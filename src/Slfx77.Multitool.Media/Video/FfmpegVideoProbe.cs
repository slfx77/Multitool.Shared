using System.Diagnostics;
using System.Globalization;
using System.Numerics;
using System.Text.Json;
using Slfx77.Multitool.Media.Processes;

namespace Slfx77.Multitool.Media.Video;

/// <summary>Probes one owned seekable input through bounded binary output and explicit first-video selection.</summary>
public static class FfmpegVideoProbe
{
    /// <summary>The maximum retained UTF-8 probe response, independent of bounded stderr diagnostics.</summary>
    public const int MaximumJsonBytes = 64 * 1024;

    /// <summary>Obtains only the metadata needed to select and bound one video poster.</summary>
    /// <param name="executablePath">The caller-resolved absolute ffprobe executable path.</param>
    /// <param name="input">A caller-owned private snapshot retained until this operation completes.</param>
    /// <param name="cancellationToken">Cancels process execution and parsing with the original caller identity.</param>
    /// <returns>The selected video metadata, or null when the input has no video stream.</returns>
    /// <exception cref="InvalidDataException">The probe fails, exceeds its output cap, or emits invalid metadata.</exception>
    /// <exception cref="OperationCanceledException">The caller cancels probing or parsing.</exception>
    public static async ValueTask<FfmpegVideoProbeResult?> ReadAsync(string executablePath,
        MediaProcessInputFile input, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        ArgumentNullException.ThrowIfNull(input);
        var start = CreateStartInfo(executablePath);
        foreach (var argument in new[]
                 {
                     "-v", "error", "-select_streams", "v:0", "-show_entries",
                     "stream=index,width,height,duration:format=duration", "-of", "json", input.Path
                 })
        {
            start.ArgumentList.Add(argument);
        }

        var result = await MediaProcessRunner.RunAsync(start,
                new MediaProcessOptions(MaximumJsonBytes, diagnosticName: "Video probe"), cancellationToken)
            .ConfigureAwait(false);
        cancellationToken.ThrowIfCancellationRequested();
        if (result.ExitCode != 0)
        {
            throw new InvalidDataException($"Video probe exited with code {result.ExitCode}. {result.StandardError}");
        }

        return Parse(result.StandardOutput, cancellationToken);
    }

    /// <summary>Parses the selected metadata without reflection, unbounded strings or floating-point duration rounding.</summary>
    /// <param name="utf8">The complete bounded UTF-8 JSON response from the first-video probe.</param>
    /// <param name="cancellationToken">Cancels before and after the bounded parse.</param>
    /// <returns>The sole selected stream, or null when its array is empty.</returns>
    /// <exception cref="InvalidDataException">The envelope, selected stream or duration is invalid.</exception>
    internal static FfmpegVideoProbeResult? Parse(ReadOnlyMemory<byte> utf8,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (utf8.IsEmpty || utf8.Length > MaximumJsonBytes)
        {
            throw new InvalidDataException("Video probe JSON is empty or exceeds its byte limit.");
        }

        try
        {
            using var document = JsonDocument.Parse(utf8, new JsonDocumentOptions { MaxDepth = 8 });
            var root = document.RootElement;
            if (root.ValueKind != JsonValueKind.Object || !Property(root, "streams", out var streams) ||
                streams.ValueKind != JsonValueKind.Array || streams.GetArrayLength() > 1)
            {
                throw new InvalidDataException("Video probe must identify one selected-video array.");
            }

            cancellationToken.ThrowIfCancellationRequested();
            if (streams.GetArrayLength() == 0)
            {
                return null;
            }

            var stream = streams[0];
            if (stream.ValueKind != JsonValueKind.Object)
            {
                throw new InvalidDataException("Video probe stream metadata must be an object.");
            }

            var index = Integer(stream, "index");
            var width = Integer(stream, "width");
            var height = Integer(stream, "height");
            if (index < 0 || width <= 0 || height <= 0 || (long)width * height > VideoPoster.MaximumSourcePixels)
            {
                throw new InvalidDataException(
                    "Video probe stream identity or dimensions exceed the admitted profile.");
            }

            var duration = Duration(stream);
            if (Property(root, "format", out var format))
            {
                if (format.ValueKind != JsonValueKind.Object)
                {
                    throw new InvalidDataException("Video probe container metadata must be an object.");
                }

                var containerDuration = Duration(format);
                duration ??= containerDuration;
            }

            cancellationToken.ThrowIfCancellationRequested();
            return new FfmpegVideoProbeResult(index, width, height, duration);
        }
        catch (JsonException error)
        {
            cancellationToken.ThrowIfCancellationRequested();
            throw new InvalidDataException("Video probe emitted invalid bounded JSON.", error);
        }
    }

    /// <summary>Reads one integral metadata field without accepting rounded or string-encoded indices and dimensions.</summary>
    /// <param name="element">The stream object.</param>
    /// <param name="name">The requested machine field.</param>
    /// <returns>The exact signed 32-bit integer; admission applies its semantic bounds separately.</returns>
    /// <exception cref="InvalidDataException">The field is missing, duplicated or not an integer.</exception>
    private static int Integer(JsonElement element, string name)
    {
        if (!Property(element, name, out var value) || value.ValueKind != JsonValueKind.Number ||
            !value.TryGetInt32(out var number))
        {
            throw new InvalidDataException("Video probe omitted a valid " + name + ".");
        }

        return number;
    }

