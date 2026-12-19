using System.Collections.Generic;
using System.Net;
using System.Net.Http;
using System.Text;
using System.Threading.Tasks;

using Kombos.Services;

using Xunit;

namespace Kombos.Tests
{
    /// <summary>Ασφάλεια του "Κόμβος Gateway": μια ιστοσελίδα (CSRF) δεν πρέπει να μπορεί να ξοδέψει τα αποθηκευμένα κλειδιά API.</summary>
    public class GatewaySafetyTests
    {
        [Fact]
        public void CheckRequestSafety_AcceptsNormalApiClient()
        {
            Assert.Null(GatewayServer.CheckRequestSafety(null, "application/json", 120));
            Assert.Null(GatewayServer.CheckRequestSafety("", "application/json; charset=utf-8", -1)); // chunked: άγνωστο μήκος
            Assert.Null(GatewayServer.CheckRequestSafety(null, "Application/JSON", GatewayServer.MaxBodyBytes));
        }

        [Fact]
        public void CheckRequestSafety_RejectsBrowserOrigin()
        {
            var r = GatewayServer.CheckRequestSafety("https://evil.example", "application/json", 10);
            Assert.NotNull(r);
            Assert.Equal(403, r!.Value.Status);
        }

        [Theory]
        [InlineData(null)]
        [InlineData("")]
        [InlineData("text/plain")]
        [InlineData("application/jsonp")]
        [InlineData("application/json-invalid")]
        [InlineData("application/json; invalid")]
        [InlineData("application/x-www-form-urlencoded")]
        [InlineData("multipart/form-data; boundary=x")]
        public void CheckRequestSafety_RejectsNonJsonContentType(string? contentType)
        {
            var r = GatewayServer.CheckRequestSafety(null, contentType, 10);
            Assert.NotNull(r);
            Assert.Equal(415, r!.Value.Status);
        }

        [Fact]
        public void CheckRequestSafety_RejectsOversizedBody()
        {
            var r = GatewayServer.CheckRequestSafety(null, "application/json", GatewayServer.MaxBodyBytes + 1);
            Assert.NotNull(r);
            Assert.Equal(413, r!.Value.Status);
        }

        [Fact]
        public async Task Request_WithOriginHeader_Returns403_EvenWithAgentsConfigured()
        {
            var server = new GatewayServer(() => new List<GatewayAgentEntry> { new("Claude", "fake-key", null, null) }, _ => { });
            Assert.True(server.TryStart(28431, out _));
            try
            {
                using var http = new HttpClient();
                using var req = new HttpRequestMessage(HttpMethod.Post, "http://127.0.0.1:28431/v1/chat/completions")
                {
                    Content = new StringContent("{\"messages\":[{\"role\":\"user\",\"content\":\"hi\"}]}", Encoding.UTF8, "application/json")
                };
                req.Headers.TryAddWithoutValidation("Origin", "https://evil.example");
                var response = await http.SendAsync(req);
                Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
            }
            finally { server.Stop(); }
        }

        [Fact]
        public async Task Request_WithTextPlain_Returns415()
        {
            var server = new GatewayServer(() => new List<GatewayAgentEntry> { new("Claude", "fake-key", null, null) }, _ => { });
            Assert.True(server.TryStart(28432, out _));
            try
            {
                using var http = new HttpClient();
                var response = await http.PostAsync("http://127.0.0.1:28432/v1/chat/completions",
                    new StringContent("{\"messages\":[{\"role\":\"user\",\"content\":\"hi\"}]}", Encoding.UTF8, "text/plain"));
                Assert.Equal(HttpStatusCode.UnsupportedMediaType, response.StatusCode);
            }
            finally { server.Stop(); }
        }

