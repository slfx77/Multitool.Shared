// SPDX-License-Identifier: 0BSD

using System.Buffers.Binary;
using ImageMagick;
using Slfx77.Multitool.Core.Media;
using Slfx77.Multitool.Core.Operations;

namespace Slfx77.Multitool.Media.Images;

/// <summary>Publishes a looping full-canvas GIF, retaining only one captured frame and its encoded bytes at a time.</summary>
public static class StreamingGifWriter
{
    /// <summary>Writes a complete animation through staged file publication.</summary>
    /// <param name="path">The destination GIF.</param>
    /// <param name="timing">The source sampling and presentation schedule.</param>
    /// <param name="capture">Obtains one straight-alpha RGBA frame at the requested time in seconds.</param>
    /// <param name="overwrite">Whether a complete animation may replace an existing file.</param>
    /// <param name="cancellationToken">Cancels capture, encoding and publication.</param>
    public static Task<StagedStreamExportResult> WriteAsync(string path, GifClipTiming timing,
        Func<double, CancellationToken, Task<DecodedImage>> capture, bool overwrite = false,
        CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(path);
        ArgumentNullException.ThrowIfNull(timing);
        ArgumentNullException.ThrowIfNull(capture);
        return StagedStreamExport.WriteGeneratedAsync(path,
            (output, token) => EncodeAsync(output, timing, capture, token), overwrite,
            cancellationToken: cancellationToken);
    }

    private static async Task EncodeAsync(Stream output, GifClipTiming timing,
        Func<double, CancellationToken, Task<DecodedImage>> capture, CancellationToken token)
    {
        using var encoded = new MemoryStream();
        var width = 0;
        var height = 0;
        for (var frame = 0; frame < timing.FrameCount; frame++)
        {
            token.ThrowIfCancellationRequested();
            var pixels = await capture(timing.SampleTime(frame), token).ConfigureAwait(false);
            token.ThrowIfCancellationRequested();
            if (frame == 0)
            {
                width = pixels.Width;
                height = pixels.Height;
                WriteHeader(output, width, height);
            }
            else if (pixels.Width != width || pixels.Height != height)
            {
                throw new InvalidDataException("All GIF frames must use the same canvas.");
            }

            var settings = new PixelReadSettings((uint)width, (uint)height, StorageType.Char, "RGBA");
            using var image = new MagickImage(pixels.Pixels.Span, settings);
            image.AnimationDelay = (uint)timing.Delay(frame);
            image.GifDisposeMethod = GifDisposeMethod.Background;
            image.Progress += (_, progress) => progress.Cancel = token.IsCancellationRequested;
            encoded.SetLength(0);
            try
            {
                image.Write(encoded, MagickFormat.Gif);
            }
            catch (MagickException) when (token.IsCancellationRequested)
            {
                throw new OperationCanceledException(token);
            }

            token.ThrowIfCancellationRequested();
            WriteFrame(output, encoded.GetBuffer().AsSpan(0, checked((int)encoded.Length)));
        }

        output.WriteByte(0x3b);
    }

    private static void WriteHeader(Stream output, int width, int height)
    {
        Span<byte> screen = stackalloc byte[7];
        screen.Clear();
        BinaryPrimitives.WriteUInt16LittleEndian(screen, checked((ushort)width));
        BinaryPrimitives.WriteUInt16LittleEndian(screen[2..], checked((ushort)height));
        screen[4] = 0x70;
        output.Write("GIF89a"u8);
        output.Write(screen);
        output.Write([0x21, 0xff, 11]);
        output.Write("NETSCAPE2.0"u8);
        output.Write([3, 1, 0, 0, 0]);
    }

    // Move the encoder's single-frame global palette into a local palette on the animation's image descriptor.
    private static void WriteFrame(Stream output, ReadOnlySpan<byte> encoded)
    {
        const int paletteStart = 13;
        if (encoded.Length <= paletteStart || (encoded[10] & 0x80) == 0 || encoded[^1] != 0x3b)
        {
            throw new InvalidDataException("The encoder returned an incomplete GIF frame.");
        }

        var paletteSize = encoded[10] & 7;
        var offset = paletteStart + 3 * (2 << paletteSize);
        while (offset < encoded.Length - 1 && encoded[offset] == 0x21)
        {
            var start = offset;
            offset = EndOfBlocks(encoded, offset + 2);
            if (encoded[start + 1] == 0xf9)
            {
                output.Write(encoded[start..offset]);
            }
        }

        if (offset > encoded.Length - 12 || encoded[offset] != 0x2c || (encoded[offset + 9] & 0x80) != 0 ||
            EndOfBlocks(encoded, offset + 11) != encoded.Length - 1)
        {
            throw new InvalidDataException("The encoder returned an unexpected GIF image descriptor.");
        }

        output.Write(encoded.Slice(offset, 9));
        output.WriteByte((byte)(0x80 | (encoded[offset + 9] & 0x40) | paletteSize));
        output.Write(encoded[paletteStart..(paletteStart + 3 * (2 << paletteSize))]);
        output.Write(encoded[(offset + 10)..^1]);
    }

    private static int EndOfBlocks(ReadOnlySpan<byte> encoded, int offset)
    {
        while (offset < encoded.Length - 1)
        {
            var count = encoded[offset++];
            if (count == 0)
            {
                return offset;
            }

            offset += count;
        }

        throw new InvalidDataException("The encoder returned an incomplete GIF data block.");
    }
}
