using Slfx77.Multitool.WinUI.Rendering;
using Xunit;

namespace Slfx77.Multitool.WinUI.Tests;

public sealed class NativeResourceDisposalTests
{
    [Fact]
    public void FailureRetainsOnlyTheFailedReleaseAndAttemptsAllOtherResources()
    {
        var calls = new List<string>();
        var retry = true;
        var releases = new NativeResourceDisposal();
        releases.Add(() => calls.Add("before"), "before");
        releases.Add(() => { calls.Add("failure"); if (retry) { throw new InvalidOperationException("partial"); } }, "failure");
        releases.Add(() => calls.Add("after"), "after");
        Assert.Throws<AggregateException>(releases.Dispose);
        Assert.Equal(["before", "failure", "after"], calls);
        Assert.True(releases.HasPending);
        retry = false;
        releases.Dispose();
        Assert.Equal(["before", "failure", "after", "failure"], calls);
        Assert.False(releases.HasPending);
        releases.Dispose();
        Assert.Equal(4, calls.Count);
    }

    [Fact]
    public void ReentrantDisposalDoesNotRepeatOrLoseCurrentActions()
    {
        var calls = 0;
        var releases = new NativeResourceDisposal();
        releases.Add(() => { calls++; releases.Dispose(); }, "reenter");
        releases.Add(() => calls++, "second");
        releases.Dispose();
        Assert.Equal(2, calls);
        Assert.False(releases.HasPending);
    }

    [Fact]
    public void NewActionsDuringDisposalStayOwnedUntilNextPass()
    {
        var calls = new List<string>();
        var releases = new NativeResourceDisposal();
        releases.Add(() => { calls.Add("first"); releases.Add(() => calls.Add("later"), "later"); }, "first");
        releases.Dispose();
        Assert.Equal(["first"], calls);
        Assert.True(releases.HasPending);
        releases.Dispose();
        Assert.Equal(["first", "later"], calls);
    }

    [Fact]
    public void ThrowingReporterCannotDiscardFailuresOrSkipTheNextRelease()
    {
        var after = false;
        var releases = new NativeResourceDisposal((_, _) => throw new InvalidOperationException("report"));
        releases.Add(() => throw new InvalidOperationException("release"), "bad");
        releases.Add(() => after = true, "after");
        var failure = Assert.Throws<AggregateException>(releases.Dispose);
        Assert.Single(failure.InnerExceptions);
        Assert.True(after);
        Assert.True(releases.HasPending);
    }

    [Fact]
    public void OwnedInstanceRemainsReachableAfterItsFirstFailedDispose()
    {
        var resource = new RetryResource();
        var releases = new NativeResourceDisposal();
        releases.Add(resource, "resource");
        Assert.Throws<AggregateException>(releases.Dispose);
        Assert.Equal(1, resource.Attempts);
        releases.Dispose();
        Assert.Equal(2, resource.Attempts);
        Assert.False(releases.HasPending);
    }

    private sealed class RetryResource : IDisposable
    {
        internal int Attempts { get; private set; }
        public void Dispose()
        {
            if (++Attempts == 1) { throw new InvalidOperationException("retry"); }
        }
    }
}
