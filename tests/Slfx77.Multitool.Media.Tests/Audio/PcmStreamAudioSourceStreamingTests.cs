using Slfx77.Multitool.Core.Media;
using Slfx77.Multitool.Media.Audio;
using Xunit;

namespace Slfx77.Multitool.Media.Tests;

/// <summary>Verifies bounded forward-only PCM frames when the encoded stream has no declared length.</summary>
public sealed class PcmStreamAudioSourceStreamingTests
{
    private static readonly float[] UnchangedFrame = [9f, 9f];

    /// <summary>Byte fragments preserve PCM16 signed extremes, stereo order and the count established only at EOF.</summary>
    /// <param name="maximumRead">The maximum bytes supplied by one underlying read.</param>
    [Theory]
    [InlineData(1)]
    [InlineData(3)]
    [InlineData(5)]
    [InlineData(7)]
    [InlineData(12)]
    public async Task FragmentedPcm16PreservesFramesAndDiscoversCountAtEof(int maximumRead)
    {
        using var stream = new PcmWaveTestStream(Convert.FromHexString("00800000004000C0FF7F0080"))
            { SupportsSeek = false, MaximumReadBytes = maximumRead };
        await using var source = PcmStreamAudioSource.CreateStreaming(stream, 48000, 2,
            PcmSampleEncoding.Signed16LittleEndian);
        Assert.Equal(48000, source.SampleRate);
        Assert.Equal(2, source.Channels);
        Assert.Equal(DecodedMediaSeekKind.None, source.SeekKind);
        Assert.Equal(0, source.FramePosition);
        Assert.Null(source.FrameCount);
        var actual = new List<float>();
        var samples = new float[8];
        while (actual.Count < 6)
        {
            Array.Fill(samples, 9f);
            var count = await source.ReadAsync(samples, TestContext.Current.CancellationToken);
            Assert.InRange(count, 2, 6 - actual.Count);
            Assert.Equal(0, count % 2);
            actual.AddRange(samples.AsSpan(0, count).ToArray());
            Assert.All(samples[count..], sample => Assert.Equal(9f, sample));
            Assert.Equal(actual.Count / 2, source.FramePosition);
            Assert.Null(source.FrameCount);
        }

        Assert.Equal<float>([-1f, 0f, 0.5f, -0.5f, 32767 / 32768f, -1f], actual);
        Assert.Equal(0, await source.ReadAsync(samples, TestContext.Current.CancellationToken));
        Assert.Equal(3, source.FrameCount);
        Assert.Equal(3, source.FramePosition);
        var readsAtEof = stream.ReadCalls;
        Assert.Equal(0, await source.ReadAsync(samples, TestContext.Current.CancellationToken));
        Assert.Equal(readsAtEof, stream.ReadCalls);
    }

    /// <summary>A complete frame returns after one short read and its pending byte joins the next caller's frame.</summary>
    [Fact]
    public async Task CompleteFrameReturnsWithoutReadingAheadToFillCaller()
    {
        using var stream = new PcmWaveTestStream(Convert.FromHexString("00800000004000C0FF7F0080"))
            { SupportsSeek = false, MaximumReadBytes = 5 };
        await using var source = PcmStreamAudioSource.CreateStreaming(stream, 48000, 2,
            PcmSampleEncoding.Signed16LittleEndian);
        var large = new float[100];
        Array.Fill(large, 9f);
        Assert.Equal(2, await source.ReadAsync(large, TestContext.Current.CancellationToken));
        Assert.Equal(new[] { -1f, 0f }, large[..2]);
        Assert.All(large[2..], sample => Assert.Equal(9f, sample));
        Assert.Equal(1, stream.ReadCalls);
        Assert.Equal(5, stream.BytesRead);
        Assert.Equal(1, source.FramePosition);
        Assert.Null(source.FrameCount);

        var frame = new float[2];
        Assert.Equal(2, await source.ReadAsync(frame, TestContext.Current.CancellationToken));
        Assert.Equal(new[] { 0.5f, -0.5f }, frame);
        Assert.Equal(2, stream.ReadCalls);
        Assert.Equal(8, stream.BytesRead);
        Assert.Equal(2, source.FramePosition);
        Assert.Equal(2, await source.ReadAsync(frame, TestContext.Current.CancellationToken));
        Assert.Equal(new[] { 32767 / 32768f, -1f }, frame);
        Assert.Equal(12, stream.BytesRead);
        Assert.Null(source.FrameCount);
        Assert.Equal(0, await source.ReadAsync(frame, TestContext.Current.CancellationToken));
        Assert.Equal(3, source.FrameCount);
    }

