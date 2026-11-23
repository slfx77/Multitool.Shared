using Slfx77.Multitool.Core.Media;
using Slfx77.Multitool.Media.Audio;
using Xunit;

namespace Slfx77.Multitool.Media.Tests;

/// <summary>Verifies normalized PCM session timestamps, seek results and dependent source ownership.</summary>
public sealed class PcmDecodedMediaDecoderTests
{
    /// <summary>Original occurrence metadata survives PCM adaptation, with owned copies of mutable source catalogs.</summary>
    [Fact]
    public async Task OriginalAudioOccurrenceMetadataAndTimingArePreserved()
    {
        using var stream = new PcmWaveTestStream(new byte[] { 0, 255, 128, 64 });
        var source = new PcmStreamAudioSource(stream, 22050, 2, PcmSampleEncoding.Unsigned8, 4, true);
        var coverage = new List<string> { "ADS revision 1 / PS2" };
        var labels = new List<string> { "left", "right" };
        var track = new DecodedMediaTrack("private-stream:A0", DecodedMediaKind.Audio, "ps2-adpcm", true,
            NativeIndex: 3, NativeId: "A0", Label: "Original voice track", Language: "ja-JP", Revision: "ADS1",
            Platform: "PS2", VerifiedCoverage: coverage, Audio: new DecodedAudioFormat(22050, 2, labels));
        var origin = TimeSpan.FromMilliseconds(3938);
        await using var decoder = new PcmDecodedMediaDecoder(source, track, origin);
        coverage[0] = "changed source metadata";
        labels[0] = "changed source label";
        var actual = Assert.Single(decoder.Description.Tracks);
        Assert.Equal(track.Id, actual.Id);
        Assert.Equal(track.Codec, actual.Codec);
        Assert.Equal(track.NativeIndex, actual.NativeIndex);
        Assert.Equal(track.NativeId, actual.NativeId);
        Assert.Equal(track.Label, actual.Label);
        Assert.Equal(track.Language, actual.Language);
        Assert.Equal(track.Revision, actual.Revision);
        Assert.Equal(track.Platform, actual.Platform);
        Assert.Equal("ADS revision 1 / PS2", Assert.Single(actual.VerifiedCoverage!));
        var expectedChannelLabels = new[] { "left", "right" };
        Assert.Equal(expectedChannelLabels, actual.Audio!.ChannelLabels);
        Assert.Equal(new DecodedMediaTrackSelection(null, track.Id), decoder.Selection);
        Assert.Equal(origin, decoder.Description.TimelineOrigin);
        var samples = new float[4];
        Assert.Equal(new DecodedAudioReadResult(0, 2, origin),
            await decoder.ReadAudioAsync(samples, TestContext.Current.CancellationToken));
        Assert.Equal(new[] { -1f, 127 / 128f, 0f, -0.5f }, samples);
    }

    /// <summary>Invalid source metadata cannot transfer ownership, consume samples or release the caller's lease.</summary>
    /// <param name="invalidMetadata">One invalid kind, support, format, occurrence or channel-label shape.</param>
    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    [InlineData(4)]
    [InlineData(5)]
    [InlineData(6)]
    [InlineData(7)]
    [InlineData(8)]
    public async Task InvalidOccurrenceMetadataLeavesSourceAndOwnersWithCaller(int invalidMetadata)
    {
        var events = new List<string>();
        using var stream = new PcmDecodedDrainTestStream(new byte[] { 128 }, events);
        await using var source = new PcmStreamAudioSource(stream, 8000, 1, PcmSampleEncoding.Unsigned8, 1);
        var owner = new PcmDecodedTestOwner("caller-lease", events);
        var track = new DecodedMediaTrack("private:A0", DecodedMediaKind.Audio, "pcm.u8", true,
            Audio: new DecodedAudioFormat(8000, 1));
        var invalidChannelLabels = new[] { "left", "right" };
        track = invalidMetadata switch
        {
            0 => track with { Kind = DecodedMediaKind.Video },
            1 => track with { IsSupported = false, UnsupportedReason = "Unsupported source revision." },
            2 => track with { Audio = null },
            3 => track with { Audio = new DecodedAudioFormat(48000, 1) },
            4 => track with { Audio = new DecodedAudioFormat(8000, 2) },
            5 => track with { Audio = new DecodedAudioFormat(8000, 1, invalidChannelLabels) },
            6 => track with { Id = " " },
            7 => track with { Codec = " " },
            8 => track with { Video = new DecodedVideoFormat(1, 1, 1, 1) },
            _ => throw new ArgumentOutOfRangeException(nameof(invalidMetadata))
        };
        Assert.Throws<ArgumentException>(() => new PcmDecodedMediaDecoder(source, track, default, owner));
        Assert.Equal(0, stream.DisposeAttempts);
        Assert.Equal(0, owner.DisposeCalls);
        Assert.Equal(0, source.FramePosition);
        Assert.Empty(events);
        var samples = new float[1];
        Assert.Equal(1, await source.ReadAsync(samples, TestContext.Current.CancellationToken));
        Assert.Equal(0f, samples[0]);
        await source.DisposeAsync();
        await owner.DisposeAsync();
    }

