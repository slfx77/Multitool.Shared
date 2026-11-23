using System.Buffers.Binary;
using System.IO.Compression;

namespace Slfx77.Multitool.Media.Images;

/// <summary>Decodes admitted grayscale16 PNG samples without an intermediate color or reduced-precision format.</summary>
/// <remarks>
///     The caller retains complete PNG validation and aggregate memory admission. This boundary checks the
///     grayscale16 header, expected dimensions and two-byte output allocation before decoding. A private Q16 decoder
///     is used only when its conservative buffers fit the existing byte allowance; larger or animated sources use
///     a portable scanline decoder. Both paths preserve the original sample value even when
///     tRNS marks it transparent. Transparency is applied separately by the caller using the original PNG marker.
///     No color management, resizing, premultiplication or RGB-to-luminance conversion occurs. Synchronous decoding
///     observes cancellation at borrowed source reads, scanlines and output groups; codec computation between reads
///     cannot be interrupted. Portable decoding retains the two-byte output, two source-width scanlines and the
///     framework inflater's bounded working storage. The static Q16 path admits its separate conservative
///     pixel/output/encoded buffer requirement against the prior decoded-payload allowance rounded to MiB, with a
///     four-MiB minimum. Neither policy
///     claims a total process-memory bound or mutates a global native resource limit.
/// </remarks>
public static class PngGray16Decoder
{
    /// <summary>Returns the original default-image grayscale samples in an independently owned little-endian buffer.</summary>
    /// <param name="admittedPng">The complete, immutable grayscale16 PNG already admitted by the caller.</param>
    /// <param name="width">The admitted positive width, which must match IHDR.</param>
    /// <param name="height">The admitted positive height, which must match IHDR.</param>
    /// <param name="cancellationToken">
    ///     Cancellation checked before allocation, during encoded reads and every 128 output
    ///     pixels.
    /// </param>
    /// <returns>Exactly two little-endian bytes per source pixel, including original transparent sample values.</returns>
    /// <exception cref="ArgumentNullException">The encoded input is null.</exception>
    /// <exception cref="ArgumentOutOfRangeException">An expected dimension is not positive.</exception>
    /// <exception cref="InvalidDataException">
    ///     The header, decoded dimensions, frame count or output allocation disagrees with
    ///     admission.
    /// </exception>
    /// <exception cref="InvalidDataException">The admitted PNG cannot be decoded.</exception>
    /// <exception cref="OperationCanceledException">Decoding or output copying was canceled.</exception>
    public static byte[] Decode(byte[] admittedPng, int width, int height, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(admittedPng);
        cancellationToken.ThrowIfCancellationRequested();
        var byteCount = GetPixelByteCount(width, height);
        var header = admittedPng.AsSpan();
        if (header.Length < 33 || BinaryPrimitives.ReadUInt64BigEndian(header) != 0x89504E470D0A1A0AUL ||
            BinaryPrimitives.ReadUInt32BigEndian(header[8..]) != 13 || !header.Slice(12, 4).SequenceEqual("IHDR"u8) ||
            BinaryPrimitives.ReadUInt32BigEndian(header[16..]) != (uint)width ||
            BinaryPrimitives.ReadUInt32BigEndian(header[20..]) != (uint)height || header[24] != 16 || header[25] != 0 ||
            header[26] != 0 || header[27] != 0 || header[28] > 1)
        {
            throw new InvalidDataException(
                "Raw Gray16 decoding requires matching admitted grayscale16 PNG dimensions.");
        }

        using var source = new MemoryStream(admittedPng, false);
        using var borrowed = new ImageFramePrefixStream(source, 0, null, cancellationToken);
        var allowance = Math.Max(4, (int)(((long)byteCount + 1048575) / 1048576)) * 1048576L;
        if (StaticImagePixels.Fits(width, height, 2, admittedPng.LongLength, allowance) &&
            StaticImagePixels.Supports(borrowed, "PNG", cancellationToken))
        {
            return StaticImagePixels.DecodeGray16(borrowed, width, height, allowance, cancellationToken);
        }

        return DecodeDefaultImage(admittedPng, width, height, cancellationToken);
    }

