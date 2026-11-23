using System.Diagnostics;
using System.Globalization;
using System.Text.Json;
using Slfx77.Multitool.Media.Processes;
using Slfx77.Multitool.Media.Video;

namespace Slfx77.Multitool.Media.Playback;

/// <summary>Reads bounded all-stream metadata from an explicit ffprobe executable without selecting a decoder.</summary>
public static class FfmpegMediaProbe
{
    /// <summary>Maximum retained UTF-8 metadata; media payloads are never captured by this probe.</summary>
    public const int MaximumJsonBytes = 1024 * 1024;

    /// <summary>Maximum detected streams admitted by one probe response.</summary>
    public const int MaximumStreams = 256;

    /// <summary>Maximum length of one retained machine metadata string.</summary>
    public const int MaximumMetadataTextCharacters = 256;

    /// <summary>Probes a caller-retained immutable local file and drains the process before returning.</summary>
    /// <param name="ffprobePath">Explicit fully qualified ffprobe executable; no tool discovery or installation occurs.</param>
    /// <param name="borrowedImmutableInputPath">Fully qualified immutable input retained by the caller through completion.</param>
    /// <param name="cancellationToken">Cancels execution and parsing; callers supply any overall deadline through this token.</param>
    /// <returns>Detected streams and nullable timing, without asserting that an installed decoder supports a recognized codec.</returns>
    /// <exception cref="InvalidDataException">
    ///     The process fails or metadata exceeds limits or violates the declared field
    ///     grammar.
    /// </exception>
    /// <exception cref="OperationCanceledException">The caller cancels probing or parsing.</exception>
    public static async ValueTask<FfmpegMediaProbeResult> ReadAsync(string ffprobePath,
        string borrowedImmutableInputPath, CancellationToken cancellationToken = default)
    {
        var result = await RunAsync(ffprobePath, borrowedImmutableInputPath, false,
            cancellationToken).ConfigureAwait(false);
        return InterpretResult(result, false, cancellationToken)!;
    }

    /// <summary>Attempts recognition while allowing another codec provider to inspect an explicitly unrecognized input.</summary>
    /// <param name="ffprobePath">Explicit fully qualified ffprobe executable; no discovery or installation occurs.</param>
    /// <param name="borrowedImmutableInputPath">
    ///     The caller-retained immutable file, opened for read access before invoking
    ///     ffprobe.
    /// </param>
    /// <param name="cancellationToken">Cancels file admission, execution or parsing; operational failures remain errors.</param>
    /// <returns>
    ///     Recognized metadata, or null only for an explicit unrecognized-format diagnostic with valid JSON and no
    ///     detected streams.
    /// </returns>
    /// <remarks>
    ///     A null result does not prove that the input is valid: malformed unknown containers may also be unrecognized.
    ///     Nonzero exits with recognized streams, malformed JSON, missing files, access errors and cancellation never become
    ///     null.
    /// </remarks>
    /// <exception cref="InvalidDataException">
    ///     Probe output is malformed, oversized, or fails without the admitted
    ///     unrecognized-input evidence.
    /// </exception>
    public static async ValueTask<FfmpegMediaProbeResult?> TryReadAsync(string ffprobePath,
        string borrowedImmutableInputPath, CancellationToken cancellationToken = default)
    {
        var result = await RunAsync(ffprobePath, borrowedImmutableInputPath, true,
            cancellationToken).ConfigureAwait(false);
        return InterpretResult(result, true, cancellationToken);
    }

    /// <summary>
    ///     Executes the shared probe profile and optionally verifies readable immutable-file access before process
    ///     creation.
    /// </summary>
    /// <param name="ffprobePath">The exact executable path.</param>
    /// <param name="inputPath">The borrowed input path.</param>
    /// <param name="verifyInputAccess">Whether a read/share-read handle must remain open through process retirement.</param>
    /// <param name="cancellationToken">Cancels admission and the owned process.</param>
    /// <returns>The completed bounded process result.</returns>
    private static async ValueTask<MediaProcessResult> RunAsync(string ffprobePath, string inputPath,
        bool verifyInputAccess, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var start = CreateStartInfo(ffprobePath, inputPath);
        using var retainedRead = verifyInputAccess
            ? File.Open(inputPath, FileMode.Open, FileAccess.Read, FileShare.Read)
            : null;
        cancellationToken.ThrowIfCancellationRequested();
        return await MediaProcessRunner.RunAsync(start,
                new MediaProcessOptions(MaximumJsonBytes, diagnosticName: "Media probe"), cancellationToken)
            .ConfigureAwait(false);
    }

