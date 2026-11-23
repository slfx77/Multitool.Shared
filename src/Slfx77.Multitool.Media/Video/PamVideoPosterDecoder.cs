using System.Globalization;
using System.Text;
using Slfx77.Multitool.Core.Media;

namespace Slfx77.Multitool.Media.Video;

/// <summary>Reads one bounded FFmpeg PAM frame with explicit dimensions and straight RGBA bytes.</summary>
internal static class PamVideoPosterDecoder
{
    /// <summary>The maximum admitted ASCII header preceding one exact RGBA payload.</summary>
    internal const int MaximumHeaderBytes = 1024;

    /// <summary>Validates the PAM envelope before allocating independently owned poster pixels.</summary>
    /// <param name="payload">Exactly one PAM image produced by the selected frame operation.</param>
    /// <param name="maximumWidth">The positive requested width bound.</param>
    /// <param name="maximumHeight">The positive requested height bound.</param>
    /// <param name="cancellationToken">Cancels before parsing and before returning owned pixels.</param>
    /// <returns>One straight RGBA image within both caller bounds.</returns>
    /// <exception cref="InvalidDataException">The header, profile, dimensions or exact byte count is invalid.</exception>
    internal static DecodedImage Read(ReadOnlyMemory<byte> payload, int maximumWidth, int maximumHeight,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var data = payload.Span;
        var position = 0;
        if (Line(data, ref position) != "P7")
        {
            throw new InvalidDataException("Video poster output is not a PAM image.");
        }

        var fields = new Dictionary<string, string>(StringComparer.Ordinal);
        while (true)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var line = Line(data, ref position);
            if (line == "ENDHDR")
            {
                break;
            }

            var separator = line.IndexOf(' ');
            if (separator <= 0 || separator == line.Length - 1)
            {
                throw new InvalidDataException("Video poster PAM header contains an invalid field.");
            }

            if (!fields.TryAdd(line[..separator], line[(separator + 1)..]))
            {
                throw new InvalidDataException("Video poster PAM header contains duplicate fields.");
            }
        }

        if (fields.Count != 5 || !fields.TryGetValue("DEPTH", out var depth) || depth != "4" ||
            !fields.TryGetValue("MAXVAL", out var maximum) || maximum != "255" ||
            !fields.TryGetValue("TUPLTYPE", out var tuple) || tuple != "RGB_ALPHA")
        {
            throw new InvalidDataException("Video poster PAM output must contain eight-bit RGBA tuples.");
        }

        var width = Dimension(fields, "WIDTH", maximumWidth);
        var height = Dimension(fields, "HEIGHT", maximumHeight);
        var bytes = checked(width * height * 4);
        if (data.Length - position != bytes)
        {
            throw new InvalidDataException("Video poster PAM output has an incomplete or trailing pixel payload.");
        }

        cancellationToken.ThrowIfCancellationRequested();
        var pixels = data.Slice(position, bytes).ToArray();
        cancellationToken.ThrowIfCancellationRequested();
        return new DecodedImage(width, height, pixels);
    }

    /// <summary>Reads a complete ASCII line without looking beyond the fixed header budget.</summary>
    /// <param name="data">The complete PAM response.</param>
    /// <param name="position">The next header byte, advanced through LF.</param>
    /// <returns>The header text without LF or an optional preceding CR.</returns>
    /// <exception cref="InvalidDataException">The line is unterminated, non-ASCII or outside the header budget.</exception>
    private static string Line(ReadOnlySpan<byte> data, ref int position)
    {
        var end = Math.Min(data.Length, MaximumHeaderBytes);
        if (position >= end)
        {
            throw new InvalidDataException("Video poster PAM header exceeds its byte limit.");
        }

        var remaining = data[position..end];
        var newline = remaining.IndexOf((byte)'\n');
        if (newline < 0)
        {
            throw new InvalidDataException("Video poster PAM header has an unterminated line.");
        }

        var line = remaining[..newline];
        position += newline + 1;
        if (!line.IsEmpty && line[^1] == '\r')
        {
            line = line[..^1];
        }

        foreach (var value in line)
        {
            if (value < 0x20 || value > 0x7e)
            {
                throw new InvalidDataException("Video poster PAM header must contain printable ASCII.");
            }
        }

        return Encoding.ASCII.GetString(line);
    }

    /// <summary>Reads a positive integer dimension without accepting extra whitespace or values above the caller bound.</summary>
    /// <param name="fields">The unique header fields.</param>
    /// <param name="name">WIDTH or HEIGHT.</param>
    /// <param name="maximum">The caller's admitted dimension.</param>
    /// <returns>The positive dimension within the requested bound.</returns>
    /// <exception cref="InvalidDataException">The dimension is absent, invalid or too large.</exception>
    private static int Dimension(Dictionary<string, string> fields, string name, int maximum)
    {
        if (!fields.TryGetValue(name, out var text) || !int.TryParse(text, NumberStyles.None,
                CultureInfo.InvariantCulture,
                out var value) || value <= 0 || value > maximum || value > VideoPoster.MaximumDimension)
        {
            throw new InvalidDataException("Video poster PAM " + name + " exceeds the requested profile.");
        }

        return value;
    }
}
