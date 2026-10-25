using System.Buffers.Binary;
using SixLabors.ImageSharp;
using SixLabors.ImageSharp.Formats;
using SixLabors.ImageSharp.Memory;
using SixLabors.ImageSharp.PixelFormats;

namespace Slfx77.Multitool.Media.Images;

/// <summary>Decodes admitted grayscale16 PNG samples without an intermediate color or reduced-precision format.</summary>
/// <remarks>
///     The caller retains complete PNG validation and aggregate memory admission. This boundary checks the
///     grayscale16 header, expected dimensions and two-byte output allocation before decoding. A private Q16 decoder
///     is used only when its conservative buffers fit the existing byte allowance; larger or animated sources retain
///     the prior decoder. Q16 copies its original R channel; the compatibility path uses L16, preserving the value even when
///     tRNS marks it transparent. Transparency is applied separately by the caller using the original PNG marker.
///     No color management, resizing, premultiplication or RGB-to-luminance conversion occurs. Synchronous decoding
///     observes cancellation at borrowed source reads and output groups; codec computation between reads cannot
///     be interrupted. The compatibility decoder's private one-worker allocator retains no pool and caps each
///     allocation group at the decoded payload rounded to MiB, with a four-MiB minimum. The static Q16 path admits
///     its separate conservative pixel/output/encoded buffer requirement against that allowance. Neither policy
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
    /// <exception cref="ImageFormatException">The admitted PNG cannot be decoded.</exception>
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
            throw new InvalidDataException(
                "Raw Gray16 decoding requires matching admitted grayscale16 PNG dimensions.");

        using var source = new MemoryStream(admittedPng, false);
        using var borrowed = new ImageFramePrefixStream(source, 0, null, cancellationToken);
        var allowance = Math.Max(4, (int)(((long)byteCount + 1048575) / 1048576)) * 1048576L;
        if (StaticImagePixels.Fits(width, height, 2, admittedPng.LongLength, allowance) &&
            StaticImagePixels.Supports(borrowed, "PNG", cancellationToken))
            return StaticImagePixels.DecodeGray16(borrowed, width, height, allowance, cancellationToken);

        using var decoded = Image.Load<L16>(CreateOptions(byteCount), borrowed);
        cancellationToken.ThrowIfCancellationRequested();
        if (decoded.Width != width || decoded.Height != height || decoded.Frames.Count != 1)
            throw new InvalidDataException(
                "The Gray16 decoder changed the admitted dimensions or default frame count.");
        var result = new byte[byteCount];
        decoded.ProcessPixelRows(accessor =>
        {
            for (var y = 0; y < height; y++)
            {
                cancellationToken.ThrowIfCancellationRequested();
                var row = accessor.GetRowSpan(y);
                var destination = result.AsSpan(y * width * 2, width * 2);
                for (var x = 0; x < width; x++)
                {
                    if ((x & 127) == 0) cancellationToken.ThrowIfCancellationRequested();
                    BinaryPrimitives.WriteUInt16LittleEndian(destination.Slice(x * 2, 2), row[x].PackedValue);
                }
            }
        });
        cancellationToken.ThrowIfCancellationRequested();
        return result;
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
            throw new InvalidDataException("The raw Gray16 image exceeds the managed array limit.");
        return (int)bytes;
    }

    /// <summary>Creates isolated PNG decoder settings with one worker, one retained frame and no allocator pool.</summary>
    /// <param name="byteCount">The already admitted two-byte-per-pixel output size.</param>
    /// <returns>Metadata-free decoder options whose per-allocation-group ceiling covers the admitted image.</returns>
    private static DecoderOptions CreateOptions(int byteCount)
    {
        const int mebibyte = 1024 * 1024;
        var configuration = Configuration.Default.Clone();
        configuration.MaxDegreeOfParallelism = 1;
        configuration.MemoryAllocator = MemoryAllocator.Create(new MemoryAllocatorOptions
        {
            AllocationLimitMegabytes = Math.Max(4, (int)(((long)byteCount + mebibyte - 1) / mebibyte)),
            MaximumPoolSizeMegabytes = 0
        });
        return new DecoderOptions { Configuration = configuration, MaxFrames = 1, SkipMetadata = true };
    }
}
