// SPDX-License-Identifier: 0BSD

using System.Collections.Concurrent;
using Slfx77.Multitool.Core.Operations;
using Xunit;

namespace Slfx77.Multitool.Core.Tests;

/// <summary>Checks actual bounded scheduling, stable occurrence receipts and original parallel observer boundaries.</summary>
public sealed class ParallelOperationTests
{
    private static readonly int[] FourIndices = [0, 1, 2, 3];
    private static readonly int[] ThreeIndices = [0, 1, 2];
    private static readonly int[] TwoIndices = [0, 1];
    private static readonly int[] OneInput = [1];
    private static readonly int[] CancelingInputs = [7, 8];

    /// <summary>A copied plan retains repeated identities while at most two asynchronous handlers own work.</summary>
    /// <returns>Completion after all held workers drain and their original occurrence indices are checked.</returns>
    [Fact]
    public async Task SnapshotRetainsOccurrencesAndBoundsConcurrentWork()
    {
        var first = new object();
        var second = new object();
        var inputs = new List<object> { first, second, first, second };
        var entered = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var release = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var concurrency = new ConcurrentBag<int>();
        var active = 0;
        var calls = 0;
        var handler = new SequentialTestOperation<object, object>(async (input, workerToken) =>
        {
            concurrency.Add(Interlocked.Increment(ref active));
            try
            {
                if (Interlocked.Increment(ref calls) == 2)
                {
                    entered.TrySetResult();
                }

                await release.Task.WaitAsync(TimeSpan.FromSeconds(10), workerToken);
                return input;
            }
            finally
            {
                Interlocked.Decrement(ref active);
            }
        });
        var request = new ParallelOperationRequest<object, object>(inputs, 2);
        inputs.Clear();
        var execution = new ParallelOperation<object, object>(handler)
            .ExecuteAsync(request, TestContext.Current.CancellationToken);
        try
        {
            await entered.Task.WaitAsync(TimeSpan.FromSeconds(10), TestContext.Current.CancellationToken);
            Assert.False(execution.IsCompleted);
            Assert.Equal(2, Volatile.Read(ref calls));
        }
        finally
        {
            release.TrySetResult();
            await execution.WaitAsync(TimeSpan.FromSeconds(10), TestContext.Current.CancellationToken);
        }

        var result = await execution.WaitAsync(TimeSpan.FromSeconds(10), TestContext.Current.CancellationToken);

        Assert.Null(result.ExecutionFailure);
        Assert.All(concurrency, value => Assert.InRange(value, 1, 2));
        Assert.Equal(4, result.ReturnedCount);
        Assert.Equal(4, result.ProcessedCount);
        Assert.Equal(FourIndices, result.Results.Select(item => item.Index));
        Assert.Same(first, result.Results[0].Input);
        Assert.Same(second, result.Results[1].Input);
        Assert.Same(first, result.Results[2].Input);
        Assert.All(result.Results, item => Assert.Same(item.Input, item.Result));
        Assert.Equal(0, Volatile.Read(ref active));
    }

    /// <summary>Completion failures retain a result before count advancement; progress failures retain the advanced count.</summary>
    /// <param name="failProgress">Whether the failure comes after processed accounting advances.</param>
    /// <returns>Completion after the exact original exception and retained current result are checked.</returns>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task ObserverFailureRetainsExactReturnAndProcessedBoundary(bool failProgress)
    {
        var expected = new IOException("Original parallel observer failure.");
        var calls = 0;
        var handler = new SequentialTestOperation<int, int>((input, _) =>
        {
            Interlocked.Increment(ref calls);
            return Task.FromResult(input + 10);
        });
        var request = new ParallelOperationRequest<int, int>(ThreeIndices, 1,
            completed: _ =>
            {
                if (!failProgress)
                {
                    throw expected;
                }
            },
            progress: _ =>
            {
                if (failProgress)
                {
                    throw expected;
                }
            });

        var result = await new ParallelOperation<int, int>(handler)
            .ExecuteAsync(request, TestContext.Current.CancellationToken);

        Assert.Same(expected, result.ExecutionFailure);
        Assert.Equal(1, calls);
        var returned = Assert.Single(result.Results);
        Assert.Equal((0, 0, 10), (returned.Index, returned.Input, returned.Result));
        Assert.Equal(failProgress ? 1 : 0, result.ProcessedCount);
    }