    /// <summary>An empty stream remains unknown until its first read proves EOF, then avoids repeated input probes.</summary>
    [Fact]
    public async Task EmptyStreamDiscoversZeroFramesWithoutInventingSamples()
    {
        using var stream = new PcmWaveTestStream([]) { SupportsSeek = false };
        await using var source = PcmStreamAudioSource.CreateStreaming(stream, 8000, 2,
            PcmSampleEncoding.Signed16LittleEndian);
        Assert.Null(source.FrameCount);
        Assert.Equal(0, stream.ReadCalls);
        var samples = new[] { 9f, 9f };
        Assert.Equal(0, await source.ReadAsync(samples, TestContext.Current.CancellationToken));
        Assert.Equal(UnchangedFrame, samples);
        Assert.Equal(0, source.FrameCount);
        Assert.Equal(0, source.FramePosition);
        Assert.Equal(1, stream.ReadCalls);
        Assert.Equal(0, await source.ReadAsync(samples, TestContext.Current.CancellationToken));
        Assert.Equal(1, stream.ReadCalls);
    }

    /// <summary>A large output buffer cannot enlarge encoded reads or require forbidden stream length and position.</summary>
    [Fact]
    public async Task LargeCallerKeepsUnknownInputReadsWithin64KiB()
    {
        const int byteLimit = 64 * 1024;
        var readCalls = 0;
        using var stream = new SourceReadForwardTestStream(new byte[byteLimit + 256],
            afterRead: () => readCalls++);
        await using var source = PcmStreamAudioSource.CreateStreaming(stream, 48000, 32,
            PcmSampleEncoding.Float64LittleEndian);
        var samples = new float[32 * 10_000];
        Array.Fill(samples, 9f);
        Assert.Equal(byteLimit / 8, await source.ReadAsync(samples, TestContext.Current.CancellationToken));
        Assert.All(samples[..(byteLimit / 8)], sample => Assert.Equal(0f, sample));
        Assert.Equal(9f, samples[byteLimit / 8]);
        Assert.Equal(1, readCalls);
        Assert.Equal(byteLimit, stream.BytesRead);
        Assert.InRange(stream.MaximumRequest, 1, byteLimit);
        Assert.Equal(256, source.FramePosition);
        Assert.Null(source.FrameCount);
        Assert.Equal(32, await source.ReadAsync(samples, TestContext.Current.CancellationToken));
        Assert.Null(source.FrameCount);
        Assert.Equal(0, await source.ReadAsync(samples, TestContext.Current.CancellationToken));
        Assert.Equal(257, source.FrameCount);
        Assert.Equal(257, source.FramePosition);
        Assert.InRange(stream.MaximumRequest, 1, byteLimit);
    }

