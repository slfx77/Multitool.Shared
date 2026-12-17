// SPDX-License-Identifier: 0BSD

using System.Buffers.Binary;
using System.Numerics;

namespace Slfx77.Multitool.Media.RenderWare;

/// <summary>Decodes a complete RenderWare frame prefix without interpreting hierarchy semantics.</summary>
public static class RenderWareFrameReader
{
    /// <summary>The byte count of twelve single-precision values, one signed parent and one flags word.</summary>
    public const int RecordSize = 56;

    /// <summary>Reads the first 56 bytes as basis rows, translation, parent and flags.</summary>
    /// <param name="recordBytes">Borrowed bytes containing at least one complete frame; any suffix is ignored.</param>
    /// <param name="frame">The decoded value, or default when the prefix is incomplete.</param>
    /// <returns>Whether a complete frame prefix was available.</returns>
    /// <remarks>
    ///     This constant-time reader allocates nothing and reads all fields explicitly as little-endian.
    ///     The caller keeps the bytes unchanged during the call. The returned value retains no borrowed
    ///     storage and preserves nonfinite floats, signed parent references and unknown flags.
    /// </remarks>
    public static bool TryRead(ReadOnlySpan<byte> recordBytes, out RenderWareFrame frame)
    {
        frame = default;
        if (recordBytes.Length < RecordSize)
        {
            return false;
        }

        var transform = new Matrix4x4(
            BinaryPrimitives.ReadSingleLittleEndian(recordBytes),
            BinaryPrimitives.ReadSingleLittleEndian(recordBytes[4..]),
            BinaryPrimitives.ReadSingleLittleEndian(recordBytes[8..]), 0,
            BinaryPrimitives.ReadSingleLittleEndian(recordBytes[12..]),
            BinaryPrimitives.ReadSingleLittleEndian(recordBytes[16..]),
            BinaryPrimitives.ReadSingleLittleEndian(recordBytes[20..]), 0,
            BinaryPrimitives.ReadSingleLittleEndian(recordBytes[24..]),
            BinaryPrimitives.ReadSingleLittleEndian(recordBytes[28..]),
            BinaryPrimitives.ReadSingleLittleEndian(recordBytes[32..]), 0,
            BinaryPrimitives.ReadSingleLittleEndian(recordBytes[36..]),
            BinaryPrimitives.ReadSingleLittleEndian(recordBytes[40..]),
            BinaryPrimitives.ReadSingleLittleEndian(recordBytes[44..]), 1);
        frame = new RenderWareFrame(transform,
            BinaryPrimitives.ReadInt32LittleEndian(recordBytes[48..]),
            BinaryPrimitives.ReadUInt32LittleEndian(recordBytes[52..]));
        return true;
    }
}
