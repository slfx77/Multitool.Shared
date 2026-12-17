// SPDX-License-Identifier: 0BSD

using Slfx77.Multitool.Core.Workflows;
using Xunit;

namespace Slfx77.Multitool.Core.Tests;

/// <summary>Checks explicitly retained tracked completions without changing default admission or cancellation policy.</summary>
public sealed class ExclusiveWorkflowRetainedCompletionTests
{
    /// <summary>Completed action and presentation faults retain their original identity for both caller and later disposal.</summary>
    /// <param name="failCompletion">Whether the completed callback fails instead of the action.</param>
    /// <returns>Completion after the original task and permanent drain expose the same normal exception.</returns>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task SettledFaultRetainsExactFailureUntilDisposal(bool failCompletion)
    {
        var failure = new IOException("Original retained workflow failure.");
        var reports = new List<Exception>();
        var rejectedCalls = 0;
        Task? admitted = null;
        ExclusiveWorkflowOperation? operation = null;
        operation = new ExclusiveWorkflowOperation(() =>
        {
            Assert.NotNull(admitted);
            Assert.Same(admitted, operation!.RunTrackedUntilRetiredAsync(() =>
            {
                rejectedCalls++;
                return Task.CompletedTask;
            }, _ => rejectedCalls++));
        }, () =>
        {
            if (failCompletion)
            {
                throw failure;
            }
        }, reports.Add);

        var pending = operation.RunTrackedUntilRetiredAsync(() =>
        {
            if (!failCompletion)
            {
                throw failure;
            }

            return Task.CompletedTask;
        }, task =>
        {
            admitted = task;
            Assert.False(task.IsCompleted);
        });

        Assert.Same(admitted, pending);
        Assert.Same(failure, await Assert.ThrowsAsync<IOException>(() => pending));
        Assert.False(operation.IsBusy);
        Assert.Equal(0, rejectedCalls);
        Assert.Empty(reports);
        var retired = await Assert.ThrowsAsync<AggregateException>(() => BeginDisposal(operation));
        Assert.Same(failure, Assert.Single(retired.Flatten().InnerExceptions));
    }

    /// <summary>A busy retained caller joins a default task without promoting its already chosen completion lifetime.</summary>
    /// <returns>Completion after the default fault is observed by its caller and remains absent from later disposal.</returns>
    [Fact]
    public async Task BusyJoinDoesNotRetainDefaultTaskAfterItSettles()
    {
        var release = NewGate();
        var failure = new IOException("Original default tracked failure.");
        var rejectedCalls = 0;
        var reports = new List<Exception>();
        var operation = new ExclusiveWorkflowOperation(static () => { }, static () => { }, reports.Add);
        var original = operation.RunTrackedAsync(() => release.Task);
        try
        {
            var joined = operation.RunTrackedUntilRetiredAsync(() =>
            {
                rejectedCalls++;
                return Task.CompletedTask;
            }, _ => rejectedCalls++);
            Assert.Same(original, joined);
            Assert.Equal(0, rejectedCalls);
        }
        finally
        {
            release.TrySetException(failure);
        }

        Assert.Same(failure, await Assert.ThrowsAsync<IOException>(() => original));
        await BeginDisposal(operation).WaitAsync(TestContext.Current.CancellationToken);
        Assert.Empty(reports);
    }

    /// <summary>Permanent disposal waits for the active retained action and exposes one stable task to repeated callers.</summary>
    /// <returns>Completion after the held action settles without an idle callback after retirement begins.</returns>
    [Fact]
    public async Task DisposalWaitsForActiveActionAndSharesItsTask()
    {
        var release = NewGate();
        var completedCalls = 0;
        var reports = new List<Exception>();
        var operation = new ExclusiveWorkflowOperation(static () => { }, () => completedCalls++, reports.Add);
        var pending = operation.RunTrackedUntilRetiredAsync(() => release.Task);
        var disposal = BeginDisposal(operation);
        try
        {
            Assert.False(pending.IsCompleted);
            Assert.False(disposal.IsCompleted);
            Assert.Same(disposal, BeginDisposal(operation));
        }
        finally
        {
            release.TrySetResult();
        }

        await pending.WaitAsync(TestContext.Current.CancellationToken);
        await disposal.WaitAsync(TestContext.Current.CancellationToken);
        Assert.Same(disposal, BeginDisposal(operation));
        Assert.Equal(0, completedCalls);
        Assert.Empty(reports);
    }

    /// <summary>Disposal started inside completion drains that callback and its reentrantly admitted nested action.</summary>
    /// <returns>Completion only after both original actions settle, without losing the nested action's lifetime.</returns>
    [Fact]
    public async Task CompletionReentryRetainsNestedActionUntilDisposal()
    {
        var outerRelease = NewGate();
        var nestedRelease = NewGate();
        var completedCalls = 0;
        var reports = new List<Exception>();
        Task? outerAdmitted = null;
        Task? nested = null;
        Task? disposal = null;
        ExclusiveWorkflowOperation? operation = null;
        operation = new ExclusiveWorkflowOperation(static () => { }, () =>
        {
            completedCalls++;
            nested = operation!.RunTrackedUntilRetiredAsync(() => nestedRelease.Task);
            disposal = BeginDisposal(operation);
            Assert.Same(disposal, BeginDisposal(operation));
            Assert.False(disposal.IsCompleted);
            Assert.NotNull(outerAdmitted);
            Assert.False(outerAdmitted.IsCompleted);
        }, reports.Add);
        var original = operation.RunTrackedUntilRetiredAsync(() => outerRelease.Task, task => outerAdmitted = task);
        outerRelease.TrySetResult();
        try
        {
            await original.WaitAsync(TestContext.Current.CancellationToken);
            Assert.NotNull(nested);
            Assert.NotNull(disposal);
            Assert.False(nested.IsCompleted);
            Assert.False(disposal.IsCompleted);
        }
        finally
        {
            nestedRelease.TrySetResult();
        }

        Assert.NotNull(nested);
        Assert.NotNull(disposal);
        await nested.WaitAsync(TestContext.Current.CancellationToken);
        await disposal.WaitAsync(TestContext.Current.CancellationToken);
        Assert.Equal(1, completedCalls);
        Assert.Empty(reports);
    }

