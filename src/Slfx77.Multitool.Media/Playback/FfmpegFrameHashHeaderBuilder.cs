using System.Globalization;

namespace Slfx77.Multitool.Media.Playback;

/// <summary>Admits the fixed version-two header fields for one selected raw decoded stream.</summary>
internal sealed class FfmpegFrameHashHeaderBuilder
{
    private readonly Dictionary<string, string> _fields = new(StringComparer.Ordinal);

    /// <summary>Retains one known bounded field and rejects duplicates, unknown semantics and multiple streams.</summary>
    /// <param name="line">A complete trimmed framehash comment line before the column declaration.</param>
    /// <exception cref="InvalidDataException">The header is malformed or repeated.</exception>
    /// <exception cref="NotSupportedException">The header describes an unrepresented field or stream.</exception>
    internal void Add(string line)
    {
        var colon = line.IndexOf(':');
        if (colon < 2)
        {
            throw new InvalidDataException("FFmpeg framehash header requires a named value.");
        }

        var key = line[1..colon].Trim();
        var value = line[(colon + 1)..].Trim();
        if (value.Length == 0)
        {
            throw new InvalidDataException("FFmpeg framehash header value is empty.");
        }

        if (key is not ("format" or "version" or "hash" or "software" or "tb 0" or "media_type 0" or "codec_id 0" or
            "dimensions 0" or "sar 0" or "sample_rate 0" or "channel_layout 0" or "channel_layout_name 0"))
        {
            throw new NotSupportedException("FFmpeg framehash header field is not represented: " + key);
        }

        if (!_fields.TryAdd(key, value))
        {
            throw new InvalidDataException("FFmpeg framehash header field is repeated: " + key);
        }
    }

    /// <summary>Validates the final format once before packet callbacks can publish metadata.</summary>
    /// <param name="maximumPacketBytes">The process owner's maximum decoded packet budget.</param>
    /// <returns>An immutable admitted stream description.</returns>
    /// <exception cref="InvalidDataException">Required fields, numeric limits or media-specific fields conflict.</exception>
    /// <exception cref="NotSupportedException">The version, hash or decoded codec is unsupported.</exception>
    internal FfmpegFrameHashHeader Build(int maximumPacketBytes)
    {
        if (Required("format") != "frame checksums" || Required("version") != "2" || Required("hash") != "SHA256")
        {
            throw new NotSupportedException("FFmpeg framehash requires version two with SHA256 packet hashes.");
        }

        var (numerator, denominator) = Pair(Required("tb 0"), '/', false);
        var media = Required("media_type 0");
        var codec = Required("codec_id 0");
        if (media == "video" && codec == "rawvideo")
        {
            if (_fields.ContainsKey("sample_rate 0") || _fields.ContainsKey("channel_layout 0") ||
                _fields.ContainsKey("channel_layout_name 0"))
            {
                throw new InvalidDataException("FFmpeg video framehash contains audio fields.");
            }

            var (width, height) = Pair(Required("dimensions 0"), 'x', false);
            if ((long)width * height > maximumPacketBytes / 4)
            {
                throw new InvalidDataException("FFmpeg RGBA dimensions exceed the decoded packet budget.");
            }

            (int? aspectNumerator, int? aspectDenominator) = (null, null);
            if (_fields.TryGetValue("sar 0", out var aspect))
            {
                var pair = Pair(aspect, '/', true);
                aspectNumerator = pair.First;
                aspectDenominator = pair.Second;
            }

            return new FfmpegFrameHashHeader(numerator, denominator, media, codec, width, height, null, null,
                aspectNumerator, aspectDenominator);
        }

        if (media == "audio" && codec == "pcm_f32le")
        {
            if (_fields.ContainsKey("dimensions 0") || _fields.ContainsKey("sar 0"))
            {
                throw new InvalidDataException("FFmpeg audio framehash contains video fields.");
            }

            var sampleRate = Positive(Required("sample_rate 0"));
            var hasOld = _fields.TryGetValue("channel_layout 0", out var oldLayout);
            var hasName = _fields.TryGetValue("channel_layout_name 0", out var namedLayout);
            if (hasOld && hasName)
            {
                throw new InvalidDataException("FFmpeg audio framehash has conflicting layout fields.");
            }

            return new FfmpegFrameHashHeader(numerator, denominator, media, codec, null, null, sampleRate,
                namedLayout ?? oldLayout, null, null);
        }

        throw new NotSupportedException("FFmpeg framehash requires a single rawvideo RGBA or pcm_f32le stream.");
    }

    /// <summary>Reads an already bounded required header value.</summary>
    /// <param name="key">The invariant field name.</param>
    /// <returns>The exact trimmed source value.</returns>
    private string Required(string key)
    {
        return _fields.TryGetValue(key, out var value)
            ? value
            : throw new InvalidDataException("FFmpeg framehash header is missing " + key + ".");
    }

    /// <summary>Parses one positive integer pair without locale-dependent separators or implicit defaults.</summary>
    /// <param name="text">The complete dimensions or rational value.</param>
    /// <param name="separator">The required separator.</param>
    /// <param name="allowZeroNumerator">True only for an unspecified sample aspect.</param>
    /// <returns>The two admitted integers.</returns>
    private static (int First, int Second) Pair(string text, char separator, bool allowZeroNumerator)
    {
        var split = text.IndexOf(separator);
        if (split <= 0 || split == text.Length - 1 || text.LastIndexOf(separator) != split ||
            !int.TryParse(text.AsSpan(0, split), NumberStyles.None, CultureInfo.InvariantCulture, out var first) ||
            first < (allowZeroNumerator ? 0 : 1))
        {
            throw new InvalidDataException("FFmpeg framehash has an invalid rational or dimensions field.");
        }

        return (first, Positive(text[(split + 1)..]));
    }

    /// <summary>Parses a positive integer using invariant decimal digits.</summary>
    /// <param name="text">The complete numeric field.</param>
    /// <returns>The positive value.</returns>
    private static int Positive(string text)
    {
        return int.TryParse(text, NumberStyles.None, CultureInfo.InvariantCulture, out var value) && value > 0
            ? value
            : throw new InvalidDataException("FFmpeg framehash requires a positive integer.");
    }
}
