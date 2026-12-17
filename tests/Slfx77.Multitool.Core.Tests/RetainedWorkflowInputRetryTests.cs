// SPDX-License-Identifier: 0BSD

using Slfx77.Multitool.Core.Media;
using Slfx77.Multitool.Core.Workflows;
using Xunit;

namespace Slfx77.Multitool.Core.Tests;

/// <summary>Checks independent prior-input retries during an admitted action without draining or retaining its new source.</summary>
public sealed class RetainedWorkflowInputRetryTests
{
    private static readonly RetainedWorkflowOperationMessages Messages = new(
        "No input-retry action is admitted.",
        "The input-retry action has drained.",
        "Input-retry preparation failed.",
        "Input-retry action and cleanup failed.",
        "Input-retry reporting failed.",
        "Input retirement failed again.",
        "Input retirement failed.");

    /// <summary>
    ///     Explicit factories retain their exact source before action work yields and preserve legacy live failure
    ///     reporting.
    /// </summary>
    /// <returns>Completion after the original failed action and a later action over a different captured source.</returns>
    [Fact]
    public async Task ActionLocalFactoryCapturesSourceAndPreservesLegacyReporting()
    {
        var history = new List<string>();
        var originalResource = new MediaInputLeaseTestResource("original", history);
        var replacementResource = new MediaInputLeaseTestResource("replacement", history);
        await using var original = new MediaInputOwner(originalResource);
        await using var replacement = new MediaInputOwner(replacementResource);
        var release = NewGate();
        var failure = new IOException("Original action failure remains live-reported.");
        var reports = new List<Exception>();
        var acquisitions = 0;
        var rejected = 0;
        RetainedWorkflowOperation? workflow = null;
        workflow = new RetainedWorkflowOperation(static _ => null, () =>
        {
            if (!workflow!.IsBusy)
            {
                return;
            }

            Assert.True(workflow.RunAsync(() =>
            {
                rejected++;
                return replacement.AcquireLease();
            }, () =>
            {
                rejected++;
                return Task.CompletedTask;
            }).IsCompletedSuccessfully);
        }, reports.Add, static () => { }, Messages);
        var pending = workflow.RunAsync(() =>
        {
            acquisitions++;
            return original.AcquireLease();
        }, async () =>
        {
            Assert.Equal(1, acquisitions);
            await original.DisposeAsync();
            Assert.Equal(0, originalResource.Calls);
            await release.Task.WaitAsync(TestContext.Current.CancellationToken);
            throw failure;
        });
        try
        {
            Assert.False(pending.IsCompleted);
            Assert.Equal(0, originalResource.Calls);
            Assert.Equal(0, rejected);
        }
        finally
        {
            release.TrySetResult();
        }

        await pending.WaitAsync(TestContext.Current.CancellationToken);
        Assert.True(pending.IsCompletedSuccessfully);
        Assert.Same(failure, Assert.Single(reports));
        Assert.Equal(1, originalResource.Calls);
        await workflow.RunAsync(replacement.AcquireLease, async () =>
        {
            await replacement.DisposeAsync();
            await workflow.RetryRetainedInputsAsync();
        });
        Assert.Equal(1, replacementResource.Calls);
        Assert.Single(reports);
        await workflow.DisposeAsync();
    }

