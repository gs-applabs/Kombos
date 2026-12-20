using Xunit;
namespace Kombos.Tests;

public sealed class InlineHistoryEditTests
{
    [Fact]
    public void RebuiltProjectChipsResolveByIdentityNotCaption()
    {
        Exception? error = null;
        var thread = new System.Threading.Thread(() =>
        {
            try
            {
                var all = new System.Windows.Controls.Button { Content = "All", Tag = new HistoryProjectChipKey(null) };
                var first = new System.Windows.Controls.Button { Content = "All", Tag = new HistoryProjectChipKey("a") };
                var second = new System.Windows.Controls.Button { Content = "All", Tag = new HistoryProjectChipKey("b") };
                var add = new System.Windows.Controls.Button { Content = "All" };
                var chips = new[] { add, all, first, second };
                Assert.Same(second, HistoryProjectChipKey.Find(chips, "b"));
                Assert.Same(first, HistoryProjectChipKey.Find(chips, "a"));
                Assert.Same(all, HistoryProjectChipKey.Find(chips, null));
                Assert.Null(HistoryProjectChipKey.Find(chips, "missing"));
                Assert.Null(HistoryProjectChipKey.Find(new[] { add }, null));
            }
            catch (Exception ex) { error = ex; }
        }) { IsBackground = true };
        thread.SetApartmentState(System.Threading.ApartmentState.STA);
        thread.Start();
        Assert.True(thread.Join(TimeSpan.FromSeconds(15)), "Native project-chip regression timed out.");
        Assert.Null(error);
    }

    [Theory]
    [InlineData(true, "new title")]
    [InlineData(false, null)]
    public void ReentrantLostFocusCannotCommitTwiceOrOverrideEscape(bool commit, string? expected)
    {
        var results = new List<string?>();
        InlineHistoryEdit? edit = null;
        edit = new InlineHistoryEdit(value => { results.Add(value); edit!.Finish("lost focus", true); });
        edit.Finish(" new title ", commit);
        edit.Finish("later", true);
        Assert.Equal(expected, Assert.Single(results));
        Assert.False(edit.IsPending);
    }
}
