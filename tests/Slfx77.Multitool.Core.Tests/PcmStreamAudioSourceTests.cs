using Slfx77.Multitool.Core.Media;
using Slfx77.Multitool.Media.Audio;
using Xunit;

namespace Slfx77.Multitool.Core.Tests;

/// <summary>Verifies independent sample oracles, bounded forward-only reads and source ownership.</summary>
public sealed class PcmStreamAudioSourceTests
{
    /// <summary>Known byte patterns preserve signed extremes, channel order and half-scale values in every encoding.</summary>
    [Theory]
    [InlineData(PcmSampleEncoding.Unsigned8, "0080C040")]
    [InlineData(PcmSampleEncoding.Signed16LittleEndian, "00800000004000C0")]
    [InlineData(PcmSampleEncoding.Signed24LittleEndian, "0000800000000000400000C0")]
    [InlineData(PcmSampleEncoding.Signed32LittleEndian, "000000800000000000000040000000C0")]
    [InlineData(PcmSampleEncoding.Float32LittleEndian, "000080BF000000000000003F000000BF")]
    [InlineData(PcmSampleEncoding.Float64LittleEndian,
        "000000000000F0BF0000000000000000000000000000E03F000000000000E0BF")]
    public async Task DecodesIndependentBytePatterns(PcmSampleEncoding encoding, string hex)
    {
        var bytes = Convert.FromHexString(hex);
        using var stream = new PcmTestStream(bytes) { MaximumReadBytes = 1 };
        await using var source = new PcmStreamAudioSource(stream, 48000, 2, encoding, bytes.Length);
        var samples = new float[4];
        Assert.Equal(48000, source.SampleRate);
        Assert.Equal(2, source.Channels);
        Assert.Equal(2, source.FrameCount);
        Assert.Equal(4, await source.ReadAsync(samples, TestContext.Current.CancellationToken));
        Assert.Equal(new[] { -1f, 0f, 0.5f, -0.5f }, samples);
        Assert.Equal(0, await source.ReadAsync(samples, TestContext.Current.CancellationToken));
        Assert.Equal(bytes.Length, stream.ReadCalls);
    }

    /// <summary>The declared PCM range ends before following container chunks, even with a larger output buffer.</summary>
    [Fact]
    public async Task DoesNotReadFollowingContainerBytes()
    {
        using var stream = new PcmTestStream(new byte[] { 0, 128, 128, 255, 0x4c, 0x49, 0x53, 0x54 });
        await using var source = new PcmStreamAudioSource(stream, 8000, 1, PcmSampleEncoding.Unsigned8, 4);
        var samples = new float[100];
        Assert.Equal(4, await source.ReadAsync(samples, TestContext.Current.CancellationToken));
        Assert.Equal(0, await source.ReadAsync(samples, TestContext.Current.CancellationToken));
        Assert.Equal(4, stream.BytesRead);
        Assert.Equal(1, stream.ReadCalls);
        Assert.Equal(127 / 128f, samples[3]);
    }

    /// <summary>Invalid destination frame sizes fail without consuming bytes or poisoning subsequent valid reads.</summary>
    [Fact]
    public async Task InvalidOutputBuffersDoNotConsumeInput()
    {
        using var stream = new PcmTestStream(new byte[] { 0, 128 });
        await using var source = new PcmStreamAudioSource(stream, 8000, 2, PcmSampleEncoding.Unsigned8, 2);
        await Assert.ThrowsAsync<ArgumentException>(() =>
            source.ReadAsync(Memory<float>.Empty, TestContext.Current.CancellationToken).AsTask());
        await Assert.ThrowsAsync<ArgumentException>(() =>
            source.ReadAsync(new float[3], TestContext.Current.CancellationToken).AsTask());
        Assert.Equal(0, stream.ReadCalls);
        Assert.Equal(2, await source.ReadAsync(new float[2], TestContext.Current.CancellationToken));
    }

