using Kombos.Models;

namespace Kombos.Services;

/// <summary>Session-only native host of the shared GatewayServer. Always authenticated,
/// loopback-only, one local route. No external credentials or automatic fallback.</summary>
internal sealed class LinuxGatewaySession:IDisposable
{
    private sealed class State
    {
        public long Success,Failure;
    }
    private GatewayServer? _server;
    private State? _state;
    private string? _token;
    public bool Running=>_server?.IsRunning==true;
    public int Port=>_server?.Port??0;
    public int HourlyLimit{get;private set;}
    public string? Model{get;private set;}
    public string? Token=>Running?_token:null;
    public (long Success,long Failure) Counts=>_state is {} s?(Interlocked.Read(ref s.Success),Interlocked.Read(ref s.Failure)):(0,0);
    public bool Start(int port,string model,int hourlyLimit,out string? error,
        Func<string,string,List<ChatTurn>,CancellationToken,Task<ClaudeResult>>? localFixture=null)
    {
        if(Running){error="Gateway is already running.";return false;}
        if(!LocalGatewayClient.ValidModel(model)||port is <1024 or >65535||port==11434||hourlyLimit is <1 or >1000)
        {error="Invalid gateway configuration.";return false;}
        Stop();
        var token=GatewayServer.CreateAccessToken();
        var state=new State();
        var candidate=new GatewayServer(()=>new List<GatewayAgentEntry>(),entry=>{
            if(entry.Success)Interlocked.Increment(ref state.Success);
            else Interlocked.Increment(ref state.Failure);
        },(_,_,_,_)=>throw new InvalidOperationException("Remote routes are disabled."),
            TimeSpan.FromSeconds(90),attemptBudget:new GatewayAttemptBudget(),attemptsPerHour:hourlyLimit,
            localModel:model,sendLocal:localFixture)
        {
            Clients=new[]{new GatewayClientGrant("Linux session",GatewayServer.HashAccessToken(token),false,true)}
        };
        if(!candidate.TryStart(port,out error)){candidate.Dispose();return false;}
        _server=candidate;_state=state;_token=token;Model=model;HourlyLimit=hourlyLimit;return true;
    }
    public void Stop()
    {
        var old=_server;
        _server=null;_token=null;_state=null;Model=null;HourlyLimit=0;
        old?.Dispose();
    }
    public void Dispose()=>Stop();
}
