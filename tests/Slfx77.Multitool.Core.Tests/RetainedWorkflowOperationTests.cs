// SPDX-License-Identifier: 0BSD

using Slfx77.Multitool.Core.Media;
using Slfx77.Multitool.Core.Workflows;
using Xunit;

namespace Slfx77.Multitool.Core.Tests;

/// <summary>Checks retained workflow admission, original-input lifetime and explicit cleanup retries.</summary>
public sealed class RetainedWorkflowOperationTests
{
    private static readonly RetainedWorkflowOperationMessages Messages = new(
        "No mesh export action owns input retirement.",
        "The mesh export action has already drained.",
        "Mesh export input preparation failed.",
        "Mesh export and input retirement failed.",
        "Mesh export cleanup reporting failed.",
        "Mesh export input retirement failed again.",
        "Mesh export retirement failed.");

    /// <summary>Admission captures the original input before yielding and a busy call neither acquires nor runs.</summary>
    /// <returns>Completion after the original action and a later action on the replacement input finish.</returns>
    [Fact]
    public async Task AdmissionRetainsOriginalInputSynchronouslyAndRejectsBusyCalls()
    {
        var history = new List<string>();
        var originalResource = new MediaInputLeaseTestResource("original", history);
        var replacementResource = new MediaInputLeaseTestResource("replacement", history);
        await using var original = new MediaInputOwner(originalResource);
        await using var replacement = new MediaInputOwner(replacementResource);
        var current = original;
        var acquisitions = 0;
        var reports = new List<Exception>();
        await using var workflow = new RetainedWorkflowOperation(() =>
        {
            acquisitions++;
            return current.AcquireLease();
        }, static _ => null, static () => { }, reports.Add, static () => { }, Messages);
        var release = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var entered = false;
        var pending = workflow.RunAsync(async () =>
        {
            entered = true;
            Assert.Equal(1, acquisitions);
            await release.Task.WaitAsync(TestContext.Current.CancellationToken);
            Assert.Equal(0, originalResource.Calls);
        });
        try
        {
            Assert.True(entered);
            Assert.True(workflow.IsBusy);
            Assert.False(pending.IsCompleted);
            current = replacement;
            await original.DisposeAsync();
            Assert.Equal(0, originalResource.Calls);
            var rejectedCalls = 0;
            await workflow.RunAsync(() =>
            {
                rejectedCalls++;
                return Task.CompletedTask;
            });
            Assert.Equal(0, rejectedCalls);
            Assert.Equal(1, acquisitions);
            release.SetResult();
            await pending.WaitAsync(TestContext.Current.CancellationToken);
            Assert.False(workflow.IsBusy);
            Assert.Equal(1, originalResource.Calls);
            Assert.Equal(0, replacementResource.Calls);
            await workflow.RunAsync(() =>
            {
                Assert.Equal(2, acquisitions);
                Assert.Equal(0, replacementResource.Calls);
                return Task.CompletedTask;
            });
            Assert.Empty(reports);
        }
        finally
        {
            release.TrySetResult();
            await pending.WaitAsync(TestContext.Current.CancellationToken);
        }
    }

