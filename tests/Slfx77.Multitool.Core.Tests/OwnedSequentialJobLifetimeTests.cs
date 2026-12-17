using System.Collections.Concurrent;
using Slfx77.Multitool.Core.Operations;
using Xunit;

namespace Slfx77.Multitool.Core.Tests;

/// <summary>Exercises serialized replacement, reentrant cancellation and exact input retirement across real owned jobs.</summary>
public sealed class OwnedSequentialJobLifetimeTests
{
    private static readonly int[] First = [1];
    private static readonly int[] Second = [2];
    private static readonly int[] Third = [3];
    private static readonly int[] FirstThenThird = [1, 3];
    private static readonly TimeSpan Deadline = TimeSpan.FromSeconds(10);

    /// <summary>A replacement waits for a writer that ignores cancellation and then for its asynchronous source retirement.</summary>
    [Fact]
    public async Task ReplacementCannotOverlapWriterOrCapturedOwnerCleanup()
    {
        var token = TestContext.Current.CancellationToken;
        var writer = new OperationJobTestGate();
        var cleanup = new OperationJobTestGate();
        var calls = new ConcurrentQueue<int>();
        var active = 0;
        var oldOwner = new TestOwnedResource(() => cleanup.HoldAsync(token));
        var newOwner = new TestOwnedResource();
        var handler = new SequentialTestOperation<int, bool>(async (input, _) =>
        {
            calls.Enqueue(input);
            Assert.Equal(1, Interlocked.Increment(ref active));
            try
            {
                if (input == 1)
                {
                    await writer.HoldAsync(token);
                }

                return true;
            }
            finally
            {
                Interlocked.Decrement(ref active);
            }
        });
        await using var jobs = new OwnedSequentialJob<int, bool>(handler);
        var old = jobs.RunAsync(new SequentialOperationRequest<int, bool>(First), oldOwner, token);
        Task<OperationJobResult<int, bool>>? next = null;
        try
        {
            await writer.WaitUntilEnteredAsync(token);
            next = jobs.RunAsync(new SequentialOperationRequest<int, bool>(Second), newOwner, token);
            Assert.True(jobs.IsRunning);
            Assert.False(next.IsCompleted);
            Assert.Equal(First, calls.ToArray());
            writer.Release();
            await cleanup.WaitUntilEnteredAsync(token);
            Assert.Equal(0, Volatile.Read(ref active));
            Assert.False(old.IsCompleted);
            Assert.False(next.IsCompleted);
            Assert.Equal(First, calls.ToArray());
            cleanup.Release();
            var retired = await old.WaitAsync(Deadline, token);
            var current = await next.WaitAsync(Deadline, token);
            Assert.Equal(OperationJobOutcome.Canceled, retired.Outcome);
            Assert.True(Assert.Single(retired.Results).Result);
            Assert.Equal(OperationJobOutcome.Completed, current.Outcome);
            Assert.Equal(current.JobId, jobs.CurrentJobId);
            Assert.Equal(1, oldOwner.DisposeCount);
            Assert.Equal(1, newOwner.DisposeCount);
            Assert.False(jobs.IsRunning);
        }
        finally
        {
            writer.Release();
            cleanup.Release();
            await OperationJobTestCleanup.DrainAsync(old, next);
        }
    }