    /// <summary>Inflates only the original IDAT image, scattering Adam7 samples without a second image buffer.</summary>
    /// <param name="admittedPng">The immutable PNG with its Gray16 header already checked by the public boundary.</param>
    /// <param name="width">The admitted image width.</param>
    /// <param name="height">The admitted image height.</param>
    /// <param name="token">Cancels chunk checks, compressed reads, scanlines and output groups.</param>
    /// <returns>Independently owned original samples in little-endian row order.</returns>
    internal static byte[] DecodeDefaultImage(byte[] admittedPng, int width, int height, CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        using var data = new PngDefaultImageDataStream(admittedPng, token);
        using var inflate = new ZLibStream(data, CompressionMode.Decompress);
        var result = new byte[GetPixelByteCount(width, height)];
        var current = new byte[checked(width * 2)];
        var previous = new byte[current.Length];
        uint checksumLow = 1, checksumHigh = 0;
        ReadOnlySpan<int> startX = [0, 4, 0, 2, 0, 1, 0];
        ReadOnlySpan<int> startY = [0, 0, 4, 0, 2, 0, 1];
        ReadOnlySpan<int> stepX = [8, 8, 4, 4, 2, 2, 1];
        ReadOnlySpan<int> stepY = [8, 8, 8, 4, 4, 2, 2];
        var interlaced = admittedPng[28] == 1;
        try
        {
            for (var pass = 0; pass < (interlaced ? 7 : 1); pass++)
            {
                var x0 = interlaced ? startX[pass] : 0;
                var y0 = interlaced ? startY[pass] : 0;
                var dx = interlaced ? stepX[pass] : 1;
                var dy = interlaced ? stepY[pass] : 1;
                if (x0 >= width || y0 >= height)
                {
                    continue;
                }

                var columns = (width - x0 - 1) / dx + 1;
                var rowBytes = checked(columns * 2);
                previous.AsSpan(0, rowBytes).Clear();
                for (long y = y0; y < height; y += dy)
                {
                    token.ThrowIfCancellationRequested();
                    var filter = inflate.ReadByte();
                    if (filter is < 0 or > 4)
                    {
                        throw new InvalidDataException("PNG scanline has no supported filter byte.");
                    }

                    AddChecksum((byte)filter, ref checksumLow, ref checksumHigh);
                    var row = current.AsSpan(0, rowBytes);
                    ReadRow(inflate, row, token);
                    for (var index = 0; index < rowBytes; index++)
                    {
                        if ((index & 255) == 0)
                        {
                            token.ThrowIfCancellationRequested();
                        }

                        AddChecksum(row[index], ref checksumLow, ref checksumHigh);
                        var left = index >= 2 ? row[index - 2] : 0;
                        var above = previous[index];
                        var upperLeft = index >= 2 ? previous[index - 2] : 0;
                        var prediction = filter switch
                        {
                            1 => left,
                            2 => above,
                            3 => (left + above) / 2,
                            4 => Paeth(left, above, upperLeft),
                            _ => 0
                        };
                        row[index] = unchecked((byte)(row[index] + prediction));
                    }

                    for (var column = 0; column < columns; column++)
                    {
                        if ((column & 127) == 0)
                        {
                            token.ThrowIfCancellationRequested();
                        }

                        var offset = checked((int)((y * width + x0 + (long)column * dx) * 2));
                        result[offset] = row[column * 2 + 1];
                        result[offset + 1] = row[column * 2];
                    }

                    (current, previous) = (previous, current);
                }
            }

            token.ThrowIfCancellationRequested();
            if (inflate.ReadByte() != -1)
            {
                throw new InvalidDataException("PNG image contains more decompressed bytes than its scanlines.");
            }

            if (((checksumHigh << 16) | checksumLow) != data.ExpectedAdler32)
            {
                throw new InvalidDataException("PNG image has a truncated or invalid zlib checksum.");
            }
        }
        catch (InvalidDataException error)
        {
            throw new InvalidDataException("Invalid grayscale16 PNG image data.", error);
        }

        token.ThrowIfCancellationRequested();
        return result;
    }

    /// <summary>Reads a bounded scanline while distinguishing premature inflater EOF from a complete row.</summary>
    private static void ReadRow(Stream inflate, Span<byte> row, CancellationToken token)
    {
        while (!row.IsEmpty)
        {
            token.ThrowIfCancellationRequested();
            var count = inflate.Read(row[..Math.Min(row.Length, 65536)]);
            token.ThrowIfCancellationRequested();
            if (count == 0)
            {
                throw new InvalidDataException("PNG image ends within a scanline.");
            }

            row = row[count..];
        }
    }

    /// <summary>Computes the byte-domain PNG Paeth predictor with the required left-then-above tie order.</summary>
    private static int Paeth(int left, int above, int upperLeft)
    {
        var estimate = left + above - upperLeft;
        var leftDistance = Math.Abs(estimate - left);
        var aboveDistance = Math.Abs(estimate - above);
        var upperLeftDistance = Math.Abs(estimate - upperLeft);
        return leftDistance <= aboveDistance && leftDistance <= upperLeftDistance ? left :
            aboveDistance <= upperLeftDistance ? above : upperLeft;
    }

    /// <summary>Tracks the original filtered bytes to reject a missing or substituted zlib trailer.</summary>
    private static void AddChecksum(byte value, ref uint low, ref uint high)
    {
        low = (low + value) % 65521;
        high = (high + low) % 65521;
    }

    /// <summary>Admits complete two-byte pixels before constructing a decoder or allocating output.</summary>
    /// <param name="width">The positive source width.</param>
    /// <param name="height">The positive source height.</param>
    /// <returns>The checked raw grayscale payload within the managed array limit.</returns>
    /// <exception cref="ArgumentOutOfRangeException">A dimension is not positive.</exception>
    /// <exception cref="InvalidDataException">The decoded grayscale payload exceeds the managed array limit.</exception>
    internal static int GetPixelByteCount(int width, int height)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(width);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(height);
        var bytes = checked((long)width * height * 2);
        if (bytes > Array.MaxLength)
        {
            throw new InvalidDataException("The raw Gray16 image exceeds the managed array limit.");
        }

        return (int)bytes;
    }
}
