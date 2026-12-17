// SPDX-License-Identifier: 0BSD

using Slfx77.Multitool.Core.Media;
using Slfx77.Multitool.Core.Workflows;
using Xunit;

namespace Slfx77.Multitool.Core.Tests;

/// <summary>Checks per-action source ownership and retryable source-last retirement for tracked workflows.</summary>
public sealed class RetainedWorkflowOperationTrackedTests
{
    private static readonly RetainedWorkflowOperationMessages Messages = new(
        "No tracked action owns input retirement.",
        "The tracked action has already drained.",
        "Tracked input preparation failed.",
        "Tracked action and input retirement failed.",
        "Tracked cleanup reporting failed.",
        "Tracked input retirement failed again.",
        "Tracked retirement failed.");

    /// <summary>Admission publishes its exact task before presentation, source acquisition or worker reentry.</summary>
    /// <returns>Completion after the original source lease is released without running busy substitutes.</returns>
    [Fact]
    public async Task AdmissionPrecedesSourceAcquisitionAndBusyReentry()
    {
        var history = new List<string>();
        var source = new MediaInputLeaseTestResource("source", history);
        await using var input = new MediaInputOwner(source);
        var release = NewGate();
        var acquisitions = 0;
        var rejected = 0;
        Task? admitted = null;
        var reports = new List<Exception>();
        RetainedWorkflowOperation? workflow = null;
        var rejectedFactory = () =>
        {
            rejected++;
            return input.AcquireLease();
        };
        var rejectedAction = () =>
        {
            rejected++;
            return Task.CompletedTask;
        };
        workflow = new RetainedWorkflowOperation(static _ => null, () =>
        {
            if (workflow!.IsBusy)
            {
                Assert.NotNull(admitted);
                Assert.Equal(1, acquisitions);
                Assert.Same(admitted, workflow.RunTrackedAsync(rejectedFactory, rejectedAction, _ => rejected++));
            }
        }, reports.Add, static () => { }, Messages);
        var pending = workflow.RunTrackedAsync(() =>
        {
            acquisitions++;
            Assert.NotNull(admitted);
            return input.AcquireLease();
        }, () =>
        {
            Assert.Equal(1, acquisitions);
            Assert.Same(admitted, workflow.RunTrackedAsync(rejectedFactory, rejectedAction));
            return release.Task;
        }, task =>
        {
            admitted = task;
            Assert.Equal(0, acquisitions);
            Assert.Same(task, workflow.RunTrackedAsync(rejectedFactory, rejectedAction, _ => rejected++));
        });
        try
        {
            Assert.Same(admitted, pending);
            Assert.Same(pending, workflow.RunTrackedAsync(rejectedFactory, rejectedAction));
            await input.DisposeAsync();
            Assert.Equal(0, source.Calls);
            Assert.Equal(0, rejected);
        }
        finally
        {
            release.TrySetResult();
        }

        await pending.WaitAsync(TestContext.Current.CancellationToken);
        Assert.Equal(1, source.Calls);
        Assert.Empty(reports);
        await workflow.DisposeAsync();
    }

    /// <summary>Each admitted action acquires its supplied factory once and retains that original source after replacement.</summary>
    /// <returns>Completion after two actions retire their distinct captured sources.</returns>
    [Fact]
    public async Task EachActionCapturesItsOwnSourceFactoryExactlyOnce()
    {
        var history = new List<string>();
        var firstSource = new MediaInputLeaseTestResource("first", history);
        var secondSource = new MediaInputLeaseTestResource("second", history);
        await using var first = new MediaInputOwner(firstSource);
        await using var second = new MediaInputOwner(secondSource);
        var firstAcquisitions = 0;
        var secondAcquisitions = 0;
        var release = NewGate();
        var workflow = new RetainedWorkflowOperation(static _ => null, static () => { },
            static _ => throw new InvalidOperationException("Unexpected legacy reporting."), static () => { },
            Messages);
        var pending = workflow.RunTrackedAsync(() =>
        {
            firstAcquisitions++;
            return first.AcquireLease();
        }, () => release.Task);
        await first.DisposeAsync();
        var busy = workflow.RunTrackedAsync(() =>
        {
            secondAcquisitions++;
            return second.AcquireLease();
        }, static () => Task.CompletedTask);
        Assert.Same(pending, busy);
        Assert.Equal(0, firstSource.Calls);
        Assert.Equal(0, secondAcquisitions);
        release.SetResult();
        await pending.WaitAsync(TestContext.Current.CancellationToken);
        Assert.Equal(1, firstSource.Calls);
        await workflow.RunTrackedAsync(() =>
        {
            secondAcquisitions++;
            return second.AcquireLease();
        }, async () => await second.DisposeAsync());
        Assert.Equal(1, secondSource.Calls);
        Assert.Equal(1, firstAcquisitions);
        Assert.Equal(1, secondAcquisitions);
        Assert.Equal(2, history.Count);
        Assert.Equal("first", history[0]);
        Assert.Equal("second", history[1]);
        await workflow.DisposeAsync();
    }