    /// <summary>Uneven stereo reads derive timestamps from absolute frame indexes instead of rounded chunk durations.</summary>
    [Fact]
    public async Task UnevenChunksRetainExactFrameTimelineAndChannelOrder()
    {
        var bytes = PcmWaveFixture.Container(
            PcmWaveFixture.Chunk("fmt ", PcmWaveFixture.Format(bits: 8, channels: 2, rate: 44100)),
            PcmWaveFixture.Chunk("data",
                Enumerable.Repeat(new byte[] { 0, 255 }, 13).SelectMany(pair => pair).ToArray()));
        using var stream = new PcmWaveTestStream(bytes) { MaximumReadBytes = 3 };
        var source = await PcmWaveReader.OpenAsync(stream, cancellationToken: TestContext.Current.CancellationToken);
        var origin = TimeSpan.FromMilliseconds(250);
        await using var decoder = new PcmDecodedMediaDecoder(source, "pcm-0", "pcm.u8", origin);
        var chunks = new[] { (1, 0L, 0L), (3, 1L, 226L), (2, 4L, 907L), (7, 6L, 1360L) };
        foreach (var (frames, start, ticks) in chunks)
        {
            var samples = new float[frames * 2];
            var result = await decoder.ReadAudioAsync(samples, TestContext.Current.CancellationToken);
            Assert.Equal(new DecodedAudioReadResult(start, frames, origin + TimeSpan.FromTicks(ticks)), result);
            for (var index = 0; index < samples.Length; index += 2)
            {
                Assert.Equal(-1f, samples[index]);
                Assert.Equal(127 / 128f, samples[index + 1]);
            }
        }

        var end = await decoder.ReadAudioAsync(new float[2], TestContext.Current.CancellationToken);
        Assert.Equal(new DecodedAudioReadResult(13, 0, origin + TimeSpan.FromTicks(2947)), end);
        Assert.Equal(TimeSpan.FromTicks(2947), decoder.Description.Duration);
        Assert.Equal(DecodedMediaSeekKind.Indexed, decoder.Description.SeekKind);
        var track = Assert.Single(decoder.Description.Tracks);
        Assert.Equal(DecodedMediaKind.Audio, track.Kind);
        Assert.Equal("pcm-0", track.Id);
        Assert.Equal("pcm.u8", track.Codec);
        Assert.True(track.IsSupported);
        Assert.Equal(new DecodedAudioFormat(44100, 2), track.Audio);
    }

