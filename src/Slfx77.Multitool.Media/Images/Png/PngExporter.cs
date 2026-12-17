using System.Buffers;
using System.Buffers.Binary;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using Slfx77.Multitool.Core.Media;
using Slfx77.Multitool.Core.Operations;
using Slfx77.Multitool.Media.IO;

namespace Slfx77.Multitool.Media.Images;

/// <summary>Shares managed raw PNG encoding and the applications' existing image normalization helpers.</summary>
/// <remarks>
///     Normalized inputs remain borrowed until encoding completes and their memory is never mutated or disposed.
///     RGB24/RGBA8 use two row buffers, bounded IDAT storage and external zlib workspace; they preserve exact straight
///     pixels,
///     including RGB under zero alpha, while compressed PNG bytes may differ from the previous encoder.
///     Ordinary-array RGBA16 also uses bounded rows; every memory-manager source is copied row-wise in full before
///     the same owned encoder starts writing, retaining the existing source-failure boundary.
///     Encoded normalization uses owned native
///     raster frames and the managed PNG/APNG writer, preserving complete displayed frames and authored timing.
///     Incompatible color profiles become active sRGB with exact original profiles retained as non-active provenance.
///     File publication still uses a sibling temporary file. Explicit memory-returning
///     APIs additionally retain a complete encoded PNG; no total process-memory or encoded-byte parity claim is made.
/// </remarks>
public static class PngExporter
{
    /// <summary>Publishes an already encoded PNG without changing its bytes or allocating another complete payload.</summary>
    /// <param name="encoded">Producer-validated PNG bytes borrowed unchanged until completion.</param>
    /// <param name="path">The caller's planned output path, including the filename.</param>
    /// <param name="overwrite">Whether a completed output may replace an existing destination.</param>
    /// <param name="cancellationToken">Cancellation during bounded copying and before publication.</param>
    /// <returns>Completion after the shared staged writer commits the exact payload.</returns>
    /// <remarks>
    ///     The producer owns PNG validation. The shared stream publisher owns its 64 KiB buffer and temporary file;
    ///     no decode/re-encode cycle changes source metadata, palettes or ancillary chunks.
    /// </remarks>
    public static async Task SaveEncodedAsync(byte[] encoded, string path, bool overwrite = true,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(encoded);
        ArgumentException.ThrowIfNullOrWhiteSpace(path);
        using var source = new MemoryStream(encoded, false);
        await StagedStreamExport.WriteAsync(source, path, encoded.LongLength, overwrite,
            cancellationToken: cancellationToken).ConfigureAwait(false);
    }

    /// <summary>Encodes away from the calling UI thread and commits a complete PNG beside its destination.</summary>
    /// <param name="image">Stable top-left RGBA pixels retained by the caller until completion.</param>
    /// <param name="path">The output path; missing parent directories are created.</param>
    /// <param name="overwrite">Whether a completed file may replace an existing destination.</param>
    /// <param name="cancellationToken">Cancels encoding and prevents replacement before the commit point.</param>
    /// <returns>Completion after the encoded file is closed and renamed into place.</returns>
    /// <exception cref="IOException">Encoding, writing or the final move fails; the previous destination remains intact.</exception>
    /// <exception cref="OperationCanceledException">Cancellation wins before the final file move.</exception>
    /// <exception cref="AggregateException">Both encoding or publication and removal of the owned temporary file fail.</exception>
    public static Task SavePngAsync(DecodedImage image, string path, bool overwrite = true,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(image);
        ArgumentException.ThrowIfNullOrWhiteSpace(path);
        return Task.Run(() => SaveCoreAsync(image, path, overwrite, cancellationToken), cancellationToken);
    }

