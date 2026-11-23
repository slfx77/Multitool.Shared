using Slfx77.Multitool.Core.Media;
using Slfx77.Multitool.Media.Playback;
using Xunit;

namespace Slfx77.Multitool.Media.Tests;

/// <summary>Verifies source-wide EOF evidence, immutable identities, bounded scanning and borrowed ownership.</summary>
public sealed class DecodedMediaTimelineScannerTests
{
    /// <summary>Every supported occurrence is isolated once and actual sample ends replace no metadata guesses.</summary>
    [Fact]
    public async Task OffsetTracksUseMaximumActualEndWithEquivalentMetadata()
    {
        var origin = TimeSpan.FromSeconds(5);
        var expected = new DecodedMediaDescription([Audio("a0", 2), Video("v0", 0), Audio("a1", 3)],
            origin, null, DecodedMediaSeekKind.Indexed);
        var actual = expected with
        {
            Duration = TimeSpan.FromHours(1),
            Tracks = expected.Tracks.Select(track => track with
            {
                Label = "Another label", VerifiedCoverage = ["independently copied"],
                Audio = track.Audio is null ? null : track.Audio with { ChannelLabels = ["Left", "Right"] }
            }).ToArray()
        };
        await using var session =
            new DecodedMediaTimelineTestSession(actual, new DecodedMediaTrackSelection("v0", "a0"));
        session.AddAudio("a0", origin + TimeSpan.FromSeconds(0.5), 10);
        session.AddAudio("a0", origin + TimeSpan.FromSeconds(4), 10);
        session.AddVideo("v0", origin + TimeSpan.FromSeconds(1), TimeSpan.FromSeconds(5));
        session.AddAudio("a1", origin + TimeSpan.FromSeconds(2), 20);

        var result =
            await DecodedMediaTimelineScanner.ReadAsync(session, expected, TestContext.Current.CancellationToken);

        Assert.Equal(TimeSpan.FromSeconds(6), result.Duration);
        Assert.Equal(origin, result.TimelineOrigin);
        Assert.Null(expected.Duration);
        Assert.All(result.Extents, extent => Assert.True(extent.IsComplete));
        Assert.Equal<string>(["a0", "v0", "a1"], result.Extents.Select(extent => extent.TrackId));
        Assert.Equal(3, session.Seeks.Count);
        Assert.All(session.Seeks, seek => Assert.Equal(origin, seek.Position));
        Assert.All(session.Seeks,
            seek => Assert.True(seek.Selection.AudioTrackId is null != seek.Selection.VideoTrackId is null));
        Assert.Equal(3, session.Reads["a0"]);
        Assert.Equal(2, session.Reads["v0"]);
        Assert.Equal(2, session.Reads["a1"]);
        Assert.Equal(0, session.DisposeCalls);
        Assert.Equal(1, session.MaximumLiveSamples);
    }

    /// <summary>Unselected nonseekable tracks and unsupported occurrences remain distinct explicit coverage gaps.</summary>
    [Fact]
    public async Task NonseekableSourceCertifiesOnlyInitiallySelectedSupportedTracks()
    {
        var description = new DecodedMediaDescription([
                Audio("a0", 0), Video("v0", 1), Audio("a1", 2),
                new DecodedMediaTrack("v1", DecodedMediaKind.Video, "unsupported", false,
                    "No decoder for this revision.")
            ],
            TimeSpan.Zero, TimeSpan.FromHours(1), DecodedMediaSeekKind.None);
        await using var session =
            new DecodedMediaTimelineTestSession(description, new DecodedMediaTrackSelection("v0", "a0"));
        session.AddAudio("a0", TimeSpan.Zero, 10);
        session.AddVideo("v0", TimeSpan.Zero, TimeSpan.FromSeconds(2));

        var result =
            await DecodedMediaTimelineScanner.ReadAsync(session, description, TestContext.Current.CancellationToken);

        Assert.Null(result.Duration);
        Assert.True(result.Extents[0].IsComplete);
        Assert.True(result.Extents[1].IsComplete);
        Assert.False(result.Extents[2].IsComplete);
        Assert.False(result.Extents[3].IsComplete);
        Assert.All(result.Extents.Skip(2), extent => Assert.False(string.IsNullOrWhiteSpace(extent.UnavailableReason)));
        Assert.False(session.Reads.ContainsKey("a1"));
        Assert.False(session.Reads.ContainsKey("v1"));
        Assert.Empty(session.Seeks);
        Assert.Equal(1, session.MaximumLiveSamples);
    }

    /// <summary>Completed empty tracks yield zero span and timeline evidence owns its extent collection.</summary>
    [Fact]
    public async Task EmptyTracksAreCompleteAndEvidenceIsImmutable()
    {
        var description = new DecodedMediaDescription([Audio("a0", 0), Video("v0", 1)],
            TimeSpan.FromSeconds(-2), null, DecodedMediaSeekKind.Indexed);
        await using var session =
            new DecodedMediaTimelineTestSession(description, new DecodedMediaTrackSelection("v0", "a0"));
        var result =
            await DecodedMediaTimelineScanner.ReadAsync(session, description, TestContext.Current.CancellationToken);
        Assert.Equal(TimeSpan.Zero, result.Duration);
        Assert.All(result.Extents, extent =>
        {
            Assert.True(extent.IsComplete);
            Assert.Null(extent.EndExclusive);
        });
        var extents = result.Extents.ToArray();
        var retained = new DecodedMediaTimeline(description.TimelineOrigin, extents);
        extents[0] = new DecodedMediaTrackExtent("replacement", null, false);
        Assert.Equal("a0", retained.Extents[0].TrackId);
        Assert.Equal(TimeSpan.Zero, retained.Duration);
        Assert.Throws<NotSupportedException>(() => ((IList<DecodedMediaTrackExtent>)retained.Extents)[0] = extents[0]);
    }

