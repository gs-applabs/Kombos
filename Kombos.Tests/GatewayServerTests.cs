using System.Collections.Generic;
using System.Net;
using System.Net.Http;
using System.Text;
using System.Threading.Tasks;

using Kombos.Services;

using Xunit;

namespace Kombos.Tests
{
    /// <summary>"Κόμβος Gateway" (v4.6.0) - επιβεβαιώνει ότι ο HttpListener πράγματι δένει σε loopback και
    /// επιστρέφει τους σωστούς κωδικούς κατάστασης, χωρίς να χρειάζεται πραγματικό κλειδί API (η διαδρομή
    /// "κανένα agent ρυθμισμένο" καλύπτεται πλήρως τοπικά).</summary>
    public class GatewayServerTests
    {
        [Fact]
        public async Task NoAgentsConfigured_Returns503()
        {
            var server = new GatewayServer(() => new List<GatewayAgentEntry>(), _ => { });
            Assert.True(server.TryStart(28421, out _));
            try
            {
                using var http = new HttpClient();
                var response = await http.PostAsync("http://127.0.0.1:28421/v1/chat/completions",
                    new StringContent("{\"messages\":[{\"role\":\"user\",\"content\":\"hi\"}]}", Encoding.UTF8, "application/json"));
                Assert.Equal(HttpStatusCode.ServiceUnavailable, response.StatusCode);
            }
            finally { server.Stop(); }
        }

        [Fact]
        public async Task WrongPathOrMethod_Returns404()
        {
            var server = new GatewayServer(() => new List<GatewayAgentEntry>(), _ => { });
            Assert.True(server.TryStart(28422, out _));
            try
            {
                using var http = new HttpClient();
                var response = await http.GetAsync("http://127.0.0.1:28422/");
                Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
            }
            finally { server.Stop(); }
        }

        [Theory]
        [InlineData("true")]
        [InlineData("null")]
        [InlineData("\"true\"")]
        public async Task UnsupportedStreamNeverSelectsProvider(string stream)
        {
            int selections = 0;
            using var server = new GatewayServer(() => { selections++; return new List<GatewayAgentEntry>(); }, _ => { });
            Assert.True(server.TryStart(28424, out _));
            using var http = new HttpClient();
            var response = await http.PostAsync("http://127.0.0.1:28424/v1/chat/completions",
                new StringContent("{\"stream\":" + stream + ",\"messages\":[{\"role\":\"user\",\"content\":\"hi\"}]}", Encoding.UTF8, "application/json"));
            Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
            Assert.Equal(0, selections);
        }

        [Fact]
        public async Task EmptyMessages_Returns400()
        {
            var server = new GatewayServer(() => new List<GatewayAgentEntry> { new("Claude", "fake-key", null, null) }, _ => { });
            Assert.True(server.TryStart(28423, out _));
            try
            {
                using var http = new HttpClient();
                var response = await http.PostAsync("http://127.0.0.1:28423/v1/chat/completions",
                    new StringContent("{\"messages\":[]}", Encoding.UTF8, "application/json"));
                Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
            }
            finally { server.Stop(); }
        }
        [Fact]
        public async Task DiscoveryIsAuthorizedAndNeverCallsAProvider()
        {
            var token = GatewayServer.CreateAccessToken();
            int selections = 0, calls = 0;
            bool configured = true;
            using var server = new GatewayServer(() => {
                selections++;
                return configured ? new List<GatewayAgentEntry> { new("Claude", "fixture-secret", null, null) } : new();
            }, _ => {}, (_,_,_,_) => {
                calls++;
                return Task.FromResult(new Kombos.Models.ClaudeResult { ReplyText = "ok" });
            }, System.TimeSpan.FromSeconds(5), accessTokenHash: GatewayServer.HashAccessToken(token));
            Assert.True(server.TryStart(28453, out _));
            using var http = new HttpClient { Timeout = System.TimeSpan.FromSeconds(10) };
            const string url = "http://127.0.0.1:28453/v1/models";
            using var denied = await http.GetAsync(url);
            Assert.Equal(HttpStatusCode.Unauthorized, denied.StatusCode);
            Assert.Equal(0, selections);
            http.DefaultRequestHeaders.Authorization = new System.Net.Http.Headers.AuthenticationHeaderValue("Bearer", token);
            using var browser = new HttpRequestMessage(HttpMethod.Get, url);
            browser.Headers.TryAddWithoutValidation("Origin", "https://example.invalid");
            using var blocked = await http.SendAsync(browser);
            Assert.Equal(HttpStatusCode.Forbidden, blocked.StatusCode);
            Assert.Equal(0, selections);
            using var response = await http.GetAsync(url);
            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            var json = await response.Content.ReadAsStringAsync();
            Assert.Contains("kombos-auto", json);
            Assert.DoesNotContain("fixture-secret", json);
            Assert.DoesNotContain(token, json);
            Assert.True(response.Headers.CacheControl?.NoStore == true);
            configured = false;
            using var empty = await http.GetAsync(url);
            Assert.Equal(HttpStatusCode.OK, empty.StatusCode);
            Assert.Contains("\"data\":[]", await empty.Content.ReadAsStringAsync());
            Assert.Equal(2, selections);
            Assert.Equal(0, calls);
        }
    }
}