    /// <summary>A failed older retry reports only its current attempt and does not retain the new action's independent source.</summary>
    /// <returns>Completion after the new source releases normally and a later action finishes the old source retry.</returns>
    [Fact]
    public async Task FailedOldInputRetryDoesNotRetainCurrentSource()
    {
        var history = new List<string>();
        var initialFailure = new IOException("Original old-source release failed.");
        var retryFailure = new IOException("Only this retry attempt failed.");
        var oldResource = new MediaInputLeaseTestResource("old", history, attempt => attempt switch
        {
            1 => ValueTask.FromException(initialFailure),
            2 => ValueTask.FromException(retryFailure),
            _ => ValueTask.CompletedTask
        });
        var currentResource = new MediaInputLeaseTestResource("current", history);
        await using var old = new MediaInputOwner(oldResource);
        await using var current = new MediaInputOwner(currentResource);
        var reports = new List<Exception>();
        var workflow = new RetainedWorkflowOperation(static _ => null, static () => { }, reports.Add,
            static () => { }, Messages);
        await workflow.RunAsync(old.AcquireLease, async () => await old.DisposeAsync());
        Assert.Same(initialFailure, Assert.Single(reports));
        await workflow.RunAsync(current.AcquireLease, async () =>
        {
            await current.DisposeAsync();
            var failure = await Assert.ThrowsAsync<AggregateException>(() => workflow.RetryRetainedInputsAsync());
            Assert.StartsWith(Messages.Retirement, failure.Message, StringComparison.Ordinal);
            Assert.Same(retryFailure, Assert.Single(failure.Flatten().InnerExceptions));
            Assert.Equal(0, currentResource.Calls);
        });
        Assert.Equal(2, oldResource.Calls);
        Assert.Equal(1, currentResource.Calls);
        Assert.Single(reports);
        await using var later = new MediaInputOwner();
        await workflow.RunAsync(later.AcquireLease, workflow.RetryRetainedInputsAsync);
        Assert.Equal(3, oldResource.Calls);
        Assert.Equal(1, currentResource.Calls);
        Assert.Single(reports);
        await workflow.DisposeAsync();
    }

    /// <summary>Reentrant and concurrent callers observe one pending retry pass instead of releasing the same old input twice.</summary>
    /// <returns>Completion after the shared prior-input pass and the current source's independent final release.</returns>
    [Fact]
    public async Task ReentrantAndConcurrentRetriesShareOneRetirementPass()
    {
        var history = new List<string>();
        var started = NewGate();
        var release = NewGate();
        var firstFailure = new IOException("Old input initially remained open.");
        Task? reentrant = null;
        RetainedWorkflowOperation? workflow = null;
        var oldResource = new MediaInputLeaseTestResource("old", history, attempt =>
        {
            if (attempt == 1)
            {
                return ValueTask.FromException(firstFailure);
            }

            Assert.NotNull(workflow);
            reentrant = workflow.RetryRetainedInputsAsync();
            Assert.False(reentrant.IsCompleted);
            started.TrySetResult();
            return new ValueTask(release.Task);
        });
        var currentResource = new MediaInputLeaseTestResource("current", history);
        await using var old = new MediaInputOwner(oldResource);
        await using var current = new MediaInputOwner(currentResource);
        var reports = new List<Exception>();
        workflow = new RetainedWorkflowOperation(static _ => null, static () => { }, reports.Add,
            static () => { }, Messages);
        await workflow.RunAsync(old.AcquireLease, async () => await old.DisposeAsync());
        var pending = workflow.RunAsync(current.AcquireLease, async () =>
        {
            await current.DisposeAsync();
            var first = workflow.RetryRetainedInputsAsync();
            await started.Task.WaitAsync(TimeSpan.FromSeconds(10), TestContext.Current.CancellationToken);
            var concurrent = workflow.RetryRetainedInputsAsync();
            try
            {
                Assert.Equal(2, oldResource.Calls);
                Assert.Equal(0, currentResource.Calls);
                Assert.False(first.IsCompleted);
                Assert.False(concurrent.IsCompleted);
                Assert.NotNull(reentrant);
            }
            finally
            {
                release.TrySetResult();
            }

            await Task.WhenAll(first, concurrent, reentrant).WaitAsync(TestContext.Current.CancellationToken);
        });
        await pending.WaitAsync(TestContext.Current.CancellationToken);
        Assert.Equal(2, oldResource.Calls);
        Assert.Equal(1, currentResource.Calls);
        Assert.Same(firstFailure, Assert.Single(reports));
        await workflow.DisposeAsync();
    }