        [Fact]
        public async Task InvalidJson_Returns400()
        {
            var server = new GatewayServer(() => new List<GatewayAgentEntry>(), _ => { });
            Assert.True(server.TryStart(28433, out _));
            try
            {
                using var http = new HttpClient();
                var response = await http.PostAsync("http://127.0.0.1:28433/v1/chat/completions",
                    new StringContent("{not json", Encoding.UTF8, "application/json"));
                Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
            }
            finally { server.Stop(); }
        }
        [Theory]
        [InlineData("[]")]
        [InlineData("{\"messages\":[null]}")]
        [InlineData("{\"messages\":[{\"role\":\"tool\",\"content\":\"x\"}]}")]
        [InlineData("{\"messages\":[{\"role\":\"user\",\"content\":42}]}")]
        [InlineData("{\"messages\":[{\"role\":\"assistant\",\"content\":\"x\"}]}")]
        [InlineData("{\"messages\":[{\"role\":\"user\",\"content\":\"x\"},{\"role\":\"system\",\"content\":\"late\"}]}")]
        public async Task InvalidMessageShape_NeverReachesProvider(string json)
        {
            int calls = 0;
            using var server = new GatewayServer(() => { calls++; return new List<GatewayAgentEntry>(); }, _ => { });
            Assert.True(server.TryStart(28434, out _));
            using var http = new HttpClient();
            var response = await http.PostAsync("http://127.0.0.1:28434/v1/chat/completions",
                new StringContent(json, Encoding.UTF8, "application/json"));
            Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
            Assert.Equal(0, calls);
        }

        [Fact]
        public async Task Restart_PreservesRequestAdmission()
        {
            using var server = new GatewayServer(() => new List<GatewayAgentEntry>(), _ => { });
            for (int i = 0; i < 10; i++)
            {
                Assert.True(server.TryStart(28435, out _));
                server.Stop();
            }
            Assert.True(server.TryStart(28435, out _));
            using var http = new HttpClient();
            var response = await http.PostAsync("http://127.0.0.1:28435/v1/chat/completions",
                new StringContent("{\"messages\":[{\"role\":\"user\",\"content\":\"hi\"}]}", Encoding.UTF8, "application/json"));
            Assert.Equal(HttpStatusCode.ServiceUnavailable, response.StatusCode);
        }
        private static List<GatewayAgentEntry> TestAgents()=>new() {new("first","fake-first",null,null),new("second","fake-second",null,null)};
        private static StringContent ValidMessage()=>new("{\"messages\":[{\"role\":\"user\",\"content\":\"hello\"}]}",Encoding.UTF8,"application/json");

        [Fact]
        public async Task LeadingSystemMessagesArePreservedInOrder()
        {
            string? observed=null;
            using var server=new GatewayServer(TestAgents,_=>{},(_,prompt,history,_)=>{
                observed=prompt;
                Assert.Single(history);
                return Task.FromResult(new ClaudeResult{ReplyText="ok"});
            },TimeSpan.FromSeconds(5));
            Assert.True(server.TryStart(28440,out _));
            using var http=new HttpClient {Timeout=TimeSpan.FromSeconds(10)};
            using var response=await http.PostAsync("http://127.0.0.1:28440/v1/chat/completions",
                new StringContent("{\"messages\":[{\"role\":\"system\",\"content\":\"first\"},{\"role\":\"system\",\"content\":\"second\"},{\"role\":\"user\",\"content\":\"hello\"}]}",Encoding.UTF8,"application/json"));
            Assert.Equal(HttpStatusCode.OK,response.StatusCode);
            Assert.Equal("first\n\nsecond",observed);
        }

        [Fact]
        public async Task DeadlineCancelsProviderAndDoesNotFallback()
        {
            int calls=0;
            using var server=new GatewayServer(TestAgents,_=>{},async (_,_,_,ct)=>{
                Interlocked.Increment(ref calls);
                await Task.Delay(Timeout.InfiniteTimeSpan,ct);
                return new ClaudeResult();
            },TimeSpan.FromMilliseconds(500));
            Assert.True(server.TryStart(28436,out _));
            using var http=new HttpClient { Timeout=TimeSpan.FromSeconds(10) };
            using var response=await http.PostAsync("http://127.0.0.1:28436/v1/chat/completions",ValidMessage());
            Assert.Equal(HttpStatusCode.GatewayTimeout,response.StatusCode);
            Assert.Equal(1,calls);
        }

