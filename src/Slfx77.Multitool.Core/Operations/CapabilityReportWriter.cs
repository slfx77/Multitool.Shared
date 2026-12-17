// SPDX-License-Identifier: 0BSD

using System.Text.Json;

namespace Slfx77.Multitool.Core.Operations;

/// <summary>Writes a versioned invariant report of registered executable capabilities to a borrowed output.</summary>
/// <remarks>The report describes registrations and declared requirements, not current-machine availability.</remarks>
public static class CapabilityReportWriter
{
    /// <summary>
    ///     Serializes one executable-registry snapshot without localizing descriptors or allocating a complete report
    ///     buffer.
    /// </summary>
    /// <param name="registry">
    ///     The application registry whose executable descriptors are captured once in invariant identifier
    ///     order.
    /// </param>
    /// <param name="output">A writable caller-owned stream, left open and written from its current position.</param>
    /// <param name="cancellationToken">
    ///     Cancels before writes, between descriptors and array values, and during asynchronous
    ///     flushes.
    /// </param>
    /// <returns>Completion after the final JSON bytes have been flushed to the borrowed output.</returns>
    /// <exception cref="ArgumentNullException">The registry or output is null.</exception>
    /// <exception cref="ArgumentException">The output is not writable.</exception>
    /// <exception cref="OperationCanceledException">The caller canceled reporting; previously flushed bytes may remain.</exception>
    /// <exception cref="IOException">The output failed; previously written bytes may remain.</exception>
    /// <remarks>
    ///     Descriptor-only registrations are excluded. Descriptor array order and strings are preserved exactly.
    ///     Each operation is flushed separately, so buffered JSON does not grow with the whole report. Cancellation
    ///     or output failure can leave partial JSON; the caller chooses staging when atomic publication is required.
    ///     The writer neither closes, truncates nor restores the position of the borrowed output.
    /// </remarks>
    public static async Task WriteAsync(CapabilityRegistry registry, Stream output,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(registry);
        ArgumentNullException.ThrowIfNull(output);
        if (!output.CanWrite)
        {
            throw new ArgumentException("The capability report output must be writable.", nameof(output));
        }

        cancellationToken.ThrowIfCancellationRequested();
        var operations = registry.ListExecutable();
        using var writer = new Utf8JsonWriter(output);
        try
        {
            cancellationToken.ThrowIfCancellationRequested();
            writer.WriteStartObject();
            writer.WriteNumber("schemaVersion", 1);
            writer.WriteStartArray("operations");
            foreach (var operation in operations)
            {
                cancellationToken.ThrowIfCancellationRequested();
                writer.WriteStartObject();
                writer.WriteString("id", operation.Id);
                cancellationToken.ThrowIfCancellationRequested();
                writer.WriteString("displayNameKey", operation.DisplayNameKey);
                WriteArray(writer, "mediaKinds", operation.MediaKinds, cancellationToken);
                WriteArray(writer, "platforms", operation.Platforms, cancellationToken);
                WriteArray(writer, "requiredDependencies", operation.RequiredDependencies, cancellationToken);
                cancellationToken.ThrowIfCancellationRequested();
                writer.WriteEndObject();
                await writer.FlushAsync(cancellationToken).ConfigureAwait(false);
                cancellationToken.ThrowIfCancellationRequested();
            }

            cancellationToken.ThrowIfCancellationRequested();
            writer.WriteEndArray();
            writer.WriteEndObject();
            await writer.FlushAsync(cancellationToken).ConfigureAwait(false);
            cancellationToken.ThrowIfCancellationRequested();
        }
        finally
        {
            // Disposal normally flushes buffered JSON synchronously. Discard it after failure/cancellation,
            // and detach the borrowed output so disposal cannot perform another write or mask its exception.
            writer.Reset(Stream.Null);
        }
    }

    /// <summary>Writes one ordered descriptor array while observing cancellation between its values.</summary>
    /// <param name="writer">The current report writer, whose lifetime remains with the caller.</param>
    /// <param name="propertyName">The fixed invariant JSON field name.</param>
    /// <param name="values">The descriptor values in their original order.</param>
    /// <param name="cancellationToken">Cancels before the array and each value and its closing delimiter.</param>
    private static void WriteArray(Utf8JsonWriter writer, string propertyName, IReadOnlyList<string> values,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        writer.WriteStartArray(propertyName);
        foreach (var value in values)
        {
            cancellationToken.ThrowIfCancellationRequested();
            writer.WriteStringValue(value);
        }

        cancellationToken.ThrowIfCancellationRequested();
        writer.WriteEndArray();
    }
}
