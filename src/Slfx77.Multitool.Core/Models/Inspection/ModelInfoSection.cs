// SPDX-License-Identifier: 0BSD

using Slfx77.Multitool.Core.Documents;

namespace Slfx77.Multitool.Core.Models.Inspection;

/// <summary>Describes an ordered metadata category without preparing its off-page text.</summary>
public sealed class ModelInfoSection
{
    /// <summary>Retains a presentation-local category identity and exact entry count.</summary>
    internal ModelInfoSection(int index, ModelInfoSectionKind kind, int? writerIndex, DocumentText title,
        int totalItems)
    {
        Index = index;
        Kind = kind;
        WriterIndex = writerIndex;
        Title = title;
        TotalItems = totalItems;
    }

    /// <summary>The zero-based category index within its presentation.</summary>
    public int Index { get; }

    /// <summary>The category of metadata shown.</summary>
    public ModelInfoSectionKind Kind { get; }

    /// <summary>The original writer ordinal, retaining repeated writer names; null for other categories.</summary>
    public int? WriterIndex { get; }

    /// <summary>The title resolved using the current language.</summary>
    public DocumentText Title { get; }

    /// <summary>The exact number of pageable entries, including nested mip or member entries and explicit summaries.</summary>
    public int TotalItems { get; }
}
