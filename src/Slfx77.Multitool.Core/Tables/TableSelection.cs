// SPDX-License-Identifier: 0BSD

namespace Slfx77.Multitool.Core.Tables;

/// <summary>Whether a table's rows can be selected. Checks are separate from selection either way.</summary>
public enum TableSelection
{
    /// <summary>One row at a time; the selection is kept across sorting and filtering, as every list table does today.</summary>
    One,

    /// <summary>No row is selected, as in NMT's Game Unpacker list; a double-click or Enter still activates a row.</summary>
    None
}
