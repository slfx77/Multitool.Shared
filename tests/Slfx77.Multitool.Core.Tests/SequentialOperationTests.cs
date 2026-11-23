using System.Collections.Concurrent;
using Slfx77.Multitool.Core.Operations;
using Xunit;

namespace Slfx77.Multitool.Core.Tests;

/// <summary>Exercises actual ordered execution, observer boundaries, source-plan capture and retained prior work.</summary>
public sealed class SequentialOperationTests
{
    private static readonly int[] FirstIndex = [0];
    private static readonly int[] TwoIndices = [0, 1];
    private static readonly int[] ThreeIndices = [0, 1, 2];
    private static readonly int[] SingleInput = [7];
    private static readonly string[] StartedTrace = ["start-0", "decode-0"];

    private static readonly string[] CompletedTrace =
    [
        "start-0", "decode-0", "return-0", "complete-0",
        "start-1", "decode-1", "return-1", "complete-1"
    ];

    private static readonly string[] ResultNames = ["result-0", "result-1"];
    private static readonly bool[] MixedResults = [true, false, true];

    /// <summary>A held asynchronous adapter blocks the next item and completion observers run before the next start.</summary>
    [Fact]
    public async Task AsyncHandlersAreSerializedAndObserversRunInOrder()
    {
        var entered = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var release = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var order = new ConcurrentQueue<string>();
        var calls = new ConcurrentQueue<int>();
        var active = 0;
        var token = TestContext.Current.CancellationToken;
        var handler = new SequentialTestOperation<int, string>(async (input, actualToken) =>
        {
            Assert.Equal(token, actualToken);
            Assert.Equal(1, Interlocked.Increment(ref active));
            try
            {
                calls.Enqueue(input);
                order.Enqueue($"decode-{input}");
                if (input == 0)
                {
                    entered.TrySetResult();
                    await release.Task.WaitAsync(TimeSpan.FromSeconds(10), actualToken);
                }
                else
                {
                    await Task.Yield();
                }

                order.Enqueue($"return-{input}");
                return $"result-{input}";
            }
            finally
            {
                Interlocked.Decrement(ref active);
            }
        });
        var request = new SequentialOperationRequest<int, string>(TwoIndices,
            (index, input) =>
            {
                Assert.Equal(index, input);
                order.Enqueue($"start-{index}");
            },
            completed =>
            {
                Assert.Equal(0, Volatile.Read(ref active));
                order.Enqueue($"complete-{completed.Index}");
            });
        var execution = new SequentialOperation<int, string>(handler).ExecuteAsync(request, token);
        try
        {
            await entered.Task.WaitAsync(TimeSpan.FromSeconds(10), token);
            Assert.False(execution.IsCompleted);
            Assert.Equal(FirstIndex, calls.ToArray());
            Assert.Equal(StartedTrace, order.ToArray());
            release.TrySetResult();
            var results = await execution.WaitAsync(TimeSpan.FromSeconds(10), token);
            Assert.Equal(CompletedTrace, order.ToArray());
            Assert.Equal(ResultNames, results.Select(item => item.Result));
            Assert.Equal(0, Volatile.Read(ref active));
        }
        finally
        {
            release.TrySetResult();
            await execution.WaitAsync(TimeSpan.FromSeconds(10), token);
        }
    }

    /// <summary>Changing the caller's list before and during execution cannot replace or deduplicate captured occurrences.</summary>
    [Fact]
    public async Task RequestSnapshotsCollectionAndRetainsRepeatedInputIdentity()
    {
        var first = new object();
        var second = new object();
        var original = new List<object> { first, second, first };
        var handler = new SequentialTestOperation<object, object>((input, _) => Task.FromResult(input));
        var request = new SequentialOperationRequest<object, object>(original,
            (index, _) =>
            {
                if (index == 0)
                {
                    original.Clear();
                }
            });
        original[0] = new object();
        original.Add(new object());

        var results = await new SequentialOperation<object, object>(handler)
            .ExecuteAsync(request, TestContext.Current.CancellationToken);

        Assert.Empty(original);
        Assert.Equal(3, request.Items.Count);
        Assert.Equal(ThreeIndices, results.Select(item => item.Index));
        Assert.Same(first, results[0].Input);
        Assert.Same(second, results[1].Input);
        Assert.Same(first, results[2].Input);
        Assert.All(results, item => Assert.Same(item.Input, item.Result));
    }