    /// <summary>
    ///     A queued middle request never writes after a third request replaces it, but all three transferred owners
    ///     retire once.
    /// </summary>
    [Fact]
    public async Task ThreeAdmissionsSkipCanceledQueuedWriterAndRetireEveryInputOnce()
    {
        var token = TestContext.Current.CancellationToken;
        var writer = new OperationJobTestGate();
        var calls = new ConcurrentQueue<int>();
        var owners = new[] { new TestOwnedResource(), new TestOwnedResource(), new TestOwnedResource() };
        var handler = new SequentialTestOperation<int, bool>(async (input, _) =>
        {
            calls.Enqueue(input);
            if (input == 1)
            {
                await writer.HoldAsync(token);
            }

            return true;
        });
        await using var jobs = new OwnedSequentialJob<int, bool>(handler);
        var first = jobs.RunAsync(new SequentialOperationRequest<int, bool>(First), owners[0], token);
        Task<OperationJobResult<int, bool>>? second = null;
        Task<OperationJobResult<int, bool>>? third = null;
        try
        {
            await writer.WaitUntilEnteredAsync(token);
            second = jobs.RunAsync(new SequentialOperationRequest<int, bool>(Second), owners[1], token);
            third = jobs.RunAsync(new SequentialOperationRequest<int, bool>(Third), owners[2], token);
            Assert.Equal(First, calls.ToArray());
            Assert.False(third.IsCompleted);
            writer.Release();
            var a = await first.WaitAsync(Deadline, token);
            var b = await second.WaitAsync(Deadline, token);
            var c = await third.WaitAsync(Deadline, token);
            Assert.Equal(OperationJobOutcome.Canceled, a.Outcome);
            Assert.Equal(OperationJobOutcome.Canceled, b.Outcome);
            Assert.Empty(b.Results);
            Assert.Equal(OperationJobOutcome.Completed, c.Outcome);
            Assert.Equal(FirstThenThird, calls.ToArray());
            Assert.True(a.JobId < b.JobId && b.JobId < c.JobId);
            Assert.Equal(c.JobId, jobs.CurrentJobId);
            Assert.All(owners, owner => Assert.Equal(1, owner.DisposeCount));
        }
        finally
        {
            writer.Release();
            await OperationJobTestCleanup.DrainAsync(first, second, third);
        }
    }

    /// <summary>A superseded writer's cancellation callback may cancel the already admitted replacement without deadlocking.</summary>
    [Fact]
    public async Task ReentrantCancellationCanCancelTheQueuedReplacement()
    {
        var token = TestContext.Current.CancellationToken;
        var writer = new OperationJobTestGate();
        var callback = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var calls = new ConcurrentQueue<int>();
        var oldOwner = new TestOwnedResource();
        var newOwner = new TestOwnedResource();
        CancellationTokenRegistration registration = default;
        OwnedSequentialJob<int, bool>? controller = null;
        var handler = new SequentialTestOperation<int, bool>(async (input, admittedToken) =>
        {
            calls.Enqueue(input);
            if (input == 1)
            {
                registration = admittedToken.Register(() =>
                {
                    controller!.Cancel();
                    callback.TrySetResult();
                });
                await writer.HoldAsync(token);
            }

            return true;
        });
        await using var jobs = new OwnedSequentialJob<int, bool>(handler);
        controller = jobs;
        var old = jobs.RunAsync(new SequentialOperationRequest<int, bool>(First), oldOwner, token);
        Task<OperationJobResult<int, bool>>? next = null;
        try
        {
            await writer.WaitUntilEnteredAsync(token);
            next = jobs.RunAsync(new SequentialOperationRequest<int, bool>(Second), newOwner, token);
            await callback.Task.WaitAsync(Deadline, token);
            writer.Release();
            Assert.Equal(OperationJobOutcome.Canceled, (await old.WaitAsync(Deadline, token)).Outcome);
            var replaced = await next.WaitAsync(Deadline, token);
            Assert.Equal(OperationJobOutcome.Canceled, replaced.Outcome);
            Assert.Empty(replaced.Results);
            Assert.Equal(First, calls.ToArray());
            Assert.Equal(1, oldOwner.DisposeCount);
            Assert.Equal(1, newOwner.DisposeCount);
        }
        finally
        {
            writer.Release();
            await OperationJobTestCleanup.DrainAsync(old, next);
            await registration.DisposeAsync();
        }
    }