    /// <summary>Repeated projected references retain one ordered prerequisite and keep the source through live reporting.</summary>
    /// <returns>Completion after explicit retirement drains both distinct prerequisites before the source.</returns>
    [Fact]
    public async Task ProjectedPrerequisitesAreDeduplicatedAndRetireBeforeTheirSource()
    {
        var history = new List<string>();
        var childStarted = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var releaseChild = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var first = new MediaInputLeaseTestResource("first", history, _ =>
        {
            childStarted.TrySetResult();
            return new ValueTask(releaseChild.Task);
        });
        var second = new MediaInputLeaseTestResource("second", history);
        var firstRetirement = new EqualRetirement(first);
        var secondRetirement = new EqualRetirement(second);
        Assert.NotSame(firstRetirement, secondRetirement);
        Assert.Equal(firstRetirement, secondRetirement);
        var source = new MediaInputLeaseTestResource("source", history);
        await using var input = new MediaInputOwner(source);
        var firstFailure = new IOException("First child still owns its input.");
        var duplicateFailure = new IOException("The same child was observed again.");
        var secondFailure = new IOException("Second child still owns its input.");
        var reports = new List<Exception>();
        var projections = new List<Exception>();
        RetainedWorkflowOperation? workflow = null;
        workflow = new RetainedWorkflowOperation(input.AcquireLease, error =>
        {
            projections.Add(error);
            return ReferenceEquals(error, secondFailure) ? secondRetirement : firstRetirement;
        }, static () => { }, error =>
        {
            Assert.True(workflow!.IsBusy);
            Assert.Empty(history);
            reports.Add(error);
        }, static () => { }, Messages);
        await workflow.RunAsync(async () =>
        {
            await input.DisposeAsync();
            var receive = workflow.CaptureInputFailure();
            receive(firstFailure);
            receive(duplicateFailure);
            receive(secondFailure);
            throw firstFailure;
        });
        Assert.Same(firstFailure, Assert.Single(reports));
        Assert.Equal(4, projections.Count);
        Assert.Empty(history);
        var retirement = workflow.DisposeAsync().AsTask();
        try
        {
            await childStarted.Task.WaitAsync(TestContext.Current.CancellationToken);
            Assert.False(retirement.IsCompleted);
            Assert.Equal(1, first.Calls);
            Assert.Equal(0, second.Calls);
            Assert.Equal(0, source.Calls);
        }
        finally
        {
            releaseChild.TrySetResult();
        }

        await retirement.WaitAsync(TestContext.Current.CancellationToken);
        await workflow.DisposeAsync();
        Assert.Equal(["first", "second", "source"], history);
        Assert.Equal(1, first.Calls);
        Assert.Equal(1, second.Calls);
        Assert.Equal(1, source.Calls);
    }

    /// <summary>A captured receiver closes with its action and cannot attach a late failure to a later admitted action.</summary>
    /// <returns>Completion after the successor action retires its own projected prerequisite.</returns>
    [Fact]
    public async Task CapturedReceiverRejectsLateFailureWithoutRebindingToTheNextAction()
    {
        var history = new List<string>();
        var child = new MediaInputLeaseTestResource("child", history);
        var source = new MediaInputLeaseTestResource("source", history);
        await using var input = new MediaInputOwner(source);
        var projections = new List<Exception>();
        var reports = new List<Exception>();
        await using var workflow = new RetainedWorkflowOperation(input.AcquireLease, error =>
        {
            projections.Add(error);
            return child;
        }, static () => { }, reports.Add, static () => { }, Messages);
        Assert.Equal(Messages.NoAction,
            Assert.Throws<InvalidOperationException>(() => workflow.CaptureInputFailure()).Message);
        Action<Exception>? firstReceiver = null;
        await workflow.RunAsync(() =>
        {
            firstReceiver = workflow.CaptureInputFailure();
            return Task.CompletedTask;
        });
        Assert.NotNull(firstReceiver);
        var failure = new IOException("Only the successor may retain this child.");
        Assert.Equal(Messages.Drained,
            Assert.Throws<InvalidOperationException>(() => firstReceiver(failure)).Message);
        var release = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        Action<Exception>? secondReceiver = null;
        var pending = workflow.RunAsync(() =>
        {
            secondReceiver = workflow.CaptureInputFailure();
            return release.Task;
        });
        try
        {
            Assert.NotNull(secondReceiver);
            Assert.NotSame(firstReceiver, secondReceiver);
            Assert.Equal(Messages.Drained,
                Assert.Throws<InvalidOperationException>(() => firstReceiver(failure)).Message);
            Assert.Empty(projections);
            secondReceiver(failure);
            Assert.Same(failure, Assert.Single(projections));
            await input.DisposeAsync();
            Assert.Empty(history);
        }
        finally
        {
            release.TrySetResult();
        }

        await pending.WaitAsync(TestContext.Current.CancellationToken);
        Assert.Equal(Messages.NoAction,
            Assert.Throws<InvalidOperationException>(() => workflow.CaptureInputFailure()).Message);
        Assert.Equal(Messages.Drained,
            Assert.Throws<InvalidOperationException>(() => secondReceiver(failure)).Message);
        await workflow.DisposeAsync();
        Assert.Equal(["child", "source"], history);
        Assert.Empty(reports);
    }

