// SPDX-License-Identifier: 0BSD

using System.Text.Json;

namespace Slfx77.Multitool.Core.Models.Catalog;

/// <summary>Streams the invariant multitool.mesh-formats/1 catalog schema without reflection or live implementations.</summary>
public static class ModelFormatJsonFormatter
{
    /// <summary>Writes one catalog object at the caller's current JSON position and flushes bounded rows.</summary>
    /// <param name="destination">The borrowed JSON writer, which remains open and may be positioned inside an array.</param>
    /// <param name="catalog">The immutable captured reader and writer descriptions.</param>
    /// <param name="cancellationToken">Cancels between registrations, variants and rules; partial output is not rolled back.</param>
    /// <exception cref="ArgumentNullException">A required argument is null.</exception>
    /// <exception cref="OperationCanceledException">The caller cancels output.</exception>
    /// <remarks>
    ///     Unknown units retain their explicit provenance alongside the arithmetic factor. Metadata absence
    ///     is represented by metadataAvailable false and metadata null. Destination failures propagate unchanged.
    /// </remarks>
    public static void Write(Utf8JsonWriter destination, ModelFormatCatalog catalog,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(destination);
        ArgumentNullException.ThrowIfNull(catalog);
        cancellationToken.ThrowIfCancellationRequested();
        destination.WriteStartObject();
        destination.WriteString("schema", "multitool.mesh-formats/1");
        destination.WriteStartArray("readers");
        foreach (var reader in catalog.Readers)
        {
            cancellationToken.ThrowIfCancellationRequested();
            destination.WriteStartObject();
            destination.WriteString("formatId", reader.FormatId);
            destination.WriteBoolean("supportsInspectionWithoutPixelDecoding",
                reader.SupportsInspectionWithoutPixelDecoding);
            destination.WriteBoolean("metadataAvailable", reader.MetadataAvailable);
            if (reader.Metadata is { } metadata)
            {
                SourceMetadata(destination, metadata, cancellationToken);
            }
            else
            {
                destination.WriteNull("metadata");
            }

            destination.WriteEndObject();
            destination.Flush();
        }

        destination.WriteEndArray();
        destination.WriteStartArray("writers");
        foreach (var writer in catalog.Writers)
        {
            cancellationToken.ThrowIfCancellationRequested();
            destination.WriteStartObject();
            destination.WriteString("format", writer.Format);
            destination.WriteBoolean("supportsResolvedFidelity", writer.SupportsResolvedFidelity);
            destination.WriteBoolean("metadataAvailable", writer.MetadataAvailable);
            if (writer.Metadata is { } metadata)
            {
                destination.WriteStartObject("metadata");
                destination.WriteString("displayName", metadata.DisplayName);
                Rules(destination, metadata.AdmissionRules, cancellationToken);
                destination.WriteEndObject();
            }
            else
            {
                destination.WriteNull("metadata");
            }

            destination.WriteEndObject();
            destination.Flush();
        }

        cancellationToken.ThrowIfCancellationRequested();
        destination.WriteEndArray();
        destination.WriteEndObject();
        destination.Flush();
    }

    /// <summary>Writes exact reader declarations while keeping unit provenance distinct from the default factor.</summary>
    /// <param name="destination">The borrowed JSON writer positioned inside a reader object.</param>
    /// <param name="metadata">The bounded immutable reader metadata.</param>
    /// <param name="cancellationToken">Cancellation between rows.</param>
    private static void SourceMetadata(Utf8JsonWriter destination, ModelSourceFormatMetadata metadata,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        destination.WriteStartObject("metadata");
        destination.WriteString("displayName", metadata.DisplayName);
        destination.WriteStartArray("supportedVariants");
        foreach (var variant in metadata.SupportedVariants)
        {
            cancellationToken.ThrowIfCancellationRequested();
            destination.WriteStringValue(variant);
            destination.Flush();
        }

        destination.WriteEndArray();
        destination.WriteStartObject("defaultUnits");
        destination.WriteNumber("metersPerUnit", metadata.DefaultUnits.MetersPerUnit);
        destination.WriteString("provenance", metadata.DefaultUnits.Provenance.ToString());
        destination.WriteString("evidence", metadata.DefaultUnits.Evidence);
        destination.WriteEndObject();
        destination.WriteString("unitPolicy", metadata.UnitPolicy);
        Rules(destination, metadata.AdmissionRules, cancellationToken);
        destination.WriteEndObject();
    }

    /// <summary>Writes the bounded static admission table without synthesizing document fidelity rows.</summary>
    /// <param name="destination">The borrowed JSON writer positioned inside metadata.</param>
    /// <param name="rules">The immutable ordered rule table.</param>
    /// <param name="cancellationToken">Cancellation before each row.</param>
    private static void Rules(Utf8JsonWriter destination, IReadOnlyList<ModelStaticAdmissionRule> rules,
        CancellationToken cancellationToken)
    {
        destination.WriteStartArray("admissionRules");
        foreach (var rule in rules)
        {
            cancellationToken.ThrowIfCancellationRequested();
            destination.WriteStartObject();
            destination.WriteString("id", rule.Id);
            destination.WriteString("condition", rule.Condition);
            destination.WriteString("handling", rule.Handling);
            destination.WriteEndObject();
            destination.Flush();
        }

        destination.WriteEndArray();
    }
}