    /// <summary>A returned failure stays opaque to the batch and does not remove successful outputs or skip later work.</summary>
    [Fact]
    public async Task ExpectedFailureResultContinuesAndRetainsSuccessfulOutputs()
    {
        using var directory = new OriginalExportTestDirectory();
        var observed = new List<SequentialOperationItemResult<int, bool>>();
        var handler = new SequentialTestOperation<int, bool>(async (input, token) =>
        {
            if (input == 1)
            {
                return false;
            }

            await File.WriteAllBytesAsync(Path.Combine(directory.Root, $"{input}.bin"),
                new[] { checked((byte)(input + 17)) }, token);
            return true;
        });
        var request = new SequentialOperationRequest<int, bool>(ThreeIndices, completed: observed.Add);

        var results = await new SequentialOperation<int, bool>(handler)
            .ExecuteAsync(request, TestContext.Current.CancellationToken);

        Assert.Equal(MixedResults, results.Select(item => item.Result));
        Assert.Equal(results, observed);
        Assert.Equal(ThreeIndices, observed.Select(item => item.Index));
        Assert.Equal(new byte[] { 17 }, File.ReadAllBytes(Path.Combine(directory.Root, "0.bin")));
        Assert.Equal(new byte[] { 19 }, File.ReadAllBytes(Path.Combine(directory.Root, "2.bin")));
        Assert.Equal(2, Directory.GetFiles(directory.Root).Length);
    }

    /// <summary>A converter's returned canceled result is not published; earlier observed results and written output survive.</summary>
    [Fact]
    public async Task PostReturnCancellationSuppressesCurrentCompletionAndRetainsPriorWork()
    {
        using var directory = new OriginalExportTestDirectory();
        using var cancellation = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        var calls = new List<int>();
        var observed = new List<SequentialOperationItemResult<int, bool>>();
        var path = Path.Combine(directory.Root, "completed.bin");
        var handler = new SequentialTestOperation<int, bool>((input, token) =>
        {
            Assert.Equal(cancellation.Token, token);
            calls.Add(input);
            if (input == 0)
            {
                File.WriteAllBytes(path, new byte[] { 42, 77 });
                return Task.FromResult(true);
            }

            cancellation.Cancel();
            return Task.FromResult(false);
        });
        var request = new SequentialOperationRequest<int, bool>(ThreeIndices, completed: observed.Add);
        var operation = new SequentialOperation<int, bool>(handler);

        var error = await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
            operation.ExecuteAsync(request, cancellation.Token));

