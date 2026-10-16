using Slfx77.Multitool.Core.Media;
using Xunit;

namespace Slfx77.Multitool.Core.Tests;

/// <summary>Checks track admission without allowing a playable video to hide an unhandled private soundtrack.</summary>
public sealed class MediaDecoderRequirementsTests
{
    /// <summary>Optional native identifiers and codec names retain their original invariant values.</summary>
    [Fact]
    public void TrackRequirementRetainsExactIdentityAndCodec()
    {
        var requirement = new MediaTrackRequirement(DecodedMediaKind.Audio, "bd:80", "ps2-adpcm");
        Assert.Equal(DecodedMediaKind.Audio, requirement.Kind);
        Assert.Equal("bd:80", requirement.NativeId);
        Assert.Equal("ps2-adpcm", requirement.Codec);
        var presenceOnly = new MediaTrackRequirement(DecodedMediaKind.Video);
        Assert.Null(presenceOnly.NativeId);
        Assert.Null(presenceOnly.Codec);
    }

    /// <summary>Only the two normalized audio and video kinds may become required tracks.</summary>
    /// <param name="kind">An undefined normalized kind.</param>
    [Theory]
    [InlineData(-1)]
    [InlineData(2)]
    public void InvalidTrackKindsAreRejected(int kind)
    {
        Assert.ThrowsAny<ArgumentException>(() => new MediaTrackRequirement((DecodedMediaKind)kind));
    }

    /// <summary>Absent optional values are allowed, but empty identifiers cannot become ambiguous constraints.</summary>
    /// <param name="value">A present but blank identifier or codec.</param>
    [Theory]
    [InlineData("")]
    [InlineData(" ")]
    [InlineData("\t")]
    public void BlankOptionalIdentityAndCodecAreRejected(string value)
    {
        Assert.ThrowsAny<ArgumentException>(() => new MediaTrackRequirement(DecodedMediaKind.Audio, value));
        Assert.ThrowsAny<ArgumentException>(() =>
            new MediaTrackRequirement(DecodedMediaKind.Audio, codec: value));
    }

    /// <summary>The requirements snapshot cannot change when an application reuses its registration list.</summary>
    [Fact]
    public void RequirementsSnapshotTheBorrowedTrackList()
    {
        var video = new MediaTrackRequirement(DecodedMediaKind.Video, "e0", "mpeg2video");
        var audio = new MediaTrackRequirement(DecodedMediaKind.Audio, "bd:80", "ps2-adpcm");
        var source = new List<MediaTrackRequirement> { video, audio };
        var requirements = new MediaDecoderRequirements(source);
        source.Clear();
        Assert.Collection(requirements.Tracks, value => Assert.Same(video, value), value => Assert.Same(audio, value));
    }

    /// <summary>Null entries and repeated kind selections cannot describe a coordinated one-track-per-kind session.</summary>
    [Fact]
    public void InvalidRequirementCollectionsAreRejected()
    {
        var audio = new MediaTrackRequirement(DecodedMediaKind.Audio);
        var video = new MediaTrackRequirement(DecodedMediaKind.Video);
        Assert.Throws<ArgumentNullException>(() => new MediaDecoderRequirements(null!));
        Assert.ThrowsAny<ArgumentException>(() => new MediaDecoderRequirements([null!]));
        Assert.ThrowsAny<ArgumentException>(() => new MediaDecoderRequirements([audio, audio]));
        Assert.ThrowsAny<ArgumentException>(() => new MediaDecoderRequirements([video, video]));
        Assert.ThrowsAny<ArgumentException>(() => new MediaDecoderRequirements([audio, video, audio]));
    }

    /// <summary>The compatibility default adds no mandatory tracks to either native or decoded admission.</summary>
    [Fact]
    public void NoneAcceptsSilentAndTracklessDescriptions()
    {
        Assert.Empty(MediaDecoderRequirements.None.Tracks);
        Assert.True(MediaDecoderRequirements.None.IsSatisfiedBy(new MediaFileMetadata(null, 0, 0)));
        Assert.True(MediaDecoderRequirements.None.IsSatisfiedBy(
            new DecodedMediaDescription([], TimeSpan.Zero, null, DecodedMediaSeekKind.None),
            new DecodedMediaTrackSelection(null, null)));
    }

