using System.Diagnostics;
using System.Globalization;

namespace Slfx77.Multitool.Media.Playback;

/// <summary>Builds one selected-stream decoder with timestamped metadata emitted before its associated raw bytes.</summary>
internal static class FfmpegDecodedTrackCommand
{
    /// <summary>
    ///     Preserves original timestamps and declared audio layout without seeking, frame-rate conversion or whole-file
    ///     transcoding.
    /// </summary>
    /// <param name="ffmpegPath">The caller-selected FFmpeg executable.</param>
    /// <param name="inputPath">The borrowed immutable absolute local media path.</param>
    /// <param name="track">One discovered source stream; decoder support is verified only after packet priming.</param>
    /// <param name="maximumPacketBytes">The admitted raw packet budget.</param>
    /// <returns>A hidden process configuration using explicit argument boundaries.</returns>
    /// <exception cref="ArgumentException">A path, identity or budget is invalid.</exception>
    /// <exception cref="NotSupportedException">The selected category or required audio layout is unknown.</exception>
    /// <exception cref="InvalidDataException">Known video dimensions exceed the packet budget.</exception>
    internal static ProcessStartInfo Create(string ffmpegPath, string inputPath, FfmpegMediaProbeTrack track,
        int maximumPacketBytes)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(ffmpegPath);
        ArgumentException.ThrowIfNullOrWhiteSpace(inputPath);
        ArgumentNullException.ThrowIfNull(track);
        ArgumentOutOfRangeException.ThrowIfNegative(track.StreamIndex);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(maximumPacketBytes);
        if (!Path.IsPathFullyQualified(inputPath))
        {
            throw new ArgumentException("Decoded media requires an absolute local input path.", nameof(inputPath));
        }

        if (track.CodecType is not ("video" or "audio"))
        {
            throw new NotSupportedException("Only an explicitly selected audio or video stream can be decoded.");
        }

        if (track.CodecType == "video" && track.Width is { } width && track.Height is { } height &&
            (width <= 0 || height <= 0 || (long)width * height > maximumPacketBytes / 4))
        {
            throw new InvalidDataException("FFmpeg video dimensions exceed the decoded packet budget.");
        }

        if (track.CodecType == "audio" && (track.SampleRate is not > 0 || track.Channels is not > 0))
        {
            throw new NotSupportedException(
                "FFmpeg PCM decoding requires a known positive source sample rate and channel count.");
        }

        var info = new ProcessStartInfo(ffmpegPath)
        {
            UseShellExecute = false, CreateNoWindow = true, RedirectStandardOutput = true, RedirectStandardError = true
        };
        foreach (var argument in new[]
                 {
                     "-hide_banner", "-loglevel", "error", "-nostdin", "-copyts", "-threads", "1",
                     "-filter_threads", "1", "-filter_complex_threads", "1"
                 })
        {
            info.ArgumentList.Add(argument);
        }

        info.ArgumentList.Add("-i");
        info.ArgumentList.Add(inputPath);
        info.ArgumentList.Add("-map");
        info.ArgumentList.Add("0:" + track.StreamIndex.ToString(CultureInfo.InvariantCulture));
        if (track.CodecType == "video")
        {
            foreach (var argument in new[]
                     {
                         "-fps_mode", "passthrough", "-enc_time_base", "demux", "-c:v", "rawvideo",
                         "-threads:v", "1", "-pix_fmt", "rgba"
                     })
            {
                info.ArgumentList.Add(argument);
            }
        }
        else
        {
            foreach (var argument in new[]
                     {
                         "-c:a", "pcm_f32le", "-threads:a", "1", "-ar",
                         track.SampleRate!.Value.ToString(CultureInfo.InvariantCulture), "-ac",
                         track.Channels!.Value.ToString(CultureInfo.InvariantCulture)
                     })
            {
                info.ArgumentList.Add(argument);
            }
        }