    /// <summary>Retains the existing synchronous RGBA file-writing API with atomic destination replacement.</summary>
    /// <param name="outputPath">The PNG destination, including its filename.</param>
    /// <param name="width">Positive pixel width.</param>
    /// <param name="height">Positive pixel height.</param>
    /// <param name="rgbaPixels">Exactly width times height times four straight-alpha RGBA bytes.</param>
    public static void WritePng(string outputPath, int width, int height, byte[] rgbaPixels)
    {
        ArgumentNullException.ThrowIfNull(rgbaPixels);
        var expected = (long)width * height * 4;
        if (rgbaPixels.Length != expected)
        {
            throw new ArgumentException(
                $"Expected {expected} bytes of RGBA for a {width}x{height} image, got {rgbaPixels.Length}.",
                nameof(rgbaPixels));
        }

        SavePngAsync(new DecodedImage(width, height, rgbaPixels), outputPath).GetAwaiter().GetResult();
    }

    /// <summary>Encodes borrowed opaque RGB24 pixels and atomically replaces the PNG destination.</summary>
    /// <param name="outputPath">The PNG destination, including its filename; missing parents are created after validation.</param>
    /// <param name="width">Positive pixel width.</param>
    /// <param name="height">Positive pixel height.</param>
    /// <param name="rgbPixels">
    ///     At least width times height times three top-left, row-major RGB bytes; trailing bytes are
    ///     ignored.
    /// </param>
    /// <exception cref="ArgumentNullException">The pixel buffer or destination is null.</exception>
    /// <exception cref="ArgumentException">The destination is blank or the pixel buffer is too short.</exception>
    /// <exception cref="ArgumentOutOfRangeException">A dimension is not positive.</exception>
    /// <exception cref="OverflowException">The required pixel extent exceeds a signed 32-bit byte count.</exception>
    /// <exception cref="IOException">Encoding, writing or publication fails; the previous destination remains intact.</exception>
    /// <exception cref="AggregateException">Both encoding or publication and removal of the owned temporary file fail.</exception>
    /// <remarks>
    ///     The caller keeps pixels stable until this synchronous, noncancelable call returns. One worker borrows the
    ///     RGB24 prefix without copying or expanding it to RGBA, using managed Paeth/Optimal RGB8 encoding and
    ///     the former default physical density. Encoder work and asynchronous writes run away from a UI context.
    ///     Two RGB row buffers, bounded IDAT storage and external zlib workspace are retained; no complete PNG
    ///     buffer or total process-memory bound is introduced. Compressed bytes and size may differ.
    /// </remarks>
    public static void WritePngRgb(string outputPath, int width, int height, byte[] rgbPixels)
    {
        ArgumentNullException.ThrowIfNull(rgbPixels);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(width);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(height);
        var pixels = rgbPixels.AsMemory(0, checked(width * height * 3));
        ArgumentException.ThrowIfNullOrWhiteSpace(outputPath);
        Task.Run(() => StagedStreamExport.WriteGeneratedAsync(outputPath,
            (output, token) => RawPngEncoder.EncodeRgbAsync(width, height, pixels, output, token),
            true, cancellationToken: CancellationToken.None), CancellationToken.None).GetAwaiter().GetResult();
    }

    /// <summary>Encodes borrowed normalized pixels to a complete owned PNG byte array.</summary>
    /// <param name="image">Stable RGBA pixels retained through this call.</param>
    /// <param name="cancellationToken">Cancellation passed to the encoder.</param>
    /// <returns>The complete encoded PNG; the input memory is unchanged.</returns>
    public static byte[] Encode(DecodedImage image, CancellationToken cancellationToken = default)
    {
        using var buffer = new MemoryStream();
        WriteAsync(image, buffer, cancellationToken).GetAwaiter().GetResult();
        return buffer.ToArray();
    }

