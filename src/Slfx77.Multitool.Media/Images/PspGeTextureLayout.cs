// SPDX-License-Identifier: 0BSD

namespace Slfx77.Multitool.Media.Images;

/// <summary>Addresses PSP GE texture bytes in fixed 16-byte by 8-row storage tiles.</summary>
/// <remarks>
///     Pixel formats, nibble order, palettes, pitch normalization and payload validation belong to callers.
///     Short mip levels retain full tile addressing; their final sampled byte can exceed pitch times height.
///     This calculation takes constant time and auxiliary space and does not allocate or access a payload.
/// </remarks>
public static class PspGeTextureLayout
{
    /// <summary>Maps a byte coordinate to its swizzled offset without compacting partial tiles.</summary>
    /// <param name="xByte">The validated nonnegative byte column, less than the physical row pitch.</param>
    /// <param name="y">The validated nonnegative row within the logical image.</param>
    /// <param name="rowBytes">The validated physical row pitch, at least 16 and a multiple of 16.</param>
    /// <returns>The zero-based offset from this mip's own encoded payload origin.</returns>
    /// <exception cref="OverflowException">The address calculation exceeds a signed 32-bit integer.</exception>
    /// <remarks>Callers validate coordinates, pitch and the returned offset against the source payload.</remarks>
    public static int SwizzledByteOffset(int xByte, int y, int rowBytes)
    {
        return checked(
            (y / 8 * (rowBytes / 16) + xByte / 16) * 128 + (y & 7) * 16 + (xByte & 15));
    }
}
