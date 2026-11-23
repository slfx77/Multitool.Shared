using Slfx77.Multitool.Core.Operations;
using Xunit;

namespace Slfx77.Multitool.Core.Tests;

/// <summary>
///     Checks additive returned-item receipts using the actual runner and actual staged output while retaining legacy
///     callbacks.
/// </summary>
public sealed class SequentialOperationReturnedResultTests
{
    private static readonly int[] FirstTwoInputs = [0, 1];

    /// <summary>
    ///     A real second publication remains a typed receipt when post-return cancellation suppresses only its ordinary
    ///     completion.
    /// </summary>
    [Fact]
    public async Task PostReturnCancellationCarriesExactReturnedOccurrenceWithoutCompletingIt()
    {
        using var directory = new OriginalExportTestDirectory();
        using var cancellation = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        var calls = new List<int>();
        var observed = new List<SequentialOperationItemResult<int, StagedStreamExportResult>>();
        StagedStreamExportResult? second = null;
        var handler = new SequentialTestOperation<int, StagedStreamExportResult>(async (input, token) =>
        {
            Assert.Equal(cancellation.Token, token);
            calls.Add(input);
            var result = await StagedStreamExport.WriteGeneratedAsync(Path.Combine(directory.Root, input + ".bin"),
                async (stream, writeToken) => await stream.WriteAsync(new byte[] { (byte)input, 77 }, writeToken),
                cancellationToken: token);
            if (input == 1)
            {
                second = result;
                await cancellation.CancelAsync();
            }

            return result;
        });
        var request = new SequentialOperationRequest<int, StagedStreamExportResult>([0, 1, 2], completed: observed.Add);

        var error = await Assert.ThrowsAsync<OperationCanceledException>(() =>
            new SequentialOperation<int, StagedStreamExportResult>(handler).ExecuteAsync(request, cancellation.Token));

        Assert.Equal(cancellation.Token, error.CancellationToken);
        Assert.Equal(FirstTwoInputs, calls);
        Assert.Equal(0, Assert.Single(observed).Index);
        var returned = Assert.IsType<SequentialOperationItemResult<int, StagedStreamExportResult>>(
            error.Data[SequentialOperation<int, StagedStreamExportResult>.ReturnedResultDataKey]);
        Assert.Equal(1, returned.Index);
        Assert.Equal(1, returned.Input);
        Assert.Same(second, returned.Result);
        Assert.Equal(2L, returned.Result.BytesWritten);
        Assert.Equal(new byte[] { 1, 77 }, await File.ReadAllBytesAsync(Path.Combine(directory.Root, "1.bin"),
            TestContext.Current.CancellationToken));
        Assert.False(File.Exists(Path.Combine(directory.Root, "2.bin")));
        Assert.Contains(nameof(SequentialOperation<int, StagedStreamExportResult>.ExecuteAsync), error.StackTrace!);
    }

    /// <summary>An adapter-thrown foreign cancellation keeps its exact exception and token without inventing a returned value.</summary>
    [Fact]
    public async Task HandlerCancellationIdentityHasNoInventedReturnedResult()
    {
        using var foreign = new CancellationTokenSource();
        await foreign.CancelAsync();
        var expected = new OperationCanceledException("Original adapter cancellation.", foreign.Token);
        var handler = new SequentialTestOperation<int, bool>((_, _) => Task.FromException<bool>(expected));
        var request =
            new SequentialOperationRequest<int, bool>([0], completed: _ => Assert.Fail("No result returned."));

        var actual = await Assert.ThrowsAsync<OperationCanceledException>(() =>
            new SequentialOperation<int, bool>(handler).ExecuteAsync(request, TestContext.Current.CancellationToken));

        Assert.Same(expected, actual);
        Assert.Equal(foreign.Token, actual.CancellationToken);
        Assert.False(actual.Data.Contains(SequentialOperation<int, bool>.ReturnedResultDataKey));
    }

    /// <summary>
    ///     Cancellation in an already delivered completion observer keeps its legacy observed result without classifying
    ///     it as suppressed.
    /// </summary>
    [Fact]
    public async Task CompletionObserverCancellationDoesNotDuplicateDeliveredResult()
    {
        using var cancellation = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        var observed = new List<SequentialOperationItemResult<int, bool>>();
        var handler = new SequentialTestOperation<int, bool>((_, _) => Task.FromResult(true));
        var request = new SequentialOperationRequest<int, bool>([0, 1], completed: item =>
        {
            observed.Add(item);
#pragma warning disable S6966 // The completion observer is synchronous; cancellation must occur before it returns.
            cancellation.Cancel();
#pragma warning restore S6966
        });

        var error = await Assert.ThrowsAsync<OperationCanceledException>(() =>
            new SequentialOperation<int, bool>(handler).ExecuteAsync(request, cancellation.Token));

        Assert.Equal(cancellation.Token, error.CancellationToken);
        Assert.Equal(0, Assert.Single(observed).Index);
        Assert.False(error.Data.Contains(SequentialOperation<int, bool>.ReturnedResultDataKey));
    }
}
