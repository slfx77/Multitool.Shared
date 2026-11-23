// SPDX-License-Identifier: 0BSD
// Word/halfword composition from Sony GS User's Manual v6.0 (April 2002),
// section 8.3.2, pp. 165-166. Historical donor provenance remains in
// NOTICE.Ps2Gs16Addressing.md. Root 0BSD covers the authored replacement only.

namespace Slfx77.Multitool.Media.Images;

/// <summary>Calculates 16-bit GS word and halfword addresses using an application-selected block order.</summary>
/// <remarks>
///     This helper owns no VRAM, decoder, texture bytes or game state. Callers retain block-layout selection
///     and apply their existing address bounds, depth swizzle and pixel interpretation after this calculation.
/// </remarks>
public static class Ps2Gs16Addressing
{
    /// <summary>Maps one 16-bit pixel coordinate to its 32-bit VRAM word and low/high halfword selector.</summary>
    /// <param name="dbp">The original base pointer in 256-byte blocks, converted to 64-word offsets.</param>
    /// <param name="dbw">The original buffer width in 64-pixel units; no normalization is applied.</param>
    /// <param name="x">The original horizontal pixel coordinate; the supported domain is nonnegative.</param>
    /// <param name="y">The original vertical pixel coordinate; the supported domain is nonnegative.</param>
    /// <param name="blockOrder">
    ///     The caller's block-order table, providing at least 32 entries for the page's four by eight
    ///     blocks.
    /// </param>
    /// <returns>The original word address and a halfword selector of zero or one for supported coordinates.</returns>
    /// <remarks>
    ///     Retains unchecked arithmetic and the original block/column index failure order. No VRAM bounds,
    ///     table values or extents are validated or clamped. Signed-color table selection and the separate
    ///     depth-address XOR remain application responsibilities.
    /// </remarks>
    /// <exception cref="IndexOutOfRangeException">
    ///     The original coordinate-derived index is outside the supplied block table or
    ///     column domain.
    /// </exception>
    public static (int wordAddr, int half) GetWordAddress(uint dbp, uint dbw, int x, int y,
        ReadOnlySpan<int> blockOrder)
    {
        var pageX = x / 64;
        var pageY = y / 64;
        var page = (int)(pageX + pageY * dbw);
        var blockX = x % 64 / 16;
        var blockY = y % 64 / 8;
        var block = blockOrder[blockY * 4 + blockX];
        var column = y % 8 / 2;

        // The former fixed table indexed x%16 + (y%8%2)*16. Keep its invalid-index
        // behavior before composing the manual's word and halfword address bits.
        var columnIndex = x % 16 + y % 8 % 2 * 16;
        if ((uint)columnIndex >= 32u)
        {
            throw new IndexOutOfRangeException();
        }

        var localX = columnIndex % 16;
        var localY = columnIndex / 16;
        var word = ColumnWord(localX, localY);
        var half = localX / 8;
        var address = (int)(dbp * 64) + page * 2048 + block * 64 + column * 16 + word;
        return (address, half);
    }

    /// <summary>Composes the CT16 within-column word bits from the manual's two-row diagram (p. 166).</summary>
    internal static int ColumnWord(int x, int y)
    {
        return (x & 1) | ((x & 6) << 1) | ((y & 1) << 1);
    }
}
