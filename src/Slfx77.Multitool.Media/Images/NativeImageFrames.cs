// SPDX-License-Identifier: 0BSD

using ImageMagick;
using SixLabors.ImageSharp;
using Slfx77.Multitool.Core.IO;
using Slfx77.Multitool.Core.Media;

namespace Slfx77.Multitool.Media.Images;

/// <summary>Decodes forced in-process raster prefixes without normalization, orientation or profile application.</summary>
/// <remarks>
/// The caller admits dimensions and prefix storage and supplies the bounded encoded view. Private Q16 images
/// are always retired before return; only independent RGBA8 samples escape. Native codec workspace remains
/// additional to the managed pixel policy. CMYK/YCCK uses the native codec's unprofiled CMYK-to-sRGB conversion;
/// embedded ICC profiles are not applied, matching the sample-oriented callers rather than PNG normalization.
/// </remarks>
internal static class NativeImageFrames
{
    /// <summary>Identifies one forced raster header without invoking a delegate or transferring source ownership.</summary>
    /// <param name="source">Borrowed input, with its image at relative position zero.</param>
    /// <param name="formatName">A previously recognized ordinary raster format.</param>
    /// <param name="token">Cancels source reads and publication.</param>
    /// <returns>Neutral first-frame facts; animation counts are provided separately by the structural census.</returns>
    internal static ImageHeaderFacts Identify(Stream source, string formatName, CancellationToken token)
    {
        using var observed = new SourceReadObservationStream(source, allowSeek: true);
        using var range = new BorrowedReadOnlyRangeStream(observed, source.Position,
            source.Length - source.Position, token);
        using var image = new MagickImage();
        image.Progress += (_, progress) => progress.Cancel = token.IsCancellationRequested;
        try
        {
            image.Ping(range, new MagickReadSettings { Format = Format(formatName), FrameIndex = 0, FrameCount = 1 });
            observed.ThrowIfSourceFailed();
            token.ThrowIfCancellationRequested();
            return new ImageHeaderFacts(checked((int)image.Width), checked((int)image.Height), formatName, 0,
                image.ColorSpace != ColorSpace.CMYK);
        }
        catch (MagickException error)
        {
            observed.ThrowIfSourceFailed();
            token.ThrowIfCancellationRequested();
            throw new InvalidImageContentException("The image header cannot be decoded: " + error.Message, error);
        }
    }

    /// <summary>Copies one frame after decoding exactly the supplied prefix or deliberately validating the complete image.</summary>
    /// <param name="source">The borrowed, already bounded relative input.</param>
    /// <param name="formatName">The forced format, never a filename or native delegate name.</param>
    /// <param name="frameIndex">The selected zero-based frame.</param>
    /// <param name="complete">Whether every image must be validated before returning frame zero.</param>
    /// <param name="skipMetadata">Whether optional profiles are omitted while decoding.</param>
    /// <param name="width">Admitted canvas width.</param>
    /// <param name="height">Admitted canvas height.</param>
    /// <param name="token">Cancels physical reads and managed pixel copies.</param>
    /// <returns>Independent straight-alpha RGBA8 samples.</returns>
    internal static DecodedImage Decode(Stream source, string formatName, int frameIndex, bool complete,
        bool skipMetadata, int width, int height, CancellationToken token)
    {
        var format = Format(formatName);
        using var observed = new SourceReadObservationStream(source, allowSeek: true);
        using var range = new BorrowedReadOnlyRangeStream(observed, source.Position,
            source.Length - source.Position, token);
        using var images = new MagickImageCollection();
        MagickCorruptImageWarningException? corrupt = null;
        images.Warning += (_, warning) =>
        {
            if (warning.Exception is MagickCorruptImageWarningException failure)
            {
                corrupt ??= failure;
            }
        };
        var settings = new MagickReadSettings { Format = format, FrameIndex = 0 };
        if (!complete || format is not (MagickFormat.Gif or MagickFormat.WebP or MagickFormat.Tiff))
        {
            // Existing ordinary formats expose one image, even when native codecs accept concatenated streams.
            settings.FrameCount = checked((uint)frameIndex + 1);
        }
        if (skipMetadata)
        {
            settings.SetDefine("profile:skip", "*");
        }
        try
        {
            token.ThrowIfCancellationRequested();
            images.Read(range, settings);
            observed.ThrowIfSourceFailed();
            token.ThrowIfCancellationRequested();
            // The native Read call can synchronously raise Warning and assign the captured local above.
#pragma warning disable CA1508
            if (corrupt is not null)
#pragma warning restore CA1508
            {
                throw new InvalidImageContentException("The image contains corrupt frame data.", corrupt);
            }
            if (images.Count <= frameIndex || (!complete && images.Count != frameIndex + 1))
            {
                throw new InvalidImageContentException("Decoded image frames differ from the admitted prefix.");
            }
            if (format is MagickFormat.Gif or MagickFormat.WebP)
            {
                images.Coalesce();
                token.ThrowIfCancellationRequested();
            }
            var selected = images[frameIndex];
            selected.Progress += (_, progress) => progress.Cancel = token.IsCancellationRequested;
            if (selected.Width != width || selected.Height != height)
            {
                throw new InvalidDataException("Decoded image dimensions differ from the admitted header.");
            }
            if (selected.ColorSpace == ColorSpace.CMYK)
            {
                // A sample conversion is necessary to produce RGB, but an embedded device profile is not applied.
                selected.ColorSpace = ColorSpace.sRGB;
            }
            var output = new byte[checked(width * height * 4)];
            using var pixels = selected.GetPixels();
            for (var y = 0; y < height; y++)
            {
                for (var x = 0; x < width; x += 16384)
                {
                    token.ThrowIfCancellationRequested();
                    var count = Math.Min(16384, width - x);
                    var row = pixels.ToByteArray(x, y, (uint)count, 1, PixelMapping.RGBA)
                        ?? throw new InvalidDataException("The raster decoder returned no RGBA pixels.");
                    if (row.Length != count * 4)
                    {
                        throw new InvalidDataException("The raster decoder changed its RGBA layout.");
                    }
                    row.CopyTo(output.AsSpan(checked((y * width + x) * 4)));
                }
            }
            token.ThrowIfCancellationRequested();
            return new DecodedImage(width, height, output);
        }
        catch (MagickException error)
        {
            observed.ThrowIfSourceFailed();
            token.ThrowIfCancellationRequested();
            throw new InvalidImageContentException("The image cannot be decoded: " + error.Message, error);
        }
    }

    /// <summary>Maps only the supported raster formats; native discovery and external delegates are never enabled.</summary>
    /// <param name="name">The exact neutral format name.</param>
    /// <returns>The corresponding in-process native raster codec.</returns>
    /// <exception cref="UnknownImageFormatException">The format is outside the existing ordinary image set.</exception>
    private static MagickFormat Format(string name) => name switch
    {
        "PNG" => MagickFormat.Png,
        "JPEG" => MagickFormat.Jpeg,
        "GIF" => MagickFormat.Gif,
        "BMP" => MagickFormat.Bmp,
        "TIFF" => MagickFormat.Tiff,
        "WEBP" => MagickFormat.WebP,
        "PBM" => MagickFormat.Pnm,
        "QOI" => MagickFormat.Qoi,
        "TGA" => MagickFormat.Tga,
        _ => throw new UnknownImageFormatException("No in-process image decoder is registered for " + name + ".")
    };
}
