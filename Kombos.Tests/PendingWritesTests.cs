using System;
using System.IO;
using System.Threading.Tasks;

using Kombos.Services;

using Xunit;

namespace Kombos.Tests
{
    public class PendingWritesTests
    {
        [Fact]
        public void Wait_CoversAnEarlierWriteThatIsStillRunning()
        {
            var writes = new PendingWrites();
            var first = new TaskCompletionSource();
            writes.Track(first.Task);
            writes.Track(Task.CompletedTask); // νεότερη εγγραφή που τελείωσε ήδη
            Assert.False(writes.Wait(TimeSpan.FromMilliseconds(100)));
            first.SetResult();
            Assert.True(writes.Wait(TimeSpan.FromSeconds(5)));
        }

        [Fact]
        public void Wait_ReportsAFailedWriteWithoutThrowing()
        {
            var writes = new PendingWrites();
            writes.Track(Task.FromException(new IOException("synthetic")));
            Assert.False(writes.Wait(TimeSpan.FromSeconds(1)));
        }

        [Fact]
        public void Wait_WithNothingTrackedSucceeds() => Assert.True(new PendingWrites().Wait(TimeSpan.Zero));
    }
}
