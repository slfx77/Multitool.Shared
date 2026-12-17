using System.Numerics;

namespace Slfx77.Multitool.Media.MemoryCards;

/// <summary>The error-correction code a PlayStation 2 card stores beside its pages: three bytes for every 128.</summary>
/// <remarks>
///     A Hamming code. One byte holds the parity of the bit columns, the other two the parity of the byte positions with an
///     odd number of set bits, each kept inverted.
/// </remarks>
internal static class Ps2CardErrorCode
{
    internal const int ChunkBytes = 128;
    internal const int CodeBytes = 3;

    private static readonly byte[] ColumnMasks = [0x55, 0x33, 0x0F, 0x00, 0xAA, 0xCC, 0xF0];

    /// <summary>Whether every chunk of a page matches its stored code.</summary>
    /// <param name="page">The page's data.</param>
    /// <param name="codes">The spare bytes stored behind it.</param>
    internal static bool Matches(ReadOnlySpan<byte> page, ReadOnlySpan<byte> codes)
    {
        Span<byte> code = stackalloc byte[CodeBytes];
        for (var chunk = 0; chunk * ChunkBytes < page.Length; chunk++)
        {
            Compute(page.Slice(chunk * ChunkBytes, ChunkBytes), code);
            if (!code.SequenceEqual(codes.Slice(chunk * CodeBytes, CodeBytes)))
            {
                return false;
            }
        }

        return true;
    }

    /// <summary>Computes the code of one chunk.</summary>
    internal static void Compute(ReadOnlySpan<byte> chunk, Span<byte> code)
    {
        var all = 0;
        var evenLines = 0;
        var oddLines = 0;
        for (var line = 0; line < chunk.Length; line++)
        {
            all ^= chunk[line];
            if ((BitOperations.PopCount(chunk[line]) & 1) != 0)
            {
                evenLines ^= ~line;
                oddLines ^= line;
            }
        }

        var columns = 0;
        for (var mask = 0; mask < ColumnMasks.Length; mask++)
        {
            columns |= (BitOperations.PopCount((uint)(all & ColumnMasks[mask])) & 1) << mask;
        }

        code[0] = (byte)(columns ^ 0x77);
        code[1] = (byte)(evenLines & 0x7F ^ 0x7F);
        code[2] = (byte)(oddLines ^ 0x7F);
    }
}
