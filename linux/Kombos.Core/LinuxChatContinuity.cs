namespace Kombos.Services;

/// <summary>Preserve explicit local model choices and edits made while a reply is pending.</summary>
internal static class LinuxChatContinuity
{
    internal static string? SelectModel(IReadOnlyList<string> available,string? preferred)
    {
        if(string.IsNullOrEmpty(preferred))return available.FirstOrDefault();
        return available.FirstOrDefault(m=>string.Equals(m,preferred,StringComparison.Ordinal));
    }

    internal static string AfterSend(string currentDraft,string sentDraft)=>
        string.Equals(currentDraft,sentDraft,StringComparison.Ordinal)?"":currentDraft;
}
