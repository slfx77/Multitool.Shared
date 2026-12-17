using System.Buffers.Binary;

namespace Slfx77.Multitool.Media.Images;

/// <summary>Recontainers finite little-endian RGBA binary16 or binary32 words as an uncompressed scanline OpenEXR.</summary>
/// <remarks>
///     This fixed profile preserves sample bits without a color transfer, alpha operation or numerical conversion.
///     It has no DDS, model, Blender or GLB dependency. The caller retains stable input ownership during the call.
/// </remarks>
internal static class OpenExrScanlineEncoder
{
    private const int HeaderBytes = 331;

    /// <summary>Calculates the exact encoded size without accessing pixels or allocating image storage.</summary>
    /// <param name="width">Positive width of the single surface.</param>
    /// <param name="height">Positive height of the single surface.</param>
    /// <param name="singlePrecision">Selects four-byte FLOAT rather than two-byte HALF samples.</param>
    /// <returns>The complete header, offset table, scanline headers and selected sample size.</returns>
    /// <exception cref="ArgumentOutOfRangeException">A dimension is not positive.</exception>
    /// <exception cref="OverflowException">The declared size exceeds signed 64-bit accounting.</exception>
    internal static long GetEncodedLength(int width, int height, bool singlePrecision)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(width);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(height);
        return checked(HeaderBytes + 16L * height + (singlePrecision ? 16L : 8L) * width * height);
    }

    /// <summary>Returns owned EXR bytes containing the original finite sample words, including either signed zero.</summary>
    /// <param name="width">Positive width in pixels.</param>
    /// <param name="height">Positive height in pixels.</param>
    /// <param name="pixels">Exactly width*height*(8 or 16) stable borrowed bytes, top row first, interleaved RGBA.</param>
    /// <param name="singlePrecision">Selects FLOAT rather than HALF storage without numerical conversion.</param>
    /// <param name="maximumEncodedBytes">Positive inclusive output allowance; source ownership is budgeted by its caller.</param>
    /// <param name="cancellationToken">Cancels validation, bounded sample work and final publication.</param>
    /// <returns>One complete owned array; no source storage is copied beyond its encoded representation.</returns>
    /// <exception cref="ArgumentOutOfRangeException">A dimension or budget is not positive.</exception>
    /// <exception cref="ArgumentException">The input byte length is not exact.</exception>
    /// <exception cref="OverflowException">Declared size arithmetic overflows.</exception>
    /// <exception cref="InvalidDataException">The encoded size exceeds the budget or managed array ceiling.</exception>
    /// <exception cref="NotSupportedException">A sample word represents infinity or NaN; nothing is sanitized.</exception>
    /// <exception cref="OperationCanceledException">Cancellation prevents a complete result from being returned.</exception>
    /// <remarks>
    ///     Finite validation precedes the only image-sized allocation. Extra workspace is bounded scalar/header state.
    ///     The source is never disposed or changed. Caller memory-access failures propagate without a published result.
    /// </remarks>
    internal static byte[] Encode(int width, int height, ReadOnlyMemory<byte> pixels, bool singlePrecision,
        long maximumEncodedBytes, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(maximumEncodedBytes);
        var encodedLength = GetEncodedLength(width, height, singlePrecision);
        var componentBytes = singlePrecision ? 4 : 2;
        var pixelBytes = componentBytes * 4;
        var sourceLength = checked((long)pixelBytes * width * height);
        if (sourceLength != pixels.Length)
        {
            throw new ArgumentException("The RGBA input must contain exactly the declared number of complete pixels.",
                nameof(pixels));
        }

        if (encodedLength > maximumEncodedBytes || encodedLength > Array.MaxLength)
        {
            throw new InvalidDataException(
                "The scanline EXR exceeds its encoded byte allowance or managed array ceiling.");
        }

        var rowBytes = checked(width * pixelBytes);
        RequireFinite(pixels, componentBytes, cancellationToken);
        cancellationToken.ThrowIfCancellationRequested();
        var encoded = new byte[(int)encodedLength];
        WriteHeader(encoded, width, height, singlePrecision);
        var chunkStart = checked(HeaderBytes + height * 8);
        for (var y = 0; y < height; y++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            BinaryPrimitives.WriteUInt64LittleEndian(encoded.AsSpan(HeaderBytes + y * 8), (ulong)chunkStart);
            BinaryPrimitives.WriteInt32LittleEndian(encoded.AsSpan(chunkStart), y);
            BinaryPrimitives.WriteInt32LittleEndian(encoded.AsSpan(chunkStart + 4), rowBytes);
            var source = pixels.Span.Slice(y * rowBytes, rowBytes);
            cancellationToken.ThrowIfCancellationRequested();
            var destination = encoded.AsSpan(chunkStart + 8, rowBytes);
            for (var plane = 0; plane < 4; plane++)
            {
                for (var x = 0; x < width; x++)
                {
                    if ((x & 1023) == 0)
                    {
                        cancellationToken.ThrowIfCancellationRequested();
                    }

                    source.Slice(x * pixelBytes + (3 - plane) * componentBytes, componentBytes)
                        .CopyTo(destination.Slice((plane * width + x) * componentBytes, componentBytes));
                }
            }

            chunkStart += 8 + rowBytes;
        }

        cancellationToken.ThrowIfCancellationRequested();
        return encoded;
    }

    /// <summary>Rejects nonfinite HALF/FLOAT words before output allocation, preserving every finite bit pattern.</summary>
    private static void RequireFinite(ReadOnlyMemory<byte> pixels, int componentBytes, CancellationToken token)
    {
        var source = pixels.Span;
        for (var at = 0; at < source.Length; at += componentBytes)
        {
            if ((at & 4095) == 0)
            {
                token.ThrowIfCancellationRequested();
            }

            var nonfinite = componentBytes == 2
                ? (BinaryPrimitives.ReadUInt16LittleEndian(source[at..]) & 0x7c00) == 0x7c00
                : (BinaryPrimitives.ReadUInt32LittleEndian(source[at..]) & 0x7f800000) == 0x7f800000;
            if (nonfinite)
            {
                throw new NotSupportedException("This EXR profile does not admit infinity or NaN sample words.");
            }
        }
    }

    /// <summary>Writes the fixed eight-attribute v2 profile directly into the already admitted output.</summary>
    private static void WriteHeader(Span<byte> output, int width, int height, bool singlePrecision)
    {
        BinaryPrimitives.WriteUInt32LittleEndian(output, 20000630);
        BinaryPrimitives.WriteUInt32LittleEndian(output[4..], 2);
        var at = 8;
        var channels = Attribute(output, ref at, "channels"u8, "chlist"u8, 73);
        channels.Clear();
        var channelAt = 0;
        foreach (var name in "ABGR"u8)
        {
            channels[channelAt] = name;
            BinaryPrimitives.WriteInt32LittleEndian(channels[(channelAt + 2)..], singlePrecision ? 2 : 1);
            BinaryPrimitives.WriteInt32LittleEndian(channels[(channelAt + 10)..], 1);
            BinaryPrimitives.WriteInt32LittleEndian(channels[(channelAt + 14)..], 1);
            channelAt += 18;
        }

        Attribute(output, ref at, "compression"u8, "compression"u8, 1)[0] = 0;
        Window(Attribute(output, ref at, "dataWindow"u8, "box2i"u8, 16), width, height);
        Window(Attribute(output, ref at, "displayWindow"u8, "box2i"u8, 16), width, height);
        Attribute(output, ref at, "lineOrder"u8, "lineOrder"u8, 1)[0] = 0;
        BinaryPrimitives.WriteUInt32LittleEndian(Attribute(output, ref at, "pixelAspectRatio"u8, "float"u8, 4),
            0x3f800000);
        Attribute(output, ref at, "screenWindowCenter"u8, "v2f"u8, 8).Clear();
        BinaryPrimitives.WriteUInt32LittleEndian(Attribute(output, ref at, "screenWindowWidth"u8, "float"u8, 4),
            0x3f800000);
        output[at++] = 0;
        if (at != HeaderBytes)
        {
            throw new InvalidOperationException("The fixed scanline EXR header length changed.");
        }
    }

    /// <summary>Writes bounded ASCII name/type and length fields, returning only the admitted attribute value span.</summary>
    private static Span<byte> Attribute(Span<byte> output, ref int at, ReadOnlySpan<byte> name,
        ReadOnlySpan<byte> type, int length)
    {
        name.CopyTo(output[at..]);
        at += name.Length;
        output[at++] = 0;
        type.CopyTo(output[at..]);
        at += type.Length;
        output[at++] = 0;
        BinaryPrimitives.WriteInt32LittleEndian(output[at..], length);
        at += 4;
        var value = output.Slice(at, length);
        at += length;
        return value;
    }

    /// <summary>Writes an exact zero-origin inclusive window without inferring a source projection or pixel aspect.</summary>
    private static void Window(Span<byte> value, int width, int height)
    {
        value.Clear();
        BinaryPrimitives.WriteInt32LittleEndian(value[8..], width - 1);
        BinaryPrimitives.WriteInt32LittleEndian(value[12..], height - 1);
    }
}