        [Fact]
        public async Task TransportFailureAfterDeadlineIsCancellationEvenWithOneProvider()
        {
            int calls=0;
            var logs=new List<GatewayRequestLogEntry>();
            using var server=new GatewayServer(()=>new List<GatewayAgentEntry>{new("one","fake",null,null)},logs.Add,async (_,_,_,ct)=>{
                Interlocked.Increment(ref calls);
                try { await Task.Delay(Timeout.InfiniteTimeSpan,ct); }
                catch(OperationCanceledException) { throw new System.IO.IOException("transport closed"); }
                return new ClaudeResult();
            },TimeSpan.FromMilliseconds(500));
            Assert.True(server.TryStart(28449,out _));
            using var http=new HttpClient {Timeout=TimeSpan.FromSeconds(10)};
            using var response=await http.PostAsync("http://127.0.0.1:28449/v1/chat/completions",ValidMessage());
            Assert.Equal(HttpStatusCode.GatewayTimeout,response.StatusCode);
            Assert.Equal(1,calls);
            Assert.Empty(logs);
        }

        [Fact]
        public async Task ProviderFailureRedactedAndFallbackSucceedsDespiteBrokenLogger()
        {
            var calls=new List<string>();var notes=new List<string>();
            using var server=new GatewayServer(TestAgents,e=>{notes.Add(e.Note);throw new InvalidOperationException("logger");},
                (agent,_,_,_)=>{
                    calls.Add(agent.Name);
                    if(agent.Name=="first")throw new InvalidOperationException("secret-test-token");
                    return Task.FromResult(new ClaudeResult {ReplyText="success"});
                },TimeSpan.FromSeconds(5));
            Assert.True(server.TryStart(28437,out _));
            using var http=new HttpClient();
            using var response=await http.PostAsync("http://127.0.0.1:28437/v1/chat/completions",ValidMessage());
            var body=await response.Content.ReadAsStringAsync();
            Assert.Equal(HttpStatusCode.OK,response.StatusCode);
            Assert.Contains("success",body);Assert.DoesNotContain("secret-test-token",body);
            Assert.Equal(new[]{"first","second"},calls);
            Assert.All(notes,n=>Assert.DoesNotContain("secret-test-token",n));
        }
        [Fact]
        public async Task ResponseFailureAfterProviderSuccessDoesNotRepeatPaidRequest()
        {
            int calls=0,writes=0;
            using var server=new GatewayServer(TestAgents,_=>{},(agent,_,_,_)=>{
                Interlocked.Increment(ref calls);
                return Task.FromResult(new ClaudeResult{ReplyText="completed"});
            },TimeSpan.FromSeconds(5),(_,_)=>{
                Interlocked.Increment(ref writes);
                throw new System.IO.IOException("synthetic response failure");
            });
            Assert.True(server.TryStart(28438,out _));
            using var http=new HttpClient {Timeout=TimeSpan.FromSeconds(10)};
            using var response=await http.PostAsync("http://127.0.0.1:28438/v1/chat/completions",ValidMessage());
            Assert.Equal(HttpStatusCode.InternalServerError,response.StatusCode);
            Assert.Equal(1,calls);Assert.Equal(1,writes);
            Assert.DoesNotContain("synthetic response failure",await response.Content.ReadAsStringAsync());
        }
        [Fact]
        public async Task DuplicateProviderAliasIsNotASecondPaidFallback()
        {
            var calls=new List<string>();
            using var server=new GatewayServer(()=>new List<GatewayAgentEntry>{new("first","key1",null,null),new("alias","key1",null,null),new("independent","key2",null,null)},_=>{},(agent,_,_,_)=>{
                calls.Add(agent.Name);
                if(agent.Name=="first")throw new InvalidOperationException("synthetic");
                return Task.FromResult(new ClaudeResult{ReplyText="ok"});
            },TimeSpan.FromSeconds(5));
            Assert.True(server.TryStart(28441,out _));
            using var http=new HttpClient {Timeout=TimeSpan.FromSeconds(10)};
            using var response=await http.PostAsync("http://127.0.0.1:28441/v1/chat/completions",ValidMessage());
            Assert.Equal(HttpStatusCode.OK,response.StatusCode);
            Assert.Equal(new[]{"first","independent"},calls);
        }