    /// <summary>A source larger than Int32 uses one bounded encoded buffer and never seeks or asks for its length.</summary>
    [Fact]
    public async Task LongSourceAndLargeOutputKeepEncodedReadsBounded()
    {
        const long byteLength = 256L * int.MaxValue;
        using var stream = new PcmTestStream(new byte[] { 0 }, byteLength);
        await using var source = new PcmStreamAudioSource(stream, 48000, 32,
            PcmSampleEncoding.Float64LittleEndian, byteLength);
        var samples = new float[32 * 10_000];
        var count = await source.ReadAsync(samples, TestContext.Current.CancellationToken);
        Assert.Equal(PcmStreamAudioSource.MaximumBufferBytes / 8, count);
        Assert.Equal(int.MaxValue, source.FrameCount);
        Assert.InRange(stream.MaximumRequestedBytes, 1, PcmStreamAudioSource.MaximumBufferBytes);
        Assert.Equal(PcmStreamAudioSource.MaximumBufferBytes, stream.BytesRead);
    }

    /// <summary>An incomplete declared frame fails before ownership transfer or allocation of input-sized storage.</summary>
    [Fact]
    public void InvalidMetadataDoesNotTakeStreamOwnership()
    {
        using var stream = new PcmTestStream(new byte[] { 0 });
        Assert.Throws<ArgumentException>(() => new PcmStreamAudioSource(stream, 48000, 2,
            PcmSampleEncoding.Signed16LittleEndian, 3));
        Assert.Throws<ArgumentOutOfRangeException>(() => new PcmStreamAudioSource(stream, 48000, 33,
            PcmSampleEncoding.Unsigned8, 0));
        Assert.Throws<ArgumentOutOfRangeException>(() => new PcmStreamAudioSource(stream, 48000, 1,
            (PcmSampleEncoding)123, 0));
        Assert.Equal(0, stream.ReadCalls);
        Assert.Equal(0, stream.DisposeCalls);
    }

