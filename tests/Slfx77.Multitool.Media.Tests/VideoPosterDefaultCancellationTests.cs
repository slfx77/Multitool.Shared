using Slfx77.Multitool.Media.Video;
using Xunit;

namespace Slfx77.Multitool.Media.Tests;

/// <summary>Checks cancellation around synchronous and asynchronous seeks without timing-dependent waits.</summary>
public sealed class VideoPosterDefaultCancellationTests
{
    /// <summary>Checks that a pre-canceled operation never seeks, reads or disposes the source.</summary>
    [Fact]
    public async Task PreCanceledTokenPreventsSeekAndRead()
    {
        using var cancellation = new CancellationTokenSource();
        cancellation.Cancel();
        var source = new VideoPosterDefaultTestSource();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
            VideoPoster.ReadDefaultAsync(source, 8, 8, cancellation.Token).AsTask());

        Assert.Empty(source.Calls);
        Assert.Equal(0, source.SeekCount);
        Assert.Equal(0, source.ReadCount);
        Assert.Equal(0, source.DisposeCount);
    }

    /// <summary>Checks cancellation raised by a synchronous seek before any frame is read.</summary>
    [Fact]
    public async Task CancellationDuringSynchronousSeekPreventsRead()
    {
        using var cancellation = new CancellationTokenSource();
        var source = new VideoPosterDefaultTestSource
        {
            OnSeek = (_, _) =>
            {
                cancellation.Cancel();
                return ValueTask.CompletedTask;
            }
        };

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
            VideoPoster.ReadDefaultAsync(source, 8, 8, cancellation.Token).AsTask());

        Assert.Equal(new[] { "seek" }, source.Calls);
        Assert.Equal(cancellation.Token, source.LastSeekToken);
        Assert.Equal(1, source.SeekCount);
        Assert.Equal(0, source.ReadCount);
        Assert.Equal(0, source.DisposeCount);
    }

    /// <summary>Checks cancellation while a seek is pending and observes it after the decoder cooperatively completes.</summary>
    [Fact]
    public async Task CancellationDuringPendingSeekPreventsReadAfterCompletion()
    {
        using var cancellation = new CancellationTokenSource();
        var seekGate = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        var source = new VideoPosterDefaultTestSource { OnSeek = (_, _) => new ValueTask(seekGate.Task) };

        var pending = VideoPoster.ReadDefaultAsync(source, 8, 8, cancellation.Token).AsTask();
        Assert.False(pending.IsCompleted);
        Assert.Equal(1, source.SeekCount);
        Assert.Equal(0, source.ReadCount);
        cancellation.Cancel();
        seekGate.SetResult(true);

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => pending);
        Assert.Equal(new[] { "seek" }, source.Calls);
        Assert.Equal(cancellation.Token, source.LastSeekToken);
        Assert.Equal(0, source.ReadCount);
        Assert.Equal(0, source.DisposeCount);
    }
}
