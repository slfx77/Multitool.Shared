// SPDX-License-Identifier: 0BSD

using Slfx77.Multitool.Core.Documents;

namespace Slfx77.Multitool.Core.Models.Inspection;

/// <summary>One bounded immutable metadata page over a borrowed inspection domain.</summary>
public sealed class ModelInfoPage
{
    /// <summary>Retains a fully prepared page and its exact navigation counts.</summary>
    internal ModelInfoPage(StructuredDocument document, ModelInfoSection section, int pageIndex, int pageSize)
    {
        Document = document;
        Section = section;
        PageIndex = pageIndex;
        PageSize = pageSize;
        PageCount = Math.Max(1, (int)(((long)section.TotalItems + pageSize - 1) / pageSize));
        FirstItemIndex = checked(pageIndex * pageSize);
        ItemCount = Math.Min(pageSize, section.TotalItems - FirstItemIndex);
    }

    /// <summary>The prepared portable document; no streams, source leases or geometry are retained.</summary>
    public StructuredDocument Document { get; }

    /// <summary>The category represented by this page.</summary>
    public ModelInfoSection Section { get; }

    /// <summary>The zero-based page number.</summary>
    public int PageIndex { get; }

    /// <summary>The requested maximum entries per page.</summary>
    public int PageSize { get; }

    /// <summary>The number of pages; an empty category has one empty page.</summary>
    public int PageCount { get; }

    /// <summary>The full category entry count, without truncation.</summary>
    public int TotalItems => Section.TotalItems;

    /// <summary>The zero-based index of the first entry on this page.</summary>
    public int FirstItemIndex { get; }

    /// <summary>The actual number of entries rendered on this page.</summary>
    public int ItemCount { get; }
}
