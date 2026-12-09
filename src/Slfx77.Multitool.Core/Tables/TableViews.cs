// SPDX-License-Identifier: 0BSD

namespace Slfx77.Multitool.Core.Tables;

/// <summary>How a table can show its rows: as a list only, or as a list and as thumbnails, with the same order.</summary>
public enum TableViews
{
    /// <summary>A list of rows under a column header.</summary>
    List,

    /// <summary>
    ///     A list or a gallery of thumbnail tiles, as BMT's Assets gallery switches between them, in the same sort and
    ///     filter; each view keeps its own scroll position.
    /// </summary>
    ListAndThumbnails
}