    /// <summary>
    ///     A cancellation callback can request shutdown while replacement admission is settling; all captured inputs
    ///     still drain.
    /// </summary>
    [Fact]
    public async Task ReentrantShutdownDrainsTheRunningWriterAndQueuedInput()
    {
        var token = TestContext.Current.CancellationToken;
        var writer = new OperationJobTestGate();
        var callback = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var calls = new ConcurrentQueue<int>();
        var oldOwner = new TestOwnedResource();
        var newOwner = new TestOwnedResource();
        CancellationTokenRegistration registration = default;
        Task? shutdown = null;
        OwnedSequentialJob<int, bool>? controller = null;
        var handler = new SequentialTestOperation<int, bool>(async (input, admittedToken) =>
        {
            calls.Enqueue(input);
            if (input == 1)
            {
                registration = admittedToken.Register(() =>
                {
                    shutdown = controller!.DisposeAsync().AsTask();
                    callback.TrySetResult();
                });
                await writer.HoldAsync(token);
            }

            return true;
        });
        await using var jobs = new OwnedSequentialJob<int, bool>(handler);
        controller = jobs;
        var old = jobs.RunAsync(new SequentialOperationRequest<int, bool>(First), oldOwner, token);
        Task<OperationJobResult<int, bool>>? next = null;
        try
        {
            await writer.WaitUntilEnteredAsync(token);
            next = jobs.RunAsync(new SequentialOperationRequest<int, bool>(Second), newOwner, token);
            await callback.Task.WaitAsync(Deadline, token);
            Assert.NotNull(shutdown);
            Assert.False(shutdown.IsCompleted);
            Assert.True(jobs.IsRunning);
            writer.Release();
            await shutdown.WaitAsync(Deadline, token);
            Assert.Equal(OperationJobOutcome.Canceled, (await old.WaitAsync(Deadline, token)).Outcome);
            Assert.Equal(OperationJobOutcome.Canceled, (await next.WaitAsync(Deadline, token)).Outcome);
            Assert.Equal(First, calls.ToArray());
            Assert.Equal(1, oldOwner.DisposeCount);
            Assert.Equal(1, newOwner.DisposeCount);
            Assert.False(jobs.IsRunning);
        }
        finally
        {
            writer.Release();
            await OperationJobTestCleanup.DrainAsync(old, next, shutdown);
            await registration.DisposeAsync();
        }
    }

    /// <summary>
    ///     A cancellation callback may admit a third plan which replaces the waiting second plan without overlapping the
    ///     first.
    /// </summary>
    [Fact]
    public async Task ReentrantReplacementPreservesTheNewestPlanAndAllInputOwners()
    {
        var token = TestContext.Current.CancellationToken;
        var writer = new OperationJobTestGate();
        var callback = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var calls = new ConcurrentQueue<int>();
        var owners = new[] { new TestOwnedResource(), new TestOwnedResource(), new TestOwnedResource() };
        CancellationTokenRegistration registration = default;
        Task<OperationJobResult<int, bool>>? third = null;
        OwnedSequentialJob<int, bool>? controller = null;
        var handler = new SequentialTestOperation<int, bool>(async (input, admittedToken) =>
        {
            calls.Enqueue(input);
            if (input == 1)
            {
                registration = admittedToken.Register(() =>
                {
                    third = controller!.RunAsync(new SequentialOperationRequest<int, bool>(Third), owners[2], token);
                    callback.TrySetResult();
                });
                await writer.HoldAsync(token);
            }

            return true;
        });
        await using var jobs = new OwnedSequentialJob<int, bool>(handler);
        controller = jobs;
        var first = jobs.RunAsync(new SequentialOperationRequest<int, bool>(First), owners[0], token);
        Task<OperationJobResult<int, bool>>? second = null;
        try
        {
            await writer.WaitUntilEnteredAsync(token);
            second = jobs.RunAsync(new SequentialOperationRequest<int, bool>(Second), owners[1], token);
            await callback.Task.WaitAsync(Deadline, token);
            Assert.NotNull(third);
            Assert.False(third.IsCompleted);
            Assert.Equal(First, calls.ToArray());
            writer.Release();
            Assert.Equal(OperationJobOutcome.Canceled, (await first.WaitAsync(Deadline, token)).Outcome);
            var b = await second.WaitAsync(Deadline, token);
            var c = await third.WaitAsync(Deadline, token);
            Assert.Equal(OperationJobOutcome.Canceled, b.Outcome);
            Assert.Empty(b.Results);
            Assert.Equal(OperationJobOutcome.Completed, c.Outcome);
            Assert.Equal(c.JobId, jobs.CurrentJobId);
            Assert.Equal(FirstThenThird, calls.ToArray());
            Assert.All(owners, owner => Assert.Equal(1, owner.DisposeCount));
        }
        finally
        {
            writer.Release();
            await OperationJobTestCleanup.DrainAsync(first, second, third);
            await registration.DisposeAsync();
        }
    }