    /// <summary>Interprets process status without hiding recognized-stream errors behind a codec fallback.</summary>
    /// <param name="result">The completed process output.</param>
    /// <param name="allowUnrecognized">Whether explicit absent recognition can return null.</param>
    /// <param name="cancellationToken">Cancels interpretation with caller identity.</param>
    /// <returns>Parsed metadata or an admitted absence of recognition.</returns>
    /// <exception cref="InvalidDataException">The process fails without complete unrecognized-input evidence.</exception>
    internal static FfmpegMediaProbeResult? InterpretResult(MediaProcessResult result, bool allowUnrecognized,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(result);
        cancellationToken.ThrowIfCancellationRequested();
        if (result.ExitCode == 0)
        {
            return Parse(result.StandardOutput, cancellationToken);
        }

        if (allowUnrecognized && HasUnrecognizedDiagnostic(result.StandardError) &&
            HasNoRecognizedStreams(result.StandardOutput, cancellationToken))
        {
            return null;
        }

        throw new InvalidDataException($"Media probe exited with code {result.ExitCode}. {result.StandardError}");
    }

    /// <summary>
    ///     Recognizes ffprobe's single invariant unrecognized-input diagnostic without swallowing unrelated operational
    ///     messages.
    /// </summary>
    /// <param name="diagnostic">The bounded original stderr text.</param>
    /// <returns>Whether stderr contains only the exact standalone or path-prefixed recognition failure.</returns>
    private static bool HasUnrecognizedDiagnostic(string diagnostic)
    {
        const string message = "Invalid data found when processing input";
        var text = diagnostic.AsSpan().Trim();
        if (text.IndexOfAny('\r', '\n') >= 0)
        {
            return false;
        }

        return text.SequenceEqual(message) || text.EndsWith(": " + message, StringComparison.Ordinal);
    }

    /// <summary>Accepts only bounded valid object JSON with absent or empty streams after an explicit recognition failure.</summary>
    /// <param name="utf8">The completed bounded response.</param>
    /// <param name="cancellationToken">Cancels before and after parsing.</param>
    /// <returns>Whether no stream was recognized; malformed envelopes and metadata remain failures.</returns>
    /// <exception cref="InvalidDataException">JSON or supplied envelope/timing fields are malformed.</exception>
    private static bool HasNoRecognizedStreams(ReadOnlyMemory<byte> utf8, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (utf8.IsEmpty || utf8.Length > MaximumJsonBytes)
        {
            throw new InvalidDataException("Unrecognized media probe JSON is empty or exceeds its byte limit.");
        }

        try
        {
            using var document = JsonDocument.Parse(utf8, new JsonDocumentOptions { MaxDepth = 8 });
            cancellationToken.ThrowIfCancellationRequested();
            var root = document.RootElement;
            if (root.ValueKind != JsonValueKind.Object)
            {
                throw new InvalidDataException("Unrecognized media probe response must be a JSON object.");
            }

            if (Property(root, "streams", out var streams))
            {
                if (streams.ValueKind != JsonValueKind.Array)
                {
                    throw new InvalidDataException("Unrecognized media probe streams must be an array.");
                }

                if (streams.GetArrayLength() != 0)
                {
                    return false;
                }
            }

            if (Property(root, "format", out var format))
            {
                if (format.ValueKind != JsonValueKind.Object)
                {
                    throw new InvalidDataException("Unrecognized media probe format must be an object.");
                }

                _ = Seconds(format, "start_time", true);
                _ = Seconds(format, "duration", false);
            }

            cancellationToken.ThrowIfCancellationRequested();
            return true;
        }
        catch (JsonException error)
        {
            cancellationToken.ThrowIfCancellationRequested();
            throw new InvalidDataException("Unrecognized media probe emitted malformed JSON.", error);
        }
    }

    /// <summary>Creates literal process arguments for the bounded metadata profile without starting a process.</summary>
    /// <param name="ffprobePath">The fully qualified executable.</param>
    /// <param name="inputPath">The fully qualified borrowed immutable file.</param>
    /// <returns>Shell-free hidden process configuration with owned stdout/stderr pipes.</returns>
    /// <exception cref="ArgumentException">An executable or input path is not fully qualified.</exception>
    internal static ProcessStartInfo CreateStartInfo(string ffprobePath, string inputPath)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(inputPath);
        if (!Path.IsPathFullyQualified(inputPath))
        {
            throw new ArgumentException("The probe input path must be fully qualified.", nameof(inputPath));
        }