    /// <summary>Encodes borrowed sixteen-bit samples to a complete RGBA16 PNG without quantization or alpha premultiplication.</summary>
    /// <param name="image">Stable little-endian RGBA16 pixels retained unchanged through this call.</param>
    /// <param name="cancellationToken">Cancels sample copying, PNG encoding and result publication.</param>
    /// <returns>Owned complete PNG bytes with exactly sixteen bits per channel, including transparent RGB.</returns>
    /// <exception cref="ArgumentNullException">The image is null.</exception>
    /// <exception cref="OperationCanceledException">Cancellation prevents a completed result from being returned.</exception>
    /// <remarks>
    ///     Ordinary arrays/slices use two rows, bounded IDAT storage and external zlib workspace. Every memory-manager
    ///     source retains one complete owned RGBA16 copy before managed encoding. This memory-returning API
    ///     additionally retains the complete encoded output buffer and its returned array copy.
    /// </remarks>
    public static byte[] Encode(Rgba16Image image, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(image);
        cancellationToken.ThrowIfCancellationRequested();
        using var buffer = new MemoryStream();
        WriteAsync(image, buffer, cancellationToken).GetAwaiter().GetResult();
        cancellationToken.ThrowIfCancellationRequested();
        var result = buffer.ToArray();
        cancellationToken.ThrowIfCancellationRequested();
        return result;
    }

    /// <summary>Retains the existing array encoder, including its unused trailing-byte behavior.</summary>
    /// <param name="width">Positive pixel width.</param>
    /// <param name="height">Positive pixel height.</param>
    /// <param name="rgbaPixels">At least width times height times four RGBA bytes.</param>
    /// <returns>An owned PNG byte array.</returns>
    public static byte[] WritePngToMemory(int width, int height, byte[] rgbaPixels)
    {
        ArgumentNullException.ThrowIfNull(rgbaPixels);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(width);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(height);
        return Encode(new DecodedImage(width, height, rgbaPixels.AsMemory(0, checked(width * height * 4))));
    }

    /// <summary>Streams encoded PNG chunks without taking ownership of the destination or input pixels.</summary>
    /// <param name="image">Borrowed normalized pixels that must remain stable until completion.</param>
    /// <param name="destination">A writable caller-owned stream; failures may leave a partial stream payload.</param>
    /// <param name="cancellationToken">Cancellation checked during bounded row/checksum work and physical writes.</param>
    /// <returns>Completion after encoding; the caller retains the open destination.</returns>
    public static async Task WriteAsync(DecodedImage image, Stream destination,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(image);
        ArgumentNullException.ThrowIfNull(destination);
        if (!destination.CanWrite)
        {
            throw new ArgumentException("The PNG destination must be writable.", nameof(destination));
        }

        cancellationToken.ThrowIfCancellationRequested();
        await RawPngEncoder.EncodeAsync(image, destination, cancellationToken).ConfigureAwait(false);
        cancellationToken.ThrowIfCancellationRequested();
    }

    /// <summary>Writes a sixteen-bit RGBA PNG while preserving source words, straight alpha and caller ownership.</summary>
    /// <param name="image">Borrowed top-left-origin little-endian RGBA16 pixels, stable until completion.</param>
    /// <param name="destination">Writable caller-owned stream; failures may leave partial encoded output.</param>
    /// <param name="cancellationToken">Cancellation checked per row, per 1024 pixels and throughout encoder writes.</param>
    /// <returns>Completion after all encoded bytes are written; the destination remains open.</returns>
    /// <exception cref="ArgumentNullException">The image or destination is null.</exception>
    /// <exception cref="ArgumentException">The destination is not writable.</exception>
    /// <exception cref="IOException">The destination cannot accept encoded bytes.</exception>
    /// <exception cref="OperationCanceledException">Copying or encoding is canceled.</exception>
    /// <remarks>
    ///     Call from a processing worker. Ordinary arrays/slices use two rows, bounded IDAT and external zlib workspace.
    ///     Every memory-manager source retains a complete raw copy before the managed encoder, so all borrowed
    ///     source reads still complete before output begins. No manager is admitted merely because it can expose an array.
    /// </remarks>
    public static async Task WriteAsync(Rgba16Image image, Stream destination,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(image);
        ArgumentNullException.ThrowIfNull(destination);
        if (!destination.CanWrite)
        {
            throw new ArgumentException("The PNG destination must be writable.", nameof(destination));
        }

        cancellationToken.ThrowIfCancellationRequested();
        // TryGetArray alone can unwrap a custom manager whose GetSpan may fault on a later row.
        // Exclude every manager first, retaining its exact copy-before-output behavior below.
        if (!MemoryMarshal.TryGetMemoryManager<byte, MemoryManager<byte>>(image.Pixels, out _) &&
            MemoryMarshal.TryGetArray(image.Pixels, out var storage))
        {
            await RawPngEncoder.EncodeRgba16Async(image, storage, destination, cancellationToken).ConfigureAwait(false);
            cancellationToken.ThrowIfCancellationRequested();
            return;
        }

        var copied = new byte[image.Pixels.Length];
        for (var y = 0; y < image.Height; y++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var rowBytes = checked(image.Width * 8);
            var source = image.Pixels.Span.Slice(checked(y * rowBytes), rowBytes);
            for (var offset = 0; offset < rowBytes; offset += 8192)
            {
                cancellationToken.ThrowIfCancellationRequested();
                var count = Math.Min(8192, rowBytes - offset);
                source.Slice(offset, count).CopyTo(copied.AsSpan(checked(y * rowBytes + offset), count));
            }
        }

        cancellationToken.ThrowIfCancellationRequested();
        var owned = new Rgba16Image(image.Width, image.Height, copied);
        await RawPngEncoder.EncodeRgba16Async(owned, new ArraySegment<byte>(copied), destination, cancellationToken)
            .ConfigureAwait(false);
        cancellationToken.ThrowIfCancellationRequested();
    }