    /// <summary>A failed admission callback never acquires inputs, and a failed factory never invokes its action.</summary>
    /// <param name="failAdmission">Whether admission fails before the source factory instead of inside it.</param>
    /// <returns>Completion after the original failure is delivered through the published task.</returns>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task AdmissionAndFactoryFailuresPreserveIdentityWithoutRunningAction(bool failAdmission)
    {
        var failure = new IOException("Original admission failure.");
        var acquisitions = 0;
        var actions = 0;
        var reports = new List<Exception>();
        var workflow = new RetainedWorkflowOperation(static _ => null, static () => { }, reports.Add,
            static () => { }, Messages);
        Task? admitted = null;
        var pending = workflow.RunTrackedAsync(() =>
        {
            acquisitions++;
            throw failure;
        }, () =>
        {
            actions++;
            return Task.CompletedTask;
        }, task =>
        {
            admitted = task;
            if (failAdmission)
            {
                throw failure;
            }
        });
        Assert.Same(pending, admitted);
        Assert.Same(failure, await Assert.ThrowsAsync<IOException>(() => pending));
        Assert.Equal(failAdmission ? 0 : 1, acquisitions);
        Assert.Equal(0, actions);
        Assert.Empty(reports);
        Assert.Same(failure, await Assert.ThrowsAsync<IOException>(() => workflow.CancelAndDrainAsync()));
        await workflow.DisposeAsync();
    }

    /// <summary>Cancellation keeps the originating token and drains the actual action before releasing its source.</summary>
    /// <returns>Completion after cancellation, source retirement and a reusable drain.</returns>
    [Fact]
    public async Task CanceledActionKeepsTokenAndRetainsSourceUntilItsContinuationReturns()
    {
        var history = new List<string>();
        var source = new MediaInputLeaseTestResource("source", history);
        await using var input = new MediaInputOwner(source);
        using var cancellation = new CancellationTokenSource();
        var release = NewGate();
        var workflow = new RetainedWorkflowOperation(static _ => null, static () => { },
            static _ => throw new InvalidOperationException("Unexpected legacy reporting."), cancellation.Cancel,
            Messages);
        var pending = workflow.RunTrackedAsync(input.AcquireLease, async () =>
        {
            await release.Task.WaitAsync(TestContext.Current.CancellationToken);
            cancellation.Token.ThrowIfCancellationRequested();
        });
        await input.DisposeAsync();
        var drain = workflow.CancelAndDrainAsync();
        Assert.True(cancellation.IsCancellationRequested);
        Assert.False(drain.IsCompleted);
        Assert.Equal(0, source.Calls);
        release.SetResult();
        var failure = await Assert.ThrowsAnyAsync<OperationCanceledException>(() => pending);
        Assert.True(pending.IsCanceled);
        Assert.Equal(cancellation.Token, failure.CancellationToken);
        var drainFailure = await Assert.ThrowsAnyAsync<OperationCanceledException>(() => drain);
        Assert.True(drain.IsCanceled);
        Assert.Equal(cancellation.Token, drainFailure.CancellationToken);
        Assert.Equal(1, source.Calls);
        await workflow.CancelAndDrainAsync();
        await workflow.DisposeAsync();
    }

