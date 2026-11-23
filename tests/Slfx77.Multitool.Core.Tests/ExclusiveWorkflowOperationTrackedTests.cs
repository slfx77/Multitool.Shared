// SPDX-License-Identifier: 0BSD

using Slfx77.Multitool.Core.Workflows;
using Xunit;

namespace Slfx77.Multitool.Core.Tests;

/// <summary>Checks observable tracked admission and reusable drains against reentrant workflow callbacks.</summary>
public sealed class ExclusiveWorkflowOperationTrackedTests
{
    /// <summary>The exact task is published before callbacks and busy callers cannot enqueue substitute work.</summary>
    /// <returns>Completion after the admitted action and every original callback have settled.</returns>
    [Fact]
    public async Task AdmissionPublishesExactTaskBeforeStartingAndActionReentry()
    {
        var release = NewGate();
        Task? admitted = null;
        var rejected = 0;
        var completed = 0;
        var reports = new List<Exception>();
        ExclusiveWorkflowOperation? operation = null;
        var rejectedAction = () =>
        {
            rejected++;
            return Task.CompletedTask;
        };

        operation = new ExclusiveWorkflowOperation(() =>
        {
            Assert.NotNull(admitted);
            Assert.Same(admitted, operation!.RunTrackedAsync(rejectedAction, _ => rejected++));
        }, () => completed++, reports.Add);
        var pending = operation.RunTrackedAsync(() =>
        {
            Assert.Same(admitted, operation.RunTrackedAsync(rejectedAction, _ => rejected++));
            return release.Task;
        }, task =>
        {
            admitted = task;
            Assert.False(task.IsCompleted);
            Assert.Same(task, operation.RunTrackedAsync(rejectedAction, _ => rejected++));
        });
        try
        {
            Assert.Same(pending, admitted);
            Assert.Same(pending, operation.RunTrackedAsync(rejectedAction, _ => rejected++));
            Assert.True(operation.IsBusy);
            Assert.Equal(0, rejected);
        }
        finally
        {
            release.TrySetResult();
        }

        await pending.WaitAsync(TestContext.Current.CancellationToken);
        await operation.DisposeAsync();
        Assert.Equal(1, completed);
        Assert.Empty(reports);
    }

    /// <summary>Tracked actions expose the original admission, starting, processing or completion failure to their caller.</summary>
    /// <param name="failurePoint">The one callback or processing boundary that fails.</param>
    /// <returns>Completion after the returned task reports the exact failure without invoking legacy reporting.</returns>
    [Theory]
    [InlineData("admitted")]
    [InlineData("starting")]
    [InlineData("action")]
    [InlineData("completed")]
    public async Task TrackedFailurePreservesOriginalException(string failurePoint)
    {
        var failure = new IOException("Original tracked failure.");
        var actionCalls = 0;
        var reports = new List<Exception>();
        var operation = new ExclusiveWorkflowOperation(() =>
        {
            if (failurePoint == "starting")
            {
                throw failure;
            }
        }, () =>
        {
            if (failurePoint == "completed")
            {
                throw failure;
            }
        }, reports.Add);
        Task? admitted = null;
        var pending = operation.RunTrackedAsync(() =>
        {
            actionCalls++;
            if (failurePoint == "action")
            {
                throw failure;
            }

            return Task.CompletedTask;
        }, task =>
        {
            admitted = task;
            if (failurePoint == "admitted")
            {
                throw failure;
            }
        });

        Assert.Same(pending, admitted);
        Assert.Same(failure, await Assert.ThrowsAsync<IOException>(() => pending));
        Assert.Equal(failurePoint is "admitted" or "starting" ? 0 : 1, actionCalls);
        Assert.Empty(reports);
        await operation.DisposeAsync();
    }

    /// <summary>Independent action and completion failures both remain available through the tracked task.</summary>
    /// <returns>Completion after both original exception identities are observed.</returns>
    [Fact]
    public async Task ActionAndCompletionFailuresAreBothRetained()
    {
        var actionFailure = new IOException("Processing failed.");
        var completionFailure = new InvalidOperationException("Completion presentation failed.");
        var operation = new ExclusiveWorkflowOperation(static () => { }, () => throw completionFailure,
            static _ => throw new InvalidOperationException("Tracked work must not use legacy reporting."));
        var pending = operation.RunTrackedAsync(() => throw actionFailure);
        var aggregate = await Assert.ThrowsAsync<AggregateException>(() => pending);
        var causes = aggregate.Flatten().InnerExceptions;
        Assert.Equal(2, causes.Count);
        Assert.Contains(actionFailure, causes);
        Assert.Contains(completionFailure, causes);
        await operation.DisposeAsync();
    }