    /// <summary>Returns PNG input unchanged, otherwise decodes by content and re-encodes to PNG.</summary>
    /// <param name="encoded">The source bytes, whose filename or extension is not trusted.</param>
    /// <returns>The original array for PNG input, or a newly encoded PNG.</returns>
    public static byte[] EnsurePng(byte[] encoded)
    {
        return EnsurePng(encoded, CancellationToken.None);
    }

    /// <summary>Retains exact PNG input or normalizes another recognized image with cancellable decoding and encoding.</summary>
    /// <param name="encoded">Unchanged complete input bytes; the same array is returned for a PNG signature.</param>
    /// <param name="cancellationToken">Cancels admission, complete image decoding and PNG encoding.</param>
    /// <returns>The original PNG array or independently owned normalized PNG bytes.</returns>
    /// <exception cref="ArgumentNullException">The input array is null.</exception>
    /// <exception cref="InvalidDataException">A non-PNG image or one of its frames is malformed or unsupported.</exception>
    /// <exception cref="OperationCanceledException">The request was canceled before the result is returned.</exception>
    /// <remarks>
    ///     PNG passthrough checks only the signature, as before. Non-PNG conversion preserves the
    ///     existing complete-frame decode, metadata and PNG encoding policy.
    ///     It does not resize, impose a thumbnail policy or restrict conversion to the first frame.
    /// </remarks>
    public static byte[] EnsurePng(byte[] encoded, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(encoded);
        cancellationToken.ThrowIfCancellationRequested();
        if (IsPng(encoded))
        {
            return encoded;
        }

        using var source = new MemoryStream(encoded, false);
        using var buffer = new MemoryStream();
        NormalizeAsync(source, buffer, cancellationToken).GetAwaiter().GetResult();
        cancellationToken.ThrowIfCancellationRequested();
        var result = buffer.ToArray();
        cancellationToken.ThrowIfCancellationRequested();
        return result;
    }