    /// <summary>Failed child cleanup stays dormant through later actions and retries only during explicit retirement.</summary>
    /// <returns>Completion after two explicit retirement attempts finish the child and its retained source lease.</returns>
    [Fact]
    public async Task FailedChildWaitsForExplicitRetirementAndRetainsSourceAcrossRetries()
    {
        var history = new List<string>();
        var childFailure = new IOException("Child retirement is temporarily blocked.");
        var child = new MediaInputLeaseTestResource("child", history,
            attempt => attempt <= 2 ? ValueTask.FromException(childFailure) : ValueTask.CompletedTask);
        var source = new MediaInputLeaseTestResource("source", history);
        await using var input = new MediaInputOwner(source);
        var reports = new List<Exception>();
        var cancelCalls = 0;
        var workflow = new RetainedWorkflowOperation(input.AcquireLease,
            error => ReferenceEquals(error, childFailure) ? child : null,
            static () => { }, reports.Add, () => cancelCalls++, Messages);
        await workflow.RunAsync(async () =>
        {
            var failure = await Assert.ThrowsAsync<IOException>(() => child.DisposeAsync().AsTask());
            workflow.CaptureInputFailure()(failure);
        });
        Assert.Equal(1, child.Calls);
        await workflow.RunAsync(static () => Task.CompletedTask);
        Assert.Equal(1, child.Calls);
        await input.DisposeAsync();
        Assert.Equal(0, source.Calls);
        var first = await Assert.ThrowsAsync<AggregateException>(() => workflow.DisposeAsync().AsTask());
        Assert.Equal(2, child.Calls);
        Assert.Equal(0, source.Calls);
        Assert.StartsWith(Messages.Retirement, first.Message, StringComparison.Ordinal);
        var retryFailure = Assert.IsType<AggregateException>(Assert.Single(first.InnerExceptions));
        Assert.StartsWith(Messages.InputRetirementRetry, retryFailure.Message, StringComparison.Ordinal);
        Assert.All(retryFailure.InnerExceptions, error => Assert.Same(childFailure, error));
        await workflow.DisposeAsync();
        await workflow.DisposeAsync();
        Assert.Equal(["child", "child", "child", "source"], history);
        Assert.Equal(1, cancelCalls);
        Assert.Empty(reports);
    }

    /// <summary>Failed final-lease cleanup is reported live, retained for retry and resumes after successful prerequisites.</summary>
    /// <returns>Completion after the source lease succeeds on its third cleanup attempt.</returns>
    [Fact]
    public async Task FailedSourceLeaseRetriesOnlyUnfinishedPrerequisitesWithoutReacquisition()
    {
        var history = new List<string>();
        var before = new MediaInputLeaseTestResource("before", history);
        var cleanupFailure = new IOException("Prepared input remains in use.");
        var blocked = new MediaInputLeaseTestResource("blocked", history,
            attempt => attempt <= 2 ? ValueTask.FromException(cleanupFailure) : ValueTask.CompletedTask);
        var after = new MediaInputLeaseTestResource("after", history);
        await using var input = new MediaInputOwner(before, blocked, after);
        var acquisitions = 0;
        var cancelCalls = 0;
        var reports = new List<Exception>();
        var workflow = new RetainedWorkflowOperation(() =>
        {
            acquisitions++;
            return input.AcquireLease();
        }, static _ => null, static () => { }, reports.Add, () => cancelCalls++, Messages);
        await workflow.RunAsync(async () => await input.DisposeAsync());
        Assert.Same(cleanupFailure, Assert.Single(reports));
        Assert.Equal(["before", "blocked"], history);
        await input.DisposeAsync();
        Assert.Equal(1, blocked.Calls);
        var retryFailure = await Assert.ThrowsAsync<AggregateException>(() => workflow.DisposeAsync().AsTask());
        Assert.All(retryFailure.Flatten().InnerExceptions, error => Assert.Same(cleanupFailure, error));
        Assert.Equal(2, blocked.Calls);
        Assert.Equal(0, after.Calls);
        await workflow.DisposeAsync();
        Assert.Equal(["before", "blocked", "blocked", "blocked", "after"], history);
        Assert.Equal(1, before.Calls);
        Assert.Equal(1, after.Calls);
        Assert.Equal(1, acquisitions);
        Assert.Equal(1, cancelCalls);
        Assert.Single(reports);
    }