    /// <summary>A trailing partial stereo frame is terminal and never turns the successfully returned prefix into a count.</summary>
    /// <param name="trailingBytes">The incomplete final frame bytes following one valid stereo frame.</param>
    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    public async Task PartialFrameEofRetainsUnknownCountAndPoisonsSource(int trailingBytes)
    {
        var bytes = Convert.FromHexString("00800000004000C0");
        using var stream = new PcmWaveTestStream(bytes[..(4 + trailingBytes)])
            { SupportsSeek = false, MaximumReadBytes = 4 };
        await using var source = PcmStreamAudioSource.CreateStreaming(stream, 8000, 2,
            PcmSampleEncoding.Signed16LittleEndian);
        var samples = new float[2];
        Assert.Equal(2, await source.ReadAsync(samples, TestContext.Current.CancellationToken));
        Assert.Equal(new[] { -1f, 0f }, samples);
        Array.Fill(samples, 9f);
        var failure = await Assert.ThrowsAsync<EndOfStreamException>(async () =>
            await source.ReadAsync(samples, TestContext.Current.CancellationToken));
        Assert.Equal(UnchangedFrame, samples);
        Assert.Equal(1, source.FramePosition);
        Assert.Null(source.FrameCount);
        Assert.Equal(4 + trailingBytes, stream.BytesRead);
        var callsAfterFailure = stream.ReadCalls;
        var retry = await Assert.ThrowsAsync<InvalidOperationException>(async () =>
            await source.ReadAsync(samples, TestContext.Current.CancellationToken));
        Assert.Same(failure, retry.InnerException);
        Assert.Equal(callsAfterFailure, stream.ReadCalls);
        Assert.Equal(1, source.FramePosition);
        Assert.Null(source.FrameCount);
    }

    /// <summary>Cancellation after consuming part of a frame cannot publish samples or permit misaligned continuation.</summary>
    [Fact]
    public async Task PartialFrameCancellationIsTerminalWithoutAdvancingPosition()
    {
        using var cancellation = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        using var stream = new PcmWaveTestStream(Convert.FromHexString("00800000"))
        {
            SupportsSeek = false,
            MaximumReadBytes = 1,
            Cancellation = cancellation,
            CancelOnRead = 2
        };
        await using var source = PcmStreamAudioSource.CreateStreaming(stream, 8000, 2,
            PcmSampleEncoding.Signed16LittleEndian);
        var samples = new[] { 9f, 9f };
        var failure = await Assert.ThrowsAnyAsync<OperationCanceledException>(async () =>
            await source.ReadAsync(samples, cancellation.Token));
        Assert.Equal(UnchangedFrame, samples);
        Assert.Equal(2, stream.BytesRead);
        Assert.Equal(0, source.FramePosition);
        Assert.Null(source.FrameCount);
        var retry = await Assert.ThrowsAsync<InvalidOperationException>(async () =>
            await source.ReadAsync(samples, TestContext.Current.CancellationToken));
        Assert.Same(failure, retry.InnerException);
        Assert.Equal(2, stream.ReadCalls);
    }

    /// <summary>Disposal waits for the held input read to observe cancellation before releasing its stream.</summary>
    [Fact]
    public async Task DisposalWaitsForHeldReadCancellation()
    {
        using var cancellation = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        var events = new List<string>();
        using var stream = new PcmDecodedDrainTestStream(Convert.FromHexString("00800000"), events)
            { BlockRead = true };
        await using var source = PcmStreamAudioSource.CreateStreaming(stream, 8000, 2,
            PcmSampleEncoding.Signed16LittleEndian);
        var pendingRead = source.ReadAsync(new float[2], cancellation.Token);
        var read = pendingRead.AsTask();
        try
        {
            await stream.ReadBlocked.Task.WaitAsync(TimeSpan.FromSeconds(5), TestContext.Current.CancellationToken);
            var pendingDisposal = source.DisposeAsync();
            var disposal = pendingDisposal.AsTask();
            Assert.False(disposal.IsCompleted);
            Assert.Equal(0, stream.DisposeAttempts);
            Assert.Equal(0, source.FramePosition);
            Assert.Null(source.FrameCount);
            await cancellation.CancelAsync();
            await Assert.ThrowsAnyAsync<OperationCanceledException>(() => read);
            await disposal.WaitAsync(TimeSpan.FromSeconds(5), TestContext.Current.CancellationToken);
            Assert.Equal(1, stream.DisposeAttempts);
            Assert.Equal(["source"], events);
            await source.DisposeAsync();
            Assert.Equal(1, stream.DisposeAttempts);
            await Assert.ThrowsAsync<ObjectDisposedException>(() =>
                source.ReadAsync(new float[2], TestContext.Current.CancellationToken).AsTask());
        }
        finally
        {
            await cancellation.CancelAsync();
            stream.AllowRead.TrySetResult();
        }
    }