        Assert.Equal(cancellation.Token, error.CancellationToken);
        Assert.Equal(TwoIndices, calls);
        var completed = Assert.Single(observed);
        Assert.Equal(0, completed.Index);
        Assert.True(completed.Result);
        Assert.Equal(new byte[] { 42, 77 }, File.ReadAllBytes(path));
        Assert.Single(Directory.GetFiles(directory.Root));
    }

    /// <summary>An already canceled empty job fails with its exact token and invokes no observer or adapter.</summary>
    [Fact]
    public async Task PreCanceledEmptyPlanPropagatesExactTokenWithoutCallbacks()
    {
        using var cancellation = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        cancellation.Cancel();
        var starts = 0;
        var completions = 0;
        var calls = 0;
        var handler = new SequentialTestOperation<int, bool>((_, _) =>
        {
            calls++;
            return Task.FromResult(true);
        });
        var request = new SequentialOperationRequest<int, bool>(Array.Empty<int>(),
            (_, _) => starts++, _ => completions++);

        var error = await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
            new SequentialOperation<int, bool>(handler).ExecuteAsync(request, cancellation.Token));

        Assert.Equal(cancellation.Token, error.CancellationToken);
        Assert.Equal(0, starts);
        Assert.Equal(0, calls);
        Assert.Equal(0, completions);
    }

    /// <summary>A synchronous start observer can cancel before the next adapter without discarding the preceding completion.</summary>
    [Fact]
    public async Task StartingObserverCancellationPreventsCurrentHandler()
    {
        using var cancellation = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        var starts = new List<int>();
        var calls = new List<int>();
        var observed = new List<SequentialOperationItemResult<int, bool>>();
        var handler = new SequentialTestOperation<int, bool>((input, _) =>
        {
            calls.Add(input);
            return Task.FromResult(true);
        });
        var request = new SequentialOperationRequest<int, bool>(ThreeIndices,
            (index, _) =>
            {
                starts.Add(index);
                if (index == 1)
                {
                    cancellation.Cancel();
                }
            }, observed.Add);

        var error = await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
            new SequentialOperation<int, bool>(handler).ExecuteAsync(request, cancellation.Token));

        Assert.Equal(cancellation.Token, error.CancellationToken);
        Assert.Equal(TwoIndices, starts);
        Assert.Equal(FirstIndex, calls);
        Assert.Equal(0, Assert.Single(observed).Index);
    }

    /// <summary>
    ///     Cancellation in the final completion observer remains cancellation while that delivered result stays
    ///     observable.
    /// </summary>
    [Fact]
    public async Task FinalCompletionObserverCancellationPreventsSuccessfulTaskResult()
    {
        using var cancellation = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        var observed = new List<SequentialOperationItemResult<int, bool>>();
        var handler = new SequentialTestOperation<int, bool>((_, _) => Task.FromResult(true));
        var request = new SequentialOperationRequest<int, bool>(SingleInput, completed: item =>
        {
            observed.Add(item);
            cancellation.Cancel();
        });

        var error = await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
            new SequentialOperation<int, bool>(handler).ExecuteAsync(request, cancellation.Token));

        Assert.Equal(cancellation.Token, error.CancellationToken);
        var completed = Assert.Single(observed);
        Assert.Equal(7, completed.Input);
        Assert.True(completed.Result);
    }

    /// <summary>
    ///     An unexpected asynchronous adapter failure stops later items and retains its exact exception and prior
    ///     observation.
    /// </summary>
    [Fact]
    public async Task UnexpectedHandlerFailurePropagatesWithoutInventedItemResult()
    {
        var failure = new InvalidOperationException("Synthetic unexpected adapter failure.");
        var calls = new List<int>();
        var observed = new List<SequentialOperationItemResult<int, bool>>();
        var handler = new SequentialTestOperation<int, bool>((input, _) =>
        {
            calls.Add(input);
            return input == 1 ? Task.FromException<bool>(failure) : Task.FromResult(true);
        });
        var request = new SequentialOperationRequest<int, bool>(ThreeIndices, completed: observed.Add);

        var error = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            new SequentialOperation<int, bool>(handler).ExecuteAsync(request, TestContext.Current.CancellationToken));

        Assert.Same(failure, error);
        Assert.Equal(TwoIndices, calls);
        Assert.Equal(0, Assert.Single(observed).Index);
    }

    /// <summary>A throwing start observer propagates immediately and cannot launch the item's adapter.</summary>
    [Fact]
    public async Task StartingObserverFailurePreventsHandlerAndPropagatesOriginalException()
    {
        var failure = new InvalidDataException("Synthetic start observer failure.");
        var calls = 0;
        var completions = 0;
        var handler = new SequentialTestOperation<int, bool>((_, _) =>
        {
            calls++;
            return Task.FromResult(true);
        });
        var request = new SequentialOperationRequest<int, bool>(TwoIndices,
            (_, _) => throw failure, _ => completions++);

        var error = await Assert.ThrowsAsync<InvalidDataException>(() =>
            new SequentialOperation<int, bool>(handler).ExecuteAsync(request, TestContext.Current.CancellationToken));

        Assert.Same(failure, error);
        Assert.Equal(0, calls);
        Assert.Equal(0, completions);
    }

    /// <summary>A throwing completion observer retains its delivered result and prevents any later start.</summary>
    [Fact]
    public async Task CompletionObserverFailureStopsBeforeNextItem()
    {
        var failure = new IOException("Synthetic completion observer failure.");
        var starts = new List<int>();
        var calls = new List<int>();
        var observed = new List<SequentialOperationItemResult<int, bool>>();
        var handler = new SequentialTestOperation<int, bool>((input, _) =>
        {
            calls.Add(input);
            return Task.FromResult(true);
        });
        var request = new SequentialOperationRequest<int, bool>(TwoIndices,
            (index, _) => starts.Add(index),
            completed =>
            {
                observed.Add(completed);
                throw failure;
            });

        var error = await Assert.ThrowsAsync<IOException>(() =>
            new SequentialOperation<int, bool>(handler).ExecuteAsync(request, TestContext.Current.CancellationToken));

        Assert.Same(failure, error);
        Assert.Equal(FirstIndex, starts);
        Assert.Equal(FirstIndex, calls);
        Assert.True(Assert.Single(observed).Result);
    }
}
