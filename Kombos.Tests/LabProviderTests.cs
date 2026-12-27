using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Text;
using System.Threading.Tasks;

using Kombos.Services;
using Kombos.Services.Lab;

using Xunit;

namespace Kombos.Tests
{
    public class LabProviderTests
    {
        [Fact]
        public void RoutingPutsLocalAndTaskPreferencesFirstAndNeverInventsProviders()
        {
            var rules = new RoutingRules { Preferred = new() { ["code"] = new() { "DeepSeek", "Gone" } } };
            var available = new[] { "Claude", "DeepSeek" };
            Assert.Equal(new[] { "local", "DeepSeek", "Claude" }, rules.Order("code", available, true));
            Assert.Equal(new[] { "DeepSeek", "Claude" }, rules.Order("code", available, false));
            rules.LocalFirst = false;
            Assert.Equal(new[] { "Claude", "DeepSeek", "local" }, rules.Order("general", available, true));
        }

        [Fact]
        public void RoutingLoadsNullPreferenceMapWithoutBreakingProviderPanel()
        {
            var path=Path.Combine(Path.GetTempPath(),"kombos-routing-"+Guid.NewGuid().ToString("N")+".json");
            try
            {
                File.WriteAllText(path,"{\"LocalFirst\":false,\"Preferred\":null}");
                var rules=RoutingRules.Load(path);
                Assert.False(rules.LocalFirst);
                Assert.Empty(rules.Preferred);
                Assert.Equal(new[]{"Claude","local"},rules.Order("general",new[]{"Claude"},true));
            }
            finally{File.Delete(path);}
        }

        [Fact]
        public void RoutingRejectsUnavailableLocalAndHandlesNullStoredPreferences()
        {
            var rules=new RoutingRules{Preferred=null!};
            Assert.Equal(new[]{"Claude"},rules.Order("general",new[]{"local","Claude","Claude",""},false));
            Assert.Equal(new[]{"local","Claude"},rules.Order("general",new[]{"Claude"},true));
        }

        [Theory]
        [InlineData("  =1+1")]
        [InlineData("\t=1+1")]
        [InlineData("\r\n@SUM(1)")]
        public void EvaluationCsvProtectsFormulaAfterWhitespace(string reply)
        {
            var result=new EvalResult{Reply=reply,Provider="local",Success=true};
            Assert.Contains("\"'"+reply+"\"",Evaluation.ToCsv(new[]{result}));
        }

        [Fact]
        public async Task EvaluationDoesNotPersistAReplyAfterCancellation()
        {
            using var cancel=new System.Threading.CancellationTokenSource();
            var recorded=new List<EvalResult>();
            await Assert.ThrowsAnyAsync<OperationCanceledException>(()=>Evaluation.RunAsync("w",new[]{"p"},new[]{"local"},
                (_,_,_)=>{cancel.Cancel();return Task.FromResult(("late response",1L,1L));},
                _=>true,cancel.Token,recorded.Add));
            Assert.Empty(recorded);
            var failed=new EvalResult{Provider="local",Success=false,Rating=5};
            Assert.Null(Assert.Single(Evaluation.Summarize(new[]{failed})).AverageRating);
        }

        [Fact]
        public void LocalModelListKeepsOnlyValidNames() =>
            Assert.Equal(new[] { "llama3:8b" }, LocalCapabilities.ParseModels("{\"data\":[{\"id\":\"llama3:8b\"},{\"id\":\"bad name\"},{\"id\":5},7]}"));