    /// <summary>
    ///     Positions above the exact-integer range of a double retain individual sample boundaries without input-sized
    ///     allocation.
    /// </summary>
    [Fact]
    public async Task HighFrameIndexesRetainExactIntegerTimestamps()
    {
        const long start = 9_007_199_254_740_993;
        using var stream = new PcmWaveTestStream(start + 3, (start, new byte[] { 0, 64, 128 }));
        var source = new PcmStreamAudioSource(stream, 192000, 1, PcmSampleEncoding.Unsigned8, start + 3);
        await source.SeekAsync(start, TestContext.Current.CancellationToken);
        await using var decoder = new PcmDecodedMediaDecoder(source, "high", "pcm.u8");
        var first = new float[1];
        Assert.Equal(new DecodedAudioReadResult(start, 1, TimeSpan.FromTicks(469_124_961_184_426_718)),
            await decoder.ReadAudioAsync(first, TestContext.Current.CancellationToken));
        Assert.Equal(-1f, first[0]);
        var rest = new float[2];
        Assert.Equal(new DecodedAudioReadResult(start + 1, 2, TimeSpan.FromTicks(469_124_961_184_426_770)),
            await decoder.ReadAudioAsync(rest, TestContext.Current.CancellationToken));
        Assert.Equal(new[] { -0.5f, 0f }, rest);
        Assert.Equal(new DecodedAudioReadResult(start + 3, 0, TimeSpan.FromTicks(469_124_961_184_426_875)),
            await decoder.ReadAudioAsync(first, TestContext.Current.CancellationToken));
        Assert.Equal(3, stream.BytesRead);
    }

    /// <summary>Seek reports the frame actually reached on the original timeline and replay begins at the correct sample.</summary>
    [Fact]
    public async Task IndexedSeekReportsActualFrameAndSupportsReplay()
    {
        using var stream = new PcmWaveTestStream(new byte[] { 0, 64, 128, 192 });
        var source = new PcmStreamAudioSource(stream, 48000, 1, PcmSampleEncoding.Unsigned8, 4);
        var origin = TimeSpan.FromSeconds(7);
        await using var decoder = new PcmDecodedMediaDecoder(source, "pcm", "pcm.u8", origin);
        var actual = await decoder.SeekAsync(
            new DecodedMediaSeekRequest(origin + TimeSpan.FromTicks(417), decoder.Selection),
            TestContext.Current.CancellationToken);
        Assert.Equal(new DecodedMediaPosition(origin + TimeSpan.FromTicks(416), decoder.Selection), actual);
        var sample = new float[1];
        Assert.Equal(new DecodedAudioReadResult(2, 1, actual.Position),
            await decoder.ReadAudioAsync(sample, TestContext.Current.CancellationToken));
        Assert.Equal(0f, sample[0]);
        Assert.Equal(origin, (await decoder.SeekAsync(new DecodedMediaSeekRequest(origin, decoder.Selection),
            TestContext.Current.CancellationToken)).Position);
        Assert.Equal(new DecodedAudioReadResult(0, 1, origin),
            await decoder.ReadAudioAsync(sample, TestContext.Current.CancellationToken));
        Assert.Equal(-1f, sample[0]);
    }

    /// <summary>The exact advertised duration reaches EOF even when the final frame boundary lies between presentation ticks.</summary>
    [Theory]
    [InlineData(1)]
    [InlineData(4)]
    public async Task AdvertisedDurationSeeksToExclusiveEnd(int frames)
    {
        using var stream = new PcmWaveTestStream(new byte[frames]);
        var source = new PcmStreamAudioSource(stream, 48000, 1, PcmSampleEncoding.Unsigned8, frames);
        var origin = TimeSpan.FromTicks(1000);
        await using var decoder = new PcmDecodedMediaDecoder(source, "pcm", "pcm.u8", origin);
        var end = origin + decoder.Description.Duration!.Value;
        Assert.Equal(new DecodedMediaPosition(end, decoder.Selection),
            await decoder.SeekAsync(new DecodedMediaSeekRequest(end, decoder.Selection),
                TestContext.Current.CancellationToken));
        Assert.Equal(frames, source.FramePosition);
        Assert.Equal(new DecodedAudioReadResult(frames, 0, end),
            await decoder.ReadAudioAsync(new float[1], TestContext.Current.CancellationToken));
        Assert.Equal(0, stream.BytesRead);
    }

