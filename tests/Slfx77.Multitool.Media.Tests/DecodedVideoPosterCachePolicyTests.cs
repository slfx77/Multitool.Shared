using Slfx77.Multitool.Core.Caching;
using Slfx77.Multitool.Core.Media;
using Slfx77.Multitool.Media.Video;
using Xunit;

namespace Slfx77.Multitool.Media.Tests;

/// <summary>Protects pixel cache identity across track collisions, changed presentation inputs and translated labels.</summary>
public sealed class DecodedVideoPosterCachePolicyTests
{
    /// <summary>Translated display labels and volatile adapter IDs cannot invalidate the same original native occurrence.</summary>
    [Fact]
    public void OriginalOccurrenceSurvivesLocalizedLabelAndAdapterIdChanges()
    {
        var first = Track();
        var translated = first with { Id = "next-session-id", Label = "Localized video" };
        Assert.Equal(Policy(first).PixelOptions, Policy(translated).PixelOptions);
    }

    /// <summary>Tracks with the same codec and names remain distinct when their original occurrences differ.</summary>
    [Fact]
    public void TrackOccurrenceAndDecoderChangesInvalidatePixels()
    {
        var first = Track();
        Assert.NotEqual(Policy(first).PixelOptions, Policy(first with { NativeIndex = 2 }).PixelOptions);
        Assert.NotEqual(Policy(first).PixelOptions, Policy(first with { NativeId = "other-stream" }).PixelOptions);
        Assert.NotEqual(Policy(first).DecoderRecipe,
            Policy(first, identity: new ThumbnailCacheKey("changed-decoder"u8)).DecoderRecipe);
    }

    /// <summary>The poster position, display aspect and decoding options all contribute to persisted pixel identity.</summary>
    [Fact]
    public void TimelineGeometryAndCodecRevisionInvalidatePixels()
    {
        var first = Track();
        var original = Policy(first).PixelOptions;
        Assert.NotEqual(original, Policy(first, TimeSpan.FromSeconds(7)).PixelOptions);
        Assert.NotEqual(original, Policy(first, duration: TimeSpan.FromSeconds(3)).PixelOptions);
        Assert.NotEqual(original,
            Policy(first with { Video = new DecodedVideoFormat(4, 2, 4, 4, (1, 2)) }).PixelOptions);
        Assert.NotEqual(original, Policy(first with { Revision = "2" }).PixelOptions);
        Assert.NotEqual(original, Policy(first with { Platform = "different" }).PixelOptions);
    }

    /// <summary>A duplicate original identity or a track not belonging to the admitted catalog cannot receive a cache policy.</summary>
    [Fact]
    public void AmbiguousOrForeignTrackIsRejected()
    {
        var first = Track();
        var duplicate = first with { Id = "other-adapter-id" };
        var description =
            new DecodedMediaDescription([first, duplicate], TimeSpan.Zero, null, DecodedMediaSeekKind.Replay);
        Assert.Throws<ArgumentException>(() =>
            DecodedVideoPosterCachePolicy.Create(new ThumbnailCacheKey("decoder"u8), description, first));
        description = description with { Tracks = [duplicate] };
        Assert.Throws<ArgumentException>(() =>
            DecodedVideoPosterCachePolicy.Create(new ThumbnailCacheKey("decoder"u8), description, first));
    }

    /// <summary>Temporary paths and generated native playback IDs are never substitutes for stable original track identity.</summary>
    [Theory]
    [InlineData("C:\\temporary\\video")]
    [InlineData("/temporary/video")]
    [InlineData("native-item:changing")]
    public void VolatileIdentityIsRejected(string identity)
    {
        Assert.Throws<ArgumentException>(() => Policy(Track() with { Id = identity, NativeId = null }));
    }

    /// <summary>Builds one declared original video occurrence with non-square display geometry.</summary>
    private static DecodedMediaTrack Track()
    {
        return new DecodedMediaTrack("adapter-id", DecodedMediaKind.Video, "rawvideo", true,
            NativeIndex: 1, NativeId: "stream-one", Label: "Video", Revision: "1", Platform: "fixture",
            Video: new DecodedVideoFormat(4, 2, 8, 2, (2, 1)));
    }

    /// <summary>Creates the real policy from a self-consistent one-track catalog and optional changed decoding inputs.</summary>
    private static VideoPosterCachePolicy Policy(DecodedMediaTrack track, TimeSpan? origin = null,
        TimeSpan? duration = null, ThumbnailCacheKey? identity = null)
    {
        return DecodedVideoPosterCachePolicy.Create(
            identity ?? new ThumbnailCacheKey("decoder"u8), new DecodedMediaDescription([track],
                origin ?? TimeSpan.FromSeconds(2),
                duration ?? TimeSpan.FromSeconds(5), DecodedMediaSeekKind.Replay), track);
    }
}
