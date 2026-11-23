using System.Buffers.Binary;
using System.IO.Compression;

namespace Slfx77.Multitool.WinUI.Direct3D12.Scenes;

/// <summary>
///     Checks bounded static-image PNG framing, checksums and complete filtered scanlines before Windows pixel
///     decoding.
/// </summary>
/// <remarks>
///     No filter reversal, palette lookup, color conversion or pixel reconstruction occurs here.
///     Ancillary payload semantics and animation frames beyond the default IDAT image remain outside this admission.
///     Unused trailing bytes inside the final IDAT are permitted by the PNG decoder recommendations.
/// </remarks>
internal static class ScenePngAdmission
{
    private const uint Ihdr = 0x49484452;
    private const uint Plte = 0x504C5445;
    private const uint Idat = 0x49444154;
    private const uint Iend = 0x49454E44;
    private const uint Trns = 0x74524E53;
    private static readonly uint[] CrcTable = CreateCrcTable();

    /// <summary>Admits one complete PNG default image under the native dimension and precision-preserving pixel budget policy.</summary>
    /// <param name="encoded">The caller's bounded immutable encoded copy, borrowed without another full copy.</param>
    /// <param name="remainingPixelBytes">
    ///     Nonnegative remaining decoded RGBA payload allowance: eight bytes per pixel for
    ///     16-bit samples, four otherwise.
    /// </param>
    /// <param name="cancellationToken">Cancellation checked during chunk CRCs and bounded inflation reads.</param>
    /// <returns>Dimensions and exact precision-preserving decoded RGBA byte count; no partial admission escapes.</returns>
    /// <exception cref="InvalidDataException">Framing, checksums, source layout or filtered-stream completeness is invalid.</exception>
    /// <exception cref="NotSupportedException">An unknown critical chunk needs another native capability.</exception>
    /// <exception cref="OperationCanceledException">Admission was canceled.</exception>
    internal static (uint Width, uint Height, long Bytes) Validate(ReadOnlyMemory<byte> encoded,
        long remainingPixelBytes, CancellationToken cancellationToken)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(remainingPixelBytes);
        cancellationToken.ThrowIfCancellationRequested();
        var header = ReadHeader(encoded.Span, remainingPixelBytes);
        var run = CheckChunks(encoded.Span, header.Color, header.Depth, cancellationToken);
        using var input = new ScenePngIdatStream(encoded, run.First, run.AfterLast, cancellationToken);
        using var inflater = new ZLibStream(input, CompressionMode.Decompress, true);
        Span<byte> scratch = stackalloc byte[8192];
        var channels =
            header.Color switch { 0 or 3 => 1, 2 => 3, 4 => 2, 6 => 4, _ => throw new InvalidDataException() };
        if (header.Interlace == 0)
        {
            CheckPass(inflater, header.Width, header.Height, channels, header.Depth, scratch, cancellationToken);
        }
        else
        {
            for (var pass = 0; pass < 7; pass++)
            {
                var size = PassSize(pass, header.Width, header.Height);
                CheckPass(inflater, size.Width, size.Height, channels, header.Depth, scratch, cancellationToken);
            }
        }

        cancellationToken.ThrowIfCancellationRequested();
        if (inflater.Read(scratch[..1]) != 0)
        {
            throw new InvalidDataException("The PNG zlib stream has extra filtered image bytes.");
        }

