// SPDX-License-Identifier: 0BSD

using System.Buffers.Binary;
using System.Numerics;

namespace Slfx77.Multitool.Media.RenderWare;

/// <summary>Reads explicitly selected legacy and observed RenderWare 3.7.0.2 WORLD header layouts.</summary>
public static class RenderWareWorldHeaderReader
{
    /// <summary>The minimum STRUCT payload size of this layout, excluding its chunk header.</summary>
    public const int LegacyHeaderSize = 52;

    /// <summary>The exact WORLD library identifier observed for the 64-byte 3.7.0.2, build 0x65 layout.</summary>
    public const uint Observed3702LibraryId = 0x1C020065;

    /// <summary>The exact STRUCT body size for the observed 3.7.0.2 WORLD declaration.</summary>
    public const int Header3702Size = 64;

    /// <summary>Reads explicit little-endian fields without interpreting counters, flags, or additional payload bytes.</summary>
    /// <param name="payload">The already bounded WORLD STRUCT payload, not a complete WORLD chunk.</param>
    /// <param name="header">The raw declaration, or default when fewer than 52 bytes are present.</param>
    /// <returns>Whether the legacy header is complete. Other WORLD revisions require their own layout selection.</returns>
    public static bool TryReadLegacy(ReadOnlySpan<byte> payload, out RenderWareWorldHeader header)
    {
        header = default;
        if (payload.Length < LegacyHeaderSize)
        {
            return false;
        }

        header = new RenderWareWorldHeader(BinaryPrimitives.ReadUInt32LittleEndian(payload),
            ReadVector(payload[4..]), ReadVector(payload[16..]),
            BinaryPrimitives.ReadInt32LittleEndian(payload[28..]),
            BinaryPrimitives.ReadInt32LittleEndian(payload[32..]),
            BinaryPrimitives.ReadInt32LittleEndian(payload[36..]),
            BinaryPrimitives.ReadInt32LittleEndian(payload[40..]),
            BinaryPrimitives.ReadInt32LittleEndian(payload[44..]),
            BinaryPrimitives.ReadUInt32LittleEndian(payload[48..]));
        return true;
    }

    /// <summary>Reads the 64-byte WORLD declaration only for its observed raw library identifier.</summary>
    /// <param name="payload">Exactly the bounded 64-byte WORLD STRUCT body, without a chunk header or suffix.</param>
    /// <param name="libraryId">The enclosing WORLD chunk's raw library word, not a wrapper ID or decoded version.</param>
    /// <param name="header">The raw declaration, or default when the identifier or size does not match.</param>
    /// <returns>Whether the identifier is 0x1C020065 and the body has exactly 64 bytes.</returns>
    /// <remarks>
    ///     The observed version is 3.7.0.2 with build 0x65. Other builds, revisions, and wrapper identifiers
    ///     are refused even when they decode to a similar version. No layout is guessed from byte length.
    ///     This constant-time, allocation-free reader preserves signed declarations and raw flags; native
    ///     geometry admission, count agreement, root-kind interpretation and bounds checks belong to callers.
    ///     The returned value contains no borrowed byte storage.
    /// </remarks>
    public static bool TryRead3702(ReadOnlySpan<byte> payload, uint libraryId, out RenderWareWorldHeader3702 header)
    {
        header = default;
        if (libraryId != Observed3702LibraryId || payload.Length != Header3702Size)
        {
            return false;
        }

        header = new RenderWareWorldHeader3702(BinaryPrimitives.ReadInt32LittleEndian(payload),
            ReadVector(payload[4..]),
            BinaryPrimitives.ReadInt32LittleEndian(payload[16..]),
            BinaryPrimitives.ReadInt32LittleEndian(payload[20..]),
            BinaryPrimitives.ReadInt32LittleEndian(payload[24..]),
            BinaryPrimitives.ReadInt32LittleEndian(payload[28..]),
            BinaryPrimitives.ReadInt32LittleEndian(payload[32..]),
            BinaryPrimitives.ReadUInt32LittleEndian(payload[36..]),
            ReadVector(payload[40..]), ReadVector(payload[52..]));
        return true;
    }

    /// <summary>Reads three floats from a caller-validated twelve-byte prefix, preserving source component order.</summary>
    /// <param name="bytes">A span containing at least twelve bytes.</param>
    /// <returns>The stored components without coordinate conversion.</returns>
    private static Vector3 ReadVector(ReadOnlySpan<byte> bytes)
    {
        return new Vector3(
            BinaryPrimitives.ReadSingleLittleEndian(bytes), BinaryPrimitives.ReadSingleLittleEndian(bytes[4..]),
            BinaryPrimitives.ReadSingleLittleEndian(bytes[8..]));
    }
}