    /// <summary>Cancellation after a sample is produced releases that sample and leaves the borrowed session with its caller.</summary>
    [Fact]
    public async Task CancellationReturnsNoTimelineAndReleasesProducedSample()
    {
        var description = new DecodedMediaDescription([Audio("a0", 0)], TimeSpan.Zero, null, DecodedMediaSeekKind.None);
        await using var session =
            new DecodedMediaTimelineTestSession(description, new DecodedMediaTrackSelection(null, "a0"));
        session.AddAudio("a0", TimeSpan.Zero, 10);
        using var cancellation = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        session.AfterRead = cancellation.Cancel;
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
            DecodedMediaTimelineScanner.ReadAsync(session, description, cancellation.Token).AsTask());
        Assert.Equal(0, session.LiveSamples);
        Assert.Equal(0, session.DisposeCalls);
        Assert.Equal(1, session.Reads["a0"]);
    }

    /// <summary>Foreign metadata, malformed samples and seeking past the source origin cannot certify a duration.</summary>
    [Fact]
    public async Task ForeignOrMalformedEvidenceIsRejected()
    {
        for (var invalid = 0; invalid < 4; invalid++)
        {
            var track = invalid == 3 ? Video("v0", 0) : Audio("a0", 0);
            var description = new DecodedMediaDescription([track], TimeSpan.Zero, null, DecodedMediaSeekKind.Indexed);
            await using var session = new DecodedMediaTimelineTestSession(description,
                invalid == 3 ? new DecodedMediaTrackSelection("v0", null) : new DecodedMediaTrackSelection(null, "a0"));
            if (invalid == 3)
            {
                session.AddVideo("v0", TimeSpan.MaxValue, TimeSpan.FromTicks(1));
            }
            else
            {
                session.AddAudio("a0", TimeSpan.Zero, 10, invalid == 1 ? 999 : null,
                    invalid == 2 ? 48000 : null);
            }

            var expected = invalid == 0 ? description with { Tracks = [track, Audio("missing", 1)] } : description;
            await Assert.ThrowsAsync<InvalidDataException>(() =>
                DecodedMediaTimelineScanner.ReadAsync(session, expected, TestContext.Current.CancellationToken)
                    .AsTask());
            Assert.Equal(0, session.LiveSamples);
            Assert.Equal(0, session.DisposeCalls);
            if (invalid == 0)
            {
                Assert.Empty(session.Reads);
            }
        }

        var lateDescription =
            new DecodedMediaDescription([Audio("a0", 0)], TimeSpan.Zero, null, DecodedMediaSeekKind.Indexed);
        await using var late =
            new DecodedMediaTimelineTestSession(lateDescription, new DecodedMediaTrackSelection(null, "a0"))
            {
                ActualSeekPosition = TimeSpan.FromSeconds(1)
            };
        late.AddAudio("a0", TimeSpan.FromSeconds(1), 10);
        var incomplete =
            await DecodedMediaTimelineScanner.ReadAsync(late, lateDescription, TestContext.Current.CancellationToken);
        Assert.Null(incomplete.Duration);
        Assert.False(Assert.Single(incomplete.Extents).IsComplete);
        Assert.False(string.IsNullOrWhiteSpace(incomplete.Extents[0].UnavailableReason));
        Assert.Empty(late.Reads);
    }

    /// <summary>Bounded stereo blocks retain timestamp gaps instead of deriving duration from decoded sample counts.</summary>
    [Fact]
    public async Task AudioBlockLimitsPreserveRealTimestampGaps()
    {
        var track = Audio("a0", 0) with { Audio = new DecodedAudioFormat(1024, 2) };
        var origin = TimeSpan.FromSeconds(-3);
        var description = new DecodedMediaDescription([track], origin, null, DecodedMediaSeekKind.Indexed);
        await using var session =
            new DecodedMediaTimelineTestSession(description, new DecodedMediaTrackSelection(null, "a0"));
        session.AddAudio("a0", origin, 4096);
        session.AddAudio("a0", origin + TimeSpan.FromSeconds(10), 4096);
        var result =
            await DecodedMediaTimelineScanner.ReadAsync(session, description, TestContext.Current.CancellationToken);
        Assert.Equal(TimeSpan.FromSeconds(14), result.Duration);
        Assert.Equal(origin + TimeSpan.FromSeconds(14), Assert.Single(result.Extents).EndExclusive);
        Assert.Equal(4096, session.MaximumAudioFrames);
        Assert.Equal(3, session.Reads["a0"]);
        Assert.Equal(1, session.MaximumLiveSamples);
        Assert.Equal(0, session.LiveSamples);
    }

    /// <summary>Creates an identified stereo fixture format with independently comparable channel metadata.</summary>
    private static DecodedMediaTrack Audio(string id, int nativeIndex)
    {
        return new DecodedMediaTrack(id, DecodedMediaKind.Audio, "pcm", true, NativeIndex: nativeIndex, NativeId: id,
            Audio: new DecodedAudioFormat(10, 2, ["Left", "Right"]));
    }

    /// <summary>Creates a tiny identified video occurrence with a fixed display geometry.</summary>
    private static DecodedMediaTrack Video(string id, int nativeIndex)
    {
        return new DecodedMediaTrack(id, DecodedMediaKind.Video, "rgba", true, NativeIndex: nativeIndex, NativeId: id,
            Video: new DecodedVideoFormat(2, 1, 2, 1));
    }
}
