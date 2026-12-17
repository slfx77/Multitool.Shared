using Slfx77.Multitool.Core.Media;
using Slfx77.Multitool.Media.Playback;
using Xunit;

namespace Slfx77.Multitool.Media.Tests;

/// <summary>Verifies bounded independent waveform PCM, original timestamps and prerequisite-safe retirement.</summary>
public sealed class DecodedMediaAudioSourceTests
{
    /// <summary>Stereo ordering survives preroll, overlap, real timeline gaps, partial reads and declared trailing silence.</summary>
    [Fact]
    public async Task StereoTimelineRetainsGapsAndTrimsPrerollAndOverlap()
    {
        var origin = TimeSpan.FromSeconds(7);
        var session =
            new DecodedMediaAudioTestSession(channels: 2, origin: origin, duration: TimeSpan.FromSeconds(0.9));
        session.Enqueue(origin - TimeSpan.FromSeconds(0.2), [-2, -20, -1, -10, 1, 10, 2, 20]);
        session.Enqueue(origin + TimeSpan.FromSeconds(0.1), [99, 990, 3, 30, 4, 40]);
        session.Enqueue(origin + TimeSpan.FromSeconds(0.6), [7, 70, 8, 80]);
        await using var source = new DecodedMediaAudioSource(session, 4);
        Assert.Equal(9, source.FrameCount);
        Assert.Equal(origin, source.TimelineOrigin);
        Assert.Equal("audio:0", source.AudioTrackId);
        var result = new List<float>();
        var oneFrame = new float[2];
        Assert.Equal(2, await source.ReadAsync(oneFrame, TestContext.Current.CancellationToken));
        result.AddRange(oneFrame);
        var rest = new float[14];
        int count;
        while ((count = await source.ReadAsync(rest, TestContext.Current.CancellationToken)) > 0)
        {
            Assert.InRange(count, 2, 8);
            result.AddRange(rest.AsSpan(0, count).ToArray());
        }

        Assert.Equal<float>([1, 10, 2, 20, 3, 30, 4, 40, 0, 0, 0, 0, 7, 70, 8, 80, 0, 0], result);
        Assert.Equal(1, session.MaximumLiveSamples);
        Assert.Equal(4, session.MaximumRequestedFrames);
    }

    /// <summary>Unknown duration preserves an initial offset but stops at the last actual packet instead of inventing a tail.</summary>
    [Fact]
    public async Task UnknownDurationStopsAfterActualAudio()
    {
        var session = new DecodedMediaAudioTestSession();
        session.Enqueue(TimeSpan.FromSeconds(0.2), [7]);
        await using var source = new DecodedMediaAudioSource(session);
        var samples = new float[10];
        Assert.Null(source.FrameCount);
        Assert.Equal(3, await source.ReadAsync(samples, TestContext.Current.CancellationToken));
        Assert.Equal([0, 0, 7], samples[..3]);
        Assert.Equal(0, await source.ReadAsync(samples, TestContext.Current.CancellationToken));
        Assert.Null(source.FrameCount);
    }

    /// <summary>Nearest-frame projection recovers 44.1 kHz boundaries rounded to native 100 ns timestamps.</summary>
    [Fact]
    public async Task QuantizedTimestampsDoNotDropAdjacentFrames()
    {
        const int rate = 44100;
        var session = new DecodedMediaAudioTestSession(rate, duration: MediaSampleTime.FromFrames(3, rate));
        session.Enqueue(MediaSampleTime.FromFrames(0, rate), [1]);
        session.Enqueue(MediaSampleTime.FromFrames(1, rate), [2]);
        session.Enqueue(MediaSampleTime.FromFrames(2, rate), [3]);
        await using var source = new DecodedMediaAudioSource(session);
        var samples = new float[3];
        Assert.Equal(3, source.FrameCount);
        Assert.Equal(3, await source.ReadAsync(samples, TestContext.Current.CancellationToken));
        Assert.Equal([1, 2, 3], samples);
    }