        [Fact]
        public async Task BrowserAdmissionCannotSpendProviderCallsButNativeClientCanFallback()
        {
            var calls=new List<string>();
            using var server=new GatewayServer(TestAgents,_=>{},(agent,_,_,_)=>{
                calls.Add(agent.Name);
                if(agent.Name=="first")throw new InvalidOperationException("synthetic");
                return Task.FromResult(new ClaudeResult{ReplyText="native-ok"});
            },TimeSpan.FromSeconds(5));
            Assert.True(server.TryStart(28439,out _));
            const string url="http://127.0.0.1:28439/v1/chat/completions";
            using var http=new HttpClient {Timeout=TimeSpan.FromSeconds(10)};
            foreach(var header in new[]{"Origin","Sec-Fetch-Site","Sec-Fetch-Mode"})
            {
                using var request=new HttpRequestMessage(HttpMethod.Post,url){Content=ValidMessage()};
                request.Headers.TryAddWithoutValidation(header,header=="Origin"?"https://example.invalid":"cross-site");
                using var rejected=await http.SendAsync(request);
                Assert.Equal(HttpStatusCode.Forbidden,rejected.StatusCode);
                Assert.Empty(calls);
            }
            using var duplicate=await http.PostAsync(url,new StringContent(
                "{\"messages\":[{\"role\":\"user\",\"content\":\"first\",\"CONTENT\":\"second\"}]}",Encoding.UTF8,"application/json"));
            Assert.Equal(HttpStatusCode.BadRequest,duplicate.StatusCode);Assert.Empty(calls);
            using var allowed=await http.PostAsync(url,ValidMessage());
            Assert.Equal(HttpStatusCode.OK,allowed.StatusCode);
            Assert.Contains("native-ok",await allowed.Content.ReadAsStringAsync());
            Assert.Equal(new[]{"first","second"},calls);
        }
        [Theory]
        [InlineData("success",200)]
        [InlineData("failure",502)]
        [InlineData("blank",502)]
        public async Task ExplicitLocalRouteNeverReadsOrCallsRemoteProviders(string outcome,int expected)
        {
            int remoteSnapshots=0,remoteCalls=0,localCalls=0;
            var logs=new List<GatewayRequestLogEntry>();
            var token=GatewayServer.CreateAccessToken();
            using var server=new GatewayServer(
                ()=>{Interlocked.Increment(ref remoteSnapshots);return TestAgents();},logs.Add,
                (_,_,_,_)=>{Interlocked.Increment(ref remoteCalls);return Task.FromResult(new ClaudeResult{ReplyText="unexpected remote"});},
                TimeSpan.FromSeconds(5),accessTokenHash:GatewayServer.HashAccessToken(token),localModel:"fixture:local",
                sendLocal:(model,system,history,ct)=>{
                    Interlocked.Increment(ref localCalls);
                    Assert.Equal("fixture:local",model);Assert.Single(history);
                    if(outcome=="failure")throw new InvalidOperationException("private-fixture-error");
                    return Task.FromResult(new ClaudeResult{ReplyText=outcome=="blank"?" ":"local-only"});
                });
            Assert.True(server.TryStart(28479,out var error),error);
            using var http=new HttpClient(new HttpClientHandler{UseProxy=false,AllowAutoRedirect=false}){Timeout=TimeSpan.FromSeconds(10)};
            const string url="http://127.0.0.1:28479/v1/chat/completions";
            StringContent LocalRequest()=>new("{\"model\":\"kombos-local\",\"messages\":[{\"role\":\"user\",\"content\":\"hello\"}]}",Encoding.UTF8,"application/json");
            using(var denied=await http.PostAsync(url,LocalRequest()))
                Assert.Equal(HttpStatusCode.Unauthorized,denied.StatusCode);
            Assert.Equal(0,localCalls);Assert.Equal(0,remoteSnapshots);
            http.DefaultRequestHeaders.Authorization=new System.Net.Http.Headers.AuthenticationHeaderValue("Bearer",token);
            using var response=await http.PostAsync(url,LocalRequest());
            var body=await response.Content.ReadAsStringAsync();
            Assert.Equal(expected,(int)response.StatusCode);
            Assert.Equal(1,localCalls);Assert.Equal(0,remoteCalls);Assert.Equal(0,remoteSnapshots);
            Assert.DoesNotContain("private-fixture-error",body);
            Assert.DoesNotContain(token,body);
            Assert.Single(logs);Assert.Equal("kombos-local",logs[0].Agent);
            Assert.Equal(outcome=="success",logs[0].Success);
            if(outcome=="success"){Assert.Contains("local-only",body);Assert.Contains("kombos-local",body);}
            else Assert.Contains("Local provider failed.",body);
        }

