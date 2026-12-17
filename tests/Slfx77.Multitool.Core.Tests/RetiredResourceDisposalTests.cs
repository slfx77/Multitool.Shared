using System.Diagnostics.CodeAnalysis;
using Slfx77.Multitool.Core.Lifetime;
using Xunit;

namespace Slfx77.Multitool.Core.Tests;

/// <summary>
///     Exercises dependent retirement, retained failed owners and callback reentrancy with deterministic fake
///     releases.
/// </summary>
public sealed class RetiredResourceDisposalTests
{
    /// <summary>Proves a failed child keeps its live prerequisite available while independent siblings still retire.</summary>
    [Fact]
    public void FailureKeepsPrerequisitesAliveWhileIndependentSiblingsRetire()
    {
        var calls = new List<string>();
        var prerequisiteAlive = true;
        var attempts = 0;
        var releases = new RetiredResourceDisposal();
        releases.Add(() =>
        {
            calls.Add("device");
            prerequisiteAlive = false;
        }, "device", 2);
        releases.Add(() =>
        {
            Assert.True(prerequisiteAlive);
            calls.Add("worker");
            if (++attempts == 1)
            {
                throw new InvalidOperationException("drain");
            }
        }, "worker");
        releases.Add(() =>
        {
            Assert.True(prerequisiteAlive);
            calls.Add("sibling");
        }, "sibling");
        releases.Add(() =>
        {
            Assert.True(prerequisiteAlive);
            calls.Add("cache");
        }, "cache", 1);
        Assert.Throws<AggregateException>(releases.Dispose);
        Assert.Equal(["worker", "sibling"], calls);
        Assert.True(prerequisiteAlive);
        releases.Dispose();
        Assert.Equal(["worker", "sibling", "worker", "cache", "device"], calls);
        Assert.False(prerequisiteAlive);
        Assert.False(releases.HasPending);
    }

    /// <summary>Checks that invalid stages reject transfer without leaving a pending release.</summary>
    [Fact]
    public void InvalidDependencyStageNeverTakesOwnership()
    {
        using var releases = new RetiredResourceDisposal();
        Assert.Throws<ArgumentOutOfRangeException>(() => releases.Add(() => { }, "invalid", -1));
        Assert.False(releases.HasPending);
    }

    /// <summary>Checks that a callback-added child blocks an existing later prerequisite until the next drain.</summary>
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

    /// <summary>Rejects transferring an earlier dependent after the prerequisite stage has already begun.</summary>
    [Fact]
    public void TransferCannotAddAnEarlierDependentAfterItsPrerequisiteStageHasBegun()
    {
        var releases = new RetiredResourceDisposal();
        var childReleased = false;
        releases.Add(() => Assert.Throws<InvalidOperationException>(() =>
            releases.Add(() => childReleased = true, "too late")), "prerequisite", 1);
        releases.Dispose();
        Assert.False(childReleased);
        Assert.False(releases.HasPending);
    }