    /// <summary>Copies original PNG bytes or normalizes another image directly from a borrowed seekable stream.</summary>
    /// <param name="source">
    ///     Readable, seekable encoded input at its first image byte; its cursor is consumed and it stays
    ///     open.
    /// </param>
    /// <param name="cancellationToken">Cancels signature reads, decoding, encoding and result completion.</param>
    /// <returns>Owned PNG bytes, preserving every original byte for a PNG signature.</returns>
    /// <exception cref="ArgumentNullException">The source is null.</exception>
    /// <exception cref="NotSupportedException">
    ///     The source cannot read and seek, or original PNG bytes exceed the managed array
    ///     limit.
    /// </exception>
    /// <exception cref="IOException">The source changes length or cannot be read.</exception>
    /// <exception cref="InvalidDataException">A non-PNG image or one of its frames is malformed or unsupported.</exception>
    /// <exception cref="OperationCanceledException">The request was canceled before the result is returned.</exception>
    /// <remarks>
    ///     Call on a processing worker: decoding is synchronous with cancellation at source reads.
    ///     The caller serializes access and keeps source bytes stable. PNG passthrough checks only the signature,
    ///     including ancillary and trailing bytes unchanged. Other formats retain all frames, metadata and the
    ///     existing non-generic pixel type; no thumbnail policy is applied. Decoder pixels and complete output
    ///     PNG remain allocated, but no complete non-PNG encoded-input copy is staged.
    /// </remarks>
    public static byte[] EnsurePng(Stream source, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(source);
        cancellationToken.ThrowIfCancellationRequested();
        if (!source.CanRead || !source.CanSeek)
        {
            throw new NotSupportedException("PNG normalization requires readable, seekable input.");
        }

        var origin = source.Position;
        var length = source.Length;
        if (origin < 0 || origin > length)
        {
            throw new IOException("The source cursor is outside its declared extent.");
        }

        Span<byte> header = stackalloc byte[8];
        var read = source.ReadAtLeast(header, header.Length, false);
        cancellationToken.ThrowIfCancellationRequested();
        source.Position = origin;
        byte[] result;
        if (IsPng(header[..read]))
        {
            result = SourceFileRead.ReadBoundedBytes(source, Array.MaxLength, null, cancellationToken);
        }
        else
        {
            using var buffer = new MemoryStream();
            NormalizeAsync(source, buffer, cancellationToken).GetAwaiter().GetResult();
            cancellationToken.ThrowIfCancellationRequested();
            result = buffer.ToArray();
        }

        cancellationToken.ThrowIfCancellationRequested();
        if (source.Length != length)
        {
            throw new IOException("The encoded image changed length while reading.");
        }

        return result;
    }

