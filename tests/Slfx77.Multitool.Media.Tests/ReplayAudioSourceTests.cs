using Slfx77.Multitool.Core.Caching;
using Slfx77.Multitool.Core.Media;
using Slfx77.Multitool.Media.Audio;
using Xunit;

namespace Slfx77.Multitool.Media.Tests;

/// <summary>Verifies bounded replay, exact PCM extents, renderer identity and retained failed cursor cleanup.</summary>
public sealed class ReplayAudioSourceTests
{
    private static readonly int[] ExpectedReadRequests = [4096, 4096, 1811, 1];

    /// <summary>Large caller buffers cannot enlarge renderer blocks or change the original interleaved samples.</summary>
    [Fact]
    public async Task BoundedReadsPreserveSamplesAndVerifyDeclaredEnd()
    {
        var token = TestContext.Current.CancellationToken;
        var cursor = new ReplayAudioTestSource();
        await using var replay =
            await ReplayAudioSource.OpenAsync(_ => ValueTask.FromResult<IAudioSource>(cursor), token);
        var buffer = new float[20006];
        var actual = new List<float>();
        int count;
        while ((count = await replay.ReadAsync(buffer, token)) != 0)
        {
            Assert.InRange(count, 2, ReplayAudioSource.MaximumReadFrames * 2);
            actual.AddRange(buffer.Take(count));
        }

        Assert.Equal(Enumerable.Range(0, 20006).Select(index => ReplayAudioTestSource.Sample(index / 2, index % 2)),
            actual);
        Assert.Equal(10003, replay.FramePosition);
        Assert.Equal(ExpectedReadRequests, cursor.ReadRequests);
        Assert.Equal(DecodedMediaSeekKind.Replay, replay.SeekKind);
    }

    /// <summary>Forward, backward and endpoint seeks replay complete frames and commit the exact requested position.</summary>
    [Fact]
    public async Task ReplaySeeksPreserveFrameAndChannelOrder()
    {
        var token = TestContext.Current.CancellationToken;
        var cursors = new List<ReplayAudioTestSource>();
        await using var replay = await ReplayAudioSource.OpenAsync(_ =>
        {
            var cursor = new ReplayAudioTestSource(9000) { MaximumReturnedFrames = 997 };
            cursors.Add(cursor);
            return ValueTask.FromResult<IAudioSource>(cursor);
        }, token);
        var samples = new float[4];
        Assert.Equal(4, await replay.ReadAsync(samples, token));
        foreach (var target in new long[] { 5002, 7, 0 })
        {
            Assert.Equal(target, await replay.SeekAsync(target, token));
            Assert.Equal(target, replay.FramePosition);
            Assert.Equal(4, await replay.ReadAsync(samples, token));
            Assert.Equal(ReplayAudioTestSource.Sample(target, 0), samples[0]);
            Assert.Equal(ReplayAudioTestSource.Sample(target, 1), samples[1]);
        }

        Assert.Equal(9000, await replay.SeekAsync(9000, token));
        Assert.Equal(0, await replay.ReadAsync(samples, token));
        Assert.All(cursors.SelectMany(cursor => cursor.ReadRequests), frames => Assert.InRange(frames, 1, 4096));
        Assert.All(cursors.Take(cursors.Count - 1), cursor => Assert.True(cursor.IsDisposed));
        Assert.False(cursors[^1].IsDisposed);
    }

