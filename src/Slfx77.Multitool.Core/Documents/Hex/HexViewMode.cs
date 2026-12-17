// SPDX-License-Identifier: 0BSD

namespace Slfx77.Multitool.Core.Documents.Hex;

/// <summary>What the hex view shows of its bytes.</summary>
public enum HexViewMode
{
    /// <summary>Offset, hex and ASCII columns, 16 bytes per row, with region colors and the minimap.</summary>
    Hex,

    /// <summary>One page of the bytes decoded as text in the selected encoding.</summary>
    Text
}