    /// <summary>A successful held read publishes its complete frame before the queued owner retirement can finish.</summary>
    [Fact]
    public async Task DisposalDrainsSuccessfulHeldRead()
    {
        using var stream = new PcmDecodedDrainTestStream(Convert.FromHexString("004000C0"), [])
            { BlockRead = true };
        await using var source = PcmStreamAudioSource.CreateStreaming(stream, 8000, 2,
            PcmSampleEncoding.Signed16LittleEndian);
        var samples = new float[2];
        var pendingRead = source.ReadAsync(samples, TestContext.Current.CancellationToken);
        var read = pendingRead.AsTask();
        Task? disposal = null;
        try
        {
            await stream.ReadBlocked.Task.WaitAsync(TimeSpan.FromSeconds(5), TestContext.Current.CancellationToken);
            disposal = source.DisposeAsync().AsTask();
            Assert.False(disposal.IsCompleted);
            Assert.Equal(0, stream.DisposeAttempts);
        }
        finally
        {
            stream.AllowRead.TrySetResult();
        }

        Assert.Equal(2, await read.WaitAsync(TimeSpan.FromSeconds(5), TestContext.Current.CancellationToken));
        Assert.Equal(new[] { 0.5f, -0.5f }, samples);
        Assert.NotNull(disposal);
        await disposal.WaitAsync(TimeSpan.FromSeconds(5), TestContext.Current.CancellationToken);
        Assert.Equal(1, source.FramePosition);
        Assert.Null(source.FrameCount);
        Assert.Equal(1, stream.DisposeAttempts);
    }

    /// <summary>Canceling a read waiting for admission leaves the active read and subsequent frames usable.</summary>
    [Fact]
    public async Task CanceledQueuedReadDoesNotPoisonActiveInput()
    {
        using var cancellation = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        using var stream = new PcmDecodedDrainTestStream(Convert.FromHexString("00800000004000C0"), [])
            { BlockRead = true };
        await using var source = PcmStreamAudioSource.CreateStreaming(stream, 8000, 2,
            PcmSampleEncoding.Signed16LittleEndian);
        var samples = new float[2];
        var pendingRead = source.ReadAsync(samples, TestContext.Current.CancellationToken);
        var read = pendingRead.AsTask();
        try
        {
            await stream.ReadBlocked.Task.WaitAsync(TimeSpan.FromSeconds(5), TestContext.Current.CancellationToken);
            var queued = source.ReadAsync(new float[2], cancellation.Token).AsTask();
            Assert.False(queued.IsCompleted);
            await cancellation.CancelAsync();
            await Assert.ThrowsAnyAsync<OperationCanceledException>(() => queued);
            Assert.Equal(0, stream.Position);
            Assert.Equal(0, source.FramePosition);
        }
        finally
        {
            stream.AllowRead.TrySetResult();
        }

        Assert.Equal(2, await read.WaitAsync(TimeSpan.FromSeconds(5), TestContext.Current.CancellationToken));
        Assert.Equal(new[] { -1f, 0f }, samples);
        Assert.Equal(2, await source.ReadAsync(samples, TestContext.Current.CancellationToken));
        Assert.Equal(new[] { 0.5f, -0.5f }, samples);
        Assert.Equal(2, source.FramePosition);
        Assert.Null(source.FrameCount);
    }