    /// <summary>Cancellation before worker scheduling still invokes the admitted action and its own cancellation handler.</summary>
    /// <returns>Completion after the action handles canceled scheduling without invoking the worker body.</returns>
    [Fact]
    public async Task PreCanceledWorkerStillRunsTheActionsCancellationHandler()
    {
        using var cancellation = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        var actionCalls = 0;
        var workerCalls = 0;
        CancellationToken? caughtToken = null;
        var reports = new List<Exception>();
        var operation = new ExclusiveWorkflowOperation(cancellation.Cancel, static () => { }, reports.Add);

        var pending = operation.RunTrackedUntilRetiredAsync(async () =>
        {
            actionCalls++;
            try
            {
                await Task.Run(() => workerCalls++, cancellation.Token);
            }
            catch (OperationCanceledException error) when (cancellation.IsCancellationRequested)
            {
                caughtToken = error.CancellationToken;
            }
        });

        await pending.WaitAsync(TestContext.Current.CancellationToken);
        Assert.True(pending.IsCompletedSuccessfully);
        Assert.Equal(1, actionCalls);
        Assert.Equal(0, workerCalls);
        Assert.Equal(cancellation.Token, caughtToken);
        await BeginDisposal(operation).WaitAsync(TestContext.Current.CancellationToken);
        Assert.Empty(reports);
    }

    /// <summary>
    ///     A sole unhandled cancellation retains canceled task status and token without promising exception-object
    ///     identity.
    /// </summary>
    /// <returns>Completion after caller cancellation and the later permanent retirement aggregate are observed.</returns>
    [Fact]
    public async Task UnhandledCancellationRetainsTokenAndCanceledCompletion()
    {
        using var cancellation = new CancellationTokenSource();
        await cancellation.CancelAsync();
        var reports = new List<Exception>();
        var operation = new ExclusiveWorkflowOperation(static () => { }, static () => { }, reports.Add);

        var pending = operation.RunTrackedUntilRetiredAsync(() =>
            throw new OperationCanceledException("Original retained cancellation.", cancellation.Token));

        var canceled = await Assert.ThrowsAnyAsync<OperationCanceledException>(() => pending);
        Assert.True(pending.IsCanceled);
        Assert.Equal(cancellation.Token, canceled.CancellationToken);
        var retired = await Assert.ThrowsAsync<AggregateException>(() => BeginDisposal(operation));
        var cause =
            Assert.IsAssignableFrom<OperationCanceledException>(Assert.Single(retired.Flatten().InnerExceptions));
        Assert.Equal(cancellation.Token, cause.CancellationToken);
        Assert.Empty(reports);
    }

    /// <summary>Reusable drains intentionally observe retained fault history on each pass while allowing later actions.</summary>
    /// <returns>Completion after two historical observations, a successful successor and permanent fault reporting.</returns>
    [Fact]
    public async Task ReusableDrainReobservesRetainedHistoryOnEachPass()
    {
        var failure = new IOException("Retained history remains observable.");
        var reports = new List<Exception>();
        var operation = new ExclusiveWorkflowOperation(static () => { }, static () => { }, reports.Add);
        var pending = operation.RunTrackedUntilRetiredAsync(() => throw failure);
        Assert.Same(failure, await Assert.ThrowsAsync<IOException>(() => pending));

        Assert.Same(failure, await Assert.ThrowsAsync<IOException>(() => operation.DrainAsync()));
        Assert.Same(failure, await Assert.ThrowsAsync<IOException>(() => operation.DrainAsync()));
        var successorCalls = 0;
        await operation.RunTrackedUntilRetiredAsync(() =>
        {
            successorCalls++;
            return Task.CompletedTask;
        });
        Assert.Equal(1, successorCalls);
        var retired = await Assert.ThrowsAsync<AggregateException>(() => BeginDisposal(operation));
        Assert.Same(failure, Assert.Single(retired.Flatten().InnerExceptions));
        Assert.Empty(reports);
    }

    /// <summary>Converts one fresh disposal ValueTask into its stable underlying task without double consumption.</summary>
    /// <param name="operation">The existing workflow owner whose permanent completion is being observed.</param>
    /// <returns>The task shared by that owner's repeated permanent-disposal calls.</returns>
    private static Task BeginDisposal(ExclusiveWorkflowOperation operation)
    {
        return operation.DisposeAsync().AsTask();
    }

    /// <summary>Creates an independently controlled action boundary with asynchronous continuations.</summary>
    /// <returns>A gate which cannot execute workflow continuations inside its result setter.</returns>
    private static TaskCompletionSource NewGate()
    {
        return new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
    }
}