    /// <summary>Cancellation can reenter disposal once while the original action and source still require draining.</summary>
    /// <returns>Completion after the uncooperative action releases and both callers observe the same retirement.</returns>
    [Fact]
    public async Task ReentrantCancellationSharesRetirementAndDoesNotReleaseActiveInput()
    {
        var history = new List<string>();
        var source = new MediaInputLeaseTestResource("source", history);
        await using var input = new MediaInputOwner(source);
        var release = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var cancelCalls = 0;
        var refreshes = 0;
        var rejectedCalls = 0;
        var reports = new List<Exception>();
        Task? reentrantRetirement = null;
        RetainedWorkflowOperation? workflow = null;
        workflow = new RetainedWorkflowOperation(input.AcquireLease, static _ => null, () => refreshes++,
            reports.Add, () =>
            {
                Assert.NotNull(workflow);
                cancelCalls++;
                reentrantRetirement = RetireAsTask(workflow);
                Assert.True(workflow.RunAsync(() =>
                {
                    rejectedCalls++;
                    return Task.CompletedTask;
                }).IsCompletedSuccessfully);
            }, Messages);
        var pending = workflow.RunAsync(async () =>
        {
            await release.Task.WaitAsync(TestContext.Current.CancellationToken);
            Assert.Equal(1, cancelCalls);
            Assert.Equal(0, source.Calls);
        });
        await input.DisposeAsync();
        var retirement = RetireAsTask(workflow);
        try
        {
            Assert.Same(retirement, reentrantRetirement);
            Assert.Same(retirement, RetireAsTask(workflow));
            Assert.False(retirement.IsCompleted);
            Assert.True(workflow.IsBusy);
            Assert.Equal(0, source.Calls);
            Assert.Equal(0, rejectedCalls);
            Assert.Equal(1, cancelCalls);
        }
        finally
        {
            release.TrySetResult();
        }

        await pending.WaitAsync(TestContext.Current.CancellationToken);
        await retirement.WaitAsync(TestContext.Current.CancellationToken);
        await RetireAsTask(workflow);
        Assert.Equal(1, source.Calls);
        Assert.Equal(1, cancelCalls);
        Assert.Equal(1, refreshes);
        Assert.False(workflow.IsBusy);
        Assert.Empty(reports);
    }

    /// <summary>A failure after retirement starts is surfaced by the first drain without replaying it on retry.</summary>
    /// <returns>Completion after the first retirement reports the original failure and a second attempt succeeds.</returns>
    [Fact]
    public async Task CompletedActionDrainFailureIsReportedOnlyOnTheFirstRetirementAttempt()
    {
        var history = new List<string>();
        var source = new MediaInputLeaseTestResource("source", history);
        await using var input = new MediaInputOwner(source);
        var actionFailure = new IOException("Action failed after cancellation was requested.");
        var reports = new List<Exception>();
        var cancelCalls = 0;
        var refreshes = 0;
        var workflow = new RetainedWorkflowOperation(input.AcquireLease, static _ => null, () => refreshes++,
            reports.Add, () => cancelCalls++, Messages);
        var release = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var pending = workflow.RunAsync(() => release.Task);
        await input.DisposeAsync();
        var retirement = RetireAsTask(workflow);
        release.SetException(actionFailure);
        await pending.WaitAsync(TestContext.Current.CancellationToken);
        var failure = await Assert.ThrowsAsync<AggregateException>(() => retirement);
        Assert.Same(actionFailure, Assert.Single(failure.Flatten().InnerExceptions));
        Assert.Equal(1, source.Calls);
        Assert.Empty(reports);
        var retry = RetireAsTask(workflow);
        Assert.NotSame(retirement, retry);
        await retry.WaitAsync(TestContext.Current.CancellationToken);
        Assert.Same(retry, RetireAsTask(workflow));
        Assert.Equal(1, source.Calls);
        Assert.Equal(1, refreshes);
        Assert.Equal(1, cancelCalls);
    }

