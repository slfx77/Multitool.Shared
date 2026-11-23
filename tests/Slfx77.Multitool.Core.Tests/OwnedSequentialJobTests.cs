using System.Collections.Concurrent;
using Slfx77.Multitool.Core.Operations;
using Xunit;

namespace Slfx77.Multitool.Core.Tests;

/// <summary>Checks retained output, failure accounting and ownership through the actual shared sequential operation.</summary>
public sealed class OwnedSequentialJobTests
{
    private static readonly int[] One = [0];
    private static readonly int[] Two = [0, 1];
    private static readonly int[] Three = [0, 1, 2];
    private static readonly bool[] MixedResults = [true, false, true];
    private static readonly byte[] WrittenBytes = [42, 77];
    private static readonly TimeSpan Deadline = TimeSpan.FromSeconds(10);

    /// <summary>Returned failures stay ordinary ordered results while successful files and completion notifications survive.</summary>
    [Fact]
    public async Task ReturnedFailuresPreserveOrderedResultsAndSuccessfulFiles()
    {
        using var directory = new OriginalExportTestDirectory();
        var owner = new TestOwnedResource();
        var completed = new List<SequentialOperationItemResult<int, bool>>();
        var progress = new ConcurrentQueue<OperationJobProgress<bool>>();
        var handler = new SequentialTestOperation<int, bool>(async (input, token) =>
        {
            if (input == 1)
            {
                return false;
            }

            await File.WriteAllBytesAsync(Path.Combine(directory.Root, $"{input}.bin"), WrittenBytes, token);
            return true;
        });
        await using var jobs = new OwnedSequentialJob<int, bool>(handler);
        jobs.ProgressChanged += (_, snapshot) => progress.Enqueue(snapshot);

        var result = await jobs.RunAsync(new SequentialOperationRequest<int, bool>(Three, completed: completed.Add),
            owner, TestContext.Current.CancellationToken).WaitAsync(Deadline, TestContext.Current.CancellationToken);

        Assert.Equal(OperationJobOutcome.Completed, result.Outcome);
        Assert.Equal(MixedResults, result.Results.Select(item => item.Result));
        Assert.Equal(Three, result.Results.Select(item => item.Index));
        Assert.Equal(result.Results, completed);
        var confirmed = progress.Where(snapshot => snapshot.HasResult).ToArray();
        Assert.Equal(MixedResults, confirmed.Select(snapshot => snapshot.Result));
        Assert.Equal(Three.Select(index => index + 1), confirmed.Select(snapshot => snapshot.ConfirmedCount));
        Assert.All(progress, snapshot =>
        {
            Assert.Equal(result.JobId, snapshot.JobId);
            Assert.Equal(Three.Length, snapshot.PlannedCount);
        });
        Assert.Equal(result.JobId, jobs.CurrentJobId);
        Assert.False(jobs.IsRunning);
        Assert.Equal(1, owner.DisposeCount);
        Assert.Null(result.ExecutionFailure);
        Assert.Null(result.CleanupFailure);
        Assert.Empty(result.PresentationFailures);
        Assert.Equal(WrittenBytes,
            await File.ReadAllBytesAsync(Path.Combine(directory.Root, "0.bin"), TestContext.Current.CancellationToken));
        Assert.Equal(WrittenBytes,
            await File.ReadAllBytesAsync(Path.Combine(directory.Root, "2.bin"), TestContext.Current.CancellationToken));
        Assert.False(File.Exists(Path.Combine(directory.Root, "1.bin")));
    }

    /// <summary>
    ///     Canceling from confirmed-result progress cannot erase a normal write that precedes the batch completion
    ///     callback.
    /// </summary>
    [Fact]
    public async Task CancellationAfterNormalHandlerReturnRetainsWriteBeforeCompletedObserver()
    {
        using var directory = new OriginalExportTestDirectory();
        var owner = new TestOwnedResource();
        var calls = new List<int>();
        var completed = new List<SequentialOperationItemResult<int, bool>>();
        var handler = new SequentialTestOperation<int, bool>(async (input, token) =>
        {
            calls.Add(input);
            await File.WriteAllBytesAsync(Path.Combine(directory.Root, $"{input}.bin"), WrittenBytes, token);
            return true;
        });
        await using var jobs = new OwnedSequentialJob<int, bool>(handler);
        jobs.ProgressChanged += (_, snapshot) =>
        {
            if (snapshot.HasResult)
            {
                jobs.Cancel();
            }
        };

        var result = await jobs.RunAsync(new SequentialOperationRequest<int, bool>(Two, completed: completed.Add),
            owner, TestContext.Current.CancellationToken).WaitAsync(Deadline, TestContext.Current.CancellationToken);

        Assert.Equal(OperationJobOutcome.Canceled, result.Outcome);
        Assert.True(result.CancellationRequested);
        Assert.Null(result.ExecutionFailure);
        Assert.Equal(One, calls);
        Assert.Empty(completed);
        Assert.True(Assert.Single(result.Results).Result);
        Assert.Equal(1, owner.DisposeCount);
        Assert.Equal(WrittenBytes,
            await File.ReadAllBytesAsync(Path.Combine(directory.Root, "0.bin"), TestContext.Current.CancellationToken));
        Assert.False(File.Exists(Path.Combine(directory.Root, "1.bin")));
    }

