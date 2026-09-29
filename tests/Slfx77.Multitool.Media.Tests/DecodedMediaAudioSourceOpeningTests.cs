using Slfx77.Multitool.Core.Media;
using Slfx77.Multitool.Media.Playback;
using Xunit;

namespace Slfx77.Multitool.Media.Tests;

/// <summary>Verifies independent waveform selection, source correspondence and failure-safe ownership transfer.</summary>
public sealed class DecodedMediaAudioSourceOpeningTests
{
    /// <summary>A changed audio occurrence is isolated at origin and retains its stereo format and initial timeline gap.</summary>
    [Fact]
    public async Task AlternateAudioOpeningDisablesVideoAndPreservesOffset()
    {
        var description = CreateDescription();
        var session =
            new DecodedMediaTimelineTestSession(description, new DecodedMediaTrackSelection("video:0", "audio:0"));
        session.AddAudio("audio:1", description.TimelineOrigin + TimeSpan.FromMilliseconds(100), 2);
        await using var source = await DecodedMediaAudioSource.OpenAsync(
            _ => ValueTask.FromResult<IDecodedMediaSession>(session), description, "audio:1",
            TestContext.Current.CancellationToken);
        var cursor = Assert.IsType<DecodedMediaAudioSource>(source);
        Assert.Equal("audio:1", cursor.AudioTrackId);
        Assert.Equal(description.TimelineOrigin, cursor.TimelineOrigin);
        Assert.Equal(20, source.SampleRate);
        Assert.Equal(2, source.Channels);
        Assert.Null(source.FrameCount);
        Assert.Equal(
            new DecodedMediaSeekRequest(description.TimelineOrigin, new DecodedMediaTrackSelection(null, "audio:1")),
            Assert.Single(session.Seeks));
        var output = new float[20];
        Array.Fill(output, 9);
        Assert.Equal(8, await source.ReadAsync(output, TestContext.Current.CancellationToken));
        Assert.Equal(new float[8], output[..8]);
        Assert.Equal(9, output[8]);
        Assert.Equal(0, await source.ReadAsync(output, TestContext.Current.CancellationToken));
        Assert.Equal("audio:1", Assert.Single(session.Reads).Key);
        Assert.Equal(1, session.MaximumLiveSamples);
        await source.DisposeAsync();
        Assert.Equal(1, session.DisposeCalls);
        Assert.Equal(0, session.LiveSamples);
    }

    /// <summary>Mutation of an unselected track invalidates the independent source before any seek or PCM read.</summary>
    [Fact]
    public async Task UnselectedSourceMutationRetiresTheIndependentSession()
    {
        var expected = CreateDescription();
        var actual = expected with
        {
            Tracks = expected.Tracks.Select(track => track.Id == "audio:0"
                ? track with { Audio = new DecodedAudioFormat(11, 1) }
                : track).ToArray()
        };
        var session = new DecodedMediaTimelineTestSession(actual, new DecodedMediaTrackSelection("video:0", "audio:0"));
        await Assert.ThrowsAsync<InvalidDataException>(() => DecodedMediaAudioSource.OpenAsync(
            _ => ValueTask.FromResult<IDecodedMediaSession>(session), expected, "audio:1",
            TestContext.Current.CancellationToken).AsTask());
        Assert.Empty(session.Seeks);
        Assert.Empty(session.Reads);
        Assert.Equal(1, session.DisposeCalls);
    }

    /// <summary>
    ///     Unsupported audio, an unselectable nonseekable occurrence and alignment after origin produce no complete
    ///     waveform.
    /// </summary>
    [Fact]
    public async Task UnavailableOrIncompleteSelectionsRetireWithoutReading()
    {
        for (var scenario = 0; scenario < 3; scenario++)
        {
            var description = CreateDescription() with
            {
                SeekKind = scenario == 1 ? DecodedMediaSeekKind.None : DecodedMediaSeekKind.Replay
            };
            var session =
                new DecodedMediaTimelineTestSession(description, new DecodedMediaTrackSelection("video:0", "audio:0"))
                {
                    ActualSeekPosition = scenario == 2 ? description.TimelineOrigin + TimeSpan.FromTicks(1) : null
                };
            await Assert.ThrowsAsync<NotSupportedException>(() => DecodedMediaAudioSource.OpenAsync(
                _ => ValueTask.FromResult<IDecodedMediaSession>(session), description,
                scenario == 0 ? "audio:2" : "audio:1", TestContext.Current.CancellationToken).AsTask());
            Assert.Empty(session.Reads);
            Assert.Equal(scenario == 2 ? 1 : 0, session.Seeks.Count);
            Assert.Equal(1, session.DisposeCalls);
        }
    }

    /// <summary>A factory returning after cancellation cannot lose its session when a live sample prevents safe cleanup.</summary>
    [Fact]
    public async Task CanceledOpeningRetainsUnsafeSessionAndOriginalCancellation()
    {
        var description = CreateDescription();
        var session =
            new DecodedMediaTimelineTestSession(description, new DecodedMediaTrackSelection("video:0", "audio:0"));
        session.AddAudio("audio:0", description.TimelineOrigin, 1);
        var held = Assert.IsType<DecodedAudioSample>(await session.ReadAudioAsync(1,
            TestContext.Current.CancellationToken));
        using var cancellation = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        try
        {
            var failure = await Assert.ThrowsAnyAsync<OperationCanceledException>(() => DecodedMediaAudioSource
                .OpenAsync(_ =>
                {
                    cancellation.Cancel();
                    return ValueTask.FromResult<IDecodedMediaSession>(session);
                }, description, "audio:0", cancellation.Token).AsTask());
            Assert.Equal(cancellation.Token, failure.CancellationToken);
            Assert.Same(session, failure.Data[DecodedMediaAudioSource.RetainedSessionDataKey]);
            Assert.IsType<InvalidOperationException>(failure.Data[DecodedMediaAudioSource.CleanupFailureDataKey]);
            Assert.Equal(1, session.LiveSamples);
            Assert.Equal(0, session.DisposeCalls);
        }
        finally
        {
            await held.DisposeAsync();
            await session.DisposeAsync();
        }

        Assert.Equal(1, session.DisposeCalls);
    }

    /// <summary>Defines distinct tiny media occurrences on an offset source timeline without a guessed duration.</summary>
    private static DecodedMediaDescription CreateDescription()
    {
        return new DecodedMediaDescription(
            [
                new DecodedMediaTrack("video:0", DecodedMediaKind.Video, "rgba", true,
                    Video: new DecodedVideoFormat(2, 1, 2, 1)),
                new DecodedMediaTrack("audio:0", DecodedMediaKind.Audio, "pcm", true,
                    Audio: new DecodedAudioFormat(10, 1)),
                new DecodedMediaTrack("audio:1", DecodedMediaKind.Audio, "pcm", true,
                    Audio: new DecodedAudioFormat(20, 2)),
                new DecodedMediaTrack("audio:2", DecodedMediaKind.Audio, "unknown", false,
                    "No decoder for this occurrence.")
            ],
            TimeSpan.FromSeconds(7), null, DecodedMediaSeekKind.Replay);
    }
}
