using Slfx77.Multitool.Core.Media;
using Slfx77.Multitool.Media.Audio;
using Xunit;

namespace Slfx77.Multitool.Core.Tests;

/// <summary>Verifies PCM frame seeking, captured container origins and serialized cursor ownership.</summary>
public sealed class PcmStreamAudioSeekTests
{
    /// <summary>Frame offsets retain stereo ordering and exclude container prefixes and following chunks during replay.</summary>
    [Fact]
    public async Task SeeksFromCapturedOriginThroughExclusiveEndAndReplaysExactSamples()
    {
        using var stream = new MemoryStream(Convert.FromHexString("AABBCC00800000004000C0FF7F0080DDEE"));
        stream.Position = 3;
        await using var source = new PcmStreamAudioSource(stream, 48000, 2,
            PcmSampleEncoding.Signed16LittleEndian, 12, true);
        Assert.Equal(DecodedMediaSeekKind.Indexed, source.SeekKind);
        Assert.Equal(0, source.FramePosition);

        Assert.Equal(1, await source.SeekAsync(1, TestContext.Current.CancellationToken));
        Assert.Equal(7, stream.Position);
        var middle = new float[2];
        Assert.Equal(2, await source.ReadAsync(middle, TestContext.Current.CancellationToken));
        Assert.Equal(new[] { 0.5f, -0.5f }, middle);
        Assert.Equal(2, source.FramePosition);

        Assert.Equal(3, await source.SeekAsync(3, TestContext.Current.CancellationToken));
        Assert.Equal(15, stream.Position);
        Assert.Equal(0, await source.ReadAsync(middle, TestContext.Current.CancellationToken));
        Assert.Equal(15, stream.Position);

        Assert.Equal(0, await source.SeekAsync(0, TestContext.Current.CancellationToken));
        var replay = new float[8];
        Array.Fill(replay, 9f);
        Assert.Equal(6, await source.ReadAsync(replay, TestContext.Current.CancellationToken));
        Assert.Equal(new[] { -1f, 0f, 0.5f, -0.5f, 32767 / 32768f, -1f, 9f, 9f }, replay);
        Assert.Equal(3, source.FramePosition);
        Assert.Equal(15, stream.Position);
    }

