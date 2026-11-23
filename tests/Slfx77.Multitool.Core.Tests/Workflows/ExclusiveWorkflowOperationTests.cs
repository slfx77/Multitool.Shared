// SPDX-License-Identifier: 0BSD

using Slfx77.Multitool.Core.Workflows;
using Xunit;

namespace Slfx77.Multitool.Core.Tests.Workflows;

/// <summary>Checks complete picker/action admission and retirement without substituting another execution owner.</summary>
public sealed class ExclusiveWorkflowOperationTests
{
    /// <summary>Busy and reentrant commands never invoke or queue another action, and idle admission remains available.</summary>
    /// <returns>Completion after the original pending action and a subsequent idle action settle.</returns>
    [Fact]
    public async Task BusyCallsDoNotInvokeOrQueueAnotherAction()
    {
        var release = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var starts = 0;
        var completed = 0;
        var calls = 0;
        ExclusiveWorkflowOperation? operation = null;
        operation = new ExclusiveWorkflowOperation(() =>
        {
            starts++;
            Assert.True(operation!.IsBusy);
            Assert.True(operation.RunAsync(() =>
            {
                calls++;
                return Task.CompletedTask;
            }).IsCompletedSuccessfully);
        }, () =>
        {
            completed++;
            Assert.False(operation!.IsBusy);
        }, error => throw new InvalidOperationException("Unexpected action failure.", error));

        var pending = operation.RunAsync(() =>
        {
            calls++;
            return release.Task;
        });
        Assert.True(operation.IsBusy);
        Assert.False(pending.IsCompleted);
        await operation.RunAsync(() =>
        {
            calls++;
            return Task.CompletedTask;
        });
        Assert.Equal(1, calls);
        release.SetResult();
        await pending.WaitAsync(TimeSpan.FromSeconds(10), TestContext.Current.CancellationToken);
        Assert.False(operation.IsBusy);
        await operation.RunAsync(() =>
        {
            calls++;
            return Task.CompletedTask;
        });
        await operation.DisposeAsync();
        Assert.Equal(2, calls);
        Assert.Equal(2, starts);
        Assert.Equal(2, completed);
    }

    /// <summary>
    ///     Starting callbacks see published ownership, so reentrant shutdown waits even for an uncancelable admitted
    ///     picker.
    /// </summary>
    /// <returns>Completion after the caller releases the original action and both completion markers settle.</returns>
    [Fact]
    public async Task ReentrantShutdownInStartingCallbackDrainsTheAdmittedAction()
    {
        var release = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var calls = 0;
        var completed = 0;
        Task? shutdown = null;
        ExclusiveWorkflowOperation? operation = null;
        operation = new ExclusiveWorkflowOperation(() => shutdown = operation!.DisposeAsync().AsTask(),
            () => completed++, error => throw new InvalidOperationException("Unexpected action failure.", error));

        var pending = operation.RunAsync(() =>
        {
            calls++;
            return release.Task;
        });
        Assert.NotNull(shutdown);
        Assert.Same(shutdown, operation.DisposeAsync().AsTask());
        Assert.False(shutdown.IsCompleted);
        Assert.False(release.Task.IsCompleted);
        await operation.RunAsync(() =>
        {
            calls++;
            return Task.CompletedTask;
        });
        Assert.Equal(1, calls);
        release.SetResult();
        await pending.WaitAsync(TimeSpan.FromSeconds(10), TestContext.Current.CancellationToken);
        await shutdown.WaitAsync(TimeSpan.FromSeconds(10), TestContext.Current.CancellationToken);
        Assert.False(operation.IsBusy);
        Assert.Equal(0, completed);
    }

    /// <summary>
    ///     Starting, synchronous picker and asynchronous operation failures keep admission closed until original-error
    ///     reporting returns.
    /// </summary>
    /// <param name="failurePoint">The callback or action boundary that fails.</param>
    /// <returns>Completion after the failure is reported and normal idle presentation returns.</returns>
    [Theory]
    [InlineData("starting")]
    [InlineData("synchronous")]
    [InlineData("asynchronous")]
    public async Task LiveFailuresAreReportedBeforeAdmissionReopens(string failurePoint)
    {
        var failure = new IOException("original failure");
        var calls = 0;
        var reports = 0;
        var completed = 0;
        ExclusiveWorkflowOperation? operation = null;
        operation = new ExclusiveWorkflowOperation(() =>
        {
            if (failurePoint == "starting")
            {
                throw failure;
            }
        }, () =>
        {
            Assert.False(operation!.IsBusy);
            completed++;
        }, error =>
        {
            Assert.Same(failure, error);
            Assert.True(operation!.IsBusy);
            Assert.True(operation.RunAsync(() =>
            {
                calls++;
                return Task.CompletedTask;
            }).IsCompletedSuccessfully);
            reports++;
        });
        Func<Task> action = failurePoint == "asynchronous"
            ? async () =>
            {
                calls++;
                await Task.Yield();
                throw failure;
            }
            : () =>
            {
                calls++;
                throw failure;
            };

        await operation.RunAsync(action).WaitAsync(TimeSpan.FromSeconds(10), TestContext.Current.CancellationToken);
        await operation.DisposeAsync();
        Assert.Equal(failurePoint == "starting" ? 0 : 1, calls);
        Assert.Equal(1, reports);
        Assert.Equal(1, completed);
    }

