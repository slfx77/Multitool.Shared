// SPDX-License-Identifier: 0BSD

using System.Buffers.Binary;
using System.Runtime.InteropServices;

namespace Slfx77.Multitool.Media.Processing.Images;

/// <summary>Evaluates one signed BC5 block's two channel equations without an image container or unsigned intermediate.</summary>
/// <remarks>
///     This fixed-size kernel owns no buffers. DDS surface admission, output allocation and destination precision
///     remain caller responsibilities. It is shared by image decoding and source-derived export verification.
///     Format equations:
///     https://learn.microsoft.com/windows/win32/direct3d10/d3d10-graphics-programming-guide-resources-block-compression .
///     Original-byte branch ordering with -128 value clamping is corroborated by Microsoft's BC4_SNORM reference:
///     https://github.com/microsoft/DirectXTex/blob/main/DirectXTex/BC4BC5.cpp . No decoder source is incorporated.
/// </remarks>
public static class Bc5SnormBlockDecoder
{
    /// <summary>Writes all sixteen texels as binary64 RGBA samples in the original four-wide row order.</summary>
    /// <param name="block">Exactly sixteen unchanged encoded bytes: red BC4_SNORM followed by green BC4_SNORM.</param>
    /// <param name="rgba">Exactly sixty-four doubles in separate storage, completely overwritten on success.</param>
    /// <param name="cancellationToken">Checked before the fixed-size operation and before successful return.</param>
    /// <exception cref="ArgumentException">A span has the wrong length or input and output storage overlap.</exception>
    /// <exception cref="OperationCanceledException">No successful result is reported after cancellation.</exception>
    /// <remarks>
    ///     R/G are in [-1,1], blue is zero and alpha one. Palette selection compares the original signed endpoint
    ///     bytes; endpoint values clamp -128 to -127. Interpolation uses an exact integer numerator and one division by
    ///     127, 635 or 889. Only that binary64 division rounds (absolute error at most 2^-53).
    ///     Each value is k/d for odd d in {127, 635, 889}. A nonzero value has magnitude at least 1/889, above 2^-10;
    ///     relevant Float32 midpoint denominators are at most 2^34. Nonintegral values are therefore separated from
    ///     a midpoint by at least 1/(889*2^34), above 6.5e-14, which exceeds the binary64 error. Integers 0 and +/-1
    ///     are exact. Thus a subsequent Float32 cast cannot cross a midpoint: it correctly rounds the rational,
    ///     with absolute error at most 2^-25. No color transfer, normal reconstruction, interpolation across texels
    ///     or GPU bit equality is implied. Cancellation during this bounded sixteen-texel operation can leave output
    ///     populated; callers must publish only after success.
    /// </remarks>
    public static void Decode(ReadOnlySpan<byte> block, Span<double> rgba,
        CancellationToken cancellationToken = default)
    {
        if (block.Length != 16)
        {
            throw new ArgumentException("A BC5_SNORM block must contain exactly sixteen bytes.", nameof(block));
        }

        if (rgba.Length != 64)
        {
            throw new ArgumentException("A BC5_SNORM block requires exactly sixty-four RGBA components.", nameof(rgba));
        }

        if (block.Overlaps(MemoryMarshal.AsBytes(rgba)))
        {
            throw new ArgumentException("BC5_SNORM input and output storage must not overlap.", nameof(rgba));
        }

        cancellationToken.ThrowIfCancellationRequested();
        Span<double> red = stackalloc double[8];
        Span<double> green = stackalloc double[8];
        Palette(block[0], block[1], red);
        Palette(block[8], block[9], green);
        var redIndices = BinaryPrimitives.ReadUInt64LittleEndian(block) >> 16;
        var greenIndices = BinaryPrimitives.ReadUInt64LittleEndian(block[8..]) >> 16;
        for (var pixel = 0; pixel < 16; pixel++)
        {
            var shift = pixel * 3;
            rgba[pixel * 4] = red[(int)((redIndices >> shift) & 7)];
            rgba[pixel * 4 + 1] = green[(int)((greenIndices >> shift) & 7)];
            rgba[pixel * 4 + 2] = 0;
            rgba[pixel * 4 + 3] = 1;
        }

        cancellationToken.ThrowIfCancellationRequested();
    }

    /// <summary>Calculates eight signed component values with exact integer weights and one binary64 division each.</summary>
    /// <param name="first">The first encoded endpoint before signed interpretation.</param>
    /// <param name="second">The second encoded endpoint before signed interpretation.</param>
    /// <param name="palette">Eight writable entries for this channel.</param>
    private static void Palette(byte first, byte second, Span<double> palette)
    {
        var firstSigned = (int)unchecked((sbyte)first);
        var secondSigned = (int)unchecked((sbyte)second);
        var a = Math.Max(firstSigned, -127);
        var b = Math.Max(secondSigned, -127);
        palette[0] = a / 127d;
        palette[1] = b / 127d;
        var denominator = firstSigned > secondSigned ? 7 : 5;
        for (var index = 2; index <= denominator; index++)
        {
            var weight = index - 1;
            palette[index] = ((denominator - weight) * a + weight * b) / (127d * denominator);
        }

        if (denominator == 5)
        {
            palette[6] = -1;
            palette[7] = 1;
        }
    }
}