    /// <summary>A canceled tracked action keeps its original cancellation token on its canceled completion task.</summary>
    /// <returns>Completion after cancellation has been observed and admission can be reused.</returns>
    [Fact]
    public async Task CancellationPreservesTokenAndDoesNotBecomeLegacyReporting()
    {
        using var cancellation = new CancellationTokenSource();
        await cancellation.CancelAsync();
        var reports = new List<Exception>();
        var operation = new ExclusiveWorkflowOperation(static () => { }, static () => { }, reports.Add);
        var pending = operation.RunTrackedAsync(() => throw new OperationCanceledException(cancellation.Token));
        var failure = await Assert.ThrowsAnyAsync<OperationCanceledException>(() => pending);
        Assert.True(pending.IsCanceled);
        Assert.Equal(cancellation.Token, failure.CancellationToken);
        Assert.Empty(reports);
        await operation.RunTrackedAsync(static () => Task.CompletedTask);
        await operation.DisposeAsync();
    }

    /// <summary>One reusable drain fences reentrant admission before cancellation and shares the entire pending action.</summary>
    /// <returns>Completion after drainage and a new independently admitted action.</returns>
    [Fact]
    public async Task ReusableDrainFencesCancellationReentryAndAllowsLaterAction()
    {
        var release = NewGate();
        var cancelCalls = 0;
        var rejected = 0;
        Task? reentrantDrain = null;
        var operation = new ExclusiveWorkflowOperation(static () => { }, static () => { },
            static _ => throw new InvalidOperationException("Unexpected legacy reporting."));
        var pending = operation.RunTrackedAsync(() => release.Task);
        var drain = operation.DrainAsync(() =>
        {
            cancelCalls++;
            Assert.Same(pending, operation.RunTrackedAsync(() =>
            {
                rejected++;
                return Task.CompletedTask;
            }, _ => rejected++));
            reentrantDrain = operation.DrainAsync(() => cancelCalls++);
        });
        try
        {
            Assert.Same(drain, reentrantDrain);
            Assert.Same(drain, operation.DrainAsync());
            Assert.False(drain.IsCompleted);
            Assert.Equal(1, cancelCalls);
            Assert.Equal(0, rejected);
        }
        finally
        {
            release.TrySetResult();
        }

        await pending.WaitAsync(TestContext.Current.CancellationToken);
        await drain.WaitAsync(TestContext.Current.CancellationToken);
        var calls = 0;
        await operation.RunTrackedAsync(() =>
        {
            calls++;
            return Task.CompletedTask;
        });
        Assert.Equal(1, calls);
        await operation.DisposeAsync();
    }

    /// <summary>Drains observe an in-flight tracked fault once and do not replay it into a later empty drain.</summary>
    /// <returns>Completion after the failed action, its first drain and a successful successor drain.</returns>
    [Fact]
    public async Task DrainDoesNotReplayAnAlreadyObservedActionFailure()
    {
        var release = NewGate();
        var failure = new IOException("Action failed while draining.");
        var operation = new ExclusiveWorkflowOperation(static () => { }, static () => { },
            static _ => throw new InvalidOperationException("Unexpected legacy reporting."));
        var pending = operation.RunTrackedAsync(() => release.Task);
        var drain = operation.DrainAsync();
        release.SetException(failure);
        Assert.Same(failure, await Assert.ThrowsAsync<IOException>(() => pending));
        Assert.Same(failure, await Assert.ThrowsAsync<IOException>(() => drain));
        await operation.DrainAsync();
        await operation.RunTrackedAsync(static () => Task.CompletedTask);
        await operation.DisposeAsync();
    }