    /// <summary>
    ///     Throwing cancellation callbacks remain attributable to the old request while replacement and cleanup can
    ///     complete.
    /// </summary>
    [Fact]
    public async Task ThrowingCancellationCallbackDoesNotStrandEitherRequest()
    {
        var token = TestContext.Current.CancellationToken;
        var writer = new OperationJobTestGate();
        var failure = new InvalidOperationException("The admitted token callback failed.");
        var oldOwner = new TestOwnedResource();
        var newOwner = new TestOwnedResource();
        CancellationTokenRegistration registration = default;
        var handler = new SequentialTestOperation<int, bool>(async (input, admittedToken) =>
        {
            if (input == 1)
            {
                registration = admittedToken.Register(() => throw failure);
                await writer.HoldAsync(token);
            }

            return true;
        });
        await using var jobs = new OwnedSequentialJob<int, bool>(handler);
        var old = jobs.RunAsync(new SequentialOperationRequest<int, bool>(First), oldOwner, token);
        Task<OperationJobResult<int, bool>>? next = null;
        try
        {
            await writer.WaitUntilEnteredAsync(token);
            next = jobs.RunAsync(new SequentialOperationRequest<int, bool>(Second), newOwner, token);
            writer.Release();
            var retired = await old.WaitAsync(Deadline, token);
            var current = await next.WaitAsync(Deadline, token);
            Assert.True(retired.CancellationRequested);
            Assert.Same(failure, retired.CancellationFailure is AggregateException aggregate
                ? Assert.Single(aggregate.Flatten().InnerExceptions)
                : retired.CancellationFailure);
            Assert.Null(retired.ExecutionFailure);
            Assert.Equal(OperationJobOutcome.Completed, current.Outcome);
            Assert.Null(current.CancellationFailure);
            Assert.Equal(1, oldOwner.DisposeCount);
            Assert.Equal(1, newOwner.DisposeCount);
        }
        finally
        {
            writer.Release();
            await OperationJobTestCleanup.DrainAsync(old, next);
            await registration.DisposeAsync();
        }
    }

    /// <summary>Distinct controllers can admit writers concurrently and canceling one does not retire or cancel the other.</summary>
    [Fact]
    public async Task IndependentControllersKeepTheirExecutionAndCancellationSeparate()
    {
        var token = TestContext.Current.CancellationToken;
        var firstGate = new OperationJobTestGate();
        var secondGate = new OperationJobTestGate();
        var firstOwner = new TestOwnedResource();
        var secondOwner = new TestOwnedResource();
        await using var firstJobs = new OwnedSequentialJob<int, bool>(
            new SequentialTestOperation<int, bool>(async (_, _) =>
            {
                await firstGate.HoldAsync(token);
                return true;
            }));
        await using var secondJobs = new OwnedSequentialJob<int, bool>(
            new SequentialTestOperation<int, bool>(async (_, admittedToken) =>
            {
                await secondGate.HoldAsync(token);
                Assert.False(admittedToken.IsCancellationRequested);
                return true;
            }));
        var first = firstJobs.RunAsync(new SequentialOperationRequest<int, bool>(First), firstOwner, token);
        var second = secondJobs.RunAsync(new SequentialOperationRequest<int, bool>(Second), secondOwner, token);
        try
        {
            await firstGate.WaitUntilEnteredAsync(token);
            await secondGate.WaitUntilEnteredAsync(token);
            firstJobs.Cancel();
            firstGate.Release();
            Assert.Equal(OperationJobOutcome.Canceled, (await first.WaitAsync(Deadline, token)).Outcome);
            Assert.True(secondJobs.IsRunning);
            Assert.False(second.IsCompleted);
            Assert.Equal(0, secondOwner.DisposeCount);
            secondGate.Release();
            Assert.Equal(OperationJobOutcome.Completed, (await second.WaitAsync(Deadline, token)).Outcome);
            Assert.Equal(1, firstOwner.DisposeCount);
            Assert.Equal(1, secondOwner.DisposeCount);
        }
        finally
        {
            firstGate.Release();
            secondGate.Release();
            await OperationJobTestCleanup.DrainAsync(first, second);
        }
    }