        info.ArgumentList.Add("-avoid_negative_ts");
        info.ArgumentList.Add("disabled");
        info.ArgumentList.Add("-f");
        info.ArgumentList.Add("tee");
        info.ArgumentList.Add("[f=framehash:hash=sha256]pipe:2|[f=" +
                              (track.CodecType == "video" ? "rawvideo" : "f32le") + "]pipe:1");
        return info;
    }

    /// <summary>Recognizes complete decoder-absence messages naming the selected codec or exact source stream.</summary>
    /// <param name="diagnostic">The process owner's bounded diagnostic snapshot.</param>
    /// <param name="track">The original selected stream metadata.</param>
    /// <returns>True for an exact known unavailable-decoder diagnostic; generic decode failures remain false.</returns>
    internal static bool IsDecoderUnavailable(string diagnostic, FfmpegMediaProbeTrack track)
    {
        ArgumentNullException.ThrowIfNull(diagnostic);
        ArgumentNullException.ThrowIfNull(track);
        if (track.StreamIndex < 0 || track.CodecType is not ("audio" or "video"))
        {
            return false;
        }

        var codec = track.CodecName;
        var unknown = string.IsNullOrEmpty(codec) || codec is "none" or "unknown";
        if (!unknown && !codec!.All(value => char.IsAsciiLetterOrDigit(value) || value == '_'))
        {
            return false;
        }

        const string modernPrefix = "Decoding requested, but no decoder found for: ";
        const string legacyPrefix = "Decoder (codec ";
        var legacySuffix = ") not found for input stream #0:" +
                           track.StreamIndex.ToString(CultureInfo.InvariantCulture);
        foreach (var source in diagnostic.Split('\n'))
        {
            var line = DiagnosticLine(source, out var component);
            if (line.StartsWith(modernPrefix, StringComparison.Ordinal))
            {
                var reportedCodec = line[modernPrefix.Length..];
                if (!MatchesCodec(reportedCodec, codec, unknown))
                {
                    continue;
                }

                var selectedComponent = (track.CodecType == "video" ? "vist" : "aist") + "#0:" +
                                        track.StreamIndex.ToString(CultureInfo.InvariantCulture) + "/" + reportedCodec;
                if (component == selectedComponent || (!unknown &&
                                                       !component.StartsWith("vist#", StringComparison.Ordinal) &&
                                                       !component.StartsWith("aist#", StringComparison.Ordinal)))
                {
                    return true;
                }
            }
            else if (line.StartsWith(legacyPrefix, StringComparison.Ordinal) &&
                     line.EndsWith(legacySuffix, StringComparison.Ordinal))
            {
                var reportedCodec = line[legacyPrefix.Length..^legacySuffix.Length];
                if (MatchesCodec(reportedCodec, codec, unknown))
                {
                    return true;
                }
            }
        }

        return false;
    }

    /// <summary>Identifies an explicitly missing component required by this selected-track transport command.</summary>
    /// <param name="diagnostic">Bounded original FFmpeg stderr, interpreted only before any framehash protocol data.</param>
    /// <param name="track">The selected category, used to admit only its required raw encoder and muxer.</param>
    /// <param name="capability">A stable encoder, muxer or option identifier when absence is proven.</param>
    /// <returns>
    ///     True only for complete missing-component diagnostics; malformed packets, bad dimensions and generic option
    ///     errors remain false.
    /// </returns>
    internal static bool TryGetUnavailableTransport(string diagnostic, FfmpegMediaProbeTrack track,
        out string? capability)
    {
        ArgumentNullException.ThrowIfNull(diagnostic);
        ArgumentNullException.ThrowIfNull(track);
        capability = null;
        if (track.CodecType is not ("audio" or "video"))
        {
            return false;
        }

        var optionParsingFailed = diagnostic.Split('\n').Any(source =>
            DiagnosticLine(source, out _) == "Error splitting the argument list: Option not found");
        foreach (var source in diagnostic.Split('\n'))
        {
            var line = DiagnosticLine(source, out _);
            if (TryQuotedValue(line, "Unknown encoder '", "'", out var encoder) &&
                encoder == (track.CodecType == "video" ? "rawvideo" : "pcm_f32le"))
            {
                capability = "encoder:" + encoder;
            }
            else if (TryQuotedValue(line, "Requested output format '", "' is not known.", out var muxer) &&
                     (muxer is "tee" or "framehash" || muxer == (track.CodecType == "video" ? "rawvideo" : "f32le")))
            {
                capability = "muxer:" + muxer;
            }
            else if (optionParsingFailed && TryQuotedValue(line, "Unrecognized option '", "'.", out var option) &&
                     IsRequiredOption(option, track.CodecType))
            {
                capability = "option:" + option;
            }
            else if (track.CodecType == "video" && line == "Invalid time base: demux")
            {
                capability = "option:enc_time_base=demux";
            }

            if (capability != null)
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>Matches a recognized codec exactly, allowing FFmpeg's none/unknown names only for unknown probe metadata.</summary>
    /// <param name="reported">The complete codec identifier from an absence diagnostic.</param>
    /// <param name="expected">The original probe identifier.</param>
    /// <param name="unknown">Whether probing left the codec unknown.</param>
    /// <returns>Whether the diagnostic names this codec.</returns>
    private static bool MatchesCodec(string reported, string? expected, bool unknown)
    {
        return unknown ? reported is "none" or "unknown" : reported == expected;
    }

    /// <summary>Removes one FFmpeg component/address prefix while preserving its identity for selected-stream checks.</summary>
    /// <param name="source">One complete diagnostic line.</param>
    /// <param name="component">The component before its optional address.</param>
    /// <returns>The remaining complete message, without trimming any interior content.</returns>
    private static string DiagnosticLine(string source, out string component)
    {
        var line = source.Trim();
        component = string.Empty;
        if (line.StartsWith('[') && line.IndexOf(']') is var end && end > 0)
        {
            component = line[1..end];
            var address = component.IndexOf(" @ ", StringComparison.Ordinal);
            if (address >= 0)
            {
                component = component[..address];
            }

            line = line[(end + 1)..].TrimStart();
        }

        return line;
    }

    /// <summary>Extracts an exact quoted diagnostic argument without accepting prefixes, suffixes or embedded messages.</summary>
    /// <param name="line">The complete message.</param>
    /// <param name="prefix">Its required prefix.</param>
    /// <param name="suffix">Its required suffix.</param>
    /// <param name="value">The exact interior argument, if matched.</param>
    /// <returns>Whether the complete message uses the required grammar.</returns>
    private static bool TryQuotedValue(string line, string prefix, string suffix, out string value)
    {
        value = string.Empty;
        if (line.Length <= prefix.Length + suffix.Length || !line.StartsWith(prefix, StringComparison.Ordinal) ||
            !line.EndsWith(suffix, StringComparison.Ordinal))
        {
            return false;
        }

        value = line[prefix.Length..^suffix.Length];
        return true;
    }

    /// <summary>Restricts unavailable-option fallthrough to options actually emitted by this selected-track command.</summary>
    /// <param name="option">The exact option name without a leading dash.</param>
    /// <param name="kind">The selected media category.</param>
    /// <returns>Whether this command requires the named option.</returns>
    private static bool IsRequiredOption(string option, string kind)
    {
        return option is "hide_banner" or "loglevel" or "nostdin" or "copyts" or "threads" or "filter_threads" or
                   "filter_complex_threads" or "i" or "map" or "avoid_negative_ts" or "f" ||
               (kind == "video"
                   ? option is "fps_mode" or "enc_time_base" or "c:v" or "threads:v" or "pix_fmt"
                   : option is "c:a" or "threads:a" or "ar" or "ac");
    }
}
