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

 // A typed tag distinguishes the unfiltered chip from the untagged New action,
 // even when a user gives two projects exactly the same displayed name.
internal readonly record struct HistoryProjectChipKey(string? ProjectId)
{
    internal static System.Windows.Controls.Button? Find(
        System.Collections.Generic.IEnumerable<System.Windows.Controls.Button> chips, string? projectId)
    {
        foreach (var chip in chips)
            if (chip.Tag is HistoryProjectChipKey key &&
                string.Equals(key.ProjectId, projectId, System.StringComparison.Ordinal))
                return chip;
        return null;
    }
}
