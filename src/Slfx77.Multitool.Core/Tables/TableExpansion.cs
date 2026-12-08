// SPDX-License-Identifier: 0BSD

namespace Slfx77.Multitool.Core.Tables;

/// <summary>Whether a table shows rows below its roots, and how.</summary>
public enum TableExpansion
{
    /// <summary>A flat list: only the roots are shown.</summary>
    None,

    /// <summary>A tree of any depth with indent and chevron rows; children load when a row is first expanded.</summary>
    Rows,

    /// <summary>
    ///     A list in sections: each root is a section header drawn across the row with its chevron, and its children are
    ///     the section's entries, loaded when the header is first expanded. Entries do not expand. The headers keep the
    ///     source order while a sort orders the entries within each section, as the Shared gallery's groups and NMT's
    ///     visibility groups keep their sections in order.
    /// </summary>
    Groups
}