    /// <summary>Absent video does not consume audio, and unsupported track changes fail without moving the PCM cursor.</summary>
    [Fact]
    public async Task AbsentVideoAndUnsupportedSelectionsDoNotConsumeAudio()
    {
        using var stream = new PcmWaveTestStream(new byte[] { 0, 128 });
        var source = new PcmStreamAudioSource(stream, 8000, 1, PcmSampleEncoding.Unsigned8, 2);
        await using var decoder = new PcmDecodedMediaDecoder(source, "pcm", "pcm.u8");
        Assert.Null(await decoder.ReadVideoAsync(TestContext.Current.CancellationToken));
        Assert.Null(await decoder.ReadVideoAsync(TestContext.Current.CancellationToken));
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
            decoder.ReadVideoAsync(new CancellationToken(true)).AsTask());
        foreach (var selection in new[]
                 {
                     new DecodedMediaTrackSelection(null, "other"),
                     new DecodedMediaTrackSelection("video", "pcm"),
                     new DecodedMediaTrackSelection(null, null)
                 })
        {
            await Assert.ThrowsAsync<NotSupportedException>(() => decoder.SeekAsync(
                new DecodedMediaSeekRequest(TimeSpan.Zero, selection), TestContext.Current.CancellationToken).AsTask());
        }