        var start = FfmpegVideoProbe.CreateStartInfo(ffprobePath);
        foreach (var argument in new[]
                 {
                     "-v", "error", "-show_entries",
                     "stream=index,id,codec_type,codec_name,sample_rate,channels,width,height,coded_width,coded_height,sample_aspect_ratio,time_base,start_pts,start_time,duration_ts,duration,r_frame_rate,avg_frame_rate:stream_disposition=default:stream_tags=language:format=start_time,duration,format_name",
                     "-of", "json", "-i", inputPath
                 })
        {
            start.ArgumentList.Add(argument);
        }

        return start;
    }

    /// <summary>Copies strictly typed stream metadata out of bounded JSON, preserving unavailable fields as null.</summary>
    /// <param name="utf8">The complete bounded probe response.</param>
    /// <param name="cancellationToken">Cancels before parsing and between streams.</param>
    /// <returns>An immutable metadata snapshot independent of the borrowed response memory.</returns>
    /// <exception cref="InvalidDataException">JSON, identities, types, ratios or timing are malformed or exceed limits.</exception>
    internal static FfmpegMediaProbeResult Parse(ReadOnlyMemory<byte> utf8,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (utf8.IsEmpty || utf8.Length > MaximumJsonBytes)
        {
            throw new InvalidDataException("Media probe JSON is empty or exceeds its byte limit.");
        }

        try
        {
            using var document = JsonDocument.Parse(utf8, new JsonDocumentOptions { MaxDepth = 8 });
            var root = document.RootElement;
            if (root.ValueKind != JsonValueKind.Object || !Property(root, "streams", out var streams) ||
                streams.ValueKind != JsonValueKind.Array || streams.GetArrayLength() > MaximumStreams)
            {
                throw new InvalidDataException("Media probe requires a bounded streams array.");
            }

            var tracks = new List<FfmpegMediaProbeTrack>(streams.GetArrayLength());
            var indices = new HashSet<int>();
            foreach (var stream in streams.EnumerateArray())
            {
                cancellationToken.ThrowIfCancellationRequested();
                if (stream.ValueKind != JsonValueKind.Object)
                {
                    throw new InvalidDataException("Media probe stream metadata must be an object.");
                }

                var rawIndex = Integer(stream, "index");
                if (rawIndex is not { } index || index < 0 || index > int.MaxValue || !indices.Add((int)index))
                {
                    throw new InvalidDataException("Media probe stream indices must be unique nonnegative integers.");
                }

                var durationTimestamp = Integer(stream, "duration_ts");
                if (durationTimestamp < 0)
                {
                    throw new InvalidDataException("Media probe duration_ts cannot be negative.");
                }

                tracks.Add(new FfmpegMediaProbeTrack((int)index, Text(stream, "codec_type"), Text(stream, "codec_name"),
                    PositiveInteger(stream, "sample_rate", true), PositiveInteger(stream, "channels"),
                    PositiveInteger(stream, "width"), PositiveInteger(stream, "height"),
                    PositiveInteger(stream, "coded_width"), PositiveInteger(stream, "coded_height"),
                    Ratio(stream, "sample_aspect_ratio", ':'), Ratio(stream, "time_base", '/'),
                    Integer(stream, "start_pts"), durationTimestamp, Seconds(stream, "start_time", true),
                    Seconds(stream, "duration", false), Ratio(stream, "r_frame_rate", '/'),
                    Ratio(stream, "avg_frame_rate", '/'), DefaultDisposition(stream), Text(stream, "id", true),
                    Language(stream)));
            }

            TimeSpan? startTime = null;
            TimeSpan? duration = null;
            string? formatName = null;
            if (Property(root, "format", out var format))
            {
                if (format.ValueKind != JsonValueKind.Object)
                {
                    throw new InvalidDataException("Media probe container metadata must be an object.");
                }

                startTime = Seconds(format, "start_time", true);
                duration = Seconds(format, "duration", false);
                formatName = Text(format, "format_name");
            }

            cancellationToken.ThrowIfCancellationRequested();
            return new FfmpegMediaProbeResult(tracks, startTime, duration, formatName);
        }
        catch (JsonException error)
        {
            cancellationToken.ThrowIfCancellationRequested();
            throw new InvalidDataException("Media probe emitted invalid bounded JSON.", error);
        }
    }

    /// <summary>Reads a unique property without silently selecting conflicting duplicate values.</summary>
    /// <param name="element">A validated object.</param>
    /// <param name="name">Exact machine property name.</param>
    /// <param name="value">Borrowed property value when present.</param>
    /// <returns>Whether the property is present exactly once.</returns>
    /// <exception cref="InvalidDataException">The requested property is duplicated.</exception>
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
                throw new InvalidDataException("Media probe contains a duplicate " + name + ".");
            }

            found = true;
            value = property.Value;
        }

        return found;
    }

    /// <summary>Recognizes only the probe's explicit unknown forms without treating malformed values as missing.</summary>
    /// <param name="element">A validated object.</param>
    /// <param name="name">Exact property name.</param>
    /// <param name="value">A borrowed known value when present.</param>
    /// <returns>Whether a non-null, non-N/A value is available.</returns>
    private static bool Available(JsonElement element, string name, out JsonElement value)
    {
        return Property(element, name, out value) && value.ValueKind != JsonValueKind.Null &&
               !(value.ValueKind == JsonValueKind.String && value.ValueEquals("N/A"));
    }

    /// <summary>Copies bounded machine strings without deriving codec availability from recognized names.</summary>
    /// <param name="element">The stream object.</param>
    /// <param name="name">The machine property.</param>
    /// <param name="allowEmpty">Whether optional uninterpreted source tags may retain an explicitly empty value.</param>
    /// <returns>The reported text, or null for absent, null or N/A metadata.</returns>
    /// <exception cref="InvalidDataException">
    ///     A present field is not a bounded string or is empty when nonempty text is
    ///     required.
    /// </exception>
    private static string? Text(JsonElement element, string name, bool allowEmpty = false)
    {
        if (!Available(element, name, out var value))
        {
            return null;
        }

        var text = value.ValueKind == JsonValueKind.String ? value.GetString() : null;
        if (text is null || text.Length > MaximumMetadataTextCharacters || (!allowEmpty && text.Length == 0))
        {
            throw new InvalidDataException("Media probe has invalid " + name + " text.");
        }

        return text;
    }

    /// <summary>Reads exact numeric timestamp fields; only sample-rate metadata separately permits digit strings.</summary>
    /// <param name="element">The stream or disposition object.</param>
    /// <param name="name">The integral property.</param>
    /// <returns>An exact signed integer, or null for unavailable metadata.</returns>
    /// <exception cref="InvalidDataException">The field is not a representable JSON integer.</exception>
    private static long? Integer(JsonElement element, string name)
    {
        if (!Available(element, name, out var value))
        {
            return null;
        }

        if (value.ValueKind != JsonValueKind.Number || !value.TryGetInt64(out var number))
        {
            throw new InvalidDataException("Media probe has invalid " + name + " integer metadata.");
        }

        return number;
    }

    /// <summary>Reads nullable positive dimensions or audio geometry; reported zero means unknown, never a default.</summary>
    /// <param name="element">The stream object.</param>
    /// <param name="name">The integral property.</param>
    /// <param name="allowString">Whether ffprobe's decimal digit-string encoding is admitted.</param>
    /// <returns>A positive 32-bit value, or null when absent, zero or explicitly unknown.</returns>
    /// <exception cref="InvalidDataException">A present value is negative, out of range or not an integer.</exception>
    private static int? PositiveInteger(JsonElement element, string name, bool allowString = false)
    {
        if (!Available(element, name, out var value))
        {
            return null;
        }

        long number;
        if (allowString && value.ValueKind == JsonValueKind.String)
        {
            var text = value.GetString();
            if (text is null || text.Length > 20 ||
                !long.TryParse(text, NumberStyles.None, CultureInfo.InvariantCulture, out number))
            {
                throw new InvalidDataException("Media probe has invalid " + name + " decimal metadata.");
            }
        }
        else if (value.ValueKind != JsonValueKind.Number || !value.TryGetInt64(out number))
        {
            throw new InvalidDataException("Media probe has invalid " + name + " integer metadata.");
        }

        if (number < 0 || number > int.MaxValue)
        {
            throw new InvalidDataException("Media probe has out-of-range " + name + " metadata.");
        }

        return number == 0 ? null : (int)number;
    }

    /// <summary>Preserves exact positive ratios and recognizes ffprobe's zero-valued unknown ratios.</summary>
    /// <param name="element">The stream object.</param>
    /// <param name="name">The rational property.</param>
    /// <param name="separator">The required ratio separator, colon for SAR and slash for time/rate.</param>
    /// <returns>The unreduced positive source pair, or null for absent or zero-valued unknown metadata.</returns>
    /// <exception cref="InvalidDataException">The ratio has invalid grammar, sign, bounds or a positive numerator over zero.</exception>
    private static FfmpegMediaProbeRational? Ratio(JsonElement element, string name, char separator)
    {
        var text = Text(element, name);
        if (text is null)
        {
            return null;
        }

        var position = text.IndexOf(separator);
        if (text.Length > 41 || position <= 0 || position == text.Length - 1 ||
            !long.TryParse(text.AsSpan(0, position), NumberStyles.None, CultureInfo.InvariantCulture,
                out var numerator) ||
            !long.TryParse(text.AsSpan(position + 1), NumberStyles.None, CultureInfo.InvariantCulture,
                out var denominator))
        {
            throw new InvalidDataException("Media probe has invalid " + name + " rational metadata.");
        }

        if (numerator == 0)
        {
            return null;
        }

        if (denominator == 0)
        {
            throw new InvalidDataException("Media probe rational denominator cannot be zero.");
        }

        return new FfmpegMediaProbeRational(numerator, denominator);
    }

    /// <summary>Reuses the first-video probe's exact decimal parser; signed starts truncate toward zero, durations floor.</summary>
    /// <param name="element">The stream or container object.</param>
    /// <param name="name">The decimal-seconds field.</param>
    /// <param name="signed">Whether negative timeline starts are valid; their absolute magnitude must fit TimeSpan.MaxValue.</param>
    /// <returns>Nullable representable timing; integer timestamp/time-base fields remain authoritative when supplied.</returns>
    /// <exception cref="InvalidDataException">Decimal text is malformed, overlong, out of range or a duration is negative.</exception>
    private static TimeSpan? Seconds(JsonElement element, string name, bool signed)
    {
        if (!Available(element, name, out var value))
        {
            return null;
        }

        var text = value.ValueKind == JsonValueKind.String ? value.GetString() :
            value.ValueKind == JsonValueKind.Number ? value.GetRawText() : null;
        if (text is null || text.Length == 0 || text.Length > 64)
        {
            throw new InvalidDataException("Media probe has invalid " + name + " decimal seconds.");
        }

        var negative = signed && text[0] == '-';
        var magnitude = negative ? text[1..] : text;
        if (magnitude.Length == 0 || (negative && magnitude[0] is '+' or '-'))
        {
            throw new InvalidDataException("Media probe decimal seconds has invalid sign or digits.");
        }

        var ticks = FfmpegVideoProbe.DurationTicks(magnitude);
        return TimeSpan.FromTicks(negative ? -ticks : ticks);
    }

    /// <summary>Distinguishes a supplied default flag from unavailable disposition metadata.</summary>
    /// <param name="stream">The stream object.</param>
    /// <returns>True or false for an explicit integer flag, otherwise null when absent.</returns>
    /// <exception cref="InvalidDataException">Disposition is malformed or the default flag is outside zero/one.</exception>
    private static bool? DefaultDisposition(JsonElement stream)
    {
        if (!Property(stream, "disposition", out var disposition))
        {
            return null;
        }

        if (disposition.ValueKind != JsonValueKind.Object)
        {
            throw new InvalidDataException("Media probe disposition must be an object.");
        }

        return Integer(disposition, "default") switch
        {
            null => null,
            0 => false,
            1 => true,
            _ => throw new InvalidDataException("Media probe default disposition must be zero or one.")
        };
    }

    /// <summary>Retains the exact optional source language without deriving identity from user-facing labels.</summary>
    /// <param name="stream">The original stream object.</param>
    /// <returns>The bounded original language tag, or null when the tag is absent or explicitly unknown.</returns>
    /// <exception cref="InvalidDataException">The tags object or language value is malformed, overlong or duplicated.</exception>
    private static string? Language(JsonElement stream)
    {
        if (!Property(stream, "tags", out var tags))
        {
            return null;
        }

        if (tags.ValueKind != JsonValueKind.Object)
        {
            throw new InvalidDataException("Media probe stream tags must be an object.");
        }

        return Text(tags, "language", true);
    }
}