    /// <summary>
    ///     An unexpected adapter fault keeps the exact exception and prior confirmed file without inventing a failed-item
    ///     result.
    /// </summary>
    [Fact]
    public async Task HandlerFaultRetainsConfirmedWritesAndStopsLaterItems()
    {
        using var directory = new OriginalExportTestDirectory();
        var failure = new InvalidDataException("The second synthetic writer failed.");
        var owner = new TestOwnedResource();
        var calls = new List<int>();
        var handler = new SequentialTestOperation<int, bool>(async (input, token) =>
        {
            calls.Add(input);
            if (input == 1)
            {
                throw failure;
            }

            await File.WriteAllBytesAsync(Path.Combine(directory.Root, $"{input}.bin"), WrittenBytes, token);
            return true;
        });
        await using var jobs = new OwnedSequentialJob<int, bool>(handler);

        var result = await jobs.RunAsync(new SequentialOperationRequest<int, bool>(Three), owner,
            TestContext.Current.CancellationToken).WaitAsync(Deadline, TestContext.Current.CancellationToken);

        Assert.Equal(OperationJobOutcome.Faulted, result.Outcome);
        Assert.Same(failure, result.ExecutionFailure);
        Assert.False(result.CancellationRequested);
        Assert.Equal(Two, calls);
        Assert.Equal(0, Assert.Single(result.Results).Input);
        Assert.Equal(1, owner.DisposeCount);
        Assert.Single(Directory.EnumerateFiles(directory.Root));
        Assert.Equal(WrittenBytes,
            await File.ReadAllBytesAsync(Path.Combine(directory.Root, "0.bin"), TestContext.Current.CancellationToken));
    }

    /// <summary>Request callbacks retain their stop-on-throw contract independently of contained presentation observers.</summary>
    /// <param name="failStarting">Whether failure occurs before the handler instead of after its normal result.</param>
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task RequestObserverFailureRetainsItsOriginalBoundary(bool failStarting)
    {
        var failure = new IOException("The request observer failed.");
        var calls = new List<int>();
        var owner = new TestOwnedResource();
        var handler = new SequentialTestOperation<int, bool>((input, _) =>
        {
            calls.Add(input);
            return Task.FromResult(true);
        });
        var request = new SequentialOperationRequest<int, bool>(Two,
            (_, _) =>
            {
                if (failStarting)
                {
                    throw failure;
                }
            },
            _ =>
            {
                if (!failStarting)
                {
                    throw failure;
                }
            });
        await using var jobs = new OwnedSequentialJob<int, bool>(handler);

        var result = await jobs.RunAsync(request, owner, TestContext.Current.CancellationToken)
            .WaitAsync(Deadline, TestContext.Current.CancellationToken);

        Assert.Equal(OperationJobOutcome.Faulted, result.Outcome);
        Assert.Same(failure, result.ExecutionFailure);
        Assert.Equal(failStarting ? 0 : 1, result.Results.Count);
        Assert.Equal(failStarting ? 0 : 1, calls.Count);
        Assert.Empty(result.PresentationFailures);
        Assert.Equal(1, owner.DisposeCount);
    }

    /// <summary>A throwing progress subscriber cannot stop execution, hide later subscribers or replace the terminal outcome.</summary>
    [Fact]
    public async Task PresentationFailuresAreRetainedWithoutStoppingOtherObservers()
    {
        var failure = new InvalidOperationException("The presentation subscriber failed.");
        var observed = new ConcurrentQueue<OperationJobProgress<bool>>();
        var completed = new List<SequentialOperationItemResult<int, bool>>();
        var handler = new SequentialTestOperation<int, bool>((_, _) => Task.FromResult(true));
        await using var jobs = new OwnedSequentialJob<int, bool>(handler);
        jobs.ProgressChanged += (_, snapshot) =>
        {
            if (snapshot.HasResult)
            {
                throw failure;
            }
        };
        jobs.ProgressChanged += (_, snapshot) => observed.Enqueue(snapshot);

        var result = await jobs.RunAsync(new SequentialOperationRequest<int, bool>(Two, completed: completed.Add),
                cancellationToken: TestContext.Current.CancellationToken)
            .WaitAsync(Deadline, TestContext.Current.CancellationToken);

        Assert.Equal(OperationJobOutcome.Completed, result.Outcome);
        Assert.Equal(2, result.Results.Count);
        Assert.Equal(result.Results, completed);
        Assert.Equal(2, observed.Count(snapshot => snapshot.HasResult));
        Assert.Equal(2, result.PresentationFailures.Count);
        Assert.All(result.PresentationFailures, error => Assert.Same(failure, error));
        Assert.Null(result.ExecutionFailure);
    }