    /// <summary>Edits only a PNG's default image in RGBA8 while retaining its complete animation and metadata.</summary>
    /// <param name="png">Complete PNG/APNG bytes, kept stable by the caller and never modified by this method.</param>
    /// <param name="edit">
    ///     Synchronous callback receiving width, height and an owned top-left straight-alpha RGBA8 canvas.
    ///     The memory is borrowed only during the callback and must not be retained or accessed concurrently.
    /// </param>
    /// <param name="cancellationToken">Cancels complete decoding, bounded digest work, encoding and result publication.</param>
    /// <returns>The original array if root pixels are unchanged; otherwise an independently owned RGBA PNG/APNG.</returns>
    /// <exception cref="ArgumentNullException">The source array or edit callback is null.</exception>
    /// <exception cref="InvalidDataException">The PNG or any declared animation frame is malformed.</exception>
    /// <exception cref="NotSupportedException">The existing PNG sample or metadata admission is exceeded.</exception>
    /// <exception cref="OperationCanceledException">Cancellation wins before the result is returned.</exception>
    /// <remarks>
    ///     Call from a processing worker. Complete validation precedes the callback, with no ICC/gamma transform,
    ///     orientation or resizing. Callback failures propagate unchanged. The callback owns cooperation during
    ///     its synchronous work; cancellation is checked immediately before and after it. SHA256 digests in 64 KiB
    ///     blocks detect a no-op without a second root canvas. An unchanged image retains every original encoded
    ///     byte, including ancillary data and trailing bytes. Changed output preserves later displayed RGBA8
    ///     canvases, exact delay fractions, play count and default-image participation using full SOURCE frames.
    ///     Sixteen-bit sources are quantized before editing/composition and expand each working byte by 257 into
    ///     sixteen-bit output, matching generic RGBA8 processing rather than claiming preserved original low bits.
    ///     Other sources produce RGBA8. Existing metadata adaptation applies to direct-color output; an actual edit
    ///     drops sBIT because arbitrary replacement samples invalidate the old significant-bit declaration.
    ///     Compressed bytes and sample layout may change. Owned complete canvases and encoded output remain allocated; this
    ///     API introduces no new pixel or process-memory allowance.
    /// </remarks>
    public static byte[] TransformRootRgba8(byte[] png, Action<int, int, Memory<byte>> edit,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(png);
        ArgumentNullException.ThrowIfNull(edit);
        cancellationToken.ThrowIfCancellationRequested();
        using var source = new MemoryStream(png, false);
        // A root edit republishes retained metadata, so keep strict ICC termination/checksum admission.
        var image = PngAnimationDecoder.ReadFrames(source, null, false, cancellationToken,
            requireCompleteMetadata: true);
        var pixels = image.Frames[0].Pixels;
        var originalDigest = RootDigest(pixels, cancellationToken);
        cancellationToken.ThrowIfCancellationRequested();
        edit(image.Width, image.Height, pixels);
        cancellationToken.ThrowIfCancellationRequested();
        var editedDigest = RootDigest(pixels, cancellationToken);
        cancellationToken.ThrowIfCancellationRequested();
        if (originalDigest.AsSpan().SequenceEqual(editedDigest))
        {
            return png;
        }

        // Arbitrary RGB/alpha edits invalidate sBIT. Preserve all other metadata and its IDAT-side ordering.
        for (var index = image.Metadata.Count - 1; index >= 0; index--)
        {
            if (image.Metadata[index].Type != "sBIT")
            {
                continue;
            }

            image.Metadata.RemoveAt(index);
            image.MetadataAfterImageData.Remove(index);
            foreach (var following in image.MetadataAfterImageData.Where(value => value > index).Order().ToArray())
            {
                image.MetadataAfterImageData.Remove(following);
                image.MetadataAfterImageData.Add(following - 1);
            }
        }

        image.AlphaWasReplaced = true;
        using var output = new MemoryStream();
        RawPngEncoder.EncodeSequenceAsync(image, 6, image.SourceBitDepth == 16 ? 16 : 8,
            output, cancellationToken).GetAwaiter().GetResult();
        cancellationToken.ThrowIfCancellationRequested();
        var result = output.ToArray();
        cancellationToken.ThrowIfCancellationRequested();
        return result;
    }

    /// <summary>Hashes an owned root canvas with bounded cancellation intervals and no second image-sized buffer.</summary>
    /// <param name="pixels">The immutable canvas during this digest pass.</param>
    /// <param name="cancellationToken">Cancels before each bounded block and digest publication.</param>
    /// <returns>An independently owned SHA256 digest.</returns>
    private static byte[] RootDigest(ReadOnlySpan<byte> pixels, CancellationToken cancellationToken)
    {
        using var hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
        for (var offset = 0; offset < pixels.Length;)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var count = Math.Min(65536, pixels.Length - offset);
            hash.AppendData(pixels.Slice(offset, count));
            offset += count;
        }