    /// <summary>Native metadata can prove only requested track presence, with audio and video checked independently.</summary>
    /// <param name="kind">The requested content kind.</param>
    /// <param name="audioCount">Discovered native audio tracks.</param>
    /// <param name="videoCount">Discovered native video tracks.</param>
    /// <param name="accepted">Whether the requested kind is observable.</param>
    [Theory]
    [InlineData(DecodedMediaKind.Audio, 0, 1, false)]
    [InlineData(DecodedMediaKind.Audio, 1, 0, true)]
    [InlineData(DecodedMediaKind.Audio, 2, 1, true)]
    [InlineData(DecodedMediaKind.Video, 1, 0, false)]
    [InlineData(DecodedMediaKind.Video, 0, 1, true)]
    [InlineData(DecodedMediaKind.Video, 1, 2, true)]
    public void NativeMetadataMustContainEachRequiredKind(DecodedMediaKind kind, int audioCount, int videoCount,
        bool accepted)
    {
        var requirements = new MediaDecoderRequirements([new MediaTrackRequirement(kind)]);
        Assert.Equal(accepted,
            requirements.IsSatisfiedBy(new MediaFileMetadata(null, audioCount, videoCount)));
    }

    /// <summary>One recognized native kind cannot satisfy an input known to require both audio and video.</summary>
    /// <param name="audioCount">Discovered native audio tracks.</param>
    /// <param name="videoCount">Discovered native video tracks.</param>
    /// <param name="accepted">Whether both requested kinds are present.</param>
    [Theory]
    [InlineData(0, 0, false)]
    [InlineData(1, 0, false)]
    [InlineData(0, 1, false)]
    [InlineData(1, 1, true)]
    public void NativeMetadataMustSatisfyBothPresenceRequirements(int audioCount, int videoCount, bool accepted)
    {
        var requirements = new MediaDecoderRequirements([
            new MediaTrackRequirement(DecodedMediaKind.Audio),
            new MediaTrackRequirement(DecodedMediaKind.Video)
        ]);
        Assert.Equal(accepted,
            requirements.IsSatisfiedBy(new MediaFileMetadata(null, audioCount, videoCount)));
    }

    /// <summary>Native track counts cannot prove private-stream identity or codec support.</summary>
    /// <param name="nativeId">The optional exact native track identity.</param>
    /// <param name="codec">The optional exact codec identity.</param>
    [Theory]
    [InlineData("bd:80", null)]
    [InlineData(null, "ps2-adpcm")]
    [InlineData("bd:80", "ps2-adpcm")]
    public void NativeMetadataCannotSatisfyUnobservableTrackConstraints(string? nativeId, string? codec)
    {
        var requirements = new MediaDecoderRequirements([
            new MediaTrackRequirement(DecodedMediaKind.Audio, nativeId, codec)
        ]);
        Assert.False(requirements.IsSatisfiedBy(new MediaFileMetadata(TimeSpan.FromSeconds(1), 2, 1)));
    }

    /// <summary>Both selected tracks must be supported and match the requested source identities and codecs.</summary>
    [Fact]
    public void SelectedPrivateAudioAndVideoPairSatisfiesRequirements()
    {
        var requirements = PrivateProgramStream();
        var description = ProgramStreamDescription();
        Assert.True(requirements.IsSatisfiedBy(description, new DecodedMediaTrackSelection("picture", "sound")));
        Assert.False(requirements.IsSatisfiedBy(new MediaFileMetadata(description.Duration, 1, 1)));
    }

    /// <summary>Presence-only requirements do not invent codec or original-identity constraints.</summary>
    [Fact]
    public void SelectedSupportedTracksCanSatisfyPresenceOnlyRequirements()
    {
        var requirements = new MediaDecoderRequirements([
            new MediaTrackRequirement(DecodedMediaKind.Audio),
            new MediaTrackRequirement(DecodedMediaKind.Video)
        ]);
        Assert.True(requirements.IsSatisfiedBy(ProgramStreamDescription(),
            new DecodedMediaTrackSelection("picture", "sound")));
    }

    /// <summary>Missing inspection results cannot establish admission even when there are no additional constraints.</summary>
    [Fact]
    public void MissingInspectionArgumentsAreRejected()
    {
        Assert.Throws<ArgumentNullException>(() =>
            MediaDecoderRequirements.None.IsSatisfiedBy((MediaFileMetadata)null!));
        Assert.Throws<ArgumentNullException>(() => MediaDecoderRequirements.None.IsSatisfiedBy(null!,
            new DecodedMediaTrackSelection(null, null)));
        Assert.Throws<ArgumentNullException>(() =>
            MediaDecoderRequirements.None.IsSatisfiedBy(ProgramStreamDescription(), null!));
    }