    /// <summary>Projected failed inputs retire before their original source and retry without rerunning a completed action.</summary>
    /// <returns>Completion after an unsuccessful child retry and a successful source-last successor retry.</returns>
    [Fact]
    public async Task FailedChildRetainsSourceUntilExplicitSuccessfulRetry()
    {
        var history = new List<string>();
        var originalFailure = new InvalidDataException("A decoder retained its failed cursor.");
        var retryFailure = new IOException("The cursor is still in use.");
        var child = new MediaInputLeaseTestResource("child", history,
            attempt => attempt == 1 ? ValueTask.FromException(retryFailure) : ValueTask.CompletedTask);
        var source = new MediaInputLeaseTestResource("source", history);
        await using var input = new MediaInputOwner(source);
        var actions = 0;
        var acquisitions = 0;
        originalFailure.Data["Tracked.InputRetirement"] = child;
        var workflow = new RetainedWorkflowOperation(error => error.Data["Tracked.InputRetirement"] as IAsyncDisposable,
            static () => { }, static _ => throw new InvalidOperationException("Unexpected legacy reporting."),
            static () => { }, Messages);
        var pending = workflow.RunTrackedAsync(() =>
        {
            acquisitions++;
            return input.AcquireLease();
        }, () =>
        {
            actions++;
            throw originalFailure;
        });
        Assert.Same(originalFailure, await Assert.ThrowsAsync<InvalidDataException>(() => pending));
        await input.DisposeAsync();
        Assert.Empty(history);
        var failure = await Assert.ThrowsAsync<AggregateException>(() => workflow.CancelAndDrainAsync());
        var causes = failure.Flatten().InnerExceptions;
        Assert.Contains(originalFailure, causes);
        Assert.Contains(retryFailure, causes);
        Assert.Equal(1, child.Calls);
        Assert.Equal(0, source.Calls);
        await workflow.CancelAndDrainAsync();
        await workflow.CancelAndDrainAsync();
        Assert.Equal(2, child.Calls);
        Assert.Equal(1, source.Calls);
        Assert.Equal(3, history.Count);
        Assert.Equal("child", history[0]);
        Assert.Equal("child", history[1]);
        Assert.Equal("source", history[2]);
        Assert.Equal(1, actions);
        Assert.Equal(1, acquisitions);
        await workflow.DisposeAsync();
    }

    /// <summary>
    ///     Final source-lease cleanup failures propagate through tracked completion and retry only unfinished
    ///     prerequisites.
    /// </summary>
    /// <returns>Completion after the existing source lease resumes from its failed prerequisite without reacquisition.</returns>
    [Fact]
    public async Task FailedSourceLeaseRetryDoesNotRepeatSuccessfulPrerequisitesOrAction()
    {
        var history = new List<string>();
        var before = new MediaInputLeaseTestResource("before", history);
        var cleanupFailure = new IOException("Final source release is temporarily blocked.");
        var blocked = new MediaInputLeaseTestResource("blocked", history,
            attempt => attempt == 1 ? ValueTask.FromException(cleanupFailure) : ValueTask.CompletedTask);
        var after = new MediaInputLeaseTestResource("after", history);
        await using var input = new MediaInputOwner(before, blocked, after);
        var actions = 0;
        var acquisitions = 0;
        var reports = new List<Exception>();
        var workflow = new RetainedWorkflowOperation(static _ => null, static () => { }, reports.Add,
            static () => { }, Messages);
        var pending = workflow.RunTrackedAsync(() =>
        {
            acquisitions++;
            return input.AcquireLease();
        }, async () =>
        {
            actions++;
            await input.DisposeAsync();
        });
        Assert.Same(cleanupFailure, await Assert.ThrowsAsync<IOException>(() => pending));
        Assert.Equal(1, before.Calls);
        Assert.Equal(1, blocked.Calls);
        Assert.Equal(0, after.Calls);
        Assert.Empty(reports);
        Assert.Same(cleanupFailure, await Assert.ThrowsAsync<IOException>(() => workflow.CancelAndDrainAsync()));
        await workflow.CancelAndDrainAsync();
        Assert.Equal(1, before.Calls);
        Assert.Equal(2, blocked.Calls);
        Assert.Equal(1, after.Calls);
        Assert.Equal(1, actions);
        Assert.Equal(1, acquisitions);
        await workflow.DisposeAsync();
    }