        cancellationToken.ThrowIfCancellationRequested();
        return hash.GetHashAndReset();
    }

    /// <summary>Replaces alpha with the maximum RGB channel for additive-art interchange export.</summary>
    /// <param name="encoded">The source image; its bytes are never modified.</param>
    /// <returns>An RGBA PNG retaining full alpha precision, including palette-image inputs.</returns>
    /// <remarks>This approximation affects exported artwork only. Native additive rendering keeps the source art.</remarks>
    public static byte[] BakeBrightnessIntoAlpha(byte[] encoded)
    {
        return BakeBrightnessIntoAlpha(encoded, CancellationToken.None);
    }

    /// <summary>Replaces alpha with max(R,G,B), ignoring authored alpha, with cancellable image processing.</summary>
    /// <param name="encoded">Encoded source artwork; the array is never modified.</param>
    /// <param name="cancellationToken">Cancellation observed during decoding, pixel rows and encoding.</param>
    /// <returns>An owned RGBA PNG whose root-frame alpha is replaced at full eight-bit working precision.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="encoded" /> is null.</exception>
    /// <exception cref="OperationCanceledException">Cancellation was requested; source bytes remain unchanged.</exception>
    /// <remarks>
    ///     This existing additive-art approximation is for interchange export. Original alpha is
    ///     deliberately not multiplied into brightness. Later decoded canvases are unchanged. Incompatible ICC
    ///     sources are converted to active sRGB before RGBA8 quantization; their exact original profiles remain
    ///     bounded, non-active provenance. Unprofiled CMYK uses declared native conversion, without inferred
    ///     colorimetric fidelity. Native additive rendering must retain the source art.
    /// </remarks>
    public static byte[] BakeBrightnessIntoAlpha(byte[] encoded, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(encoded);
        cancellationToken.ThrowIfCancellationRequested();
        using var source = new MemoryStream(encoded, false);
        var image = NativePngTransform.Read(source, true, cancellationToken);
        var pixels = image.Frames[0].Pixels;
        for (var offset = 0; offset < pixels.Length; offset += 4)
        {
            if ((offset & 4095) == 0)
            {
                cancellationToken.ThrowIfCancellationRequested();
            }

            pixels[offset + 3] = Math.Max(pixels[offset], Math.Max(pixels[offset + 1], pixels[offset + 2]));
        }

        image.AlphaWasReplaced = true;
        cancellationToken.ThrowIfCancellationRequested();
        using var buffer = new MemoryStream();
        RawPngEncoder.EncodeSequenceAsync(image, 6, image.SourceBitDepth == 16 ? 16 : 8, buffer, cancellationToken)
            .GetAwaiter().GetResult();
        cancellationToken.ThrowIfCancellationRequested();
        return buffer.ToArray();
    }

    /// <summary>Recognizes the eight-byte PNG signature without claiming that the remaining payload is valid.</summary>
    /// <param name="data">The encoded bytes to inspect.</param>
    /// <returns>Whether the complete PNG signature is present.</returns>
    public static bool IsPng(ReadOnlySpan<byte> data)
    {
        ReadOnlySpan<byte> signature = [0x89, (byte)'P', (byte)'N', (byte)'G', 0x0d, 0x0a, 0x1a, 0x0a];
        return data.StartsWith(signature);
    }

    /// <summary>Checks PNG headers for possible transparency without decoding pixel data.</summary>
    /// <param name="png">The encoded image.</param>
    /// <returns>False only for an opaque declaration; malformed or uncertain headers return true.</returns>
    public static bool PngDeclaresAlpha(ReadOnlySpan<byte> png)
    {
        if (!IsPng(png) || png.Length < 26 || !png.Slice(12, 4).SequenceEqual("IHDR"u8))
        {
            return true;
        }

        if (png[25] is 4 or 6)
        {
            return true;
        }

        var offset = 8;
        while (offset <= png.Length - 8)
        {
            var length = BinaryPrimitives.ReadUInt32BigEndian(png[offset..]);
            var tag = png.Slice(offset + 4, 4);
            if (tag.SequenceEqual("tRNS"u8))
            {
                return true;
            }

            if (tag.SequenceEqual("IDAT"u8) || tag.SequenceEqual("IEND"u8))
            {
                return false;
            }

            if (length > int.MaxValue - 12 || length + 12L > png.Length - offset)
            {
                return true;
            }

            offset += 12 + (int)length;
        }

        return true;
    }

    /// <summary>Decodes content and determines whether any pixel has alpha below 255.</summary>
    /// <param name="encoded">The source image bytes.</param>
    /// <returns>Whether at least one pixel is not fully opaque.</returns>
    public static bool HasTransparentPixel(byte[] encoded)
    {
        return HasTransparentPixel(encoded, CancellationToken.None);
    }

    /// <summary>Uses shared alpha analysis to determine whether a decoded root-frame pixel is nonopaque.</summary>
    /// <param name="encoded">Original encoded bytes, borrowed without mutation.</param>
    /// <param name="cancellationToken">Cancels complete decoding and bounded root-frame scans.</param>
    /// <returns>Whether the root frame has any alpha below 255.</returns>
    /// <exception cref="ArgumentNullException">The encoded array is null.</exception>
    /// <exception cref="InvalidDataException">The image or any decoded frame is malformed or unsupported.</exception>
    /// <exception cref="OperationCanceledException">The request was canceled.</exception>
    public static bool HasTransparentPixel(byte[] encoded, CancellationToken cancellationToken)
    {
        return ImageAlphaAnalyzer.AnalyzeEncoded(encoded, cancellationToken).HasTransparency;
    }

    /// <summary>Normalizes complete raster frames through private native decoding and managed PNG/APNG encoding.</summary>
    /// <param name="source">Borrowed readable, seekable encoded input at its first image byte; its cursor is consumed.</param>
    /// <param name="destination">Borrowed writable PNG destination, which may contain partial output on failure.</param>
    /// <param name="cancellationToken">Cancels decoding, encoding and result completion.</param>
    /// <returns>Completion after every encoded frame and metadata has been written; both streams remain open.</returns>
    /// <exception cref="ArgumentNullException">One of the streams is null.</exception>
    /// <exception cref="NotSupportedException">The input cannot read and seek.</exception>
    /// <exception cref="InvalidDataException">The image or any decoded frame is malformed or unsupported.</exception>
    /// <exception cref="OperationCanceledException">The request was canceled.</exception>
    /// <remarks>
    ///     No subprocess codec or whole encoded-tail staging is used. Gray and sixteen-bit samples retain their
    ///     precision; GIF/WebP timing and plays are translated from the source rather than an encoder default.
    ///     APNG output uses equivalent complete SOURCE canvases. PNG metadata remains byte-exact except sample-layout
    ///     declarations and explicit ICC conversion. Non-PNG profiles/density/text are retained; per-page profiles
    ///     that cannot be active PNG metadata remain identified provenance. Q16/PNG cannot preserve floating-point
    ///     or greater-than-sixteen-bit sample precision. Native synchronous work between callbacks is not preemptible.
    /// </remarks>
    public static async Task NormalizeAsync(Stream source, Stream destination, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(source);
        ArgumentNullException.ThrowIfNull(destination);
        cancellationToken.ThrowIfCancellationRequested();
        var image = NativePngTransform.Read(source, false, cancellationToken);
        cancellationToken.ThrowIfCancellationRequested();
        var gray = image.SourceColorType is 0 or 4;
        // APNG disposal/subrectangles can create transparent canvas regions even for opaque source sample types.
        var alpha = image.HasAnimation || image.SourceColorType is 4 or 6 or 3 ||
                    image.Metadata.Any(chunk => chunk.Type == "tRNS");
        var colorType = (gray, alpha) switch { (true, true) => 4, (true, false) => 0, (false, true) => 6, _ => 2 };
        await RawPngEncoder.EncodeSequenceAsync(image, colorType, image.BitsPerSample, destination, cancellationToken)
            .ConfigureAwait(false);
        cancellationToken.ThrowIfCancellationRequested();
    }

    /// <summary>Encodes borrowed pixels through the shared generated-content publisher.</summary>
    /// <param name="image">The borrowed normalized image.</param>
    /// <param name="path">The final destination.</param>
    /// <param name="overwrite">Whether the final rename may replace a completed file.</param>
    /// <param name="cancellationToken">Cancellation checked before destination creation and immediately before commit.</param>
    /// <returns>Completion after committing the destination and removing any uncommitted temporary file.</returns>
    private static async Task SaveCoreAsync(DecodedImage image, string path, bool overwrite,
        CancellationToken cancellationToken)
    {
        await StagedStreamExport.WriteGeneratedAsync(path,
            (output, token) => WriteAsync(image, output, token), overwrite,
            cancellationToken: cancellationToken).ConfigureAwait(false);
    }
}