        [Fact]
        public async Task EvaluationNeedsApprovalRecordsRealCallsAndNeverScores()
        {
            int calls = 0;
            Task<(string, long, long)> Call(string provider, string prompt, System.Threading.CancellationToken ct)
            {
                calls++;
                if (provider == "Bad") throw new HttpRequestException("secret-key in message");
                return Task.FromResult(("ok", 3L, 4L));
            }
            var none = await Evaluation.RunAsync("w", new[] { "p" }, new[] { "Good" }, Call, _ => false);
            Assert.Empty(none);
            Assert.Equal(0, calls);
            await Assert.ThrowsAsync<ArgumentException>(() => Evaluation.RunAsync("w", Enumerable.Repeat("p", 26).ToList(), new[] { "A", "B" }, Call, _ => true));

            var results = await Evaluation.RunAsync("w", new[] { "p1", "p2" }, new[] { "Good", "Bad" }, Call, n => n == 4);
            var summary = Evaluation.Summarize(results);
            Assert.Equal(2, summary.Single(s => s.Provider == "Good").Succeeded);
            Assert.Equal(0, summary.Single(s => s.Provider == "Bad").Succeeded);
            Assert.All(summary, s => Assert.Null(s.AverageRating));
            results[0].Rating = 4;
            Assert.Equal(4, Evaluation.Summarize(results).Single(s => s.Provider == "Good").AverageRating);
            results[0].Reply = "=HYPERLINK(1)";
            var csv = Evaluation.ToCsv(results);
            Assert.Contains("\"'=HYPERLINK(1)\"", csv);
            Assert.DoesNotContain("secret-key", csv);
        }

        [Fact]
        public async Task EvaluationPersistsCompletedCallsBeforeCancellation()
        {
            using var cancel = new System.Threading.CancellationTokenSource();
            var recorded = new List<EvalResult>();
            int calls = 0;
            await Assert.ThrowsAnyAsync<OperationCanceledException>(() => Evaluation.RunAsync("w",
                new[] { "p1", "p2" }, new[] { "provider" },
                (_, _, _) => { calls++; return Task.FromResult(("ok", 1L, 2L)); },
                _ => true, cancel.Token, onResult: result => { recorded.Add(result); cancel.Cancel(); }));
            Assert.Equal(1, calls);
            Assert.Single(recorded);
            Assert.True(recorded[0].Success);
            Assert.Equal(0, recorded[0].Rating);
        }

        [Fact]
        public async Task EvaluationStopsIfCompletedCallCannotBeRecorded()
        {
            int calls = 0;
            await Assert.ThrowsAsync<IOException>(() => Evaluation.RunAsync("w",
                new[] { "p1", "p2" }, new[] { "provider" },
                (_, _, _) => { calls++; return Task.FromResult(("ok", 1L, 2L)); },
                _ => true, onResult: _ => throw new IOException("storage unavailable")));
            Assert.Equal(1, calls);
        }

        [Fact]
        public async Task EvaluationRecordsRequestedModelAndSeparatesHistoricalModels()
        {
            var models=new Dictionary<string,string>{{"local","fixture-a"}};
            var results=await Evaluation.RunAsync("w",new[]{"p"},new[]{"local"},
                (_,_,_)=>Task.FromResult(("reply",1L,2L)),_=>true,requestedModels:models);
            var first=Assert.Single(results);
            Assert.Equal("fixture-a",first.RequestedModel);
            var second=new EvalResult{Provider="local",RequestedModel="fixture-b",Success=true};
            var legacy=new EvalResult{Provider="local",Success=true};
            Assert.Equal(3,Evaluation.Summarize(new[]{first,second,legacy}).Count);
            Assert.Contains("requested_model",Evaluation.ToCsv(results));
            Assert.Contains("fixture-a",Evaluation.ToCsv(results));
            int calls=0;
            await Assert.ThrowsAsync<ArgumentException>(()=>Evaluation.RunAsync("w",new[]{"p"},new[]{"local"},
                (_,_,_)=>{calls++;return Task.FromResult(("reply",1L,2L));},_=>true,
                requestedModels:new Dictionary<string,string>()));
            Assert.Equal(0,calls);
        }

        [Fact]
        public void EvaluationRefusesChangedModelBeforeSending()
        {
            MainWindow.RequireSameLabModel("fixture-a","fixture-a");
            MainWindow.RequireSameLabModel(null,"fixture-b");
            Assert.Throws<InvalidOperationException>(()=>MainWindow.RequireSameLabModel("fixture-a","fixture-b"));
        }

