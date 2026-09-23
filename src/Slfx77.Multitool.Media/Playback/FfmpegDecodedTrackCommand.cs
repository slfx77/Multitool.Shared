using System.Diagnostics;
using System.Globalization;

namespace Slfx77.Multitool.Media.Playback;

/// <summary>Builds one selected-stream decoder with timestamped metadata emitted before its associated raw bytes.</summary>
internal static class FfmpegDecodedTrackCommand
{
    /// <summary>Preserves original timestamps and declared audio layout without seeking, frame-rate conversion or whole-file transcoding.</summary>
    /// <param name="ffmpegPath">The caller-selected FFmpeg executable.</param>
    /// <param name="inputPath">The borrowed immutable absolute local media path.</param>
    /// <param name="track">One discovered source stream; decoder support is verified only after packet priming.</param>
    /// <param name="maximumPacketBytes">The admitted raw packet budget.</param>
    /// <returns>A hidden process configuration using explicit argument boundaries.</returns>
    /// <exception cref="ArgumentException">A path, identity or budget is invalid.</exception>
    /// <exception cref="NotSupportedException">The selected category or required audio layout is unknown.</exception>
    /// <exception cref="InvalidDataException">Known video dimensions exceed the packet budget.</exception>
    internal static ProcessStartInfo Create(string ffmpegPath, string inputPath, FfmpegMediaProbeTrack track, int maximumPacketBytes)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(ffmpegPath);
        ArgumentException.ThrowIfNullOrWhiteSpace(inputPath);
        ArgumentNullException.ThrowIfNull(track);
        ArgumentOutOfRangeException.ThrowIfNegative(track.StreamIndex);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(maximumPacketBytes);
        if (!Path.IsPathFullyQualified(inputPath)) throw new ArgumentException("Decoded media requires an absolute local input path.", nameof(inputPath));
        if (track.CodecType is not ("video" or "audio")) throw new NotSupportedException("Only an explicitly selected audio or video stream can be decoded.");
        if (track.CodecType == "video" && track.Width is { } width && track.Height is { } height &&
            (width <= 0 || height <= 0 || (long)width * height > maximumPacketBytes / 4))
            throw new InvalidDataException("FFmpeg video dimensions exceed the decoded packet budget.");
        if (track.CodecType == "audio" && (track.SampleRate is not > 0 || track.Channels is not > 0))
            throw new NotSupportedException("FFmpeg PCM decoding requires a known positive source sample rate and channel count.");
        var info = new ProcessStartInfo(ffmpegPath)
        {
            UseShellExecute = false, CreateNoWindow = true, RedirectStandardOutput = true, RedirectStandardError = true
        };
        foreach (var argument in new[] { "-hide_banner", "-loglevel", "error", "-nostdin", "-copyts", "-threads", "1",
            "-filter_threads", "1", "-filter_complex_threads", "1" }) info.ArgumentList.Add(argument);
        info.ArgumentList.Add("-i");
        info.ArgumentList.Add(inputPath);
        info.ArgumentList.Add("-map");
        info.ArgumentList.Add("0:" + track.StreamIndex.ToString(CultureInfo.InvariantCulture));
        if (track.CodecType == "video")
        {
            foreach (var argument in new[] { "-fps_mode", "passthrough", "-enc_time_base", "demux", "-c:v", "rawvideo",
                "-threads:v", "1", "-pix_fmt", "rgba" }) info.ArgumentList.Add(argument);
        }
        else
        {
            foreach (var argument in new[] { "-c:a", "pcm_f32le", "-threads:a", "1", "-ar",
                track.SampleRate!.Value.ToString(CultureInfo.InvariantCulture), "-ac", track.Channels!.Value.ToString(CultureInfo.InvariantCulture) })
                info.ArgumentList.Add(argument);
        }
        info.ArgumentList.Add("-avoid_negative_ts");
        info.ArgumentList.Add("disabled");
        info.ArgumentList.Add("-f");
        info.ArgumentList.Add("tee");
        info.ArgumentList.Add("[f=framehash:hash=sha256]pipe:2|[f=" + (track.CodecType == "video" ? "rawvideo" : "f32le") + "]pipe:1");
        return info;
    }

    /// <summary>Recognizes only complete decoder-absence messages naming the selected codec or exact source stream.</summary>
    /// <param name="diagnostic">The process owner's bounded diagnostic snapshot.</param>
    /// <param name="track">The original selected stream metadata.</param>
    /// <returns>True for an exact known unavailable-decoder diagnostic; generic decode failures remain false.</returns>
    internal static bool IsDecoderUnavailable(string diagnostic, FfmpegMediaProbeTrack track)
    {
        var codec = track.CodecName;
        if (string.IsNullOrEmpty(codec) || !codec.All(value => char.IsAsciiLetterOrDigit(value) || value == '_')) return false;
        var first = "Decoding requested, but no decoder found for: " + codec;
        var second = "Decoder (codec " + codec + ") not found for input stream #0:" + track.StreamIndex.ToString(CultureInfo.InvariantCulture);
        foreach (var source in diagnostic.Split('\n'))
        {
            var line = source.Trim();
            // FFmpeg may prefix the message with one component identity and address.
            if (line.StartsWith('[') && line.IndexOf(']') is var end && end >= 0) line = line[(end + 1)..].TrimStart();
            if (line == first || line == second) return true;
        }
        return false;
    }
}
