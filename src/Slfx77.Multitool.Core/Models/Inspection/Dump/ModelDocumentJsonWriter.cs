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
        ArgumentNullException.ThrowIfNull(output);
        ArgumentNullException.ThrowIfNull(document);
        if (!output.CanWrite)
            throw new ArgumentException("The model dump destination must be writable.", nameof(output));
        cancellationToken.ThrowIfCancellationRequested();
        using var session = new ModelDumpJsonSession(cancellationToken);
        using var buffered = new ModelDumpBufferedStream(output, cancellationToken);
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