    /// <summary>
    ///     Paired action and source-cleanup failures preserve both exception identities during live reporting or
    ///     retirement.
    /// </summary>
    /// <param name="retireBeforeFailure">Whether retirement begins before the action reports its failure.</param>
    /// <returns>Completion after both failures are observed and the original source lease successfully retries.</returns>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task ActionAndCleanupFailuresPreserveBothOriginalExceptions(bool retireBeforeFailure)
    {
        var history = new List<string>();
        var actionFailure = new InvalidDataException("Action input was malformed.");
        var cleanupFailure = new IOException("Source release needs another attempt.");
        var source = new MediaInputLeaseTestResource("source", history,
            attempt => attempt == 1 ? ValueTask.FromException(cleanupFailure) : ValueTask.CompletedTask);
        await using var input = new MediaInputOwner(source);
        var reports = new List<Exception>();
        var workflow = new RetainedWorkflowOperation(input.AcquireLease, static _ => null, static () => { },
            reports.Add, static () => { }, Messages);
        var release = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var pending = workflow.RunAsync(() => release.Task);
        await input.DisposeAsync();
        var retirement = retireBeforeFailure ? workflow.DisposeAsync().AsTask() : null;
        release.SetException(actionFailure);
        await pending.WaitAsync(TestContext.Current.CancellationToken);
        AggregateException failure;
        if (retirement is null)
        {
            failure = Assert.IsType<AggregateException>(Assert.Single(reports));
            Assert.StartsWith(Messages.ActionAndCleanup, failure.Message, StringComparison.Ordinal);
        }
        else
        {
            failure = await Assert.ThrowsAsync<AggregateException>(() => retirement);
            Assert.Empty(reports);
        }

        var causes = failure.Flatten().InnerExceptions;
        Assert.Equal(2, causes.Count);
        Assert.Contains(actionFailure, causes);
        Assert.Contains(cleanupFailure, causes);
        await workflow.DisposeAsync();
        Assert.Equal(2, source.Calls);
    }

    /// <summary>Starts or joins one retirement attempt and converts its fresh value task exactly once.</summary>
    /// <param name="workflow">The workflow whose retirement identity is being observed.</param>
    /// <returns>The underlying task shared by callers of the same retirement attempt.</returns>
    private static Task RetireAsTask(RetainedWorkflowOperation workflow)
    {
        var retirement = workflow.DisposeAsync();
        return retirement.AsTask();
    }

    /// <summary>Wraps a distinct prerequisite while deliberately comparing equal to every sibling wrapper.</summary>
    /// <param name="resource">The separately observed prerequisite whose disposal remains independent.</param>
    private sealed class EqualRetirement(MediaInputLeaseTestResource resource) : IAsyncDisposable
    {
        /// <summary>Forwards actual retirement to the independent observed prerequisite.</summary>
        /// <returns>The prerequisite's pending or completed cleanup attempt.</returns>
        public ValueTask DisposeAsync()
        {
            return resource.DisposeAsync();
        }

        /// <summary>Makes different wrapper references equal so the test detects value-based deduplication.</summary>
        /// <param name="obj">The object to compare with this wrapper.</param>
        /// <returns>Whether the other object is another deliberately equal retirement wrapper.</returns>
        public override bool Equals(object? obj)
        {
            return obj is EqualRetirement;
        }

        /// <summary>Returns the same hash for every wrapper, consistently with their deliberate value equality.</summary>
        /// <returns>The constant hash shared by all instances.</returns>
        public override int GetHashCode()
        {
            return 0;
        }
    }
}