    /// <summary>A pre-canceled parallel request does not admit a handler and retains its actual awaited cancellation token.</summary>
    /// <returns>Completion after the empty receipt and exact caller token are checked.</returns>
    [Fact]
    public async Task PreCanceledRequestRetainsAwaitedCancellationWithoutAdmission()
    {
        using var cancellation = new CancellationTokenSource();
        await cancellation.CancelAsync();
        var calls = 0;
        var handler = new SequentialTestOperation<int, int>((input, _) =>
        {
            Interlocked.Increment(ref calls);
            return Task.FromResult(input);
        });

        var result = await new ParallelOperation<int, int>(handler).ExecuteAsync(
            new ParallelOperationRequest<int, int>(OneInput, 1), cancellation.Token);

        var canceled = Assert.IsAssignableFrom<OperationCanceledException>(result.ExecutionFailure);
        Assert.Equal(cancellation.Token, canceled.CancellationToken);
        Assert.Equal(0, calls);
        Assert.Empty(result.Results);
        Assert.Equal(0, result.ProcessedCount);
    }

    /// <summary>A normal return that requests cancellation remains recorded and observed without a post-return token check.</summary>
    /// <returns>Completion after the original parallel cancellation and returned current occurrence are retained.</returns>
    [Fact]
    public async Task CancellationDuringNormalReturnPreservesCompletedAccounting()
    {
        using var cancellation = new CancellationTokenSource();
        var observed = new List<int>();
        var handler = new SequentialTestOperation<int, int>(async (input, _) =>
        {
            await cancellation.CancelAsync();
            return input + 2;
        });
        var request = new ParallelOperationRequest<int, int>(CancelingInputs, 1,
            completed: item => observed.Add(item.Result));

        var result = await new ParallelOperation<int, int>(handler).ExecuteAsync(request, cancellation.Token);

        var canceled = Assert.IsAssignableFrom<OperationCanceledException>(result.ExecutionFailure);
        Assert.Equal(cancellation.Token, canceled.CancellationToken);
        Assert.Equal(9, Assert.Single(observed));
        Assert.Equal(9, Assert.Single(result.Results).Result);
        Assert.Equal(1, result.ProcessedCount);
    }

    /// <summary>An observer failure cannot release the caller before an already admitted peer handler finishes.</summary>
    /// <returns>Completion after both returned occurrences and the unchanged awaited observer exception are checked.</returns>
    [Fact]
    public async Task FailureDrainsHeldPeerBeforePublishingTerminalSnapshot()
    {
        var peerEntered = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var peerRelease = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var failed = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var expected = new IOException("Original completion failure with held peer.");
        var handler = new SequentialTestOperation<int, int>(async (input, _) =>
        {
            if (input == 0)
            {
                await peerEntered.Task.WaitAsync(TimeSpan.FromSeconds(10), TestContext.Current.CancellationToken);
            }
            else
            {
                peerEntered.TrySetResult();
                await peerRelease.Task.WaitAsync(TimeSpan.FromSeconds(10), TestContext.Current.CancellationToken);
            }

            return input;
        });
        var request = new ParallelOperationRequest<int, int>(TwoIndices, 2, completed: item =>
        {
            if (item.Index != 0)
            {
                return;
            }

            failed.TrySetResult();
            throw expected;
        });
        var execution = new ParallelOperation<int, int>(handler)
            .ExecuteAsync(request, TestContext.Current.CancellationToken);
        try
        {
            await failed.Task.WaitAsync(TimeSpan.FromSeconds(10), TestContext.Current.CancellationToken);
            Assert.False(execution.IsCompleted);
        }
        finally
        {
            peerRelease.TrySetResult();
            await execution.WaitAsync(TimeSpan.FromSeconds(10), TestContext.Current.CancellationToken);
        }

        var result = await execution.WaitAsync(TimeSpan.FromSeconds(10), TestContext.Current.CancellationToken);

        Assert.Same(expected, result.ExecutionFailure);
        Assert.Equal(2, result.ReturnedCount);
        Assert.Equal(1, result.ProcessedCount);
        Assert.Equal(TwoIndices, result.Results.Select(item => item.Index));
    }

    /// <summary>Null plans/handlers and nonpositive worker limits are rejected before any input can run.</summary>
    [Fact]
    public void InvalidAdmissionIsRejected()
    {
        Assert.Throws<ArgumentNullException>(() => new ParallelOperation<int, int>(null!));
        Assert.Throws<ArgumentNullException>(() => new ParallelOperationRequest<int, int>(null!, 1));
        Assert.Throws<ArgumentOutOfRangeException>(() => new ParallelOperationRequest<int, int>([], 0));
        Assert.Throws<ArgumentOutOfRangeException>(() => new ParallelOperationRequest<int, int>([], -1));
    }
}