    /// <summary>Checks exact sibling order, failed-action retry and a no-op drain after all same-stage releases succeed.</summary>
    [Fact]
    public void FailureRetainsOnlyTheFailedReleaseAndAttemptsAllOtherResources()
    {
        var calls = new List<string>();
        var retry = true;
        var releases = new RetiredResourceDisposal();
        releases.Add(() => calls.Add("before"), "before");
        releases.Add(() =>
        {
            calls.Add("failure");
            if (retry)
            {
                throw new InvalidOperationException("partial");
            }
        }, "failure");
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

    /// <summary>Proves a release callback can request disposal recursively without repeating or dropping snapshot actions.</summary>
    [Fact]
    public void ReentrantDisposalDoesNotRepeatOrLoseCurrentActions()
    {
        var calls = 0;
        var releases = new RetiredResourceDisposal();
        releases.Add(() =>
        {
            calls++;
            releases.Dispose();
        }, "reenter");
        releases.Add(() => calls++, "second");
        releases.Dispose();
        Assert.Equal(2, calls);
        Assert.False(releases.HasPending);
    }

    /// <summary>Checks that new same-stage actions stay reachable and execute only on the next outer disposal call.</summary>
    [Fact]
    public void NewActionsDuringDisposalStayOwnedUntilNextPass()
    {
        var calls = new List<string>();
        var releases = new RetiredResourceDisposal();
        releases.Add(() =>
        {
            calls.Add("first");
            releases.Add(() => calls.Add("later"), "later");
        }, "first");
        releases.Dispose();
        Assert.Equal(["first"], calls);
        Assert.True(releases.HasPending);
        releases.Dispose();
        Assert.Equal(["first", "later"], calls);
    }

    /// <summary>Checks that a throwing diagnostic sink preserves the actual failure and does not skip its independent sibling.</summary>
    [Fact]
    [SuppressMessage("Reliability", "CA2000:Dispose objects before losing scope",
        Justification = "This owner deliberately retains a permanently failing fake release so the test can inspect the original failure.")]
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

    /// <summary>Proves the IDisposable overload retains the same partially released instance for a successful second attempt.</summary>
    [Fact]
    [SuppressMessage("Reliability", "CA2000:Dispose objects before losing scope",
        Justification = "The tested owner retains and retries the resource; a separate cleanup disposal would add an unowned attempt.")]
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

    /// <summary>Preserves sibling insertion order for mixed resource kinds in both ordered and unordered stage queues.</summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    [SuppressMessage("Reliability", "CA2000:Dispose objects before losing scope",
        Justification = "Fake resources transfer to the tested owner; assertions verify their release without a second cleanup disposal.")]
    public void MixedResourcesRetireInStableStageOrder(bool reverseStages)
    {
        var calls = new List<string>();
        var releases = new RetiredResourceDisposal();
        var stages = reverseStages ? new[] { 2, 1, 0 } : [0, 1, 2];
        foreach (var stage in stages)
        {
            releases.Add(new CallbackResource(() => calls.Add($"resource {stage}")), "resource", stage);
            releases.Add(() => calls.Add($"action {stage}"), "action", stage);
            releases.Add(new CallbackResource(() => calls.Add($"sibling {stage}")), "sibling", stage);
        }

        releases.Dispose();
        Assert.Equal(["resource 0", "action 0", "sibling 0", "resource 1", "action 1", "sibling 1",
            "resource 2", "action 2", "sibling 2"], calls);
        Assert.False(releases.HasPending);
    }

    /// <summary>Direct disposable callbacks retain new dependents and do not execute reentrant disposal.</summary>
    [Fact]
    [SuppressMessage("Reliability", "CA2000:Dispose objects before losing scope",
        Justification = "Fake resources transfer to the tested owner; assertions verify their release without a second cleanup disposal.")]
    public void DisposableCallbackDefersNewDependentAndItsPrerequisite()
    {
        var calls = new List<string>();
        var releases = new RetiredResourceDisposal();
        releases.Add(new CallbackResource(() =>
        {
            calls.Add("first");
            Assert.True(releases.HasPending);
            releases.Add(new CallbackResource(() => calls.Add("later")), "later");
            releases.Dispose();
        }), "first");
        releases.Add(new CallbackResource(() => calls.Add("prerequisite")), "prerequisite", 1);

        releases.Dispose();
        Assert.Equal(["first"], calls);
        Assert.True(releases.HasPending);
        releases.Dispose();
        Assert.Equal(["first", "later", "prerequisite"], calls);
        Assert.False(releases.HasPending);
    }

    /// <summary>Preserves optional-resource validation order and leaves rejected resources with the caller.</summary>
    [Fact]
    public void DisposableTransferValidatesBeforeTakingOwnership()
    {
        var calls = 0;
        var resource = new CallbackResource(() => calls++);
        var releases = new RetiredResourceDisposal();
        releases.Add((IDisposable?)null, null!);
        Assert.Throws<ArgumentOutOfRangeException>("stage", () => releases.Add((IDisposable?)null, null!, -1));
        Assert.Throws<ArgumentOutOfRangeException>("stage", () => releases.Add(resource, null!, -1));
        Assert.Throws<ArgumentNullException>("label", () => releases.Add(resource, null!));
        Assert.False(releases.HasPending);
        releases.Dispose();
        Assert.Equal(0, calls);
        resource.Dispose();
        Assert.Equal(1, calls);
    }

    /// <summary>Runs an observable callback when an owned disposable is released.</summary>
    private sealed class CallbackResource(Action release) : IDisposable
    {
        /// <summary>Executes this resource's release callback.</summary>
        public void Dispose() => release();
    }

    /// <summary>Fake owned resource which fails once and records each actual disposal attempt.</summary>
    private sealed class RetryResource : IDisposable
    {
        /// <summary>Gets the exact number of disposal calls received by this instance.</summary>
        internal int Attempts { get; private set; }

        /// <summary>Fails the first release attempt and succeeds on subsequent calls without changing identity.</summary>
        /// <exception cref="InvalidOperationException">This is the first disposal attempt.</exception>
        public void Dispose()
        {
            if (++Attempts == 1)
            {
                throw new InvalidOperationException("retry");
            }
        }
    }
}
