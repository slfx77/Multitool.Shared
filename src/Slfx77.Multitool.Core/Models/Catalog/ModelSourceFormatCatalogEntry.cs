// SPDX-License-Identifier: 0BSD

namespace Slfx77.Multitool.Core.Models.Catalog;

/// <summary>Captures a registered reader identity and declared capabilities without retaining the implementation.</summary>
public sealed class ModelSourceFormatCatalogEntry
{
    /// <summary>Retains values already validated against one source registry snapshot.</summary>
    /// <param name="formatId">The original exact registration identity.</param>
    /// <param name="supportsInspectionWithoutPixelDecoding">The reader's current explicit capability.</param>
    /// <param name="metadata">Optional immutable provider metadata; absence remains explicit.</param>
    internal ModelSourceFormatCatalogEntry(string formatId, bool supportsInspectionWithoutPixelDecoding,
        ModelSourceFormatMetadata? metadata)
    {
        FormatId = formatId;
        SupportsInspectionWithoutPixelDecoding = supportsInspectionWithoutPixelDecoding;
        Metadata = metadata;
    }

    /// <summary>The original application-namespaced registration identity.</summary>
    public string FormatId { get; }

    /// <summary>The captured pixel-free inspection capability.</summary>
    public bool SupportsInspectionWithoutPixelDecoding { get; }

    /// <summary>Whether the registered implementation provided static metadata.</summary>
    public bool MetadataAvailable => Metadata is not null;

    /// <summary>The bounded static description, or null when the reader does not provide one.</summary>
    public ModelSourceFormatMetadata? Metadata { get; }
}