    /// <summary>Invalid destinations and cancellation before admission do not read bytes or poison the source.</summary>
    [Fact]
    public async Task RejectedReadAdmissionLeavesSourceUsable()
    {
        using var stream = new PcmWaveTestStream(Convert.FromHexString("004000C0"));
        await using var source = PcmStreamAudioSource.CreateStreaming(stream, 8000, 2,
            PcmSampleEncoding.Signed16LittleEndian);
        await Assert.ThrowsAsync<ArgumentException>(async () =>
            await source.ReadAsync(Memory<float>.Empty, TestContext.Current.CancellationToken));
        await Assert.ThrowsAsync<ArgumentException>(async () =>
            await source.ReadAsync(new float[3], TestContext.Current.CancellationToken));
        await Assert.ThrowsAnyAsync<OperationCanceledException>(async () =>
            await source.ReadAsync(new float[2], new CancellationToken(true)));
        Assert.Equal(0, stream.ReadCalls);
        Assert.Equal(0, stream.DisposeCalls);
        Assert.Equal(0, source.FramePosition);
        Assert.Null(source.FrameCount);
        var samples = new float[2];
        Assert.Equal(2, await source.ReadAsync(samples, TestContext.Current.CancellationToken));
        Assert.Equal(new[] { 0.5f, -0.5f }, samples);
    }

    /// <summary>Invalid streaming metadata never transfers the caller's stream ownership.</summary>
    [Fact]
    public void InvalidMetadataLeavesInputOwnedByCaller()
    {
        using var stream = new PcmWaveTestStream([]);
        Assert.Throws<ArgumentNullException>(() => PcmStreamAudioSource.CreateStreaming(null!, 8000, 1,
            PcmSampleEncoding.Unsigned8));
        Assert.Throws<ArgumentOutOfRangeException>(() => PcmStreamAudioSource.CreateStreaming(stream, 0, 1,
            PcmSampleEncoding.Unsigned8));
        Assert.Throws<ArgumentOutOfRangeException>(() => PcmStreamAudioSource.CreateStreaming(stream, 8000, 0,
            PcmSampleEncoding.Unsigned8));
        Assert.Throws<ArgumentOutOfRangeException>(() => PcmStreamAudioSource.CreateStreaming(stream, 8000, 33,
            PcmSampleEncoding.Unsigned8));
        Assert.Throws<ArgumentOutOfRangeException>(() => PcmStreamAudioSource.CreateStreaming(stream, 8000, 1,
            (PcmSampleEncoding)123));
        Assert.Equal(0, stream.ReadCalls);
        Assert.Equal(0, stream.DisposeCalls);
        using var unreadable = new PcmWaveTestStream([]) { SupportsRead = false };
        Assert.Throws<ArgumentException>(() => PcmStreamAudioSource.CreateStreaming(unreadable, 8000, 1,
            PcmSampleEncoding.Unsigned8));
        Assert.Equal(0, unreadable.ReadCalls);
        Assert.Equal(0, unreadable.DisposeCalls);
    }

    /// <summary>The streaming factory honors explicit borrowing and retires an owned input only once.</summary>
    /// <param name="leaveOpen">Whether disposal ownership remains with the caller.</param>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task LeaveOpenControlsStreamOwnership(bool leaveOpen)
    {
        using var stream = new PcmWaveTestStream(Convert.FromHexString("004000C0"));
        await using var source = PcmStreamAudioSource.CreateStreaming(stream, 8000, 2,
            PcmSampleEncoding.Signed16LittleEndian, leaveOpen);
        await source.DisposeAsync();
        await source.DisposeAsync();
        Assert.Equal(leaveOpen ? 0 : 1, stream.DisposeCalls);
        Assert.Equal(leaveOpen, stream.CanRead);
        Assert.Equal(0, stream.ReadCalls);
        await Assert.ThrowsAsync<ObjectDisposedException>(() =>
            source.ReadAsync(new float[2], TestContext.Current.CancellationToken).AsTask());
    }

