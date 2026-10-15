// Imported implementation from NMT's THUG-derived GS addressing.
// This file is excluded from the repository root 0BSD license.
// Original THUG permission terms have not been identified.
// See NOTICE.Ps2Gs16Addressing.md for scoped provenance and unresolved terms.

namespace Slfx77.Multitool.Media.Images;

/// <summary>Calculates 16-bit GS word and halfword addresses using an application-selected block order.</summary>
/// <remarks>This helper owns no VRAM, decoder, texture bytes or game state. Callers retain block-layout selection
/// and apply their existing address bounds, depth swizzle and pixel interpretation after this calculation.</remarks>
public static class Ps2Gs16Addressing
{
    private static readonly int[] ColumnWord16 =
    [
        0, 1, 4, 5, 8, 9, 12, 13, 0, 1, 4, 5, 8, 9, 12, 13,
        2, 3, 6, 7, 10, 11, 14, 15, 2, 3, 6, 7, 10, 11, 14, 15
    ];

    private static readonly int[] ColumnHalf16 =
    [
        0, 0, 0, 0, 0, 0, 0, 0, 1, 1, 1, 1, 1, 1, 1, 1,
        0, 0, 0, 0, 0, 0, 0, 0, 1, 1, 1, 1, 1, 1, 1, 1
    ];

    /// <summary>Maps one 16-bit pixel coordinate to its 32-bit VRAM word and low/high halfword selector.</summary>
    /// <param name="dbp">The original base pointer in 256-byte blocks, converted to 64-word offsets.</param>
    /// <param name="dbw">The original buffer width in 64-pixel units; no normalization is applied.</param>
    /// <param name="x">The original horizontal pixel coordinate; the supported domain is nonnegative.</param>
    /// <param name="y">The original vertical pixel coordinate; the supported domain is nonnegative.</param>
    /// <param name="blockOrder">The caller's block-order table, providing at least 32 entries for the page's four by eight blocks.</param>
    /// <returns>The original word address and a halfword selector of zero or one for supported coordinates.</returns>
    /// <remarks>Retains the managed donor's unchecked integer arithmetic and indexing order. No VRAM bounds,
    /// coordinates, table values or extents are validated or clamped. The caller checks the resulting word address
    /// against its original allocation. Invalid coordinates or a short table can fail by indexing, as in the donor.
    /// Signed-color table selection and the separate depth-address XOR remain application responsibilities.</remarks>
    /// <exception cref="IndexOutOfRangeException">The original coordinate-derived index is outside a supplied or fixed table.</exception>
    public static (int wordAddr, int half) GetWordAddress(uint dbp, uint dbw, int x, int y,
        ReadOnlySpan<int> blockOrder)
    {
        var pageX = x / 64;
        var pageY = y / 64;
        var page = (int)(pageX + pageY * dbw);

        var blockX = x % 64 / 16;
        var blockY = y % 64 / 8;
        var block = blockOrder[blockY * 4 + blockX];

        var colY = y % 8;
        var column = colY / 2;
        var cy = colY % 2;
        var cx = x % 16;
        var word = ColumnWord16[cx + cy * 16];
        var half = ColumnHalf16[cx + cy * 16];

        var addr = (int)(dbp * 64) + page * 2048 + block * 64 + column * 16 + word;
        return (addr, half);
    }
}
