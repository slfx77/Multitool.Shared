using Windows.Media.Core;
using Windows.Media.MediaProperties;
using Slfx77.Multitool.Core.Media;

namespace Slfx77.Multitool.WinUI.Playback;

/// <summary>
///     Copies native track metadata without converting per-kind collection positions into unrelated decoder stream
///     IDs.
/// </summary>
internal static class NativeMediaTrackCatalogEntry
{
    /// <summary>Copies an audio occurrence's original metadata and actual decoder support status.</summary>
    /// <param name="track">The retained native audio track.</param>
    /// <param name="id">Stable catalog occurrence identity.</param>
    /// <param name="index">The current index in MediaPlaybackItem.AudioTracks, never an FFmpeg absolute stream index.</param>
    /// <returns>The UI track and original Windows decoder status.</returns>
    internal static (DecodedMediaTrack Track, int Status) Audio(AudioTrack track, string id, int index)
    {
        var status = (int)track.SupportInfo.DecoderStatus;
        var encoding = track.GetEncodingProperties();
        var entry = Create(id, DecodedMediaKind.Audio, index, track.Id, track.Label, track.Language, encoding?.Subtype,
            status);
        if (encoding is { SampleRate: > 0, ChannelCount: > 0 } &&
            encoding.SampleRate <= int.MaxValue && encoding.ChannelCount <= int.MaxValue)
        {
            entry = entry with { Audio = new DecodedAudioFormat((int)encoding.SampleRate, (int)encoding.ChannelCount) };
        }

        return (entry, status);
    }

    /// <summary>Copies a video occurrence's original metadata and actual decoder support status.</summary>
    /// <param name="track">The retained native video track.</param>
    /// <param name="id">Stable catalog occurrence identity.</param>
    /// <param name="index">The current index in MediaPlaybackItem.VideoTracks, never an FFmpeg absolute stream index.</param>
    /// <returns>The UI track and original Windows decoder status.</returns>
    internal static (DecodedMediaTrack Track, int Status) Video(VideoTrack track, string id, int index)
    {
        var status = (int)track.SupportInfo.DecoderStatus;
        var encoding = track.GetEncodingProperties();
        var entry = Create(id, DecodedMediaKind.Video, index, track.Id, track.Label, track.Language, encoding?.Subtype,
            status);
        var profileReason = NativeVideoProfilePolicy.GetUnsupportedReason(
            encoding?.Subtype, encoding?.Width ?? 0, encoding?.Height ?? 0);
        if (entry.IsSupported && profileReason is not null)
        {
            entry = entry with { IsSupported = false, UnsupportedReason = profileReason };
        }

        return (entry with { Video = VideoFormat(encoding) }, status);
    }

    /// <summary>Retains source geometry for catalog correspondence without assuming decoded support or square pixels.</summary>
    /// <param name="encoding">The source encoding properties reported by the retained native track.</param>
    /// <returns>Exact representable geometry, or null when dimensions or aspect cannot be represented.</returns>
    private static DecodedVideoFormat? VideoFormat(VideoEncodingProperties? encoding)
    {
        if (encoding is not { Width: > 0 and <= int.MaxValue, Height: > 0 and <= int.MaxValue })
        {
            return null;
        }

        var width = (int)encoding.Width;
        var height = (int)encoding.Height;
        var aspect = encoding.PixelAspectRatio;
        (int Numerator, int Denominator)? pixelAspect = null;
        long displayWidth = width;
        long displayHeight = height;
        if (aspect is { Numerator: > 0, Denominator: > 0 })
        {
            var divisor = GreatestCommonDivisor(aspect.Numerator, aspect.Denominator);
            var numerator = aspect.Numerator / divisor;
            var denominator = aspect.Denominator / divisor;
            if (numerator > int.MaxValue || denominator > int.MaxValue)
            {
                return null;
            }

            pixelAspect = ((int)numerator, (int)denominator);
            displayWidth *= numerator;
            displayHeight *= denominator;
            if (displayWidth > int.MaxValue || displayHeight > int.MaxValue)
            {
                var displayDivisor = GreatestCommonDivisor(displayWidth, displayHeight);
                displayWidth /= displayDivisor;
                displayHeight /= displayDivisor;
                if (displayWidth > int.MaxValue || displayHeight > int.MaxValue)
                {
                    return null;
                }
            }
        }

        var rate = encoding.FrameRate;
        (int Numerator, int Denominator)? frameRate = rate is
            { Numerator: > 0 and <= int.MaxValue, Denominator: > 0 and <= int.MaxValue }
            ? ((int)rate.Numerator, (int)rate.Denominator)
            : null;
        return new DecodedVideoFormat(width, height, (int)displayWidth, (int)displayHeight, pixelAspect, frameRate);
    }

    /// <summary>Reduces positive native aspect values while retaining their exact ratio.</summary>
    private static long GreatestCommonDivisor(long left, long right)
    {
        while (right != 0)
        {
            (left, right) = (right, left % right);
        }

        return left;
    }

    /// <summary>
    ///     Represents explicit Windows support, retaining degradation and unknown future statuses without guessing codec
    ///     capability.
    /// </summary>
    /// <param name="id">The catalog occurrence identity.</param>
    /// <param name="kind">Its actual media kind.</param>
    /// <param name="index">Its per-kind native collection position.</param>
    /// <param name="nativeId">Original native identifier.</param>
    /// <param name="label">Original native label.</param>
    /// <param name="language">Original native language identity.</param>
    /// <param name="subtype">The actual native encoding subtype, when reported.</param>
    /// <param name="status">Actual Windows decoder status.</param>
    /// <returns>Immutable display metadata; no fallback, source admission or native opening-failure policy is applied.</returns>
    private static DecodedMediaTrack Create(string id, DecodedMediaKind kind, int index, string? nativeId,
        string? label, string? language, string? subtype, int status)
    {
        var reason = status switch
        {
            (int)MediaDecoderStatus.FullySupported or (int)MediaDecoderStatus.Degraded => null,
            (int)MediaDecoderStatus.UnsupportedSubtype => "Windows does not support this track's encoding subtype.",
            (int)MediaDecoderStatus.UnsupportedEncoderProperties =>
                "Windows does not support this track's encoding properties.",
            _ => FormattableString.Invariant($"Windows reported unrecognized decoder status {status} for this track.")
        };
        return new DecodedMediaTrack(id, kind, string.IsNullOrWhiteSpace(subtype) ? "unknown" : subtype,
            reason is null, reason, index, nativeId, label, language);
    }
}
