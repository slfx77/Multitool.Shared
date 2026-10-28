// SPDX-License-Identifier: 0BSD

namespace Slfx77.Multitool.Core.Models;

/// <summary>How an IndexRemapByPointer post reads its table at the pointer.</summary>
public enum ScenePaletteLightPointerAlignment
{
    /// <summary>The pointer selects the row it falls in (address >> 8), read at the index.</summary>
    RowAligned,

    /// <summary>The entry at the pointer plus the index.</summary>
    Unaligned
}
