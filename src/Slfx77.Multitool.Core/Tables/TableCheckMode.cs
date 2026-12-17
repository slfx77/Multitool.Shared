// SPDX-License-Identifier: 0BSD

namespace Slfx77.Multitool.Core.Tables;

/// <summary>Whether a table's rows carry check boxes, and whether a parent's check covers its children.</summary>
public enum TableCheckMode
{
    /// <summary>No check boxes.</summary>
    None,

    /// <summary>Each row is checked on its own; a parent's check does not change its children.</summary>
    Rows,

    /// <summary>Three-state parents: checking a row checks every row below it, and a parent shows mixed when its children differ.</summary>
    Tree
}