    /// <summary>Cancellation publishes its reusable drain before callbacks reenter and source leases outlive active work.</summary>
    /// <returns>Completion after one drain and a later action on a separately captured source.</returns>
    [Fact]
    public async Task CancellationReentrySharesDrainAndCannotAcquireAnotherSource()
    {
        var history = new List<string>();
        var source = new MediaInputLeaseTestResource("source", history);
        await using var input = new MediaInputOwner(source);
        var release = NewGate();
        var cancelCalls = 0;
        var rejected = 0;
        Task? reentrantDrain = null;
        Task? pending = null;
        RetainedWorkflowOperation? workflow = null;
        workflow = new RetainedWorkflowOperation(static _ => null, static () => { },
            static _ => throw new InvalidOperationException("Unexpected legacy reporting."), () =>
            {
                cancelCalls++;
                reentrantDrain = workflow!.CancelAndDrainAsync();
                var rejectedTask = workflow.RunTrackedAsync(() =>
                {
                    rejected++;
                    return input.AcquireLease();
                }, () =>
                {
                    rejected++;
                    return Task.CompletedTask;
                }, _ => rejected++);
                if (pending is { IsCompleted: false })
                {
                    Assert.Same(pending, rejectedTask);
                }
                else
                {
                    Assert.True(rejectedTask.IsCompletedSuccessfully);
                }
            }, Messages);
        pending = workflow.RunTrackedAsync(input.AcquireLease, () => release.Task);
        await input.DisposeAsync();
        var drain = workflow.CancelAndDrainAsync();
        Assert.Same(drain, reentrantDrain);
        Assert.Same(drain, workflow.CancelAndDrainAsync());
        Assert.Equal(1, cancelCalls);
        Assert.Equal(0, rejected);
        Assert.Equal(0, source.Calls);
        release.SetResult();
        await pending.WaitAsync(TestContext.Current.CancellationToken);
        await drain.WaitAsync(TestContext.Current.CancellationToken);
        Assert.Equal(1, source.Calls);
        await using var replacement = new MediaInputOwner();
        await workflow.RunTrackedAsync(replacement.AcquireLease, static () => Task.CompletedTask);
        await workflow.DisposeAsync();
    }

    /// <summary>
    ///     Factoryless owners reject legacy admission before callbacks and remain usable through explicit tracked
    ///     factories.
    /// </summary>
    /// <returns>Completion after an explicit tracked action and ordinary shutdown.</returns>
    [Fact]
    public async Task FactorylessOwnerRejectsLegacyCallWithoutChangingTrackedAdmission()
    {
        var refreshes = 0;
        var actions = 0;
        var workflow = new RetainedWorkflowOperation(static _ => null, () => refreshes++,
            static _ => throw new InvalidOperationException("Unexpected legacy reporting."), static () => { },
            Messages);
        Assert.Throws<InvalidOperationException>(() =>
        {
            _ = workflow.RunAsync(() =>
            {
                actions++;
                return Task.CompletedTask;
            });
        });
        Assert.False(workflow.IsBusy);
        Assert.Equal(0, refreshes);
        Assert.Equal(0, actions);
        await using var input = new MediaInputOwner();
        await workflow.RunTrackedAsync(input.AcquireLease, () =>
        {
            actions++;
            return Task.CompletedTask;
        });
        Assert.Equal(1, actions);
        await workflow.DisposeAsync();
    }

    /// <summary>A receiver captured by an earlier tracked action cannot attach failures to a later action's source.</summary>
    /// <returns>Completion after both receivers close and the late call is rejected without projection.</returns>
    [Fact]
    public async Task CapturedFailureReceiverDoesNotRebindToNextTrackedAction()
    {
        var projections = 0;
        var workflow = new RetainedWorkflowOperation(_ =>
            {
                projections++;
                return null;
            }, static () => { }, static _ => throw new InvalidOperationException("Unexpected legacy reporting."),
            static () => { }, Messages);
        await using var first = new MediaInputOwner();
        await using var second = new MediaInputOwner();
        Action<Exception>? firstReceiver = null;
        Action<Exception>? secondReceiver = null;
        await workflow.RunTrackedAsync(first.AcquireLease, () =>
        {
            firstReceiver = workflow.CaptureInputFailure();
            return Task.CompletedTask;
        });
        await workflow.RunTrackedAsync(second.AcquireLease, () =>
        {
            secondReceiver = workflow.CaptureInputFailure();
            Assert.NotNull(firstReceiver);
            Assert.NotSame(firstReceiver, secondReceiver);
            var failure = Assert.Throws<InvalidOperationException>(() => firstReceiver(new IOException("Late input.")));
            Assert.Equal(Messages.Drained, failure.Message);
            return Task.CompletedTask;
        });
        Assert.NotNull(secondReceiver);
        Assert.Equal(Messages.Drained,
            Assert.Throws<InvalidOperationException>(() => secondReceiver(new IOException("Another late input.")))
                .Message);
        Assert.Equal(0, projections);
        await workflow.DisposeAsync();
    }

