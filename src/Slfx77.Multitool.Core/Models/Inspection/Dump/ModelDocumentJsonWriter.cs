// SPDX-License-Identifier: 0BSD

using System.Text.Json;

namespace Slfx77.Multitool.Core.Models.Inspection.Dump;

/// <summary>Streams versioned, exact model state without reflection serialization, lowering or payload copies.</summary>
public static class ModelDocumentJsonWriter
{
    /// <summary>Writes schemaVersion 1 and every retained document value to a borrowed UTF-8 destination.</summary>
    /// <param name="output">Writable destination; it remains open after success, cancellation or failure.</param>
    /// <param name="document">Owned immutable source-domain model, including all retained native state.</param>
    /// <param name="cancellationToken">Cancels between values and bounded string or byte segments.</param>
    /// <remarks>
    ///     Vectors and quaternions use component arrays in X,Y,Z,W order; matrices use sixteen row-major
    ///     components. Encoded content uses base64. JSON-valued source metadata remains its exact stored string.
    ///     Invalid UTF-16 strings use an object with encoding "utf16le" and base64 codeUnits, preserving isolated
    ///     surrogates. Numeric model values use round-trip JSON numbers; diagnostic scalars carry explicit types.
    ///     Output is incremental and cannot be rolled back. The caller stages files when atomic publication is needed.
    /// </remarks>
    /// <exception cref="ArgumentException">The destination is not writable.</exception>
    /// <exception cref="OperationCanceledException">The caller canceled writing; partial output may remain.</exception>
    /// <exception cref="NotSupportedException">A retained type lacks an explicit exact serialization contract.</exception>
    public static void Write(Stream output, ModelDocument document, CancellationToken cancellationToken = default)
    {
        WriteCore(output, document, null, cancellationToken);
    }

    /// <summary>Writes the exact dump with known four-byte null spans in place of image payload values.</summary>
    /// <param name="output">Borrowed structure stream, left open on all outcomes.</param>
    /// <param name="document">The complete immutable source document.</param>
    /// <param name="payloadPlaceholder">
    ///     Receives each original payload and its exact null-token byte offset, relative to this
    ///     dump's start (not the destination's initial position), after a complete drain.
    /// </param>
    /// <param name="cancellationToken">Cancels bounded serialization work.</param>
    /// <remarks>
    ///     Only payload values change; surrounding punctuation and every other value retain the ordinary dump encoding.
    ///     The callback runs after the null span is physically drained. Its exceptions propagate unchanged; output is
    ///     incremental and remains borrowed on cancellation, destination failure or callback failure.
    /// </remarks>
    /// <exception cref="ArgumentNullException">A required argument is null.</exception>
    /// <exception cref="ArgumentException">The destination is not writable.</exception>
    /// <exception cref="OperationCanceledException">The caller cancels before or during the write.</exception>
    /// <exception cref="NotSupportedException">A retained type lacks an explicit exact serialization contract.</exception>
    public static void WriteWithImagePayloadPlaceholders(Stream output, ModelDocument document,
        Action<SceneImagePayload, long> payloadPlaceholder, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(payloadPlaceholder);
        WriteCore(output, document, payloadPlaceholder, cancellationToken);
    }

    /// <summary>Streams one payload through the unchanged exact converter, with placeholder substitution disabled.</summary>
    /// <param name="output">Borrowed writable destination.</param>
    /// <param name="payload">The immutable image payload to serialize.</param>
    /// <param name="cancellationToken">Cancels bounded serialization work.</param>
    /// <remarks>The output remains borrowed on success or failure; no decoder or payload copy is introduced.</remarks>
    /// <exception cref="ArgumentNullException">The destination or payload is null.</exception>
    /// <exception cref="ArgumentException">The destination is not writable.</exception>
    /// <exception cref="OperationCanceledException">The caller cancels before or during the write.</exception>
    public static void WriteImagePayload(Stream output, SceneImagePayload payload,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(output);
        ArgumentNullException.ThrowIfNull(payload);
        if (!output.CanWrite)
        {
            throw new ArgumentException("The payload destination must be writable.", nameof(output));
        }

        using var session = new ModelDumpJsonSession(cancellationToken);
        using var buffered = new ModelDumpBufferedStream(output, cancellationToken);
        using var writer = new Utf8JsonWriter(buffered, new JsonWriterOptions { MaxDepth = 128 });
        session.WriteValue(writer, payload);
        writer.Flush();
        buffered.Complete();
    }

    private static void WriteCore(Stream output, ModelDocument document,
        Action<SceneImagePayload, long>? payloadPlaceholder, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(output);
        ArgumentNullException.ThrowIfNull(document);
        if (!output.CanWrite)
        {
            throw new ArgumentException("The model dump destination must be writable.", nameof(output));
        }

        cancellationToken.ThrowIfCancellationRequested();
        using var buffered = new ModelDumpBufferedStream(output, cancellationToken);
        using var session = new ModelDumpJsonSession(cancellationToken, payloadPlaceholder, buffered.Complete);
        using var writer = new Utf8JsonWriter(buffered, new JsonWriterOptions { MaxDepth = 128 });
        writer.WriteStartObject();
        writer.WriteNumber("schemaVersion", 1);
        writer.WritePropertyName("document");
        session.WriteValue(writer, document);
        session.Check(writer);
        writer.WriteEndObject();
        writer.Flush();
        buffered.Complete();
    }
}
