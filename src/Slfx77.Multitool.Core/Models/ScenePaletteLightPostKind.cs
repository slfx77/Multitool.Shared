// SPDX-License-Identifier: 0BSD

namespace Slfx77.Multitool.Core.Models;

/// <summary>Names the post stage applied to a row table's result.</summary>
public enum ScenePaletteLightPostKind
{
    /// <summary>A palette index remapped through a table row addressed by a pointer that moves with view depth.</summary>
    IndexRemapByPointer,

    /// <summary>An x555 color code remapped channel by channel through three level-indexed tables.</summary>
    ChannelTables,

    /// <summary>An RGB444 color code remapped through a level-indexed table of 4,096 codes.</summary>
    PackedCodes
}