    /// <summary>Permanent shutdown joining reusable drainage keeps the exact source alive and never reopens admission.</summary>
    /// <returns>Completion after action, reusable drain and shutdown finish without a second source acquisition.</returns>
    [Fact]
    public async Task DisposalDuringReusableDrainRetainsSourceAndClosesAdmission()
    {
        var history = new List<string>();
        var source = new MediaInputLeaseTestResource("source", history);
        await using var input = new MediaInputOwner(source);
        var release = NewGate();
        var rejected = 0;
        var workflow = new RetainedWorkflowOperation(static _ => null, static () => { },
            static _ => throw new InvalidOperationException("Unexpected legacy reporting."), static () => { },
            Messages);
        var pending = workflow.RunTrackedAsync(input.AcquireLease, () => release.Task);
        await input.DisposeAsync();
        var drain = workflow.CancelAndDrainAsync();
        var disposal = BeginDisposal(workflow);
        Assert.False(disposal.IsCompleted);
        Assert.Equal(0, source.Calls);
        release.SetResult();
        await pending.WaitAsync(TestContext.Current.CancellationToken);
        await drain.WaitAsync(TestContext.Current.CancellationToken);
        await disposal.WaitAsync(TestContext.Current.CancellationToken);
        Assert.Equal(1, source.Calls);
        await workflow.RunTrackedAsync(() =>
        {
            rejected++;
            return input.AcquireLease();
        }, () =>
        {
            rejected++;
            return Task.CompletedTask;
        }, _ => rejected++);
        Assert.Equal(0, rejected);
        Assert.Same(disposal, BeginDisposal(workflow));
    }

    /// <summary>
    ///     A synchronously completed tracked fault reaches the first later drain exactly once without poisoning
    ///     successors.
    /// </summary>
    /// <returns>Completion after the remembered original failure, an empty drain and a separately admitted successful action.</returns>
    [Fact]
    public async Task CompletedTrackedFailureIsObservedByFirstLaterDrainOnly()
    {
        var history = new List<string>();
        var source = new MediaInputLeaseTestResource("source", history);
        await using var input = new MediaInputOwner(source);
        var failure = new IOException("The action failed before reset began.");
        var actions = 0;
        var acquisitions = 0;
        var reports = new List<Exception>();
        var workflow = new RetainedWorkflowOperation(static _ => null, static () => { }, reports.Add,
            static () => { }, Messages);
        var acquire = () =>
        {
            acquisitions++;
            return input.AcquireLease();
        };
        var pending = workflow.RunTrackedAsync(acquire, () =>
        {
            actions++;
            throw failure;
        });
        Assert.True(pending.IsFaulted);
        Assert.Same(failure, await Assert.ThrowsAsync<IOException>(() => pending));
        Assert.False(workflow.IsBusy);
        Assert.Same(failure, await Assert.ThrowsAsync<IOException>(() => workflow.CancelAndDrainAsync()));
        await workflow.CancelAndDrainAsync();
        await workflow.RunTrackedAsync(acquire, () =>
        {
            actions++;
            return Task.CompletedTask;
        });
        await workflow.CancelAndDrainAsync();
        Assert.Equal(2, actions);
        Assert.Equal(2, acquisitions);
        Assert.Empty(reports);
        await input.DisposeAsync();
        Assert.Equal(1, source.Calls);
        await workflow.DisposeAsync();
    }