    /// <summary>Premature EOF fails explicitly and prevents misaligned continuation from the partially consumed source.</summary>
    [Fact]
    public async Task TruncatedDataCannotBeResumedAsValidFrames()
    {
        using var stream = new PcmTestStream(new byte[] { 1, 2, 3 });
        await using var source = new PcmStreamAudioSource(stream, 8000, 2,
            PcmSampleEncoding.Signed16LittleEndian, 4);
        var samples = new float[2];
        await Assert.ThrowsAsync<EndOfStreamException>(() =>
            source.ReadAsync(samples, TestContext.Current.CancellationToken).AsTask());
        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            source.ReadAsync(samples, TestContext.Current.CancellationToken).AsTask());
        Assert.Equal(3, stream.BytesRead);
    }

    /// <summary>Cancellation after one byte cannot expose a partial frame; pending disposal waits for the read to finish.</summary>
    [Fact]
    public async Task PartialReadCancellationDrainsBeforeDisposal()
    {
        using var cancellation = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        using var stream = new PcmTestStream(new byte[] { 1, 2, 3, 4 }) { MaximumReadBytes = 1, BlockOnRead = 2 };
        await using var source = new PcmStreamAudioSource(stream, 8000, 2,
            PcmSampleEncoding.Signed16LittleEndian, 4);
        var read = source.ReadAsync(new float[2], cancellation.Token).AsTask();
        await stream.ReadBlocked.Task.WaitAsync(TimeSpan.FromSeconds(5), TestContext.Current.CancellationToken);
        var disposal = source.DisposeAsync().AsTask();
        Assert.False(disposal.IsCompleted);
        Assert.Equal(0, stream.DisposeCalls);
        cancellation.Cancel();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => read);
        await disposal.WaitAsync(TimeSpan.FromSeconds(5), TestContext.Current.CancellationToken);
        Assert.Equal(1, stream.BytesRead);
        Assert.Equal(1, stream.DisposeCalls);
        await source.DisposeAsync();
        Assert.Equal(1, stream.DisposeCalls);
    }

    /// <summary>Concurrent and later disposal callers all observe one failed stream retirement instead of false success.</summary>
    [Fact]
    public async Task FailedDisposalRemainsVisibleToEveryCaller()
    {
        var failure = new IOException("Expected retained PCM stream failure.");
        using var stream = new PcmTestStream(new byte[] { 128 }) { BlockDisposal = true, DisposalFailure = failure };
        var source = new PcmStreamAudioSource(stream, 8000, 1, PcmSampleEncoding.Unsigned8, 1);
        var first = source.DisposeAsync().AsTask();
        await stream.DisposalStarted.Task.WaitAsync(TimeSpan.FromSeconds(5), TestContext.Current.CancellationToken);
        var second = source.DisposeAsync().AsTask();
        Assert.False(first.IsCompleted);
        Assert.False(second.IsCompleted);
        stream.AllowDisposal.TrySetResult();
        Assert.Same(failure, await Assert.ThrowsAsync<IOException>(() => first));
        Assert.Same(failure, await Assert.ThrowsAsync<IOException>(() => second));
        Assert.Same(failure, await Assert.ThrowsAsync<IOException>(() => source.DisposeAsync().AsTask()));
        Assert.Equal(1, stream.DisposeAttempts);
        Assert.Equal(0, stream.DisposeCalls);
        Assert.True(stream.CanRead);
    }

    /// <summary>Cancellation before admission neither reads bytes nor poisons an otherwise usable source.</summary>
    [Fact]
    public async Task PrecancellationLeavesSourceUsable()
    {
        using var stream = new PcmTestStream(new byte[] { 128 });
        await using var source = new PcmStreamAudioSource(stream, 8000, 1, PcmSampleEncoding.Unsigned8, 1);
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
            source.ReadAsync(new float[1], new CancellationToken(true)).AsTask());
        Assert.Equal(0, stream.ReadCalls);
        Assert.Equal(1, await source.ReadAsync(new float[1], TestContext.Current.CancellationToken));
    }

    /// <summary>The caller can explicitly retain its stream, and empty ranges do not perform a speculative read.</summary>
    [Fact]
    public async Task EmptyRangeAndBorrowedStreamKeepOwnershipExplicit()
    {
        using var stream = new PcmTestStream(new byte[] { 0 });
        var source = new PcmStreamAudioSource(stream, 8000, 1, PcmSampleEncoding.Unsigned8, 0, true);
        Assert.Equal(0, await source.ReadAsync(new float[1], TestContext.Current.CancellationToken));
        Assert.Equal(0, stream.ReadCalls);
        await source.DisposeAsync();
        Assert.Equal(0, stream.DisposeCalls);
        await Assert.ThrowsAsync<ObjectDisposedException>(() =>
            source.ReadAsync(new float[1], TestContext.Current.CancellationToken).AsTask());
    }

    /// <summary>Opposite channel peaks survive the actual PCM source and progressive waveform pipeline.</summary>
    [Fact]
    public async Task WaveformConsumesRealPcmWithoutChannelCancellation()
    {
        var stream = new PcmTestStream(Convert.FromHexString("004000C000800040")) { MaximumReadBytes = 3 };
        AudioWaveformEnvelope? final = null;
        await foreach (var envelope in AudioWaveformGenerator.GenerateAsync(_ =>
                               ValueTask.FromResult<IAudioSource>(new PcmStreamAudioSource(stream, 1000, 2,
                                   PcmSampleEncoding.Signed16LittleEndian, 8)), new AudioWaveformOptions(2, 1),
                           TestContext.Current.CancellationToken))
        {
            final = envelope;
        }

        Assert.NotNull(final);
        Assert.True(final.IsFinal);
        Assert.Equal(2, final.TotalFrames);
        Assert.Equal(new AudioWaveformPeak(0.5f, 0.5f), final.GetPeak(0, 0));
        Assert.Equal(new AudioWaveformPeak(-0.5f, -0.5f), final.GetPeak(0, 1));
        Assert.Equal(new AudioWaveformPeak(-1f, -1f), final.GetPeak(1, 0));
        Assert.Equal(1, stream.DisposeCalls);
    }

    /// <summary>Float sanitation remains the shared waveform/export policy rather than disappearing inside the decoder.</summary>
    [Fact]
    public async Task FloatSourcePreservesExceptionalSamplesForReporting()
    {
        using var stream = new PcmTestStream(Convert.FromHexString("0000C07F0000807F00000040"));
        await using var source = new PcmStreamAudioSource(stream, 8000, 1, PcmSampleEncoding.Float32LittleEndian, 12);
        var samples = new float[3];
        Assert.Equal(3, await source.ReadAsync(samples, TestContext.Current.CancellationToken));
        Assert.True(float.IsNaN(samples[0]));
        Assert.True(float.IsPositiveInfinity(samples[1]));
        Assert.Equal(2f, samples[2]);
    }
}
