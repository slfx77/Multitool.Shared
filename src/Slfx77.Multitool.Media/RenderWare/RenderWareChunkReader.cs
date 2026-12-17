// SPDX-License-Identifier: 0BSD

using System.Buffers.Binary;

namespace Slfx77.Multitool.Media.RenderWare;

/// <summary>Reads little-endian chunk declarations and optionally enforces complete payload bounds without copying input.</summary>
public static class RenderWareChunkReader
{
    /// <summary>The byte count of a chunk header, independent of its payload.</summary>
    public const int HeaderSize = 12;

    /// <summary>Reads a raw header within a caller-selected parent range without requiring its declared payload to fit.</summary>
    /// <param name="data">Borrowed source bytes.</param>
    /// <param name="offset">The header's absolute byte offset.</param>
    /// <param name="endOffset">The exclusive parent boundary, which must not exceed the source length.</param>
    /// <param name="header">The original declaration, or default when the header or range is incomplete.</param>
    /// <returns>Whether all twelve header bytes fit in the valid range.</returns>
    public static bool TryReadHeader(ReadOnlySpan<byte> data, int offset, int endOffset,
        out RenderWareChunkHeader header)
    {
        header = default;
        if (offset < 0 || endOffset > data.Length || offset > endOffset || endOffset - offset < HeaderSize)
        {
            return false;
        }

        var bytes = data.Slice(offset, HeaderSize);
        header = new RenderWareChunkHeader(BinaryPrimitives.ReadUInt32LittleEndian(bytes),
            BinaryPrimitives.ReadUInt32LittleEndian(bytes[4..]), BinaryPrimitives.ReadUInt32LittleEndian(bytes[8..]));
        return true;
    }

    /// <summary>Reads one complete sibling chunk and advances only on success; it does not recursively interpret payloads.</summary>
    /// <param name="data">Borrowed source bytes; the returned payload has the same lifetime.</param>
    /// <param name="offset">The header offset, advanced to the next sibling only when the complete chunk fits.</param>
    /// <param name="endOffset">The exclusive parent boundary within the source.</param>
    /// <param name="header">The raw declaration on success, otherwise default.</param>
    /// <param name="payload">The exact borrowed declared payload on success, otherwise empty.</param>
    /// <returns>Whether a complete chunk was read without exceeding the parent or source.</returns>
    public static bool TryReadChunk(ReadOnlySpan<byte> data, ref int offset, int endOffset,
        out RenderWareChunkHeader header, out ReadOnlySpan<byte> payload)
    {
        header = default;
        payload = default;
        if (!TryReadHeader(data, offset, endOffset, out var candidate))
        {
            return false;
        }

        var payloadOffset = offset + HeaderSize;
        if (candidate.DeclaredSize > (uint)(endOffset - payloadOffset))
        {
            return false;
        }

        payload = data.Slice(payloadOffset, (int)candidate.DeclaredSize);
        header = candidate;
        offset = payloadOffset + payload.Length;
        return true;
    }
}