    /// <summary>Shutdown joins an older retry and then retires a source lease that failed after that pass captured its inputs.</summary>
    /// <returns>
    ///     Completion after the joined prior pass and the newly retained source both finish without repeating old
    ///     cleanup.
    /// </returns>
    [Fact]
    public async Task DisposalJoinsPriorRetryAndVisitsNewlyRetainedSource()
    {
        var history = new List<string>();
        var started = NewGate();
        var release = NewGate();
        var releaseAction = NewGate();
        var firstFailure = new IOException("Old input needs an explicit retry.");
        var currentFailure = new IOException("Current source failed after the prior pass began.");
        var oldResource = new MediaInputLeaseTestResource("old", history, attempt =>
        {
            if (attempt == 1)
            {
                return ValueTask.FromException(firstFailure);
            }

            started.TrySetResult();
            return new ValueTask(release.Task);
        });
        var currentResource = new MediaInputLeaseTestResource("current", history,
            attempt => attempt == 1 ? ValueTask.FromException(currentFailure) : ValueTask.CompletedTask);
        await using var old = new MediaInputOwner(oldResource);
        await using var current = new MediaInputOwner(currentResource);
        var reports = new List<Exception>();
        var cancellationCalls = 0;
        var workflow = new RetainedWorkflowOperation(static _ => null, static () => { }, reports.Add,
            () => cancellationCalls++, Messages);
        await workflow.RunAsync(old.AcquireLease, async () => await old.DisposeAsync());
        var pending = workflow.RunAsync(current.AcquireLease, async () =>
        {
            await current.DisposeAsync();
            await releaseAction.Task.WaitAsync(TestContext.Current.CancellationToken);
        });
        var retry = workflow.RetryRetainedInputsAsync();
        await started.Task.WaitAsync(TimeSpan.FromSeconds(10), TestContext.Current.CancellationToken);
        Assert.Equal(0, cancellationCalls);
        Assert.Equal(0, currentResource.Calls);
        releaseAction.SetResult();
        await pending.WaitAsync(TestContext.Current.CancellationToken);
        Assert.Equal(1, currentResource.Calls);
        Assert.True(pending.IsCompletedSuccessfully);
        var idleRetry = workflow.RetryRetainedInputsAsync();
        var disposal = BeginDisposal(workflow);
        try
        {
            Assert.False(disposal.IsCompleted);
            Assert.False(retry.IsCompleted);
            Assert.False(idleRetry.IsCompleted);
            Assert.Equal(2, oldResource.Calls);
            Assert.Equal(1, currentResource.Calls);
            Assert.Equal(1, cancellationCalls);
        }
        finally
        {
            release.TrySetResult();
        }

        await Task.WhenAll(retry, idleRetry).WaitAsync(TestContext.Current.CancellationToken);
        await disposal.WaitAsync(TestContext.Current.CancellationToken);
        Assert.Same(disposal, BeginDisposal(workflow));
        Assert.Equal(2, oldResource.Calls);
        Assert.Equal(2, currentResource.Calls);
        Assert.Equal(2, reports.Count);
        Assert.Same(firstFailure, reports[0]);
        Assert.Same(currentFailure, reports[1]);
    }

    /// <summary>Starts or joins permanent retirement while consuming this call's fresh value task once.</summary>
    /// <param name="owner">The retained workflow whose complete disposal is observed.</param>
    /// <returns>The task shared by callers of the current permanent retirement attempt.</returns>
    private static Task BeginDisposal(RetainedWorkflowOperation owner)
    {
        var disposal = owner.DisposeAsync();
        return disposal.AsTask();
    }

    /// <summary>Creates an independently controlled boundary without inline continuation reentry.</summary>
    /// <returns>A fresh completion source for one held action or cleanup attempt.</returns>
    private static TaskCompletionSource NewGate()
    {
        return new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
    }
}
