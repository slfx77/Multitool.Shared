// SPDX-License-Identifier: 0BSD

namespace Slfx77.Multitool.Core.Models.Catalog;

/// <summary>Captures a registered writer identity and capabilities without retaining the implementation or an environment.</summary>
public sealed class ModelWriterFormatCatalogEntry
{
    /// <summary>Retains values already validated against one writer registry snapshot.</summary>
    /// <param name="format">The exact registered writer identity.</param>
    /// <param name="supportsResolvedFidelity">Whether the writer implements the executable fidelity resolver.</param>
    /// <param name="metadata">Optional immutable provider metadata.</param>
    internal ModelWriterFormatCatalogEntry(string format, bool supportsResolvedFidelity,
        ModelWriterFormatMetadata? metadata)
    {
        Format = format;
        SupportsResolvedFidelity = supportsResolvedFidelity;
        Metadata = metadata;
    }

    /// <summary>The exact writer registration identity, not a guessed source-extension capability.</summary>
    public string Format { get; }

    /// <summary>Whether the registered writer implements executable resolved fidelity.</summary>
    public bool SupportsResolvedFidelity { get; }

    /// <summary>Whether the registered implementation supplied static metadata.</summary>
    public bool MetadataAvailable => Metadata is not null;

    /// <summary>The bounded description, or null when the writer does not supply one.</summary>
    public ModelWriterFormatMetadata? Metadata { get; }
}