    /// <summary>Rejecting an owner already transferred to a live job does not cancel that job or release its input twice.</summary>
    [Fact]
    public async Task DuplicateOwnerAdmissionLeavesItsExistingJobIntact()
    {
        var token = TestContext.Current.CancellationToken;
        var writer = new OperationJobTestGate();
        var owner = new TestOwnedResource();
        var handler = new SequentialTestOperation<int, bool>(async (_, admittedToken) =>
        {
            await writer.HoldAsync(token);
            Assert.False(admittedToken.IsCancellationRequested);
            return true;
        });
        await using var jobs = new OwnedSequentialJob<int, bool>(handler);
        var first = jobs.RunAsync(new SequentialOperationRequest<int, bool>(First), owner, token);
        try
        {
            await writer.WaitUntilEnteredAsync(token);
            var originalId = jobs.CurrentJobId;
            await Assert.ThrowsAsync<ArgumentException>(() => jobs.RunAsync(
                new SequentialOperationRequest<int, bool>(Second), owner, token));
            Assert.Equal(originalId, jobs.CurrentJobId);
            Assert.Equal(0, owner.DisposeCount);
            writer.Release();
            var result = await first.WaitAsync(Deadline, token);
            Assert.Equal(OperationJobOutcome.Completed, result.Outcome);
            Assert.False(result.CancellationRequested);
            Assert.Equal(1, owner.DisposeCount);
        }
        finally
        {
            writer.Release();
            await OperationJobTestCleanup.DrainAsync(first);
        }
    }

    /// <summary>Shutdown surfaces failed retirement after draining while the job result returns the exact failed owner.</summary>
    [Fact]
    public async Task ShutdownReportsPendingOwnerFailureAfterTheWriterRetires()
    {
        var token = TestContext.Current.CancellationToken;
        var writer = new OperationJobTestGate();
        var failure = new IOException("Shutdown could not retire the captured source.");
        var owner = new TestOwnedResource(() => Task.FromException(failure));
        var handler = new SequentialTestOperation<int, bool>(async (_, _) =>
        {
            await writer.HoldAsync(token);
            return true;
        });
        var jobs = new OwnedSequentialJob<int, bool>(handler);
        var running = jobs.RunAsync(new SequentialOperationRequest<int, bool>(First), owner, token);
        Task? shutdown = null;
        try
        {
            await writer.WaitUntilEnteredAsync(token);
            shutdown = jobs.DisposeAsync().AsTask();
            Assert.False(shutdown.IsCompleted);
            Assert.True(jobs.IsRunning);
            writer.Release();
            var result = await running.WaitAsync(Deadline, token);
            var error = await Assert.ThrowsAsync<AggregateException>(() => shutdown.WaitAsync(Deadline, token));
            Assert.Same(failure, Assert.Single(error.Flatten().InnerExceptions));
            Assert.Equal(OperationJobOutcome.Faulted, result.Outcome);
            Assert.True(result.CancellationRequested);
            Assert.True(Assert.Single(result.Results).Result);
            Assert.Same(failure, result.CleanupFailure);
            Assert.Same(owner, result.FailedInputOwner);
            Assert.Equal(1, owner.DisposeCount);
            Assert.False(jobs.IsRunning);
            Assert.Same(shutdown, jobs.DisposeAsync().AsTask());
        }
        finally
        {
            writer.Release();
            await OperationJobTestCleanup.DrainAsync(running);
            shutdown ??= jobs.DisposeAsync().AsTask();
            await Assert.ThrowsAsync<AggregateException>(() => shutdown.WaitAsync(Deadline, CancellationToken.None));
        }
    }
}