        [Fact]
        public async Task TokenGateDeniesBeforeProviderAndAllowsAuthorizedFallback()
        {
            var token=GatewayServer.CreateAccessToken();
            var hash=GatewayServer.HashAccessToken(token);
            var calls=new List<string>();
            using var server=new GatewayServer(TestAgents,_=>{},(agent,_,_,_)=>{
                calls.Add(agent.Name);
                if(agent.Name=="first")throw new InvalidOperationException("synthetic");
                return Task.FromResult(new ClaudeResult{ReplyText="authorized"});
            },TimeSpan.FromSeconds(5),accessTokenHash:hash);
            Assert.True(server.TryStart(28451,out _));
            const string url="http://127.0.0.1:28451/v1/chat/completions";
            using var http=new HttpClient {Timeout=TimeSpan.FromSeconds(10)};
            foreach(var value in new string?[]{null,"Bearer "+GatewayServer.CreateAccessToken(),"Basic "+token})
            {
                using var req=new HttpRequestMessage(HttpMethod.Post,url){Content=ValidMessage()};
                if(value!=null)req.Headers.TryAddWithoutValidation("Authorization",value);
                using var denied=await http.SendAsync(req);
                Assert.Equal(HttpStatusCode.Unauthorized,denied.StatusCode);
                Assert.Empty(calls);
            }
            using var good=new HttpRequestMessage(HttpMethod.Post,url){Content=ValidMessage()};
            good.Headers.TryAddWithoutValidation("Authorization","Bearer "+token);
            using var allowed=await http.SendAsync(good);
            Assert.Equal(HttpStatusCode.OK,allowed.StatusCode);
            Assert.Equal(new[]{"first","second"},calls);
            Assert.DoesNotContain(token,await allowed.Content.ReadAsStringAsync());
            Assert.False(GatewayServer.IsAuthorized("invalid",new[]{"Bearer "+token}));
            Assert.False(GatewayServer.IsAuthorized(hash,new[]{"Bearer "+token,"Bearer "+token}));
            Assert.Equal(new[]{"ChatGPT","Claude","Other"},MainWindow.GatewayProviderOrder("ChatGPT",new[]{"Claude","ChatGPT","Other"}));
        }
    }
}