        [Fact]
        public void BillingSeparatesUnknownZeroAndCurrenciesWithoutEstimates()
        {
            var euro=Evaluation.CreateBilling("0,125","eur","invoice",System.Globalization.CultureInfo.GetCultureInfo("el-GR"));
            var zero=Evaluation.CreateBilling("0","USD","usage_dashboard",System.Globalization.CultureInfo.InvariantCulture);
            Assert.Equal(0.125m,euro.Amount);
            var rows=new[]{new EvalResult{Billing=euro},new EvalResult{Billing=zero},new EvalResult{InputTokens=1000000}};
            var coverage=Evaluation.BillingCoverage(rows);
            Assert.Equal(2,coverage.RecordedCalls);Assert.Equal(3,coverage.TotalCalls);
            Assert.Equal(new[]{"EUR","USD"},coverage.Totals.Select(b=>b.Currency));
            Assert.Equal(0m,coverage.Totals.Single(b=>b.Currency=="USD").Amount);
            var csv=Evaluation.ToCsv(rows);
            Assert.Contains("billed_amount_user_reported",csv);
            Assert.Contains("0.125,\"EUR\",\"invoice\"",csv);
            Assert.Contains("0,\"USD\",\"usage_dashboard\"",csv);
            Assert.Throws<ArgumentException>(()=>Evaluation.CreateBilling("-1","EUR","invoice",System.Globalization.CultureInfo.InvariantCulture));
            Assert.Throws<ArgumentException>(()=>Evaluation.CreateBilling("1","EUR","estimate",System.Globalization.CultureInfo.InvariantCulture));
            Assert.Throws<ArgumentException>(()=>Evaluation.CreateBilling("1","EU","invoice",System.Globalization.CultureInfo.InvariantCulture));
        }