        return ((uint)header.Width, (uint)header.Height, header.Bytes);
    }

    /// <summary>Checks the leading image profile and budget before allocating inflater or decoded image storage.</summary>
    /// <param name="encoded">Bounded original encoded bytes.</param>
    /// <param name="remainingPixelBytes">Remaining decoded RGBA8 or RGBA16 payload allowance, selected by source precision.</param>
    /// <returns>Checked dimensions, source scanline layout and retained pixel byte count.</returns>
    private static (int Width, int Height, int Depth, int Color, int Interlace, long Bytes) ReadHeader(
        ReadOnlySpan<byte> encoded, long remainingPixelBytes)
    {
        if (encoded.Length < 33 || BinaryPrimitives.ReadUInt64BigEndian(encoded) != 0x89504E470D0A1A0AUL ||
            BinaryPrimitives.ReadUInt32BigEndian(encoded[8..]) != 13 ||
            BinaryPrimitives.ReadUInt32BigEndian(encoded[12..]) != Ihdr)
        {
            throw new InvalidDataException("The scene PNG has no complete leading IHDR chunk.");
        }

        var width = BinaryPrimitives.ReadUInt32BigEndian(encoded[16..]);
        var height = BinaryPrimitives.ReadUInt32BigEndian(encoded[20..]);
        if (width == 0 || height == 0 || width > 16384 || height > 16384)
        {
            throw new InvalidDataException("The scene PNG exceeds the native texture dimension domain.");
        }

        var depth = encoded[24];
        var color = encoded[25];
        var legalDepth = color switch
        {
            0 => depth is 1 or 2 or 4 or 8 or 16,
            3 => depth is 1 or 2 or 4 or 8,
            2 or 4 or 6 => depth is 8 or 16,
            _ => false
        };
        if (!legalDepth || encoded[26] != 0 || encoded[27] != 0 || encoded[28] > 1)
        {
            throw new InvalidDataException(
                "The PNG header has an invalid color, bit depth, compression, filter or interlace method.");
        }

        var bytes = checked((long)width * height * (depth == 16 ? 8 : 4));
        if (bytes > remainingPixelBytes || bytes > int.MaxValue)
        {
            throw new InvalidDataException("The scene PNG exceeds the retained pixel budget.");
        }

        return ((int)width, (int)height, depth, color, encoded[28], bytes);
    }

    /// <summary>Checks every chunk CRC/boundary, critical ordering and the single static IDAT zlib header.</summary>
    /// <param name="encoded">The complete bounded PNG copy.</param>
    /// <param name="color">The admitted PNG color type.</param>
    /// <param name="depth">The admitted source bit depth.</param>
    /// <param name="cancellationToken">Cancellation checked per chunk and per CRC block.</param>
    /// <returns>The exact consecutive IDAT run, without a descriptor list or concatenated payload allocation.</returns>
    private static (int First, int AfterLast) CheckChunks(ReadOnlySpan<byte> encoded, int color, int depth,
        CancellationToken cancellationToken)
    {
        var offset = 8;
        var first = -1;
        var afterLast = -1;
        var endedIdat = false;
        var paletteEntries = 0;
        var transparency = false;
        var zlibHeader = 0;
        var zlibHeaderBytes = 0;
        while (offset < encoded.Length)
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (encoded.Length - offset < 12)
            {
                throw new InvalidDataException("The PNG has a truncated chunk header or CRC.");
            }

            var length = BinaryPrimitives.ReadUInt32BigEndian(encoded[offset..]);
            if (length > (uint)(encoded.Length - offset - 12))
            {
                throw new InvalidDataException("The PNG chunk exceeds the encoded input.");
            }

            var count = checked((int)length);
            var name = encoded.Slice(offset + 4, 4);
            CheckName(name);
            var kind = BinaryPrimitives.ReadUInt32BigEndian(name);
            var data = encoded.Slice(offset + 8, count);
            if (Crc(encoded.Slice(offset + 4, count + 4), cancellationToken) !=
                BinaryPrimitives.ReadUInt32BigEndian(encoded[(offset + 8 + count)..]))
            {
                throw new InvalidDataException("The PNG chunk CRC does not match its type and contents.");
            }

            var next = checked(offset + 12 + count);
            if (kind == Ihdr)
            {
                if (offset != 8 || count != 13)
                {
                    throw new InvalidDataException("The PNG has a repeated or misplaced IHDR.");
                }
            }
            else if (kind == Idat)
            {
                if (endedIdat || (color == 3 && paletteEntries == 0))
                {
                    throw new InvalidDataException("The PNG IDAT ordering or palette is invalid.");
                }

                if (first < 0)
                {
                    first = offset;
                }

                afterLast = next;
                for (var index = 0; index < data.Length && zlibHeaderBytes < 2; index++, zlibHeaderBytes++)
                {
                    zlibHeader = (zlibHeader << 8) | data[index];
                }
            }
            else
            {
                if (first >= 0)
                {
                    endedIdat = true;
                }

                if (kind == Plte)
                {
                    if (first >= 0 || paletteEntries != 0 || transparency || color is 0 or 4 || count == 0 ||
                        count % 3 != 0 ||
                        count > 768 || (color == 3 && count / 3 > 1 << depth))
                    {
                        throw new InvalidDataException("The PNG palette length or ordering is invalid.");
                    }

                    paletteEntries = count / 3;
                }
                else if (kind == Trns)
                {
                    var legal = color switch
                    {
                        0 => count == 2, 2 => count == 6, 3 => paletteEntries > 0 && count <= paletteEntries,
                        _ => false
                    };
                    if (first >= 0 || transparency || !legal)
                    {
                        throw new InvalidDataException("The PNG transparency chunk is invalid.");
                    }

                    transparency = true;
                }
                else if (kind == Iend)
                {
                    if (count != 0 || first < 0 || next != encoded.Length)
                    {
                        throw new InvalidDataException("The PNG has no exact terminal IEND after image data.");
                    }

                    if (zlibHeaderBytes != 2 || zlibHeader % 31 != 0 || ((zlibHeader >> 8) & 15) != 8 ||
                        zlibHeader >> 12 > 7 || (zlibHeader & 32) != 0)
                    {
                        throw new InvalidDataException("The PNG zlib header or preset-dictionary flag is invalid.");
                    }

                    return (first, afterLast);
                }
                else if ((name[0] & 32) == 0)
                {
                    throw new NotSupportedException("The PNG contains an unsupported critical chunk.");
                }
            }

            offset = next;
        }

        throw new InvalidDataException("The PNG has no complete terminal IEND chunk.");
    }

    /// <summary>Checks the four PNG type letters and currently reserved uppercase third letter.</summary>
    /// <param name="name">Exactly four bounded chunk type bytes.</param>
    private static void CheckName(ReadOnlySpan<byte> name)
    {
        foreach (var value in name)
        {
            if (value is not (>= (byte)'A' and <= (byte)'Z') and not (>= (byte)'a' and <= (byte)'z'))
            {
                throw new InvalidDataException("The PNG chunk type is not four ASCII letters.");
            }
        }

        if ((name[2] & 32) != 0)
        {
            throw new InvalidDataException("The PNG chunk type uses the reserved lowercase third letter.");
        }
    }

    /// <summary>Checks filtered row boundaries and tags without reversing filters or allocating a pixel image.</summary>
    /// <param name="inflater">Actual public zlib decompressor over bounded checked IDAT payloads.</param>
    /// <param name="width">Pass width; empty passes emit no filter bytes.</param>
    /// <param name="height">Pass height.</param>
    /// <param name="channels">Source channels per pixel.</param>
    /// <param name="depth">Source bits per channel or palette index.</param>
    /// <param name="scratch">One reusable bounded output span.</param>
    /// <param name="cancellationToken">Cancellation observed per row and output chunk.</param>
    private static void CheckPass(ZLibStream inflater, int width, int height, int channels, int depth,
        Span<byte> scratch, CancellationToken cancellationToken)
    {
        if (width == 0 || height == 0)
        {
            return;
        }

        var rowBytes = checked((width * channels * depth + 7) / 8);
        for (var row = 0; row < height; row++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var filter = inflater.ReadByte();
            if (filter is < 0 or > 4)
            {
                throw new InvalidDataException("The PNG filtered scanline is missing or has an invalid filter tag.");
            }

            var remaining = rowBytes;
            while (remaining != 0)
            {
                cancellationToken.ThrowIfCancellationRequested();
                var count = inflater.Read(scratch[..Math.Min(remaining, scratch.Length)]);
                if (count == 0)
                {
                    throw new InvalidDataException("The PNG zlib stream ends before all filtered image bytes.");
                }

                remaining -= count;
            }
        }
    }

    /// <summary>Computes the exact seven Adam7 subimage dimensions, preserving empty-pass behavior.</summary>
    /// <param name="pass">Zero-based Adam7 pass.</param>
    /// <param name="width">Admitted source width.</param>
    /// <param name="height">Admitted source height.</param>
    /// <returns>Exact pass width and height.</returns>
    private static (int Width, int Height) PassSize(int pass, int width, int height)
    {
        var layout = pass switch
        {
            0 => (X: 0, Y: 0, Dx: 8, Dy: 8), 1 => (X: 4, Y: 0, Dx: 8, Dy: 8),
            2 => (X: 0, Y: 4, Dx: 4, Dy: 8), 3 => (X: 2, Y: 0, Dx: 4, Dy: 4),
            4 => (X: 0, Y: 2, Dx: 2, Dy: 4), 5 => (X: 1, Y: 0, Dx: 2, Dy: 2),
            6 => (X: 0, Y: 1, Dx: 1, Dy: 2), _ => throw new ArgumentOutOfRangeException(nameof(pass))
        };
        return (width <= layout.X ? 0 : (width - layout.X + layout.Dx - 1) / layout.Dx,
            height <= layout.Y ? 0 : (height - layout.Y + layout.Dy - 1) / layout.Dy);
    }

    /// <summary>Computes PNG's reflected IEEE CRC32 over type and payload with bounded cancellation intervals.</summary>
    /// <param name="bytes">Exact chunk type followed by contents; excludes length and stored CRC.</param>
    /// <param name="cancellationToken">Cancellation observed at most every 4096 bytes.</param>
    /// <returns>The PNG CRC32 check value.</returns>
    private static uint Crc(ReadOnlySpan<byte> bytes, CancellationToken cancellationToken)
    {
        var crc = uint.MaxValue;
        for (var index = 0; index < bytes.Length; index++)
        {
            if ((index & 4095) == 0)
            {
                cancellationToken.ThrowIfCancellationRequested();
            }

            crc = CrcTable[(crc ^ bytes[index]) & 255] ^ (crc >> 8);
        }

        return ~crc;
    }

    /// <summary>Creates the immutable one-KiB lookup table for PNG's specified CRC polynomial.</summary>
    /// <returns>All 256 one-byte reflected remainders.</returns>
    private static uint[] CreateCrcTable()
    {
        var table = new uint[256];
        for (uint index = 0; index < table.Length; index++)
        {
            var value = index;
            for (var bit = 0; bit < 8; bit++)
            {
                value = (value >> 1) ^ ((value & 1) == 0 ? 0 : 0xEDB88320u);
            }

            table[index] = value;
        }

        return table;
    }
}
