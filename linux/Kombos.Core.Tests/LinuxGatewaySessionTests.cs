using System.Net;
using System.Net.Http.Headers;
using System.Net.Sockets;
using System.Text;
using Kombos.Models;
using Kombos.Services;
using Xunit;

namespace Kombos.Core.Tests;
public sealed class LinuxGatewaySessionTests
{
    private static int FreePort()
    {
        var listener=new TcpListener(IPAddress.Loopback,0);listener.Start();
        int port=((IPEndPoint)listener.LocalEndpoint).Port;listener.Stop();return port;
    }
    [Fact]
    public async Task RealLoopbackRequiresTokenAndNeverRoutesRemote()
    {
        using var session=new LinuxGatewaySession();int calls=0;
        var port=FreePort();
        Assert.True(session.Start(port,"fixture-model",1,out var error,(_,_,_,_)=>{
            Interlocked.Increment(ref calls);return Task.FromResult(new ClaudeResult{ReplyText="synthetic result"});
        }),error);
        var token=session.Token;Assert.NotNull(token);
        Assert.Equal(port,session.Port);Assert.Equal(1,session.HourlyLimit);
        Assert.False(session.Start(port,"other-model",20,out _));
        Assert.Equal(1,session.HourlyLimit);Assert.Equal("fixture-model",session.Model);
        using var client=new HttpClient(new HttpClientHandler{UseProxy=false}){BaseAddress=new Uri($"http://127.0.0.1:{port}"),Timeout=TimeSpan.FromSeconds(10)};
        using var denied=await client.GetAsync("/v1/models");Assert.Equal(HttpStatusCode.Unauthorized,denied.StatusCode);
        client.DefaultRequestHeaders.Authorization=new AuthenticationHeaderValue("Bearer",token);
        using var models=await client.GetAsync("/v1/models");models.EnsureSuccessStatusCode();
        var body=await models.Content.ReadAsStringAsync();
        Assert.Contains("kombos-local",body);Assert.DoesNotContain("kombos-auto",body);Assert.DoesNotContain(token!,body);
        using var browser=new HttpRequestMessage(HttpMethod.Get,"/v1/models");browser.Headers.TryAddWithoutValidation("Origin","https://example.invalid");
        using var forbidden=await client.SendAsync(browser);Assert.Equal(HttpStatusCode.Forbidden,forbidden.StatusCode);
        Task<HttpResponseMessage> Ask(string model)=>client.PostAsync("/v1/chat/completions",
            new StringContent(System.Text.Json.JsonSerializer.Serialize(new{model,messages=new[]{new{role="user",content="synthetic"}},stream=false}),Encoding.UTF8,"application/json"));
        using var remote=await Ask("kombos-auto");Assert.Equal(HttpStatusCode.Forbidden,remote.StatusCode);
        Assert.Equal(0,calls);
        using var local=await Ask("kombos-local");local.EnsureSuccessStatusCode();Assert.Contains("synthetic result",await local.Content.ReadAsStringAsync());
        using var limit=await Ask("kombos-local");Assert.Equal(HttpStatusCode.TooManyRequests,limit.StatusCode);Assert.Equal(1,calls);
        Assert.Equal((1L,0L),session.Counts);
        session.Stop();Assert.False(session.Running);Assert.Null(session.Token);
        Assert.Equal(0,session.HourlyLimit);Assert.Equal(0,session.Port);
        Assert.True(session.Start(port,"fixture-model",7,out error),error);Assert.NotEqual(token,session.Token);
        Assert.Equal(7,session.HourlyLimit);
        using var revoked=await client.GetAsync("/v1/models");Assert.Equal(HttpStatusCode.Unauthorized,revoked.StatusCode);
    }
}
