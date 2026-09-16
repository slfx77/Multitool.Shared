using System.Buffers.Binary;
using System.Runtime.InteropServices;
using SixLabors.ImageSharp;
using SixLabors.ImageSharp.Formats.Png;
using SixLabors.ImageSharp.PixelFormats;
using Slfx77.Multitool.Core.Media;
using Slfx77.Multitool.Core.Operations;

namespace Slfx77.Multitool.Media.Images;

/// <summary>Shares ImageSharp PNG encoding and the applications' image normalization helpers.</summary>
/// <remarks>Normalized inputs remain borrowed until encoding completes. Encoding never mutates or
/// disposes their pixel memory, and does not copy the complete RGBA buffer. File output writes to a
/// sibling temporary file without allocating another complete PNG in this wrapper. ImageSharp 3.1.12
/// still buffers compressed IDAT data internally, so total encoder memory is not bounded by row width.
/// The explicit memory-returning APIs additionally retain a complete encoded PNG.</remarks>
public static class PngExporter
{
    /// <summary>Publishes an already encoded PNG without changing its bytes or allocating another complete payload.</summary>
    /// <param name="encoded">Producer-validated PNG bytes borrowed unchanged until completion.</param>
    /// <param name="path">The caller's planned output path, including the filename.</param>
    /// <param name="overwrite">Whether a completed output may replace an existing destination.</param>
    /// <param name="cancellationToken">Cancellation during bounded copying and before publication.</param>
    /// <returns>Completion after the shared staged writer commits the exact payload.</returns>
    /// <remarks>The producer owns PNG validation. The shared stream publisher owns its 64 KiB buffer and temporary file;
    /// no decode/re-encode cycle changes source metadata, palettes or ancillary chunks.</remarks>
    public static async Task SaveEncodedAsync(byte[] encoded, string path, bool overwrite = true,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(encoded);
        ArgumentException.ThrowIfNullOrWhiteSpace(path);
        using var source = new MemoryStream(encoded, writable: false);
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
            throw new ArgumentException(
                $"Expected {expected} bytes of RGBA for a {width}x{height} image, got {rgbaPixels.Length}.", nameof(rgbaPixels));
        SavePngAsync(new DecodedImage(width, height, rgbaPixels), outputPath).GetAwaiter().GetResult();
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
    /// <param name="cancellationToken">Cancellation checked by ImageSharp while encoding and writing.</param>
    /// <returns>Completion after encoding; the caller retains the open destination.</returns>
    public static async Task WriteAsync(DecodedImage image, Stream destination, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(image);
        ArgumentNullException.ThrowIfNull(destination);
        if (!destination.CanWrite) throw new ArgumentException("The PNG destination must be writable.", nameof(destination));
        cancellationToken.ThrowIfCancellationRequested();
        // The wrapper exposes ImageSharp's required mutable view only inside this read-only encoding
        // operation. It borrows the memory and is never passed to a pixel-processing API.
        using var wrapped = Image.WrapMemory<Rgba32>(MemoryMarshal.AsMemory(image.Pixels), image.Width, image.Height);
        await wrapped.SaveAsPngAsync(destination, cancellationToken).ConfigureAwait(false);
        cancellationToken.ThrowIfCancellationRequested();
    }

    /// <summary>Returns PNG input unchanged, otherwise decodes by content and re-encodes to PNG.</summary>
    /// <param name="encoded">The source bytes, whose filename or extension is not trusted.</param>
    /// <returns>The original array for PNG input, or a newly encoded PNG.</returns>
    public static byte[] EnsurePng(byte[] encoded)
    {
        ArgumentNullException.ThrowIfNull(encoded);
        if (IsPng(encoded)) return encoded;
        using var image = Image.Load(encoded);
        using var buffer = new MemoryStream();
        image.SaveAsPng(buffer);
        return buffer.ToArray();
    }

    /// <summary>Replaces alpha with the maximum RGB channel for additive-art interchange export.</summary>
    /// <param name="encoded">The source image; its bytes are never modified.</param>
    /// <returns>An RGBA PNG retaining full alpha precision, including palette-image inputs.</returns>
    /// <remarks>This approximation affects exported artwork only. Native additive rendering keeps the source art.</remarks>
    public static byte[] BakeBrightnessIntoAlpha(byte[] encoded)
        => BakeBrightnessIntoAlpha(encoded, CancellationToken.None);

    /// <summary>Replaces alpha with max(R,G,B), ignoring authored alpha, with cancellable image processing.</summary>
    /// <param name="encoded">Encoded source artwork; the array is never modified.</param>
    /// <param name="cancellationToken">Cancellation observed during decoding, pixel rows and encoding.</param>
    /// <returns>An owned RGBA PNG preserving RGB and replacing alpha at full eight-bit precision.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="encoded"/> is null.</exception>
    /// <exception cref="OperationCanceledException">Cancellation was requested; source bytes remain unchanged.</exception>
    /// <remarks>This existing additive-art approximation is for interchange export. Original alpha is
    /// deliberately not multiplied into brightness. Native additive rendering must retain the source art.</remarks>
    public static byte[] BakeBrightnessIntoAlpha(byte[] encoded, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(encoded);
        cancellationToken.ThrowIfCancellationRequested();
        using var source = new MemoryStream(encoded, writable: false);
        using var image = Image.LoadAsync<Rgba32>(source, cancellationToken).GetAwaiter().GetResult();
        cancellationToken.ThrowIfCancellationRequested();
        image.ProcessPixelRows(accessor =>
        {
            for (var y = 0; y < accessor.Height; y++)
            {
                cancellationToken.ThrowIfCancellationRequested();
                var row = accessor.GetRowSpan(y);
                for (var x = 0; x < row.Length; x++)
                {
                    if ((x & 1023) == 0) cancellationToken.ThrowIfCancellationRequested();
                    ref var pixel = ref row[x];
                    pixel.A = Math.Max(pixel.R, Math.Max(pixel.G, pixel.B));
                }
            }
        });
        cancellationToken.ThrowIfCancellationRequested();
        using var buffer = new MemoryStream();
        image.SaveAsPngAsync(buffer, new PngEncoder { ColorType = PngColorType.RgbWithAlpha }, cancellationToken)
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
        if (!IsPng(png) || png.Length < 26 || !png.Slice(12, 4).SequenceEqual("IHDR"u8)) return true;
        if (png[25] is 4 or 6) return true;
        var offset = 8;
        while (offset <= png.Length - 8)
        {
            var length = BinaryPrimitives.ReadUInt32BigEndian(png[offset..]);
            var tag = png.Slice(offset + 4, 4);
            if (tag.SequenceEqual("tRNS"u8)) return true;
            if (tag.SequenceEqual("IDAT"u8) || tag.SequenceEqual("IEND"u8)) return false;
            if (length > int.MaxValue - 12 || length + 12L > png.Length - offset) return true;
            offset += 12 + (int)length;
        }
        return true;
    }

    /// <summary>Decodes content and determines whether any pixel has alpha below 255.</summary>
    /// <param name="encoded">The source image bytes.</param>
    /// <returns>Whether at least one pixel is not fully opaque.</returns>
    public static bool HasTransparentPixel(byte[] encoded)
    {
        ArgumentNullException.ThrowIfNull(encoded);
        using var image = Image.Load<Rgba32>(encoded);
        var transparent = false;
        image.ProcessPixelRows(accessor =>
        {
            for (var y = 0; y < accessor.Height && !transparent; y++)
                foreach (ref var pixel in accessor.GetRowSpan(y))
                    if (pixel.A < 255) { transparent = true; break; }
        });
        return transparent;
    }

    /// <summary>Writes only a uniquely owned temporary path until the completed file can be committed.</summary>
    /// <param name="image">The borrowed normalized image.</param>
    /// <param name="path">The final destination.</param>
    /// <param name="overwrite">Whether the final rename may replace a completed file.</param>
    /// <param name="cancellationToken">Cancellation checked before destination creation and immediately before commit.</param>
    /// <returns>Completion after committing the destination and removing any uncommitted temporary file.</returns>
    private static async Task SaveCoreAsync(DecodedImage image, string path, bool overwrite, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var output = Path.GetFullPath(path);
        var directory = Path.GetDirectoryName(output)!;
        Directory.CreateDirectory(directory);
        var temporary = Path.Combine(directory, ".png-" + Guid.NewGuid().ToString("N") + ".tmp");
        try
        {
            await using (var stream = new FileStream(temporary, FileMode.CreateNew, FileAccess.Write, FileShare.None,
                             bufferSize: 65536, options: FileOptions.Asynchronous | FileOptions.SequentialScan))
            {
                await WriteAsync(image, stream, cancellationToken).ConfigureAwait(false);
                await stream.FlushAsync(cancellationToken).ConfigureAwait(false);
            }
            cancellationToken.ThrowIfCancellationRequested();
            File.Move(temporary, output, overwrite);
        }
        finally
        {
            if (File.Exists(temporary)) File.Delete(temporary);
        }
    }
}
