// SPDX-License-Identifier: 0BSD

namespace Slfx77.Multitool.WinUI.Images;

/// <summary>The reasons an unchecked thumbnail check is shown; a checked or mixed check is always shown.</summary>
[Flags]
internal enum ThumbnailCheckReveal
{
    /// <summary>No reason: the unchecked check is hidden.</summary>
    None = 0,

    /// <summary>The pointer is over the tile.</summary>
    Pointer = 1,

    /// <summary>The tile or its check holds keyboard focus.</summary>
    Focus = 2,

    /// <summary>The tile is the gallery's selected tile.</summary>
    Selection = 4
}
