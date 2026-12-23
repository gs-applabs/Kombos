using System;
using System.Collections.Generic;
using System.IO;
using System.Net.Sockets;
using System.Text;
using System.Threading.Tasks;

using Kombos.Services;

using Xunit;

namespace Kombos.Tests
{
    /// <summary>Ο πελάτης που δηλώνει σώμα και δεν το ολοκληρώνει δεν πρέπει να κρατά θέση της πύλης
    /// πέρα από την προθεσμία του αιτήματος.</summary>
    public class GatewayStalledBodyTests
    {
        [Fact]
        public async Task StalledBodyIsAnsweredAtTheDeadlineWithoutCallingAProvider()
        {
            int selections = 0, calls = 0;
            using var server = new GatewayServer(
                () => { selections++; return new List<GatewayAgentEntry> { new("Claude", "fixture-secret", null, null) }; },
                _ => { },
                (_, _, _, _) => { calls++; return Task.FromResult(new ClaudeResult { ReplyText = "ok" }); },
                TimeSpan.FromSeconds(1));
            Assert.True(server.TryStart(28462, out var error), error);

            using var client = new TcpClient();
            await client.ConnectAsync("127.0.0.1", 28462);
            var stream = client.GetStream();
            var partial = "POST /v1/chat/completions HTTP/1.1\r\nHost: 127.0.0.1:28462\r\n" +
                          "Content-Type: application/json\r\nContent-Length: 200\r\n\r\n{\"messages\":";
            await stream.WriteAsync(Encoding.ASCII.GetBytes(partial));

            using var reader = new StreamReader(stream, Encoding.ASCII);
            var status = await reader.ReadLineAsync().WaitAsync(TimeSpan.FromSeconds(10));

            Assert.Contains(" 504 ", status);
            Assert.Equal(0, selections);
            Assert.Equal(0, calls);
        }
    }
}
