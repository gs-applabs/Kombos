using Kombos.Models;
using Kombos.Services.Lab;

namespace Kombos.Services;

/// <summary>Local-only, explicitly admitted comparison using the canonical evaluation engine.</summary>
internal static class LinuxEvaluationSession
{
    internal const int MaxModels=5;
    internal static Task<List<EvalResult>> RunAsync(string prompt,IReadOnlyList<string> models,
        bool approved,CancellationToken ct,Action<EvalResult>? onResult=null,
        Func<string,string,CancellationToken,Task<(string Reply,long In,long Out)>>? fixture=null)
    {
        if(models.Count is <1 or >MaxModels||models.Any(m=>!LocalGatewayClient.ValidModel(m))||
            models.Distinct(StringComparer.Ordinal).Count()!=models.Count)
            throw new ArgumentException("Select one to five distinct local models.");
        var call=fixture??CallAsync;
        return Evaluation.RunAsync("linux-local",new[]{prompt},models,async (model,text,token)=>
            {
                var response=await call(model,text,token);
                token.ThrowIfCancellationRequested();
                return response;
            },count=>approved&&count<=MaxModels,ct,onResult);
    }
    private static async Task<(string Reply,long In,long Out)> CallAsync(string model,string prompt,CancellationToken ct)
    {
        using var limit=CancellationTokenSource.CreateLinkedTokenSource(ct);
        limit.CancelAfter(TimeSpan.FromSeconds(120));
        var result=await LocalGatewayClient.SendAsync(model,"You are the local Kombos assistant.",
            new(){new ChatTurn{Role="user",Content=prompt}},limit.Token);
        return (result.ReplyText,result.InputTokens,result.OutputTokens);
    }
}
