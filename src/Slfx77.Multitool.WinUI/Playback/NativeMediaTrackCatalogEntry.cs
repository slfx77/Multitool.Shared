using Slfx77.Multitool.Core.Media;
using Windows.Media.Core;

namespace Slfx77.Multitool.WinUI.Playback;

/// <summary>Copies native track metadata without converting per-kind collection positions into unrelated decoder stream IDs.</summary>
internal static class NativeMediaTrackCatalogEntry
{
    /// <summary>Copies an audio occurrence's original metadata and actual decoder support status.</summary>
    /// <param name="track">The retained native audio track.</param><param name="id">Stable catalog occurrence identity.</param>
    /// <param name="index">The current index in MediaPlaybackItem.AudioTracks, never an FFmpeg absolute stream index.</param>
    /// <returns>The UI track and original Windows decoder status.</returns>
    internal static (DecodedMediaTrack Track, int Status) Audio(AudioTrack track, string id, int index)
    {
        var status = (int)track.SupportInfo.DecoderStatus;
        var encoding = track.GetEncodingProperties();
        var entry = Create(id, DecodedMediaKind.Audio, index, track.Id, track.Label, track.Language, encoding?.Subtype, status);
        if (encoding is { SampleRate: > 0, ChannelCount: > 0 } &&
            encoding.SampleRate <= int.MaxValue && encoding.ChannelCount <= int.MaxValue)
            entry = entry with { Audio = new DecodedAudioFormat((int)encoding.SampleRate, (int)encoding.ChannelCount) };
        return (entry, status);
    }

    /// <summary>Copies a video occurrence's original metadata and actual decoder support status.</summary>
    /// <param name="track">The retained native video track.</param><param name="id">Stable catalog occurrence identity.</param>
    /// <param name="index">The current index in MediaPlaybackItem.VideoTracks, never an FFmpeg absolute stream index.</param>
    /// <returns>The UI track and original Windows decoder status.</returns>
    internal static (DecodedMediaTrack Track, int Status) Video(VideoTrack track, string id, int index)
    {
        var status = (int)track.SupportInfo.DecoderStatus;
        var encoding = track.GetEncodingProperties();
        return (Create(id, DecodedMediaKind.Video, index, track.Id, track.Label, track.Language, encoding?.Subtype, status), status);
    }

    /// <summary>Represents explicit Windows support, retaining degradation and unknown future statuses without guessing codec capability.</summary>
    /// <param name="id">The catalog occurrence identity.</param><param name="kind">Its actual media kind.</param>
    /// <param name="index">Its per-kind native collection position.</param><param name="nativeId">Original native identifier.</param>
    /// <param name="label">Original native label.</param><param name="language">Original native language identity.</param>
    /// <param name="subtype">The actual native encoding subtype, when reported.</param><param name="status">Actual Windows decoder status.</param>
    /// <returns>Immutable display metadata; no fallback, source admission or native opening-failure policy is applied.</returns>
    private static DecodedMediaTrack Create(string id, DecodedMediaKind kind, int index, string? nativeId,
        string? label, string? language, string? subtype, int status)
    {
        var reason = status switch
        {
            (int)MediaDecoderStatus.FullySupported or (int)MediaDecoderStatus.Degraded => null,
            (int)MediaDecoderStatus.UnsupportedSubtype => "Windows does not support this track's encoding subtype.",
            (int)MediaDecoderStatus.UnsupportedEncoderProperties => "Windows does not support this track's encoding properties.",
            _ => FormattableString.Invariant($"Windows reported unrecognized decoder status {status} for this track.")
        };
        return new DecodedMediaTrack(id, kind, string.IsNullOrWhiteSpace(subtype) ? "unknown" : subtype,
            reason is null, reason, NativeIndex: index, NativeId: nativeId, Label: label, Language: language);
    }
}
