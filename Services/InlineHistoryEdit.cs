namespace Kombos;

// Finish an inline editor exactly once. Rebuilding the visual tree can raise
// LostFocus synchronously, including after an explicit Escape.
internal sealed class InlineHistoryEdit(Action<string?> complete)
{
    internal bool IsPending { get; private set; } = true;
    internal void Finish(string? text, bool commit)
    {
        if (!IsPending) return;
        IsPending = false;
        string? value = commit ? text?.Trim() : null;
        complete(string.IsNullOrEmpty(value) ? null : value);
    }
}