        Assert.Equal(0, source.FramePosition);
        Assert.Equal(0, stream.ReadCalls);
        var sample = new float[1];
        Assert.Equal(new DecodedAudioReadResult(0, 1, TimeSpan.Zero),
            await decoder.ReadAudioAsync(sample, TestContext.Current.CancellationToken));
        Assert.Equal(-1f, sample[0]);
    }

    /// <summary>A forward-only source admits its unchanged initial position but rejects real seeking without consuming input.</summary>
    [Fact]
    public async Task ForwardOnlySourceRejectsRepositioning()
    {
        using var stream = new PcmWaveTestStream(new byte[] { 0, 128 }) { SupportsSeek = false };
        var source = new PcmStreamAudioSource(stream, 8000, 1, PcmSampleEncoding.Unsigned8, 2);
        var origin = TimeSpan.FromSeconds(1);
        await using var decoder = new PcmDecodedMediaDecoder(source, "pcm", "pcm.u8", origin);
        Assert.Equal(DecodedMediaSeekKind.None, decoder.Description.SeekKind);
        Assert.Equal(origin, (await decoder.SeekAsync(new DecodedMediaSeekRequest(origin, decoder.Selection),
            TestContext.Current.CancellationToken)).Position);
        await Assert.ThrowsAsync<NotSupportedException>(() => decoder.SeekAsync(
            new DecodedMediaSeekRequest(origin + TimeSpan.FromSeconds(1), decoder.Selection),
            TestContext.Current.CancellationToken).AsTask());
        await Assert.ThrowsAsync<ArgumentOutOfRangeException>(() => decoder.SeekAsync(
            new DecodedMediaSeekRequest(origin - TimeSpan.FromTicks(1), decoder.Selection),
            TestContext.Current.CancellationToken).AsTask());
        Assert.Equal(0, stream.ReadCalls);
        Assert.Equal(0, source.FramePosition);
    }

    /// <summary>Dependent leases remain alive until the real PCM source drains its active read and retires the input.</summary>
    [Fact]
    public async Task DependentOwnersRetireInOrderAfterSourceDrain()
    {
        var events = new List<string>();
        using var cancellation = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        using var stream = new PcmDecodedDrainTestStream(new byte[] { 128 }, events) { BlockRead = true };
        var source = new PcmStreamAudioSource(stream, 8000, 1, PcmSampleEncoding.Unsigned8, 1);
        var first = new PcmDecodedTestOwner("first-lease", events);
        var second = new PcmDecodedTestOwner("second-lease", events);
        await using var decoder = new PcmDecodedMediaDecoder(source, "pcm", "pcm.u8", default, first, second);
        var read = decoder.ReadAudioAsync(new float[1], cancellation.Token).AsTask();
        Task? retirement = null;
        try
        {
            await stream.ReadBlocked.Task.WaitAsync(TimeSpan.FromSeconds(5), TestContext.Current.CancellationToken);
            retirement = decoder.DisposeAsync().AsTask();
            Assert.False(retirement.IsCompleted);
            Assert.Empty(events);
            Assert.Equal(0, first.DisposeCalls);
            Assert.Equal(0, second.DisposeCalls);
            await Assert.ThrowsAsync<ObjectDisposedException>(() =>
                decoder.ReadVideoAsync(TestContext.Current.CancellationToken).AsTask());
            cancellation.Cancel();
            await Assert.ThrowsAnyAsync<OperationCanceledException>(() => read);
        }
        finally
        {
            stream.AllowRead.TrySetResult();
        }

        Assert.NotNull(retirement);
        await retirement.WaitAsync(TimeSpan.FromSeconds(5), TestContext.Current.CancellationToken);
        Assert.Collection(events, item => Assert.Equal("source", item),
            item => Assert.Equal("first-lease", item), item => Assert.Equal("second-lease", item));
        await decoder.DisposeAsync();
        Assert.Equal(1, first.DisposeCalls);
        Assert.Equal(1, second.DisposeCalls);
        Assert.Equal(1, stream.DisposeAttempts);
    }

    /// <summary>A failed PCM retirement remains visible on every call and cannot release a still-dependent lease.</summary>
    [Fact]
    public async Task SourceRetirementFailureRetainsDependentOwners()
    {
        var events = new List<string>();
        var failure = new IOException("Expected decoder input retirement failure.");
        using var stream = new PcmDecodedDrainTestStream(new byte[] { 128 }, events) { DisposalFailure = failure };
        var source = new PcmStreamAudioSource(stream, 8000, 1, PcmSampleEncoding.Unsigned8, 1);
        var owner = new PcmDecodedTestOwner("lease", events);
        var decoder = new PcmDecodedMediaDecoder(source, "pcm", "pcm.u8", default, owner);
        var first = decoder.DisposeAsync().AsTask();
        var second = decoder.DisposeAsync().AsTask();
        Assert.Same(failure, await Assert.ThrowsAsync<IOException>(() => first));
        Assert.Same(failure, await Assert.ThrowsAsync<IOException>(() => second));
        Assert.Same(failure, await Assert.ThrowsAsync<IOException>(() => decoder.DisposeAsync().AsTask()));
        Assert.Equal(0, owner.DisposeCalls);
        Assert.Equal(1, stream.DisposeAttempts);
        Assert.Equal("source", Assert.Single(events));
        Assert.True(stream.CanRead);
    }

    /// <summary>A recoverable source failure retains its leases while every decoding entry point stays closed.</summary>
    [Fact]
    public async Task RecoverableSourceRetirementRetriesWithoutReopeningAdmission()
    {
        var events = new List<string>();
        var failure = new IOException("Expected recoverable PCM retirement failure.");
        var attempts = 0;
        var source = new RetirementAudioSource(() =>
        {
            events.Add("source");
            return ++attempts == 1 ? ValueTask.FromException(failure) : ValueTask.CompletedTask;
        });
        var owner = new PcmDecodedTestOwner("lease", events);
        var decoder = new PcmDecodedMediaDecoder(source, "pcm", "pcm.f32", default, owner);

        Assert.Same(failure, await Assert.ThrowsAsync<IOException>(() => decoder.DisposeAsync().AsTask()));
        Assert.Equal("source", Assert.Single(events));
        Assert.Equal(0, owner.DisposeCalls);
        await Assert.ThrowsAsync<ObjectDisposedException>(() =>
            decoder.GetAnalysisIdentityAsync(TestContext.Current.CancellationToken).AsTask());
        await Assert.ThrowsAsync<ObjectDisposedException>(() =>
            decoder.ReadVideoAsync(TestContext.Current.CancellationToken).AsTask());
        await Assert.ThrowsAsync<ObjectDisposedException>(() =>
            decoder.ReadAudioAsync(new float[1], TestContext.Current.CancellationToken).AsTask());
        await Assert.ThrowsAsync<ObjectDisposedException>(() => decoder.SeekAsync(
                new DecodedMediaSeekRequest(TimeSpan.Zero, decoder.Selection), TestContext.Current.CancellationToken)
            .AsTask());

        await decoder.DisposeAsync();
        await decoder.DisposeAsync();
        var expectedRetirement = new[] { "source", "source", "lease" };
        Assert.Equal(expectedRetirement, events);
        Assert.Equal(2, attempts);
        Assert.Equal(1, owner.DisposeCalls);
        Assert.Equal(0, source.ReadCalls);
        await Assert.ThrowsAsync<ObjectDisposedException>(() =>
            decoder.ReadAudioAsync(new float[1], TestContext.Current.CancellationToken).AsTask());
    }

    /// <summary>A failed later lease blocks its dependents and retries without replaying the retired source or earlier lease.</summary>
    [Fact]
    public async Task DependentOwnerRetirementResumesAtFailedPrerequisite()
    {
        var events = new List<string>();
        var source = new RetirementAudioSource(() =>
        {
            events.Add("source");
            return ValueTask.CompletedTask;
        });
        var first = new PcmDecodedTestOwner("first-lease", events);
        var failure = new IOException("Expected later lease retirement failure.");
        var attempts = 0;
        var failing = new CallbackRetirementOwner(() =>
        {
            events.Add("retry-lease");
            return ++attempts == 1 ? ValueTask.FromException(failure) : ValueTask.CompletedTask;
        });
        var last = new PcmDecodedTestOwner("last-lease", events);
        var decoder = new PcmDecodedMediaDecoder(source, "pcm", "pcm.f32", default, first, failing, last);

        Assert.Same(failure, await Assert.ThrowsAsync<IOException>(() => decoder.DisposeAsync().AsTask()));
        var expectedAfterFailure = new[] { "source", "first-lease", "retry-lease" };
        Assert.Equal(expectedAfterFailure, events);
        Assert.Equal(1, first.DisposeCalls);
        Assert.Equal(0, last.DisposeCalls);

        await decoder.DisposeAsync();
        await decoder.DisposeAsync();
        var expectedAfterRetry = new[] { "source", "first-lease", "retry-lease", "retry-lease", "last-lease" };
        Assert.Equal(expectedAfterRetry, events);
        Assert.Equal(2, attempts);
        Assert.Equal(1, first.DisposeCalls);
        Assert.Equal(1, last.DisposeCalls);
    }

    /// <summary>A synchronous source callback and external callers share one pending retirement before dependent release.</summary>
    [Fact]
    public async Task SynchronousReentrantDisposalSharesInFlightRetirement()
    {
        var events = new List<string>();
        var entered = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var drain = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var attempts = 0;
        PcmDecodedMediaDecoder? decoder = null;
        Task? reentrant = null;
        var source = new RetirementAudioSource(() =>
        {
            events.Add("source");
            if (++attempts != 1)
            {
                return ValueTask.FromException(new InvalidOperationException("Source retirement was reentered."));
            }

            reentrant = decoder!.DisposeAsync().AsTask();
            entered.SetResult();
            return new ValueTask(drain.Task);
        });
        var owner = new PcmDecodedTestOwner("lease", events);
        decoder = new PcmDecodedMediaDecoder(source, "pcm", "pcm.f32", default, owner);
        var retirement = decoder.DisposeAsync().AsTask();
        try
        {
            await entered.Task.WaitAsync(TimeSpan.FromSeconds(5), TestContext.Current.CancellationToken);
            Assert.Same(retirement, reentrant);
            Assert.Same(retirement, decoder.DisposeAsync().AsTask());
            Assert.False(retirement.IsCompleted);
            Assert.Equal(1, attempts);
            Assert.Equal(0, owner.DisposeCalls);
            Assert.Equal("source", Assert.Single(events));
        }
        finally
        {
            drain.TrySetResult();
            await retirement.WaitAsync(TimeSpan.FromSeconds(5), TestContext.Current.CancellationToken);
        }

        await decoder.DisposeAsync();
        var expectedRetirement = new[] { "source", "lease" };
        Assert.Equal(expectedRetirement, events);
        Assert.Equal(1, attempts);
        Assert.Equal(1, owner.DisposeCalls);
    }

    /// <summary>Integer time conversion preserves known boundary values beyond floating-point exact integer precision.</summary>
    [Theory]
    [InlineData(1L, 48000, 208L)]
    [InlineData(44101L, 44100, 10_000_226L)]
    [InlineData(48001L, 48000, 10_000_208L)]
    [InlineData(2_147_483_648L, 44100, 486_957_743_310L)]
    [InlineData(9_007_199_254_740_993L, 192000, 469_124_961_184_426_718L)]
    public void SampleTimesUseExactIntegerFrameBoundaries(long frames, int rate, long ticks)
    {
        Assert.Equal(TimeSpan.FromTicks(ticks), MediaSampleTime.FromFrames(frames, rate));
    }

    /// <summary>Time-to-frame conversion rounds elapsed time down explicitly and rejects invalid or overflowing ranges.</summary>
    [Fact]
    public void SampleTimeBoundsAndFlooringAreExplicit()
    {
        Assert.Equal(0, MediaSampleTime.ToFrame(TimeSpan.FromTicks(208), 48000));
        Assert.Equal(1, MediaSampleTime.ToFrame(TimeSpan.FromTicks(209), 48000));
        Assert.Equal(172_938_225_691_027, MediaSampleTime.ToFrame(TimeSpan.FromTicks(9_007_199_254_740_993), 192000));
        Assert.Throws<ArgumentOutOfRangeException>(() => MediaSampleTime.FromFrames(-1, 48000));
        Assert.Throws<ArgumentOutOfRangeException>(() => MediaSampleTime.FromFrames(1, 0));
        Assert.Throws<ArgumentOutOfRangeException>(() => MediaSampleTime.ToFrame(TimeSpan.FromTicks(-1), 48000));
        Assert.Throws<ArgumentOutOfRangeException>(() => MediaSampleTime.ToFrame(TimeSpan.Zero, 0));
        Assert.Throws<OverflowException>(() => MediaSampleTime.FromFrames(long.MaxValue, 1));
        Assert.Throws<OverflowException>(() => MediaSampleTime.ToFrame(TimeSpan.MaxValue, int.MaxValue));
    }

    /// <summary>Supplies fixed PCM metadata while an independent callback controls actual source retirement.</summary>
    /// <param name="retire">The test-owned fault, drain or synchronous callback.</param>
    private sealed class RetirementAudioSource(Func<ValueTask> retire) : IAudioSource
    {
        /// <summary>Counts any accidentally admitted read after retirement begins.</summary>
        public int ReadCalls { get; private set; }

        /// <summary>The valid fixed sample rate used without reading any payload.</summary>
        public int SampleRate => 8000;

        /// <summary>The source contains one normalized sample per frame.</summary>
        public int Channels => 1;

        /// <summary>The source advertises an empty sample sequence.</summary>
        public long? FrameCount => 0;

        /// <summary>Observes decoder admission without allocating or touching any external input.</summary>
        /// <param name="samples">The caller-owned bounded sample destination.</param>
        /// <param name="cancellationToken">The caller's operation cancellation.</param>
        /// <returns>The empty source's end-of-input result.</returns>
        public ValueTask<int> ReadAsync(Memory<float> samples, CancellationToken cancellationToken = default)
        {
            ReadCalls++;
            return ValueTask.FromResult(0);
        }

        /// <summary>Lets each test independently observe source-retirement ordering and failures.</summary>
        /// <returns>The test-owned drain or fault.</returns>
        public ValueTask DisposeAsync()
        {
            return retire();
        }
    }

    /// <summary>Lets a later prerequisite fail independently of source and earlier owner retirement.</summary>
    /// <param name="retire">The test-owned lease-retirement callback.</param>
    private sealed class CallbackRetirementOwner(Func<ValueTask> retire) : IAsyncDisposable
    {
        /// <summary>Records or fails the requested explicit prerequisite retirement.</summary>
        /// <returns>The test-owned completion or failure.</returns>
        public ValueTask DisposeAsync()
        {
            return retire();
        }
    }
}