    /// <summary>Reads decimal seconds with explicit unavailable values and floor-to-tick conversion.</summary>
    /// <param name="element">The stream or container metadata object.</param>
    /// <returns>A nonnegative representable duration, or null for absent, null or N/A metadata.</returns>
    /// <exception cref="InvalidDataException">A supplied duration is invalid, negative or outside TimeSpan bounds.</exception>
    private static TimeSpan? Duration(JsonElement element)
    {
        if (!Property(element, "duration", out var value) || value.ValueKind == JsonValueKind.Null)
        {
            return null;
        }

        var text = value.ValueKind == JsonValueKind.String ? value.GetString() :
            value.ValueKind == JsonValueKind.Number ? value.GetRawText() : null;
        if (text == "N/A")
        {
            return null;
        }

        if (text is null || text.Length == 0 || text.Length > 64)
        {
            throw new InvalidDataException("Video probe duration is invalid or outside the supported range.");
        }

        return TimeSpan.FromTicks(DurationTicks(text));
    }

    /// <summary>Converts bounded decimal seconds to ticks exactly, without rounding or negative underflow.</summary>
    /// <param name="text">One nonempty numeric string of at most 64 characters.</param>
    /// <returns>The nonnegative tick count after exact floor division.</returns>
    /// <exception cref="InvalidDataException">The grammar, sign or resulting duration is invalid.</exception>
    internal static long DurationTicks(string text)
    {
        Span<char> digits = stackalloc char[64];
        var digitCount = 0;
        var fractionalDigits = 0;
        var position = 0;
        var negative = text[0] == '-';
        if (text[0] is '+' or '-')
        {
            position++;
        }

        var point = false;
        while (position < text.Length && text[position] is not 'e' and not 'E')
        {
            var character = text[position++];
            if (character == '.' && !point)
            {
                point = true;
                continue;
            }

            if (character is < '0' or > '9')
            {
                throw new InvalidDataException("Video probe duration contains invalid decimal syntax.");
            }

            digits[digitCount++] = character;
            if (point)
            {
                fractionalDigits++;
            }
        }

        if (digitCount == 0)
        {
            throw new InvalidDataException("Video probe duration has no decimal digits.");
        }

        var exponent = 0;
        if (position < text.Length)
        {
            position++;
            var exponentNegative = position < text.Length && text[position] == '-';
            if (position < text.Length && text[position] is '+' or '-')
            {
                position++;
            }

            var firstExponentDigit = position;
            while (position < text.Length)
            {
                var character = text[position++];
                if (character is < '0' or > '9')
                {
                    throw new InvalidDataException("Video probe duration contains an invalid exponent.");
                }

                // A 64-digit mantissa cannot offset an exponent magnitude of 1000.
                exponent = Math.Min(1000, exponent * 10 + character - '0');
            }

            if (position == firstExponentDigit)
            {
                throw new InvalidDataException("Video probe duration has no exponent digits.");
            }

            if (exponentNegative)
            {
                exponent = -exponent;
            }
        }

        var mantissa = BigInteger.Parse(digits[..digitCount], NumberStyles.None, CultureInfo.InvariantCulture);
        if (negative && mantissa != BigInteger.Zero)
        {
            throw new InvalidDataException("Video probe duration cannot be negative.");
        }

        if (mantissa == BigInteger.Zero)
        {
            return 0;
        }

        var significantStart = 0;
        while (digits[significantStart] == '0')
        {
            significantStart++;
        }

        var power = exponent - fractionalDigits + 7;
        var resultDigits = digitCount - significantStart + power;
        if (resultDigits <= 0)
        {
            return 0;
        }

        if (resultDigits > 19)
        {
            throw new InvalidDataException("Video probe duration exceeds the supported tick range.");
        }

        var ticks = power >= 0 ? mantissa * BigInteger.Pow(10, power) : mantissa / BigInteger.Pow(10, -power);
        if (ticks > long.MaxValue)
        {
            throw new InvalidDataException("Video probe duration exceeds the supported tick range.");
        }

        return (long)ticks;
    }

    /// <summary>Obtains a unique known property without silently selecting one of two conflicting values.</summary>
    /// <param name="element">A validated object.</param>
    /// <param name="name">The exact machine field name.</param>
    /// <param name="value">The borrowed field value, or default when absent.</param>
    /// <returns>Whether the field occurs exactly once.</returns>
    /// <exception cref="InvalidDataException">The requested field appears more than once.</exception>
    private static bool Property(JsonElement element, string name, out JsonElement value)
    {
        value = default;
        var found = false;
        foreach (var property in element.EnumerateObject())
        {
            if (!property.NameEquals(name))
            {
                continue;
            }

            if (found)
            {
                throw new InvalidDataException("Video probe contains a duplicate " + name + ".");
            }

            found = true;
            value = property.Value;
        }

        return found;
    }

    /// <summary>Creates an owned-pipe invocation from an absolute caller-resolved executable, without a shell.</summary>
    /// <param name="executablePath">The exact absolute executable path.</param>
    /// <returns>A configuration with bounded-capture-compatible redirection and literal argument storage.</returns>
    /// <exception cref="ArgumentException">The path is empty or not fully qualified.</exception>
    internal static ProcessStartInfo CreateStartInfo(string executablePath)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(executablePath);
        if (!Path.IsPathFullyQualified(executablePath))
        {
            throw new ArgumentException("A media executable path must be fully qualified.", nameof(executablePath));
        }

        return new ProcessStartInfo(executablePath)
        {
            UseShellExecute = false,
            CreateNoWindow = true,
            RedirectStandardError = true,
            RedirectStandardOutput = true
        };
    }
}