    /// <summary>Rejected frame indexes and precancellation leave the next sample and the underlying cursor unchanged.</summary>
    [Fact]
    public async Task InvalidAndCanceledSeeksLeaveCursorUsable()
    {
        using var stream = new MemoryStream(new byte[] { 0, 64, 128, 192 });
        await using var source = new PcmStreamAudioSource(stream, 8000, 1,
            PcmSampleEncoding.Unsigned8, 4);
        Assert.Equal(1, await source.SeekAsync(1, TestContext.Current.CancellationToken));
        await Assert.ThrowsAsync<ArgumentOutOfRangeException>(() =>
            source.SeekAsync(-1, TestContext.Current.CancellationToken).AsTask());
        await Assert.ThrowsAsync<ArgumentOutOfRangeException>(() =>
            source.SeekAsync(5, TestContext.Current.CancellationToken).AsTask());
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
            source.SeekAsync(3, new CancellationToken(true)).AsTask());
        Assert.Equal(1, source.FramePosition);
        Assert.Equal(1, stream.Position);
        var next = new float[1];
        Assert.Equal(1, await source.ReadAsync(next, TestContext.Current.CancellationToken));
        Assert.Equal(-0.5f, next[0]);
        Assert.Equal(2, source.FramePosition);
    }

    /// <summary>Forward-only adapters refuse seeking without consulting forbidden stream position or length properties.</summary>
    [Fact]
    public async Task ForwardOnlySourceReportsNoSeekingAndContinuesReading()
    {
        using var stream = new PcmTestStream(new byte[] { 0, 128, 192, 64 });
        await using var source = new PcmStreamAudioSource(stream, 8000, 2,
            PcmSampleEncoding.Unsigned8, 4);
        Assert.Equal(DecodedMediaSeekKind.None, source.SeekKind);
        var frame = new float[2];
        Assert.Equal(2, await source.ReadAsync(frame, TestContext.Current.CancellationToken));
        await Assert.ThrowsAsync<NotSupportedException>(() =>
            source.SeekAsync(0, TestContext.Current.CancellationToken).AsTask());
        Assert.Equal(1, source.FramePosition);
        Assert.Equal(2, stream.BytesRead);
        Assert.Equal(2, await source.ReadAsync(frame, TestContext.Current.CancellationToken));
        Assert.Equal(new[] { 0.5f, -0.5f }, frame);
        Assert.Equal(2, source.FramePosition);
    }

    /// <summary>A seek cannot change the stream cursor while an admitted read still owns its sample buffer.</summary>
    [Fact]
    public async Task QueuedSeekWaitsForCompleteRead()
    {
        using var stream = new PcmSeekTestStream(new byte[] { 0, 64, 128, 192 }) { BlockOnRead = 1 };
        await using var source = new PcmStreamAudioSource(stream, 8000, 1,
            PcmSampleEncoding.Unsigned8, 4);
        var samples = new float[1];
        var read = source.ReadAsync(samples, TestContext.Current.CancellationToken).AsTask();
        Task<long>? seek = null;
        try
        {
            await stream.ReadBlocked.Task.WaitAsync(TimeSpan.FromSeconds(5), TestContext.Current.CancellationToken);
            seek = source.SeekAsync(2, TestContext.Current.CancellationToken).AsTask();
            Assert.False(seek.IsCompleted);
            Assert.Equal(0, stream.PositionWrites);
        }
        finally
        {
            stream.AllowRead.TrySetResult();
        }

        Assert.Equal(1, await read.WaitAsync(TimeSpan.FromSeconds(5), TestContext.Current.CancellationToken));
        Assert.Equal(-1f, samples[0]);
        Assert.NotNull(seek);
        Assert.Equal(2, await seek.WaitAsync(TimeSpan.FromSeconds(5), TestContext.Current.CancellationToken));
        Assert.Equal(1, stream.PositionWrites);
        Assert.Equal(2, source.FramePosition);
        Assert.Equal(1, await source.ReadAsync(samples, TestContext.Current.CancellationToken));
        Assert.Equal(0f, samples[0]);
    }

    /// <summary>Canceling a seek waiting behind a read does not reposition or poison that read's continuation.</summary>
    [Fact]
    public async Task CanceledQueuedSeekDoesNotMoveReadCursor()
    {
        using var cancellation = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        using var stream = new PcmSeekTestStream(new byte[] { 0, 64, 128, 192 }) { BlockOnRead = 1 };
        await using var source = new PcmStreamAudioSource(stream, 8000, 1,
            PcmSampleEncoding.Unsigned8, 4);
        var samples = new float[1];
        var read = source.ReadAsync(samples, TestContext.Current.CancellationToken).AsTask();
        try
        {
            await stream.ReadBlocked.Task.WaitAsync(TimeSpan.FromSeconds(5), TestContext.Current.CancellationToken);
            var seek = source.SeekAsync(3, cancellation.Token).AsTask();
            Assert.False(seek.IsCompleted);
            cancellation.Cancel();
            await Assert.ThrowsAnyAsync<OperationCanceledException>(() => seek);
            Assert.Equal(0, stream.PositionWrites);
        }
        finally
        {
            stream.AllowRead.TrySetResult();
        }

        Assert.Equal(1, await read.WaitAsync(TimeSpan.FromSeconds(5), TestContext.Current.CancellationToken));
        Assert.Equal(1, source.FramePosition);
        Assert.Equal(1, await source.ReadAsync(samples, TestContext.Current.CancellationToken));
        Assert.Equal(-0.5f, samples[0]);
        Assert.Equal(0, stream.PositionWrites);
    }

    /// <summary>A queued seek waits for stream retirement and then rejects access without touching the disposed cursor.</summary>
    [Fact]
    public async Task SeekDuringDisposalWaitsAndThenRejectsAccess()
    {
        using var stream = new PcmSeekTestStream(new byte[] { 128 }) { BlockDisposal = true };
        await using var source = new PcmStreamAudioSource(stream, 8000, 1,
            PcmSampleEncoding.Unsigned8, 1);
        var disposal = source.DisposeAsync().AsTask();
        Task<long>? seek = null;
        try
        {
            await stream.DisposalStarted.Task.WaitAsync(TimeSpan.FromSeconds(5), TestContext.Current.CancellationToken);
            seek = source.SeekAsync(0, TestContext.Current.CancellationToken).AsTask();
            Assert.False(seek.IsCompleted);
            Assert.Equal(0, stream.PositionWrites);
        }
        finally
        {
            stream.AllowDisposal.TrySetResult();
        }

        await disposal.WaitAsync(TimeSpan.FromSeconds(5), TestContext.Current.CancellationToken);
        Assert.NotNull(seek);
        await Assert.ThrowsAsync<ObjectDisposedException>(() => seek);
        Assert.Equal(0, stream.PositionWrites);
        Assert.Equal(1, stream.DisposalCalls);
    }

    /// <summary>A successful frame seek repairs a canceled partial read without exposing its misaligned sample bytes.</summary>
    [Fact]
    public async Task SuccessfulSeekRecoversAfterPartialReadCancellation()
    {
        using var cancellation = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        using var stream = new PcmSeekTestStream(Convert.FromHexString("00800000004000C0"))
            { MaximumReadBytes = 1, BlockOnRead = 2 };
        await using var source = new PcmStreamAudioSource(stream, 8000, 2,
            PcmSampleEncoding.Signed16LittleEndian, 8);
        var samples = new float[2];
        var read = source.ReadAsync(samples, cancellation.Token).AsTask();
        try
        {
            await stream.ReadBlocked.Task.WaitAsync(TimeSpan.FromSeconds(5), TestContext.Current.CancellationToken);
            Assert.Equal(1, stream.Position);
            cancellation.Cancel();
            await Assert.ThrowsAnyAsync<OperationCanceledException>(() => read);
        }
        finally
        {
            stream.AllowRead.TrySetResult();
        }

        Assert.Equal(0, source.FramePosition);
        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            source.ReadAsync(samples, TestContext.Current.CancellationToken).AsTask());
        Assert.Equal(1, await source.SeekAsync(1, TestContext.Current.CancellationToken));
        Assert.Equal(4, stream.Position);
        Assert.Equal(2, await source.ReadAsync(samples, TestContext.Current.CancellationToken));
        Assert.Equal(new[] { 0.5f, -0.5f }, samples);
        Assert.Equal(2, source.FramePosition);
    }
}
