using System.Text;
using Slfx77.Multitool.Core.Caching;
using Slfx77.Multitool.Core.Media;

namespace Slfx77.Multitool.Media.Video;

/// <summary>Combines admitted decoder identity with the selected original video occurrence and presentation recipe.</summary>
public static class DecodedVideoPosterCachePolicy
{
    private static readonly UTF8Encoding IdentityEncoding = new(false, true);

    /// <summary>Creates a bounded invariant policy before an independently owned session seeks or reads video.</summary>
    /// <param name="decoderIdentity">Complete actual pixel-decoder and external-dependency fingerprint.</param>
    /// <param name="description">Immutable original timeline and catalog from the admitted session.</param>
    /// <param name="selected">The supported video occurrence selected in that catalog.</param>
    /// <returns>
    ///     The decoder and selection policy; source bytes, asset occurrence and requested dimensions are added by
    ///     CachedVideoPoster.
    /// </returns>
    /// <exception cref="ArgumentException">
    ///     Selected identity, catalog membership, geometry or metadata is incomplete or
    ///     inconsistent.
    /// </exception>
    public static VideoPosterCachePolicy Create(ThumbnailCacheKey decoderIdentity,
        DecodedMediaDescription description, DecodedMediaTrack selected)
    {
        ArgumentNullException.ThrowIfNull(decoderIdentity);
        ArgumentNullException.ThrowIfNull(description);
        ArgumentNullException.ThrowIfNull(selected);
        if (description.Tracks is null || description.Tracks.Count is < 1 or > 256 ||
            description.Duration < TimeSpan.Zero ||
            description.Tracks.Count(track => track.Id == selected.Id) != 1 ||
            description.Tracks.Single(track => track.Id == selected.Id) != selected ||
            selected.Kind != DecodedMediaKind.Video || !selected.IsSupported || selected.Video is not { } video ||
            video.StoredWidth <= 0 || video.StoredHeight <= 0 || video.DisplayWidth <= 0 || video.DisplayHeight <= 0 ||
            selected.NativeIndex < 0 || string.IsNullOrWhiteSpace(selected.Codec))
        {
            throw new ArgumentException(
                "Poster persistence requires one supported original video occurrence and complete geometry.",
                nameof(selected));
        }

        var stableId = selected.NativeId ?? selected.Id;
        if (string.IsNullOrWhiteSpace(stableId) || stableId.StartsWith("native-item:", StringComparison.Ordinal) ||
            stableId[0] is '/' or '\\' || stableId.StartsWith("file:", StringComparison.OrdinalIgnoreCase) ||
            (stableId.Length >= 3 && char.IsAsciiLetter(stableId[0]) && stableId[1] == ':' &&
             stableId[2] is '/' or '\\'))
        {
            throw new ArgumentException("Poster persistence requires a stable original track identity.",
                nameof(selected));
        }

        if (selected.NativeId is not null && description.Tracks.Count(track => track.Kind == DecodedMediaKind.Video &&
                                                                               track.NativeId == selected.NativeId &&
                                                                               track.NativeIndex ==
                                                                               selected.NativeIndex) != 1)
        {
            throw new ArgumentException("The original video occurrence identity is ambiguous.", nameof(selected));
        }

        using var bytes = new MemoryStream();
        using (var writer = new BinaryWriter(bytes, IdentityEncoding, true))
        {
            writer.Write("Multitool.Poster.SelectedVideo.v1");
            writer.Write(selected.NativeId is not null);
            WriteText(writer, stableId);
            writer.Write(selected.NativeIndex.HasValue);
            if (selected.NativeIndex is { } nativeIndex)
            {
                writer.Write(nativeIndex);
            }

            WriteText(writer, selected.Codec);
            WriteText(writer, selected.Revision);
            WriteText(writer, selected.Platform);
            WriteText(writer, selected.Language);
            writer.Write(video.StoredWidth);
            writer.Write(video.StoredHeight);
            writer.Write(video.DisplayWidth);
            writer.Write(video.DisplayHeight);
            writer.Write(video.PixelAspect.HasValue);
            if (video.PixelAspect is { } aspect)
            {
                writer.Write(aspect.Numerator);
                writer.Write(aspect.Denominator);
            }

            writer.Write(description.TimelineOrigin.Ticks);
            writer.Write(description.Duration.HasValue);
            if (description.Duration is { } duration)
            {
                writer.Write(duration.Ticks);
            }

            writer.Write((int)description.SeekKind);
        }

        var selection = new ThumbnailCacheKey(bytes.GetBuffer().AsSpan(0, checked((int)bytes.Length)));
        return new VideoPosterCachePolicy("shared-decoded-video-v1", decoderIdentity.Digest, selection.Digest);
    }

    /// <summary>Length-prefixes bounded UTF-8 metadata while preserving null independently of empty source strings.</summary>
    private static void WriteText(BinaryWriter writer, string? value)
    {
        writer.Write(value is not null);
        if (value is null)
        {
            return;
        }

        if (IdentityEncoding.GetByteCount(value) > 4096)
        {
            throw new ArgumentException("Poster identity metadata exceeds the supported UTF-8 field bound.",
                nameof(value));
        }

        writer.Write(value);
    }
}