        [Fact]
        public void BillingUpdatesOnlyExactSelectedCallAndRejectsStaleEvidence()
        {
            var root=Path.Combine(Path.GetTempPath(),"kombos-billing-"+Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(root);
            try
            {
                var store=new EvalStore(Path.Combine(root,"eval.json"));
                var first=new EvalResult{Workload="w",Provider="local",Prompt=1,RequestedModel="a",AtUtc=DateTime.UtcNow};
                var second=new EvalResult{Workload="w",Provider="local",Prompt=2,RequestedModel="a",AtUtc=first.AtUtc};
                store.Save(new(){first,second});
                var bill=Evaluation.CreateBilling("0.25","EUR","invoice",System.Globalization.CultureInfo.InvariantCulture);
                var rows=store.RecordBilling(first,bill);
                Assert.Equal(bill,rows[0].Billing);Assert.Null(rows[1].Billing);
                Assert.Throws<InvalidOperationException>(()=>store.RecordBilling(first,null));
                store.RecordBilling(rows[0],null);
                Assert.All(store.Load(),r=>Assert.Null(r.Billing));
            }
            finally{Directory.Delete(root,true);}
        }

        [Fact]
        public void MemoryImportMergesWithoutDuplicatesOrOversizedEntries()
        {
            var json = "[\"b\",\"A\",null,\"  \",\"" + new string('x', HiveMemoryStore.MaxFactChars + 1) + "\",\"c\"]";
            Assert.Equal(new[] { "a", "b", "c" }, HiveMemoryStore.Merge(new() { "a" }, json));
            Assert.Equal(new[] { "a" }, HiveMemoryStore.Merge(new(), HiveMemoryStore.Export(new() { "a" })));
        }

        [Fact]
        public void RedactorMasksKnownSecretShapesAndLeavesTextAlone()
        {
            var fake = "sk-" + new string('a', 24);
            const string pemLabel = "PRIVATE KEY"; // Construct synthetic redaction input at runtime.
            var text = $"key {fake}\npassword = hunter2hunter2\nAuthorization: Bearer abcdefgh12345678\n-----BEGIN {pemLabel}-----\nAAAA\n-----END {pemLabel}-----";
            var clean = Redactor.Clean(text);
            Assert.DoesNotContain(fake, clean);
            Assert.DoesNotContain("hunter2", clean);
            Assert.DoesNotContain("abcdefgh12345678", clean);
            Assert.DoesNotContain("AAAA", clean);
            Assert.Contains("password = [REDACTED]", clean);
            const string plain = "Ο κωδικός προϊόντος και το token της πύλης εξηγούνται στη σελίδα 4.";
            Assert.Equal(plain, Redactor.Clean(plain));
        }

        [Fact]
        public async Task RevokedLastCredentialNeverReopensAnonymousAccess()
        {
            int snapshots=0,calls=0;
            using var server=new GatewayServer(()=>{snapshots++;return new List<GatewayAgentEntry>{new("fixture","key",null,null)};},
                _=>{},(_,_,_,_)=>{calls++;return Task.FromResult(new ClaudeResult{ReplyText="unexpected"});},
                TimeSpan.FromSeconds(10)){RequireAuthorization=true};
            Assert.True(server.TryStart(28479,out var error),error);
            using var http=new HttpClient();
            foreach(string? token in new string?[]{null,GatewayServer.CreateAccessToken()})
            {
                using var get=new HttpRequestMessage(HttpMethod.Get,"http://127.0.0.1:28479/v1/models");
                using var post=new HttpRequestMessage(HttpMethod.Post,"http://127.0.0.1:28479/v1/chat/completions")
                {Content=new StringContent("{\"messages\":[{\"role\":\"user\",\"content\":\"hi\"}]}",Encoding.UTF8,"application/json")};
                if(token!=null){get.Headers.Authorization=new AuthenticationHeaderValue("Bearer",token);post.Headers.Authorization=new AuthenticationHeaderValue("Bearer",token);}
                using var discovery=await http.SendAsync(get);using var completion=await http.SendAsync(post);
                Assert.Equal(HttpStatusCode.Unauthorized,discovery.StatusCode);
                Assert.Equal(HttpStatusCode.Unauthorized,completion.StatusCode);
            }
            Assert.Equal(0,snapshots+calls);
        }

        [Theory]
        [InlineData("success",true,200,0)]
        [InlineData("failure",true,200,1)]
        [InlineData("blank",true,200,1)]
        [InlineData("failure",false,403,0)]
        [InlineData("budget",true,429,0)]
        public async Task ExplicitLocalFirstRouteRequiresBothPermissionsAndUsesRemoteOnlyAfterLocalFailure(
            string outcome,bool allowRemote,int expectedStatus,int expectedRemoteCalls)
        {
            var token=GatewayServer.CreateAccessToken();
            int localCalls=0,remoteCalls=0,snapshots=0;
            using var server=new GatewayServer(
                ()=>{snapshots++;return new List<GatewayAgentEntry>{new("remote-fixture","fixture-key",null,null)};},
                _=>{},(_,_,_,_)=>{remoteCalls++;return Task.FromResult(new ClaudeResult{ReplyText="remote result"});},
                TimeSpan.FromSeconds(10),attemptsPerHour:outcome=="budget"?1:0,localModel:"fixture:local",
                sendLocal:(_,_,_,_)=>{
                    localCalls++;
                    if(outcome is "failure" or "budget")throw new IOException("fixture local failure");
                    return Task.FromResult(new ClaudeResult{ReplyText=outcome=="blank"?" ":"local result"});
                })
            {
                Clients=new[]{new GatewayClientGrant("fixture-client",GatewayServer.HashAccessToken(token),allowRemote,true)}
            };
            Assert.True(server.TryStart(28480,out var error),error);
            using var http=new HttpClient();
            using var request=new HttpRequestMessage(HttpMethod.Post,"http://127.0.0.1:28480/v1/chat/completions")
            {
                Content=new StringContent("{\"model\":\"kombos-local-first\",\"messages\":[{\"role\":\"user\",\"content\":\"hi\"}],\"stream\":false}",Encoding.UTF8,"application/json")
            };
            request.Headers.Authorization=new AuthenticationHeaderValue("Bearer",token);
            using var response=await http.SendAsync(request);
            Assert.Equal(expectedStatus,(int)response.StatusCode);
            Assert.Equal(allowRemote?1:0,localCalls);
            Assert.Equal(expectedRemoteCalls,remoteCalls);
            if(outcome=="success"||!allowRemote)Assert.Equal(0,snapshots);
            var body=await response.Content.ReadAsStringAsync();
            if(outcome=="success")Assert.Contains("\"model\":\"kombos-local\"",body);
            if(expectedRemoteCalls==1)Assert.Contains("remote result",body);
            Assert.DoesNotContain("fixture-key",body);
        }

        [Fact]
        public async Task GatewayClientsGetOnlyTheirOwnRoutes()
        {
            var localOnly = GatewayServer.CreateAccessToken();
            var remoteOnly = GatewayServer.CreateAccessToken();
            var log = new List<GatewayRequestLogEntry>();
            int remoteCalls = 0, localCalls = 0;
            using var server = new GatewayServer(() => new List<GatewayAgentEntry> { new("Claude", "fixture", null, null) }, log.Add,
                (_, _, _, _) => { remoteCalls++; return Task.FromResult(new ClaudeResult { ReplyText = "remote" }); },
                TimeSpan.FromSeconds(10), localModel: "llama3",
                sendLocal: (_, _, _, _) => { localCalls++; return Task.FromResult(new ClaudeResult { ReplyText = "local" }); })
            {
                Clients = new[]
                {
                    new GatewayClientGrant("editor", GatewayServer.HashAccessToken(localOnly), AllowRemote: false, AllowLocal: true),
                    new GatewayClientGrant("script", GatewayServer.HashAccessToken(remoteOnly), AllowRemote: true, AllowLocal: false),
                }
            };
            Assert.True(server.TryStart(28463, out var error), error);
            using var http = new HttpClient();

            async Task<(HttpStatusCode Status, string Body)> Send(string? token, string? model)
            {
                var request = model == null
                    ? new HttpRequestMessage(HttpMethod.Get, "http://127.0.0.1:28463/v1/models")
                    : new HttpRequestMessage(HttpMethod.Post, "http://127.0.0.1:28463/v1/chat/completions")
                    { Content = new StringContent("{\"model\":\"" + model + "\",\"messages\":[{\"role\":\"user\",\"content\":\"hi\"}]}", Encoding.UTF8, "application/json") };
                if (token != null) request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
                var response = await http.SendAsync(request);
                return (response.StatusCode, await response.Content.ReadAsStringAsync());
            }

            Assert.Equal(HttpStatusCode.Unauthorized, (await Send(null, "kombos-auto")).Status);
            Assert.Equal(HttpStatusCode.Unauthorized, (await Send(GatewayServer.CreateAccessToken(), "kombos-auto")).Status);
            Assert.Equal(HttpStatusCode.Forbidden, (await Send(localOnly, "kombos-auto")).Status);
            Assert.Equal(HttpStatusCode.Forbidden, (await Send(remoteOnly, "kombos-local")).Status);
            Assert.Equal(HttpStatusCode.Forbidden,(await Send(localOnly,GatewayServer.LocalFirstRoute)).Status);
            Assert.Equal(HttpStatusCode.Forbidden,(await Send(remoteOnly,GatewayServer.LocalFirstRoute)).Status);
            Assert.DoesNotContain(GatewayServer.LocalFirstRoute,(await Send(localOnly,null)).Body);
            Assert.DoesNotContain(GatewayServer.LocalFirstRoute,(await Send(remoteOnly,null)).Body);
            Assert.DoesNotContain("kombos-auto", (await Send(localOnly, null)).Body);
            Assert.DoesNotContain("kombos-local", (await Send(remoteOnly, null)).Body);
            Assert.Equal(0, remoteCalls + localCalls);

            Assert.Equal(HttpStatusCode.OK, (await Send(localOnly, "kombos-local")).Status);
            Assert.Equal(HttpStatusCode.OK, (await Send(remoteOnly, "kombos-auto")).Status);
            Assert.Equal((1, 1), (remoteCalls, localCalls));
            Assert.Contains(log, e => e.Note.StartsWith("script · ", StringComparison.Ordinal));
        }
    }
}
