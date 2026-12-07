// SPDX-License-Identifier: 0BSD

namespace Slfx77.Multitool.Core.Tables;

/// <summary>Whether a table shows rows below its roots.</summary>
public enum TableExpansion
{
    /// <summary>A flat list: only the roots are shown.</summary>
    None,

    /// <summary>A tree of any depth with indent and chevron rows; children load when a row is first expanded.</summary>
    Rows
}