    /// <summary>A seekable input remains forward-only in streaming mode before and after its count becomes known.</summary>
    [Fact]
    public async Task StreamingSourceNeverEnablesSeeking()
    {
        using var stream = new MemoryStream(Convert.FromHexString("AA00800000004000C0"));
        stream.Position = 1;
        await using var source = PcmStreamAudioSource.CreateStreaming(stream, 8000, 2,
            PcmSampleEncoding.Signed16LittleEndian);
        Assert.Equal(DecodedMediaSeekKind.None, source.SeekKind);
        Assert.Null(source.FrameCount);
        await Assert.ThrowsAsync<NotSupportedException>(async () =>
            await source.SeekAsync(0, TestContext.Current.CancellationToken));
        Assert.Equal(1, stream.Position);
        var samples = new float[2];
        Assert.Equal(2, await source.ReadAsync(samples, TestContext.Current.CancellationToken));
        Assert.Equal(new[] { -1f, 0f }, samples);
        await Assert.ThrowsAsync<NotSupportedException>(async () =>
            await source.SeekAsync(0, TestContext.Current.CancellationToken));
        Assert.Equal(5, stream.Position);
        Assert.Equal(1, source.FramePosition);
        Assert.Equal(2, await source.ReadAsync(samples, TestContext.Current.CancellationToken));
        Assert.Equal(new[] { 0.5f, -0.5f }, samples);
        Assert.Equal(0, await source.ReadAsync(samples, TestContext.Current.CancellationToken));
        Assert.Equal(2, source.FrameCount);
        Assert.Equal(DecodedMediaSeekKind.None, source.SeekKind);
        await Assert.ThrowsAsync<NotSupportedException>(async () =>
            await source.SeekAsync(0, TestContext.Current.CancellationToken));
        Assert.Equal(9, stream.Position);
        Assert.Equal(2, source.FramePosition);
    }

    /// <summary>A read that consumes bytes and then fails retains only the frames already returned to its caller.</summary>
    [Fact]
    public async Task FailedReadRetainsPriorPositionAndOriginalFailure()
    {
        var failure = new IOException("Expected PCM streaming input failure.");
        var readCalls = 0;
        using var stream = new SourceReadForwardTestStream(Convert.FromHexString("00800000004000C0"),
            afterRead: () =>
            {
                if (++readCalls == 2)
                {
                    throw failure;
                }
            });
        await using var source = PcmStreamAudioSource.CreateStreaming(stream, 8000, 2,
            PcmSampleEncoding.Signed16LittleEndian);
        var samples = new float[2];
        Assert.Equal(2, await source.ReadAsync(samples, TestContext.Current.CancellationToken));
        Array.Fill(samples, 9f);
        Assert.Same(failure, await Assert.ThrowsAsync<IOException>(async () =>
            await source.ReadAsync(samples, TestContext.Current.CancellationToken)));
        Assert.Equal(UnchangedFrame, samples);
        Assert.Equal(8, stream.BytesRead);
        Assert.Equal(1, source.FramePosition);
        Assert.Null(source.FrameCount);
        var retry = await Assert.ThrowsAsync<InvalidOperationException>(async () =>
            await source.ReadAsync(samples, TestContext.Current.CancellationToken));
        Assert.Same(failure, retry.InnerException);
        Assert.Equal(2, readCalls);
    }

    /// <summary>Repeated streaming-source retirement preserves the original stream disposal failure.</summary>
    [Fact]
    public async Task FailedDisposalRemainsVisibleToLaterCallers()
    {
        var failure = new IOException("Expected PCM streaming disposal failure.");
        using var stream = new PcmDecodedDrainTestStream([], []) { DisposalFailure = failure };
        var source = PcmStreamAudioSource.CreateStreaming(stream, 8000, 1, PcmSampleEncoding.Unsigned8);
        Assert.Same(failure, await Assert.ThrowsAsync<IOException>(async () => await source.DisposeAsync()));
        Assert.Same(failure, await Assert.ThrowsAsync<IOException>(async () => await source.DisposeAsync()));
        Assert.Equal(1, stream.DisposeAttempts);
        Assert.True(stream.CanRead);
        Assert.Null(source.FrameCount);
    }
}
