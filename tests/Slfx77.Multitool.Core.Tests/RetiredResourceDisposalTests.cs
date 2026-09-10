using Slfx77.Multitool.Core.Lifetime;
using Xunit;

namespace Slfx77.Multitool.Core.Tests;

public sealed class RetiredResourceDisposalTests
{
    [Fact]
    public void FailureKeepsPrerequisitesAliveWhileIndependentSiblingsRetire()
    {
        var calls = new List<string>();
        var prerequisiteAlive = true;
        var attempts = 0;
        var releases = new RetiredResourceDisposal();
        releases.Add(() => { calls.Add("device"); prerequisiteAlive = false; }, "device", 2);
        releases.Add(() =>
        {
            Assert.True(prerequisiteAlive);
            calls.Add("worker");
            if (++attempts == 1) { throw new InvalidOperationException("drain"); }
        }, "worker");
        releases.Add(() => { Assert.True(prerequisiteAlive); calls.Add("sibling"); }, "sibling");
        releases.Add(() => { Assert.True(prerequisiteAlive); calls.Add("cache"); }, "cache", 1);
        Assert.Throws<AggregateException>(releases.Dispose);
        Assert.Equal(["worker", "sibling"], calls);
        Assert.True(prerequisiteAlive);
        releases.Dispose();
        Assert.Equal(["worker", "sibling", "worker", "cache", "device"], calls);
        Assert.False(prerequisiteAlive);
        Assert.False(releases.HasPending);
    }

    [Fact]
    public void InvalidDependencyStageNeverTakesOwnership()
    {
        var releases = new RetiredResourceDisposal();
        Assert.Throws<ArgumentOutOfRangeException>(() => releases.Add(() => { }, "invalid", -1));
        Assert.False(releases.HasPending);
    }

    [Fact]
    public void NewlyTransferredDependentDefersItsExistingPrerequisiteToTheNextPass()
    {
        var calls = new List<string>();
        var releases = new RetiredResourceDisposal();
        releases.Add(() =>
        {
            calls.Add("first child");
            releases.Add(() => calls.Add("late child"), "late child");
        }, "first child");
        releases.Add(() => calls.Add("prerequisite"), "prerequisite", 1);
        releases.Dispose();
        Assert.Equal(["first child"], calls);
        Assert.True(releases.HasPending);
        releases.Dispose();
        Assert.Equal(["first child", "late child", "prerequisite"], calls);
        Assert.False(releases.HasPending);
    }

    [Fact]
    public void TransferCannotAddAnEarlierDependentAfterItsPrerequisiteStageHasBegun()
    {
        var releases = new RetiredResourceDisposal();
        var childReleased = false;
        releases.Add(() => Assert.Throws<InvalidOperationException>(() =>
            releases.Add(() => childReleased = true, "too late", 0)), "prerequisite", 1);
        releases.Dispose();
        Assert.False(childReleased);
        Assert.False(releases.HasPending);
    }

    [Fact]
    public void FailureRetainsOnlyTheFailedReleaseAndAttemptsAllOtherResources()
    {
        var calls = new List<string>();
        var retry = true;
        var releases = new RetiredResourceDisposal();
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
        var releases = new RetiredResourceDisposal();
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
        var releases = new RetiredResourceDisposal();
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
        var releases = new RetiredResourceDisposal((_, _) => throw new InvalidOperationException("report"));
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
        var releases = new RetiredResourceDisposal();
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
