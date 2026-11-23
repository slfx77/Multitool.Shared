using System.Buffers.Binary;

namespace Slfx77.Multitool.WinUI.Direct3D12.Scenes;

/// <summary>Expands raw grayscale16 samples without Windows grayscale-to-RGBA precision reduction.</summary>
/// <remarks>
///     The caller first validates the complete PNG with <see cref="ScenePngAdmission" /> and obtains
///     raw Gray16 samples without color management. This helper preserves every sample bit and compares any
///     admitted PNG transparency marker in the original sixteen-bit domain. It does not decode PNG scanlines.
/// </remarks>
internal static class SceneGray16Pixels
{
    /// <summary>Copies each raw grayscale sample into straight RGBA16 while preserving exact PNG transparency.</summary>
    /// <param name="grayLittleEndian">The complete borrowed Gray16 buffer, with two little-endian bytes per pixel.</param>
    /// <param name="admittedPng">The immutable grayscale16 PNG already admitted by the strict PNG validator.</param>
    /// <param name="cancellationToken">Cancellation checked before allocation, between chunks and every 128 pixels.</param>
    /// <returns>Independent little-endian RGBA16 pixels; RGB retains the exact source sample and alpha is zero or 65535.</returns>
    /// <exception cref="InvalidDataException">
    ///     Decoded length, image header or transparency framing disagrees with the admitted
    ///     source.
    /// </exception>
    /// <exception cref="OperationCanceledException">Expansion is canceled; no partial buffer is returned.</exception>
    internal static byte[] Expand(ReadOnlySpan<byte> grayLittleEndian, ReadOnlySpan<byte> admittedPng,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var outputBytes = GetExpandedByteCount(grayLittleEndian.Length);
        if (admittedPng.Length < 33 || BinaryPrimitives.ReadUInt64BigEndian(admittedPng) != 0x89504E470D0A1A0AUL ||
            BinaryPrimitives.ReadUInt32BigEndian(admittedPng[8..]) != 13 ||
            !admittedPng.Slice(12, 4).SequenceEqual("IHDR"u8) || admittedPng[24] != 16 || admittedPng[25] != 0)
        {
            throw new InvalidDataException("Raw Gray16 expansion requires an admitted grayscale16 PNG.");
        }

        var width = BinaryPrimitives.ReadUInt32BigEndian(admittedPng[16..]);
        var height = BinaryPrimitives.ReadUInt32BigEndian(admittedPng[20..]);
        if (width == 0 || height == 0 || width > 16384 || height > 16384 ||
            (long)width * height * 2 != grayLittleEndian.Length)
        {
            throw new InvalidDataException("The raw Gray16 buffer does not match the admitted image dimensions.");
        }

        var transparent = ReadTransparency(admittedPng, cancellationToken);
        cancellationToken.ThrowIfCancellationRequested();
        var result = new byte[outputBytes];
        for (var offset = 0; offset < grayLittleEndian.Length; offset += 2)
        {
            if ((offset & 255) == 0)
            {
                cancellationToken.ThrowIfCancellationRequested();
            }

            var target = result.AsSpan(offset * 4, 8);
            var sample = grayLittleEndian.Slice(offset, 2);
            sample.CopyTo(target);
            sample.CopyTo(target[2..]);
            sample.CopyTo(target[4..]);
            var alpha = transparent == BinaryPrimitives.ReadUInt16LittleEndian(sample) ? (ushort)0 : ushort.MaxValue;
            BinaryPrimitives.WriteUInt16LittleEndian(target[6..], alpha);
        }

        cancellationToken.ThrowIfCancellationRequested();
        return result;
    }

    /// <summary>Checks the complete expanded allocation before source scanning or output allocation.</summary>
    /// <param name="grayByteCount">Positive byte length containing complete two-byte Gray16 samples.</param>
    /// <returns>The exact eight-byte-per-pixel RGBA16 buffer length, within the managed array ceiling.</returns>
    /// <exception cref="InvalidDataException">The source length is empty, negative, odd or too large for expanded storage.</exception>
    internal static int GetExpandedByteCount(int grayByteCount)
    {
        if (grayByteCount <= 0 || (grayByteCount & 1) != 0)
        {
            throw new InvalidDataException("A Gray16 buffer must contain complete two-byte samples.");
        }

        var bytes = (long)grayByteCount * 4;
        if (bytes > Array.MaxLength)
        {
            throw new InvalidDataException("The expanded Gray16 image exceeds the managed array limit.");
        }

        return (int)bytes;
    }

    /// <summary>
    ///     Locates the original grayscale transparency sample before the admitted IDAT run without copying chunk
    ///     payloads.
    /// </summary>
    /// <param name="png">A previously validated grayscale16 PNG whose IHDR identity was already checked.</param>
    /// <param name="cancellationToken">Cancellation checked before every bounded chunk step.</param>
    /// <returns>The big-endian tRNS sample value, or null when no transparency marker precedes image data.</returns>
    /// <exception cref="InvalidDataException">
    ///     Chunk bounds, marker size or image-data placement is inconsistent with prior
    ///     admission.
    /// </exception>
    /// <exception cref="OperationCanceledException">The operation was canceled.</exception>
    private static ushort? ReadTransparency(ReadOnlySpan<byte> png, CancellationToken cancellationToken)
    {
        ushort? transparent = null;
        var offset = 33;
        while (offset < png.Length)
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (png.Length - offset < 12)
            {
                throw new InvalidDataException("The admitted Gray16 PNG has a truncated chunk.");
            }

            var length = BinaryPrimitives.ReadUInt32BigEndian(png[offset..]);
            var end = checked(offset + length + 12);
            if (end > png.Length)
            {
                throw new InvalidDataException("The admitted Gray16 PNG chunk exceeds its encoded extent.");
            }

            var type = png.Slice(offset + 4, 4);
            if (type.SequenceEqual("IDAT"u8))
            {
                return transparent;
            }

            if (type.SequenceEqual("tRNS"u8))
            {
                if (length != 2 || transparent.HasValue)
                {
                    throw new InvalidDataException("The admitted Gray16 PNG has an invalid transparency marker.");
                }

                transparent = BinaryPrimitives.ReadUInt16BigEndian(png.Slice(offset + 8, 2));
            }

            if (type.SequenceEqual("IEND"u8))
            {
                break;
            }

            offset = checked((int)end);
        }

        throw new InvalidDataException("The admitted Gray16 PNG has no image data.");
    }
}
