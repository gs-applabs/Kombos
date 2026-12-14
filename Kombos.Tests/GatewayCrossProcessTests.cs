using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Threading.Tasks;

using Kombos.Services;

using Xunit;

namespace Kombos.Tests
{
    /// <summary>Η πύλη απέναντι σε ΞΕΧΩΡΙΣΤΗ διεργασία-πελάτη (το curl.exe των Windows): άδεια με token και
    /// fallback παρόχου. Οι πάροχοι είναι ψεύτικοι - καμία κλήση δικτύου εκτός loopback.</summary>
    public class GatewayCrossProcessTests
    {
        private const string Body = "{\"messages\":[{\"role\":\"user\",\"content\":\"hello\"}]}";

        private static async Task<(int Status, string Body)> CurlAsync(int port, params string[] headers)
        {
            var info = new ProcessStartInfo(Path.Combine(Environment.SystemDirectory, "curl.exe"))
            {
                UseShellExecute = false, RedirectStandardOutput = true, RedirectStandardError = true, CreateNoWindow = true,
            };
            foreach (var a in new[] { "-q", "--silent", "--show-error", "--noproxy", "*", "--max-time", "20",
                         "--write-out", "\n%{http_code}", "--data-binary", Body, "-H", "Content-Type: application/json" })
                info.ArgumentList.Add(a);
            foreach (var header in headers) { info.ArgumentList.Add("-H"); info.ArgumentList.Add(header); }
            info.ArgumentList.Add($"http://127.0.0.1:{port}/v1/chat/completions");

            using var process = Process.Start(info)!;
            var output = process.StandardOutput.ReadToEndAsync();
            var error = process.StandardError.ReadToEndAsync();
            await process.WaitForExitAsync();
            Assert.True(process.ExitCode == 0, await error);
            var text = await output;
            int split = text.LastIndexOf('\n');
            return (int.Parse(text[(split + 1)..]), text[..split]);
        }

        [Theory]
        [InlineData("127.0.0.1", true)]
        [InlineData("127.0.0.1:8420", true)]
        [InlineData("LocalHost:8420", true)]
        [InlineData(null, false)]
        [InlineData("", false)]
        [InlineData("rebound.example.invalid", false)]
        [InlineData("127.0.0.1.example.invalid", false)]
        [InlineData("localhost:8420@example.invalid", false)]
        [InlineData("127.0.0.1:", false)]
        public void IsLoopbackHost_AcceptsOnlyOwnNames(string? host, bool expected) =>
            Assert.Equal(expected, GatewayServer.IsLoopbackHost(host));

        [Fact]
        public async Task ExternalProcess_NeedsTheTokenBeforeAnyProviderCall_ThenFallsBack()
        {
            var token = GatewayServer.CreateAccessToken();
            var calls = new List<string>();
            using var server = new GatewayServer(
                () => new List<GatewayAgentEntry> { new("first", "fixture-key-1", null, null), new("second", "fixture-key-2", null, null) },
                _ => { },
                (agent, _, _, _) =>
                {
                    calls.Add(agent.Name);
                    if (agent.Name == "first") throw new InvalidOperationException("fixture-key-1 rejected");
                    return Task.FromResult(new ClaudeResult { ReplyText = "from-second" });
                },
                TimeSpan.FromSeconds(10), accessTokenHash: GatewayServer.HashAccessToken(token));
            Assert.True(server.TryStart(28461, out var startError), startError);

            Assert.Equal(401, (await CurlAsync(28461)).Status);
            Assert.Equal(401, (await CurlAsync(28461, "Authorization: Bearer " + GatewayServer.CreateAccessToken())).Status);
            Assert.Equal(403, (await CurlAsync(28461, "Authorization: Bearer " + token, "Origin: https://example.invalid")).Status);
            // Άλλο Host (π.χ. DNS rebinding προς 127.0.0.1): δεν πρέπει να φτάσει σε πάροχο.
            Assert.Equal(403, (await CurlAsync(28461, "Authorization: Bearer " + token, "Host: rebound.example.invalid:28461")).Status);
            Assert.Empty(calls);

            var allowed = await CurlAsync(28461, "Authorization: Bearer " + token, "Host: localhost:28461");
            Assert.Equal(200, allowed.Status);
            Assert.Contains("from-second", allowed.Body);
            Assert.DoesNotContain("fixture-key", allowed.Body);
            Assert.Equal(new[] { "first", "second" }, calls);
        }
    }
}
