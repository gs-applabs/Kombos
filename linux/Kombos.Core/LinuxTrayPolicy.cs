namespace Kombos.Services;

/// <summary>Tray commands must not silently discard a draft, an unsaved answer
/// or an active request. No hidden-window/background-close assumption.</summary>
internal static class LinuxTrayPolicy
{
    internal static bool CanChangeConversationOrExit(bool busy,bool unsavedReply,string? draft,bool modal)
        => !busy&&!unsavedReply&&string.IsNullOrWhiteSpace(draft)&&!modal;
}