    /// <summary>
    ///     A failed diagnostic sink and failed idle refresh preserve all original errors without escaping the awaited
    ///     command.
    /// </summary>
    /// <returns>Completion after command success and the containing retirement's aggregate are observed.</returns>
    [Fact]
    public async Task ReportingAndCompletionFailuresRemainObservableAtRetirement()
    {
        var failure = new IOException("action failed");
        var reportingFailure = new InvalidOperationException("reporting failed");
        var completionFailure = new InvalidOperationException("idle refresh failed");
        var operation = new ExclusiveWorkflowOperation(() => { }, () => throw completionFailure,
            error =>
            {
                Assert.Same(failure, error);
                throw reportingFailure;
            });

        await operation.RunAsync(() => throw failure);
        var shutdown = operation.DisposeAsync().AsTask();
        var aggregate = await Assert.ThrowsAsync<AggregateException>(() => shutdown);
        var retained = aggregate.Flatten().InnerExceptions;
        Assert.Equal(3, retained.Count);
        Assert.Contains(failure, retained);
        Assert.Contains(reportingFailure, retained);
        Assert.Contains(completionFailure, retained);
        Assert.Same(shutdown, operation.DisposeAsync().AsTask());
        Assert.False(operation.IsBusy);
    }

    /// <summary>
    ///     Late action errors join shutdown accounting without calling retired presentation or the live diagnostic
    ///     callback.
    /// </summary>
    /// <returns>Completion after the pending action returns its original failure.</returns>
    [Fact]
    public async Task FailureAfterRetirementIsRetainedWithoutLiveCallbacks()
    {
        var release = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var failure = new IOException("late picker failure");
        var completed = 0;
        var reports = 0;
        var operation = new ExclusiveWorkflowOperation(() => { }, () => completed++, _ => reports++);
        var pending = operation.RunAsync(() => release.Task);
        var shutdown = operation.DisposeAsync().AsTask();
        Assert.False(shutdown.IsCompleted);
        release.SetException(failure);
        await pending.WaitAsync(TimeSpan.FromSeconds(10), TestContext.Current.CancellationToken);
        var aggregate = await Assert.ThrowsAsync<AggregateException>(() => shutdown);
        Assert.Same(failure, Assert.Single(aggregate.InnerExceptions));
        Assert.Equal(0, reports);
        Assert.Equal(0, completed);
    }

    /// <summary>A completion callback can admit a new action without its predecessor clearing the new busy state.</summary>
    /// <returns>Completion after shutdown drains the reentrantly admitted second action.</returns>
    [Fact]
    public async Task CompletionCallbackCanAdmitAnIndependentlyTrackedNextAction()
    {
        var release = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var completed = 0;
        Task? next = null;
        ExclusiveWorkflowOperation? operation = null;
        operation = new ExclusiveWorkflowOperation(() => { }, () =>
        {
            completed++;
            next = operation!.RunAsync(() => release.Task);
        }, error => throw new InvalidOperationException("Unexpected action failure.", error));

        await operation.RunAsync(() => Task.CompletedTask);
        Assert.NotNull(next);
        Assert.False(next.IsCompleted);
        Assert.True(operation.IsBusy);
        var shutdown = operation.DisposeAsync().AsTask();
        Assert.False(shutdown.IsCompleted);
        release.SetResult();
        await next.WaitAsync(TimeSpan.FromSeconds(10), TestContext.Current.CancellationToken);
        await shutdown.WaitAsync(TimeSpan.FromSeconds(10), TestContext.Current.CancellationToken);
        Assert.False(operation.IsBusy);
        Assert.Equal(1, completed);
    }

    /// <summary>Nested synchronous completion and shutdown cannot hide a predecessor callback still unwinding with an error.</summary>
    /// <returns>Completion after both action markers and the predecessor's original failure reach shutdown.</returns>
    [Fact]
    public async Task ReentrantRetirementIncludesEarlierUnwindingCompletionCallbacks()
    {
        var completionFailure = new IOException("outer completion failed");
        var completed = 0;
        Task? shutdown = null;
        ExclusiveWorkflowOperation? operation = null;
        operation = new ExclusiveWorkflowOperation(() => { }, () =>
        {
            if (++completed == 1)
            {
                var inner = operation!.RunAsync(() => Task.CompletedTask);
                Assert.True(inner.IsCompletedSuccessfully);
                Assert.NotNull(shutdown);
                Assert.False(shutdown.IsCompleted);
                throw completionFailure;
            }

            shutdown = operation!.DisposeAsync().AsTask();
            Assert.False(shutdown.IsCompleted);
        }, error => throw new InvalidOperationException("Unexpected action failure.", error));

        await operation.RunAsync(() => Task.CompletedTask);
        Assert.NotNull(shutdown);
        var aggregate = await Assert.ThrowsAsync<AggregateException>(() => shutdown);
        Assert.Same(completionFailure, Assert.Single(aggregate.InnerExceptions));
        Assert.Equal(2, completed);
    }
}
