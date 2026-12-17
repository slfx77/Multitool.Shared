// SPDX-License-Identifier: 0BSD

using System.Globalization;

namespace Slfx77.Multitool.Core.Models.Catalog;

/// <summary>Writes a registry-backed format catalog as invariant escaped text without invoking implementations.</summary>
public static class ModelFormatTextFormatter
{
    /// <summary>Writes every reader, writer and available conditional table in captured registration order.</summary>
    /// <param name="destination">The borrowed text channel, neither closed nor flushed.</param>
    /// <param name="catalog">The immutable captured catalog.</param>
    /// <param name="cancellationToken">Cancels between metadata fields and rows.</param>
    /// <exception cref="ArgumentNullException">A required argument is null.</exception>
    /// <exception cref="OperationCanceledException">Output is canceled; already written text remains.</exception>
    /// <remarks>
    ///     Unknown unit provenance prints Unknown rather than claiming the arithmetic fallback is meters.
    ///     Source text is escaped through the shared model text helper. Destination failures propagate unchanged.
    /// </remarks>
    public static void Write(TextWriter destination, ModelFormatCatalog catalog,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(destination);
        ArgumentNullException.ThrowIfNull(catalog);
        cancellationToken.ThrowIfCancellationRequested();
        foreach (var reader in catalog.Readers)
        {
            Line(destination, "reader", reader.FormatId, cancellationToken);
            Line(destination, "  metadata", reader.MetadataAvailable ? "available" : "unavailable", cancellationToken);
            Line(destination, "  pixelFreeInspection", reader.SupportsInspectionWithoutPixelDecoding ? "true" : "false",
                cancellationToken);
            if (reader.Metadata is not { } metadata)
            {
                continue;
            }

            Line(destination, "  name", metadata.DisplayName, cancellationToken);
            foreach (var variant in metadata.SupportedVariants)
            {
                Line(destination, "  variant", variant, cancellationToken);
            }

            var units = metadata.DefaultUnits;
            Line(destination, "  units",
                units.Provenance == SceneValueProvenance.Unknown
                    ? "Unknown"
                    : string.Create(CultureInfo.InvariantCulture, $"{units.MetersPerUnit:R} meters per source unit"),
                cancellationToken);
            Line(destination, "  unitProvenance", units.Provenance.ToString(), cancellationToken);
            Line(destination, "  unitEvidence", units.Evidence, cancellationToken);
            Line(destination, "  unitPolicy", metadata.UnitPolicy, cancellationToken);
            Rules(destination, metadata.AdmissionRules, cancellationToken);
        }

        foreach (var writer in catalog.Writers)
        {
            Line(destination, "writer", writer.Format, cancellationToken);
            Line(destination, "  metadata", writer.MetadataAvailable ? "available" : "unavailable", cancellationToken);
            Line(destination, "  resolvedFidelity", writer.SupportsResolvedFidelity ? "true" : "false",
                cancellationToken);
            if (writer.Metadata is not { } metadata)
            {
                continue;
            }

            Line(destination, "  name", metadata.DisplayName, cancellationToken);
            Rules(destination, metadata.AdmissionRules, cancellationToken);
        }

        cancellationToken.ThrowIfCancellationRequested();
    }

    /// <summary>Writes conditional rules without treating them as evaluated fidelity outcomes.</summary>
    /// <param name="destination">The borrowed text writer.</param>
    /// <param name="rules">The immutable bounded table.</param>
    /// <param name="cancellationToken">Cancels between individual fields.</param>
    private static void Rules(TextWriter destination, IReadOnlyList<ModelStaticAdmissionRule> rules,
        CancellationToken cancellationToken)
    {
        foreach (var rule in rules)
        {
            Line(destination, "  rule", rule.Id, cancellationToken);
            Line(destination, "    condition", rule.Condition, cancellationToken);
            Line(destination, "    handling", rule.Handling, cancellationToken);
        }
    }

    /// <summary>Escapes a source-controlled value before writing one fixed-key line.</summary>
    /// <param name="destination">The borrowed text writer.</param>
    /// <param name="key">An invariant formatter-owned field label.</param>
    /// <param name="value">The exact metadata, or null for absent evidence.</param>
    /// <param name="cancellationToken">Cancellation before the line is written.</param>
    private static void Line(TextWriter destination, string key, string? value, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        destination.Write(key);
        destination.Write(": ");
        destination.WriteLine(ModelTextOutput.Escape(value));
    }
}