    /// <summary>Failed input retirement exposes the exact owner for caller recovery and is not retried by controller shutdown.</summary>
    [Fact]
    public async Task CleanupFailureReturnsItsOwnerWithoutAutomaticRetry()
    {
        var failure = new IOException("The captured input could not be retired.");
        var owner = new TestOwnedResource(() => Task.FromException(failure));
        var handler = new SequentialTestOperation<int, bool>((_, _) => Task.FromResult(true));
        await using var jobs = new OwnedSequentialJob<int, bool>(handler);

        var result = await jobs.RunAsync(new SequentialOperationRequest<int, bool>(One), owner,
            TestContext.Current.CancellationToken).WaitAsync(Deadline, TestContext.Current.CancellationToken);
        await jobs.DisposeAsync();

        Assert.Equal(OperationJobOutcome.Faulted, result.Outcome);
        Assert.True(Assert.Single(result.Results).Result);
        Assert.Null(result.ExecutionFailure);
        Assert.Same(failure, result.CleanupFailure);
        Assert.Same(owner, result.FailedInputOwner);
        Assert.Equal(1, owner.DisposeCount);
        Assert.False(jobs.IsRunning);
    }

    /// <summary>Rejected admission after shutdown leaves an untransferred input resource with its original caller.</summary>
    [Fact]
    public async Task RejectedAdmissionDoesNotDisposeCallerInput()
    {
        var owner = new TestOwnedResource();
        var calls = 0;
        var handler = new SequentialTestOperation<int, bool>((_, _) =>
        {
            calls++;
            return Task.FromResult(true);
        });
        await using var jobs = new OwnedSequentialJob<int, bool>(handler);
        await jobs.DisposeAsync();
        try
        {
            await Assert.ThrowsAsync<ObjectDisposedException>(() => jobs.RunAsync(
                new SequentialOperationRequest<int, bool>(One), owner, TestContext.Current.CancellationToken));
            Assert.Equal(0, calls);
            Assert.Equal(0, owner.DisposeCount);
            Assert.Null(jobs.CurrentJobId);
        }
        finally
        {
            await owner.DisposeAsync();
        }
    }

    /// <summary>An unrelated canceled token is a converter fault, not evidence that the admitted job was canceled.</summary>
    [Fact]
    public async Task UnrelatedCancellationExceptionRemainsAnExecutionFault()
    {
        using var unrelated = new CancellationTokenSource();
        await unrelated.CancelAsync();
        var failure = new OperationCanceledException("A different operation was canceled.", unrelated.Token);
        var handler = new SequentialTestOperation<int, bool>((_, _) => Task.FromException<bool>(failure));
        await using var jobs = new OwnedSequentialJob<int, bool>(handler);

        var result = await jobs.RunAsync(new SequentialOperationRequest<int, bool>(One),
                cancellationToken: TestContext.Current.CancellationToken)
            .WaitAsync(Deadline, TestContext.Current.CancellationToken);

        Assert.Equal(OperationJobOutcome.Faulted, result.Outcome);
        Assert.False(result.CancellationRequested);
        Assert.Same(failure, result.ExecutionFailure);
        Assert.Empty(result.Results);
    }

    /// <summary>
    ///     An already canceled empty plan still retires its admitted owner and reports cancellation without executing
    ///     callbacks.
    /// </summary>
    [Fact]
    public async Task CanceledEmptyPlanRetiresInputWithoutInvokingTheOperation()
    {
        using var cancellation = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        await cancellation.CancelAsync();
        var owner = new TestOwnedResource();
        var calls = 0;
        var observations = 0;
        var handler = new SequentialTestOperation<int, bool>((_, _) =>
        {
            calls++;
            return Task.FromResult(true);
        });
        var request = new SequentialOperationRequest<int, bool>(Array.Empty<int>(),
            (_, _) => observations++, _ => observations++);
        await using var jobs = new OwnedSequentialJob<int, bool>(handler);

        var result = await jobs.RunAsync(request, owner, cancellation.Token)
            .WaitAsync(Deadline, TestContext.Current.CancellationToken);

        Assert.Equal(OperationJobOutcome.Canceled, result.Outcome);
        Assert.True(result.CancellationRequested);
        Assert.Null(result.ExecutionFailure);
        Assert.Empty(result.Results);
        Assert.Equal(0, calls);
        Assert.Equal(0, observations);
        Assert.Equal(1, owner.DisposeCount);
        Assert.False(jobs.IsRunning);
    }
}
