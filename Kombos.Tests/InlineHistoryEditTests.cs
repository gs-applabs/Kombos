using Xunit;
namespace Kombos.Tests;

public sealed class InlineHistoryEditTests
{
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
