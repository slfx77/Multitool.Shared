// SPDX-License-Identifier: 0BSD

namespace Slfx77.Multitool.Media.RenderWare;

/// <summary>Unpacks a RenderWare library identifier without selecting game layouts or admitting a revision.</summary>
public static class RenderWareLibraryVersion
{
    /// <summary>Returns the encoded RenderWare version, accepting both legacy and packed header representations.</summary>
    /// <param name="libraryId">The original unsigned library identifier from the chunk header.</param>
    /// <returns>The numeric version; callers decide which layouts they support.</returns>
    public static uint Decode(uint libraryId)
    {
        return (libraryId & 0xFFFF0000) == 0
            ? libraryId << 8
            : (((libraryId >> 14) & 0x3FF00) + 0x30000) | ((libraryId >> 16) & 0x3F);
    }
}