    /// <summary>Cancellation during candidate rendering does not consume or replace the original active cursor.</summary>
    [Fact]
    public async Task CanceledReplayPreservesTheOriginalCursor()
    {
        var token = TestContext.Current.CancellationToken;
        using var cancellation = CancellationTokenSource.CreateLinkedTokenSource(token);
        var original = new ReplayAudioTestSource();
        var candidate = new ReplayAudioTestSource { AfterRead = cancellation.Cancel };
        var opens = 0;
        await using var replay = await ReplayAudioSource.OpenAsync(_ =>
            ValueTask.FromResult<IAudioSource>(opens++ == 0 ? original : candidate), token);
        var samples = new float[4];
        await replay.ReadAsync(samples, token);
        var failure =
            await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
                replay.SeekAsync(9000, cancellation.Token).AsTask());
        Assert.Equal(cancellation.Token, failure.CancellationToken);
        Assert.Equal(2, replay.FramePosition);
        Assert.True(candidate.IsDisposed);
        Assert.False(original.IsDisposed);
        Assert.Equal(4, await replay.ReadAsync(samples, token));
        Assert.Equal(ReplayAudioTestSource.Sample(2, 0), samples[0]);
    }

    /// <summary>Changed reopened metadata is rejected before any replay samples are consumed.</summary>
    [Fact]
    public async Task ChangedCandidateMetadataLeavesOriginalUsable()
    {
        var token = TestContext.Current.CancellationToken;
        var original = new ReplayAudioTestSource(12);
        var candidate = new ReplayAudioTestSource(12) { SampleRate = 44100 };
        var opens = 0;
        await using var replay = await ReplayAudioSource.OpenAsync(_ =>
            ValueTask.FromResult<IAudioSource>(opens++ == 0 ? original : candidate), token);
        await replay.ReadAsync(new float[2], token);
        await Assert.ThrowsAsync<InvalidDataException>(() => replay.SeekAsync(5, token).AsTask());
        Assert.Empty(candidate.ReadRequests);
        Assert.True(candidate.IsDisposed);
        Assert.Equal(1, replay.FramePosition);
        var samples = new float[2];
        await replay.ReadAsync(samples, token);
        Assert.Equal(ReplayAudioTestSource.Sample(1, 0), samples[0]);
    }

    /// <summary>A reused factory cursor cannot be mistaken for a fresh cursor or disposed as a rejected candidate.</summary>
    [Fact]
    public async Task ReusedActiveCursorIsRejectedWithoutClosingIt()
    {
        var token = TestContext.Current.CancellationToken;
        var cursor = new ReplayAudioTestSource(12);
        await using var replay =
            await ReplayAudioSource.OpenAsync(_ => ValueTask.FromResult<IAudioSource>(cursor), token);
        await replay.ReadAsync(new float[2], token);
        await Assert.ThrowsAsync<InvalidDataException>(() => replay.SeekAsync(5, token).AsTask());
        Assert.Equal(0, cursor.DisposalAttempts);
        Assert.Equal(1, replay.FramePosition);
        Assert.Equal(2, await replay.ReadAsync(new float[2], token));
    }

    /// <summary>Actual early EOF and extra samples both invalidate the declared fixed-length cursor.</summary>
    [Theory]
    [InlineData(2)]
    [InlineData(4)]
    public async Task DeclaredExtentMustMatchActualEof(int actualFrames)
    {
        var token = TestContext.Current.CancellationToken;
        var cursor = new ReplayAudioTestSource(3, actualFrames);
        await using var replay =
            await ReplayAudioSource.OpenAsync(_ => ValueTask.FromResult<IAudioSource>(cursor), token);
        await Assert.ThrowsAsync<InvalidDataException>(async () =>
        {
            while (await replay.ReadAsync(new float[6], token) != 0)
            {
                // Drain until the cursor exposes its mismatch with the declared endpoint.
            }
        });
        await Assert.ThrowsAsync<InvalidOperationException>(() => replay.ReadAsync(new float[2], token).AsTask());
    }

    /// <summary>Partial, negative and oversized returned counts cannot advance the published cursor.</summary>
    [Theory]
    [InlineData(-1)]
    [InlineData(1)]
    [InlineData(5)]
    public async Task InvalidReturnedSampleCountIsRejected(int reportedCount)
    {
        var token = TestContext.Current.CancellationToken;
        var cursor = new ReplayAudioTestSource(12) { ReportedSampleCount = reportedCount };
        await using var replay =
            await ReplayAudioSource.OpenAsync(_ => ValueTask.FromResult<IAudioSource>(cursor), token);
        await Assert.ThrowsAsync<InvalidDataException>(() => replay.ReadAsync(new float[4], token).AsTask());
        Assert.Equal(0, replay.FramePosition);
    }

    /// <summary>Opening rejects invalid or unknown fixed metadata and any seekable cursor already past frame zero.</summary>
    [Theory]
    [InlineData(0, 2, 3L, 0L)]
    [InlineData(48000, 0, 3L, 0L)]
    [InlineData(48000, 33, 3L, 0L)]
    [InlineData(48000, 2, null, 0L)]
    [InlineData(48000, 2, -1L, 0L)]
    [InlineData(48000, 2, 3L, 1L)]
    public async Task InvalidInitialCursorIsRetired(int sampleRate, int channels, long? frames, long position)
    {
        var cursor = new ReplayAudioTestSource(frames)
        {
            SampleRate = sampleRate, Channels = channels, FramePosition = position
        };
        await Assert.ThrowsAsync<InvalidDataException>(() => ReplayAudioSource.OpenAsync(
            _ => ValueTask.FromResult<IAudioSource>(cursor), TestContext.Current.CancellationToken).AsTask());
        Assert.True(cursor.IsDisposed);
        Assert.Empty(cursor.ReadRequests);
    }

    /// <summary>Failed opening cleanup keeps its original admission error and exposes a retryable retained owner.</summary>
    [Fact]
    public async Task OpeningCleanupFailureRetainsTheRejectedCursor()
    {
        var cursor = new ReplayAudioTestSource { SampleRate = 0, DisposalFailuresRemaining = 1 };
        var failure = await Assert.ThrowsAsync<InvalidDataException>(() => ReplayAudioSource.OpenAsync(
            _ => ValueTask.FromResult<IAudioSource>(cursor), TestContext.Current.CancellationToken).AsTask());
        var retirement = Assert.IsType<MediaInputOwner>(failure.Data[ReplayAudioSource.RetirementDataKey]);
        Assert.Same(cursor.DisposalFailure, failure.Data[ReplayAudioSource.CleanupFailureDataKey]);
        Assert.False(cursor.IsDisposed);
        await retirement.DisposeAsync();
        Assert.True(cursor.IsDisposed);
        Assert.Equal(2, cursor.DisposalAttempts);
    }

    /// <summary>A canceled candidate whose cleanup fails remains owned while the original cursor can still read.</summary>
    [Fact]
    public async Task FailedCandidateCleanupIsRetainedUntilSourceRetirement()
    {
        var token = TestContext.Current.CancellationToken;
        using var cancellation = CancellationTokenSource.CreateLinkedTokenSource(token);
        var original = new ReplayAudioTestSource();
        var candidate = new ReplayAudioTestSource
        {
            AfterRead = cancellation.Cancel, DisposalFailuresRemaining = 1
        };
        var opens = 0;
        await using var replay = await ReplayAudioSource.OpenAsync(_ =>
            ValueTask.FromResult<IAudioSource>(opens++ == 0 ? original : candidate), token);
        var failure =
            await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
                replay.SeekAsync(9000, cancellation.Token).AsTask());
        Assert.Same(candidate.DisposalFailure, failure.Data[ReplayAudioSource.CleanupFailureDataKey]);
        Assert.False(candidate.IsDisposed);
        Assert.False(original.IsDisposed);
        Assert.Equal(2, await replay.ReadAsync(new float[2], token));
        await replay.DisposeAsync();
        Assert.True(candidate.IsDisposed);
        Assert.True(original.IsDisposed);
        Assert.Equal(2, candidate.DisposalAttempts);
    }

    /// <summary>A committed seek does not report failure after moving; an old cursor's failed cleanup remains owned.</summary>
    [Fact]
    public async Task SuccessfulSeekRetainsOldCursorUntilCleanupRetry()
    {
        var token = TestContext.Current.CancellationToken;
        var original = new ReplayAudioTestSource(20) { DisposalFailuresRemaining = 1 };
        var candidate = new ReplayAudioTestSource(20);
        var opens = 0;
        await using var replay = await ReplayAudioSource.OpenAsync(_ =>
            ValueTask.FromResult<IAudioSource>(opens++ == 0 ? original : candidate), token);
        Assert.Equal(7, await replay.SeekAsync(7, token));
        Assert.False(original.IsDisposed);
        var samples = new float[2];
        await replay.ReadAsync(samples, token);
        Assert.Equal(ReplayAudioTestSource.Sample(7, 0), samples[0]);
        await Assert.ThrowsAsync<InvalidOperationException>(() => replay.SeekAsync(8, token).AsTask());
        Assert.Equal(2, opens);
        await replay.DisposeAsync();
        Assert.True(original.IsDisposed);
        Assert.True(candidate.IsDisposed);
        Assert.Equal(2, original.DisposalAttempts);
    }

    /// <summary>Disposal rejects new work immediately and retries only the shared owner's unfinished cursor.</summary>
    [Fact]
    public async Task DisposalFailureCanBeRetriedWithoutDoubleRelease()
    {
        var token = TestContext.Current.CancellationToken;
        var cursor = new ReplayAudioTestSource(3) { DisposalFailuresRemaining = 1 };
        var replay = await ReplayAudioSource.OpenAsync(_ => ValueTask.FromResult<IAudioSource>(cursor), token);
#pragma warning disable S5034 // Each method call creates a new ValueTask; this result is converted once and only its Task is awaited.
        var failedRetirement = replay.DisposeAsync().AsTask();
#pragma warning restore S5034
        await Assert.ThrowsAsync<IOException>(() => failedRetirement);
        Assert.False(cursor.IsDisposed);
        await Assert.ThrowsAsync<ObjectDisposedException>(() => replay.ReadAsync(new float[2], token).AsTask());
        await Assert.ThrowsAsync<ObjectDisposedException>(() => replay.SeekAsync(0, token).AsTask());
        await replay.DisposeAsync();
        await replay.DisposeAsync();
        Assert.True(cursor.IsDisposed);
        Assert.Equal(2, cursor.DisposalAttempts);
    }

    /// <summary>Separate analysis and playback opens never share their sample position.</summary>
    [Fact]
    public async Task IndependentOpensKeepIndependentPositions()
    {
        var token = TestContext.Current.CancellationToken;
        var cursors = new List<ReplayAudioTestSource>();

        // <summary>Creates and records a fresh twenty-frame cursor for the independent playback and analysis position assertions.</summary>
        // <param name="cancellationToken">Cancellation checked before allocating or recording a cursor.</param>
        // <returns>A new independently owned audio source for the replay wrapper to retire.</returns>
        ValueTask<IAudioSource> Open(CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var cursor = new ReplayAudioTestSource(20);
            cursors.Add(cursor);
            return ValueTask.FromResult<IAudioSource>(cursor);
        }

        await using var playback = await ReplayAudioSource.OpenAsync(Open, token);
        await using var analysis = await ReplayAudioSource.OpenAsync(Open, token);
        await playback.ReadAsync(new float[6], token);
        await analysis.ReadAsync(new float[2], token);
        Assert.Equal(3, playback.FramePosition);
        Assert.Equal(1, analysis.FramePosition);
        Assert.NotSame(cursors[0], cursors[1]);
        Assert.Equal(2, cursors.Count);
    }

    /// <summary>Both replay and the PCM decoder expose the actual renderer identity without consuming audio.</summary>
    [Fact]
    public async Task RendererIdentityFlowsThroughPcmDecoderWithoutReadingSamples()
    {
        var token = TestContext.Current.CancellationToken;
        var key = new AudioWaveformCacheKey("actual-renderer-and-bank-v1"u8);
        var cursor = new ReplayAudioTestSource(20) { Identity = key };
        var replay = await ReplayAudioSource.OpenAsync(_ => ValueTask.FromResult<IAudioSource>(cursor), token);
        await using var decoder = new PcmDecodedMediaDecoder(replay, "audio-0", "fixture.pcm");
        Assert.Same(key, await replay.GetAnalysisIdentityAsync(token));
        Assert.Same(key, await decoder.GetAnalysisIdentityAsync(token));
        Assert.Equal(2, cursor.IdentityCalls);
        Assert.Empty(cursor.ReadRequests);
        Assert.Equal(0, replay.FramePosition);
#pragma warning disable S5034 // Each method call creates a new ValueTask; this result is converted once and only its Task is awaited.
        var canceledIdentity = decoder.GetAnalysisIdentityAsync(new CancellationToken(true)).AsTask();
#pragma warning restore S5034
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => canceledIdentity);
        Assert.Equal(2, cursor.IdentityCalls);
        await decoder.DisposeAsync();
        await Assert.ThrowsAsync<ObjectDisposedException>(() => decoder.GetAnalysisIdentityAsync(token).AsTask());
    }
}