    /// <summary>A throwing cancellation callback cannot abandon the pending action or permanently close reusable admission.</summary>
    /// <returns>Completion after the original callback failure is reported by the fully drained attempt.</returns>
    [Fact]
    public async Task CancellationCallbackFailureStillDrainsTheAction()
    {
        var release = NewGate();
        var failure = new IOException("Cancellation dispatch failed.");
        var operation = new ExclusiveWorkflowOperation(static () => { }, static () => { },
            static _ => throw new InvalidOperationException("Unexpected legacy reporting."));
        var pending = operation.RunTrackedAsync(() => release.Task);
        var drain = operation.DrainAsync(() => throw failure);
        Assert.False(drain.IsCompleted);
        release.SetResult();
        await pending.WaitAsync(TestContext.Current.CancellationToken);
        Assert.Same(failure, await Assert.ThrowsAsync<IOException>(() => drain));
        await operation.RunTrackedAsync(static () => Task.CompletedTask);
        await operation.DisposeAsync();
    }

    /// <summary>Shutdown joining an active reusable drain keeps admission permanently closed after the action completes.</summary>
    /// <returns>Completion after both owners drain the same pending continuation.</returns>
    [Fact]
    public async Task DisposalDuringReusableDrainDoesNotReopenAdmission()
    {
        var release = NewGate();
        var rejected = 0;
        var operation = new ExclusiveWorkflowOperation(static () => { }, static () => { },
            static _ => throw new InvalidOperationException("Unexpected legacy reporting."));
        var pending = operation.RunTrackedAsync(() => release.Task);
        var drain = operation.DrainAsync();
        var disposal = BeginDisposal(operation);
        Assert.False(disposal.IsCompleted);
        release.SetResult();
        await pending.WaitAsync(TestContext.Current.CancellationToken);
        await drain.WaitAsync(TestContext.Current.CancellationToken);
        await disposal.WaitAsync(TestContext.Current.CancellationToken);
        await operation.RunTrackedAsync(() =>
        {
            rejected++;
            return Task.CompletedTask;
        }, _ => rejected++);
        Assert.Equal(0, rejected);
        Assert.Same(disposal, BeginDisposal(operation));
    }

    /// <summary>Shutdown observes a faulted or canceled tracked action and always completes its own permanent marker.</summary>
    /// <param name="cancelAction">Whether the in-flight action ends with cancellation rather than an I/O failure.</param>
    /// <returns>Completion after both the original action and its shutdown owner expose the terminal failure.</returns>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task DisposalOfFailingTrackedActionCompletesAndPreservesFailure(bool cancelAction)
    {
        var release = NewGate();
        using var cancellation = new CancellationTokenSource();
        await cancellation.CancelAsync();
        Exception failure = cancelAction
            ? new OperationCanceledException(cancellation.Token)
            : new IOException("Tracked work failed during shutdown.");
        var operation = new ExclusiveWorkflowOperation(static () => { }, static () => { },
            static _ => throw new InvalidOperationException("Unexpected legacy reporting."));
        var pending = operation.RunTrackedAsync(() => release.Task);
        var disposal = BeginDisposal(operation);
        release.SetException(failure);
        if (cancelAction)
        {
            var canceled = await Assert.ThrowsAnyAsync<OperationCanceledException>(() => pending);
            Assert.Equal(cancellation.Token, canceled.CancellationToken);
        }
        else
        {
            Assert.Same(failure, await Assert.ThrowsAsync<IOException>(() => pending));
        }

        var aggregate = await Assert.ThrowsAsync<AggregateException>(() =>
            disposal.WaitAsync(TimeSpan.FromSeconds(10), TestContext.Current.CancellationToken));
        var retained = Assert.Single(aggregate.Flatten().InnerExceptions);
        if (cancelAction)
        {
            Assert.Equal(cancellation.Token,
                Assert.IsAssignableFrom<OperationCanceledException>(retained).CancellationToken);
        }
        else
        {
            Assert.Same(failure, retained);
        }

        Assert.Same(disposal, BeginDisposal(operation));
    }

    /// <summary>Starts or joins disposal and consumes this call's fresh value task exactly once.</summary>
    /// <param name="owner">The workflow whose permanent retirement identity is being observed.</param>
    /// <returns>The underlying task shared by callers of that disposal attempt.</returns>
    private static Task BeginDisposal(ExclusiveWorkflowOperation owner)
    {
        var disposal = owner.DisposeAsync();
        return disposal.AsTask();
    }

    /// <summary>Creates a release marker whose continuations cannot run inside its setter.</summary>
    /// <returns>An independently controlled asynchronous test boundary.</returns>
    private static TaskCompletionSource NewGate()
    {
        return new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
    }
}