    /// <summary>Signed timestamp differences larger than TimeSpan remain bounded silence without allocating the gap.</summary>
    [Fact]
    public async Task ExtremeTimestampGapUsesOnlyBoundedOutputAndOneSample()
    {
        var session = new DecodedMediaAudioTestSession(48000, origin: TimeSpan.MinValue);
        session.Enqueue(TimeSpan.MaxValue, [1]);
        var source = new DecodedMediaAudioSource(session, 2);
        var samples = new float[100];
        Array.Fill(samples, 9);
        Assert.Equal(2, await source.ReadAsync(samples, TestContext.Current.CancellationToken));
        Assert.Equal([0, 0, 9], samples[..3]);
        Assert.Equal(2, await source.ReadAsync(samples, TestContext.Current.CancellationToken));
        Assert.Equal(1, session.ReadCalls);
        Assert.Equal(1, session.LiveSamples);
        await source.DisposeAsync();
        Assert.Equal(0, session.LiveSamples);
        Assert.Equal(1, session.DisposeCalls);
        Assert.False(session.DisposedBeforeReaders);
    }

    /// <summary>Foreign selection, stale generations, changed formats and oversized packets cannot become waveform data.</summary>
    [Fact]
    public async Task InvalidDecoderChangesAreRejectedAndOwnedSamplesRetire()
    {
        for (var invalid = 0; invalid < 5; invalid++)
        {
            var session = new DecodedMediaAudioTestSession();
            session.Enqueue(TimeSpan.Zero, invalid == 4 ? [1, 2, 3] : [1],
                invalid == 2 ? 99 : null, invalid == 3 ? 48000 : null);
            var source = new DecodedMediaAudioSource(session, 2);
            if (invalid == 0)
            {
                session.Selection = new DecodedMediaTrackSelection(null, "foreign");
            }

            if (invalid == 1)
            {
                session.Generation++;
            }

            await Assert.ThrowsAsync<InvalidDataException>(() =>
                source.ReadAsync(new float[2], TestContext.Current.CancellationToken).AsTask());
            await source.DisposeAsync();
            Assert.Equal(0, session.LiveSamples);
            Assert.Equal(1, session.DisposeCalls);
            Assert.False(session.DisposedBeforeReaders);
        }

        var unselected = new DecodedMediaAudioTestSession { Selection = new DecodedMediaTrackSelection(null, null) };
        Assert.Throws<ArgumentException>(() => new DecodedMediaAudioSource(unselected));
        Assert.Equal(0, unselected.DisposeCalls);
        await unselected.DisposeAsync();
    }

    /// <summary>Cancellation during decoding is terminal, and invalid consumer frame alignment never consumes a packet.</summary>
    [Fact]
    public async Task CanceledDecoderReadCannotBeContinued()
    {
        var session = new DecodedMediaAudioTestSession(channels: 2);
        var entered = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        session.ReadOverride = async token =>
        {
            entered.SetResult();
            await Task.Delay(Timeout.Infinite, token);
            return null;
        };
        var source = new DecodedMediaAudioSource(session);
        await Assert.ThrowsAsync<ArgumentException>(() =>
            source.ReadAsync(new float[3], TestContext.Current.CancellationToken).AsTask());
        Assert.Equal(0, session.ReadCalls);
        using var cancellation = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        var read = source.ReadAsync(new float[2], cancellation.Token).AsTask();
        await entered.Task.WaitAsync(TestContext.Current.CancellationToken);
        cancellation.Cancel();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => read);
        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            source.ReadAsync(new float[2], TestContext.Current.CancellationToken).AsTask());
        Assert.Equal(0, session.DisposeCalls);
        await source.DisposeAsync();
        Assert.Equal(1, session.DisposeCalls);
    }

    /// <summary>Disposal waits for a noncooperative read, then releases its late sample before the decoder's input lease.</summary>
    [Fact]
    public async Task DisposalDrainsLateSampleBeforeSession()
    {
        var session = new DecodedMediaAudioTestSession();
        var entered = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var release = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        session.ReadOverride = async _ =>
        {
            entered.SetResult();
            await release.Task.WaitAsync(TestContext.Current.CancellationToken);
            return session.CreateSample(TimeSpan.Zero, [5]);
        };
        var source = new DecodedMediaAudioSource(session);
        var read = source.ReadAsync(new float[2], TestContext.Current.CancellationToken).AsTask();
        await entered.Task.WaitAsync(TestContext.Current.CancellationToken);
        var retirement = source.DisposeAsync().AsTask();
        Assert.Same(retirement, source.DisposeAsync().AsTask());
        Assert.False(retirement.IsCompleted);
        Assert.Equal(0, session.DisposeCalls);
        release.SetResult();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => read);
        await retirement.WaitAsync(TestContext.Current.CancellationToken);
        Assert.Equal(0, session.LiveSamples);
        Assert.Equal(1, session.DisposeCalls);
        Assert.False(session.DisposedBeforeReaders);
    }
}