    /// <summary>The final drain refresh observes idle state after source cleanup while reentrant admission remains fenced.</summary>
    /// <param name="failFinalRefresh">Whether the final idle presentation callback throws its original failure.</param>
    /// <returns>Completion after the full drain reports its final callback and restores ordinary idle admission.</returns>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task ReusableDrainPublishesIdleOnlyAfterCleanupAndFencesFinalRefresh(bool failFinalRefresh)
    {
        var history = new List<string>();
        var releaseAction = NewGate();
        var cleanupStarted = NewGate();
        var releaseCleanup = NewGate();
        var cleanupFinished = false;
        var source = new MediaInputLeaseTestResource("source", history, async _ =>
        {
            cleanupStarted.TrySetResult();
            await releaseCleanup.Task.WaitAsync(TestContext.Current.CancellationToken);
            cleanupFinished = true;
        });
        await using var input = new MediaInputOwner(source);
        var draining = false;
        var finalIdleRefreshes = 0;
        var rejected = 0;
        var refreshFailure = new IOException("Final idle presentation failed.");
        RetainedWorkflowOperation? workflow = null;
        workflow = new RetainedWorkflowOperation(static _ => null, () =>
        {
            if (!draining || workflow!.IsBusy)
            {
                return;
            }

            finalIdleRefreshes++;
            Assert.True(cleanupFinished);
            Assert.Equal(1, source.Calls);
            var reentrant = workflow.RunTrackedAsync(() =>
            {
                rejected++;
                return input.AcquireLease();
            }, () =>
            {
                rejected++;
                return Task.CompletedTask;
            }, _ => rejected++);
            Assert.True(reentrant.IsCompletedSuccessfully);
            Assert.False(workflow.IsBusy);
            if (failFinalRefresh)
            {
                throw refreshFailure;
            }
        }, static _ => throw new InvalidOperationException("Unexpected legacy reporting."), static () => { }, Messages);
        var pending = workflow.RunTrackedAsync(input.AcquireLease, () => releaseAction.Task);
        await input.DisposeAsync();
        draining = true;
        var drain = workflow.CancelAndDrainAsync();
        try
        {
            Assert.False(drain.IsCompleted);
            releaseAction.SetResult();
            await cleanupStarted.Task.WaitAsync(TestContext.Current.CancellationToken);
            Assert.True(workflow.IsBusy);
            Assert.False(drain.IsCompleted);
            Assert.Equal(0, finalIdleRefreshes);
        }
        finally
        {
            releaseAction.TrySetResult();
            releaseCleanup.TrySetResult();
        }

        await pending.WaitAsync(TestContext.Current.CancellationToken);
        if (failFinalRefresh)
        {
            Assert.Same(refreshFailure, await Assert.ThrowsAsync<IOException>(() => drain));
        }
        else
        {
            await drain.WaitAsync(TestContext.Current.CancellationToken);
        }

        Assert.Equal(1, finalIdleRefreshes);
        Assert.Equal(0, rejected);
        Assert.False(workflow.IsBusy);
        draining = false;
        await using var replacement = new MediaInputOwner();
        await workflow.RunTrackedAsync(replacement.AcquireLease, static () => Task.CompletedTask);
        await workflow.DisposeAsync();
    }

    /// <summary>Independent action and cancellation-dispatch failures remain distinct even when they carry the same token.</summary>
    /// <returns>Completion after both causes are reported once and a later drain succeeds without replaying either.</returns>
    [Fact]
    public async Task IndependentCancellationFailuresWithSameTokenRemainSeparateCauses()
    {
        using var cancellation = new CancellationTokenSource();
        await cancellation.CancelAsync();
        var actionFailure = new OperationCanceledException("The action was canceled.", cancellation.Token);
        var dispatchFailure =
            new OperationCanceledException("Cancellation dispatch failed separately.", cancellation.Token);
        var cancellationCalls = 0;
        var actions = 0;
        var workflow = new RetainedWorkflowOperation(static _ => null, static () => { },
            static _ => throw new InvalidOperationException("Unexpected legacy reporting."), () =>
            {
                if (++cancellationCalls == 1)
                {
                    throw dispatchFailure;
                }
            }, Messages);
        await using var input = new MediaInputOwner();
        var pending = workflow.RunTrackedAsync(input.AcquireLease, () =>
        {
            actions++;
            throw actionFailure;
        });
        Assert.True(pending.IsCanceled);
        var canceled = await Assert.ThrowsAnyAsync<OperationCanceledException>(() => pending);
        Assert.Equal(cancellation.Token, canceled.CancellationToken);
        var drain = workflow.CancelAndDrainAsync();
        var aggregate = await Assert.ThrowsAsync<AggregateException>(() => drain);
        Assert.True(drain.IsFaulted);
        var causes = aggregate.Flatten().InnerExceptions;
        Assert.Equal(2, causes.Count);
        Assert.Contains(dispatchFailure, causes);
        Assert.All(causes, cause => Assert.Equal(cancellation.Token,
            Assert.IsAssignableFrom<OperationCanceledException>(cause).CancellationToken));
        await workflow.CancelAndDrainAsync();
        Assert.Equal(1, actions);
        await workflow.DisposeAsync();
    }

    /// <summary>Starts or joins disposal and consumes this call's fresh value task exactly once.</summary>
    /// <param name="owner">The workflow whose permanent retirement identity is being observed.</param>
    /// <returns>The underlying task shared by callers of that disposal attempt.</returns>
    private static Task BeginDisposal(RetainedWorkflowOperation owner)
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