    /// <summary>Partial decoding and selection mismatches cannot silently turn an audiovisual source into silent video.</summary>
    /// <param name="failure">The incomplete or incorrect decoder claim.</param>
    [Theory]
    [InlineData("missing-audio")]
    [InlineData("unsupported-audio")]
    [InlineData("unselected-audio")]
    [InlineData("wrong-audio-id")]
    [InlineData("wrong-audio-codec")]
    [InlineData("audio-id-case")]
    [InlineData("audio-codec-case")]
    [InlineData("wrong-selection")]
    [InlineData("wrong-kind")]
    [InlineData("missing-video")]
    [InlineData("unselected-video")]
    public void IncompletePrivateTrackAdmissionIsRejected(string failure)
    {
        var description = ProgramStreamDescription();
        var video = description.Tracks[0];
        var audio = description.Tracks[1];
        var tracks = description.Tracks.ToList();
        var selection = new DecodedMediaTrackSelection(video.Id, audio.Id);
        switch (failure)
        {
            case "missing-audio": tracks.RemoveAt(1); break;
            case "unsupported-audio": tracks[1] = audio with { IsSupported = false, UnsupportedReason = "unsupported" }; break;
            case "unselected-audio": selection = selection with { AudioTrackId = null }; break;
            case "wrong-audio-id": tracks[1] = audio with { NativeId = "bd:81" }; break;
            case "wrong-audio-codec": tracks[1] = audio with { Codec = "pcm" }; break;
            case "audio-id-case": tracks[1] = audio with { NativeId = "BD:80" }; break;
            case "audio-codec-case": tracks[1] = audio with { Codec = "PS2-ADPCM" }; break;
            case "wrong-selection": selection = selection with { AudioTrackId = "another-sound" }; break;
            case "wrong-kind": selection = selection with { AudioTrackId = video.Id }; break;
            case "missing-video": tracks.RemoveAt(0); break;
            case "unselected-video": selection = selection with { VideoTrackId = null }; break;
            default: throw new ArgumentOutOfRangeException(nameof(failure));
        }

        Assert.False(PrivateProgramStream().IsSatisfiedBy(description with { Tracks = tracks }, selection));
    }

    /// <summary>Unrequested unsupported tracks remain descriptive and do not disqualify a selected supported occurrence.</summary>
    [Fact]
    public void UnselectedUnsupportedAlternativeDoesNotRejectTheRequiredPair()
    {
        var description = ProgramStreamDescription();
        var tracks = description.Tracks.Append(new DecodedMediaTrack("alternative", DecodedMediaKind.Audio,
            "unknown", false, "unsupported alternative", NativeId: "bd:81")).ToArray();
        Assert.True(PrivateProgramStream().IsSatisfiedBy(description with { Tracks = tracks },
            new DecodedMediaTrackSelection("picture", "sound")));
    }

    /// <summary>Creates exact audiovisual requirements for one MPEG picture stream and private ADPCM soundtrack.</summary>
    /// <returns>Both mandatory selected track identities.</returns>
    private static MediaDecoderRequirements PrivateProgramStream()
    {
        return new MediaDecoderRequirements([
            new MediaTrackRequirement(DecodedMediaKind.Video, "e0", "mpeg2video"),
            new MediaTrackRequirement(DecodedMediaKind.Audio, "bd:80", "ps2-adpcm")
        ]);
    }

    /// <summary>Creates independent stable selection identifiers for the original private program-stream tracks.</summary>
    /// <returns>A supported audio/video pair on one source timeline.</returns>
    private static DecodedMediaDescription ProgramStreamDescription()
    {
        return new DecodedMediaDescription([
            new DecodedMediaTrack("picture", DecodedMediaKind.Video, "mpeg2video", true, NativeId: "e0",
                Video: new DecodedVideoFormat(320, 240, 320, 240)),
            new DecodedMediaTrack("sound", DecodedMediaKind.Audio, "ps2-adpcm", true, NativeId: "bd:80",
                Audio: new DecodedAudioFormat(48000, 2))
        ], TimeSpan.FromSeconds(3), TimeSpan.FromSeconds(10), DecodedMediaSeekKind.Replay);
    }
}
