// SPDX-License-Identifier: 0BSD

using System.Buffers.Binary;
using System.Text;
using System.Text.Json;
using ImageMagick;
using Slfx77.Multitool.Core.IO;

namespace Slfx77.Multitool.Media.Images;

/// <summary>Owns complete native raster decoding and returns only independent PNG canvases and metadata.</summary>
/// <remarks>
///     Raster formats are selected by the existing content identifier and explicitly forced, so no external codec
///     delegate participates. PNG/APNG framing uses the in-process compositor. Other formats use private Q16
///     images; floating-point or greater-than-sixteen-bit source samples necessarily become PNG integer samples.
///     Incompatible or frame-varying ICC profiles are converted to active sRGB and retained as non-active provenance.
///     Unprofiled CMYK uses ImageMagick's declared CMYK-to-sRGB conversion, without inferring a device profile.
///     Complete decoded frames remain resident as before; pixel arrays and metadata have explicit managed limits,
///     but this does not establish a process-wide native memory or synchronous codec interruption guarantee.
/// </remarks>
internal static class NativePngTransform
{
    private static readonly ImageFramePolicy CompletePolicy =
        new(int.MaxValue, int.MaxValue, int.MaxValue, Array.MaxLength);

    /// <summary>Decodes all frames from a borrowed cursor without staging its unused encoded tail.</summary>
    internal static PngImageSequence Read(Stream source, bool quantizeToRgba8, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(source);
        cancellationToken.ThrowIfCancellationRequested();
        using var relative = new ImageFramePrefixStream(source, source.Position, null, cancellationToken);
        var formatName = ImageHeaderAdmission.DetectFrameFormat(relative, cancellationToken, allowBigTiff: true);
        relative.Position = 0;
        if (formatName == "PNG")
        {
            return PngAnimationDecoder.Read(relative, quantizeToRgba8, cancellationToken);
        }

        var format = formatName switch
        {
            "JPEG" => MagickFormat.Jpeg,
            "GIF" => MagickFormat.Gif,
            "BMP" => MagickFormat.Bmp,
            "TIFF" => MagickFormat.Tiff,
            "WEBP" => MagickFormat.WebP,
            "TGA" => MagickFormat.Tga,
            "PBM" => MagickFormat.Pnm,
            "QOI" => MagickFormat.Qoi,
            _ => throw new InvalidDataException("No in-process PNG normalization codec is registered for " +
                                                formatName + ".")
        };
        using var observed = new SourceReadObservationStream(relative, true);
        var encodedLength = NativeImageFrames.GetEncodedLength(observed, formatName, cancellationToken,
            out var sizeUnspecified);
        using var nativeInput = new BorrowedReadOnlyRangeStream(observed, 0,
            encodedLength, cancellationToken);
        var settings = new MagickReadSettings { Format = format };
        if (sizeUnspecified)
        {
            settings.SetDefine("bmp:ignore-filesize", "true");
        }

        using var images = new MagickImageCollection();
        MagickCorruptImageWarningException? corrupt = null;
        images.Warning += (_, warning) =>
        {
            if (warning.Exception is MagickCorruptImageWarningException error)
            {
                corrupt ??= error;
            }
        };
        try
        {
            using (var headers = new MagickImageCollection())
            {
                headers.Ping(nativeInput, settings);
                observed.ThrowIfSourceFailed();
                cancellationToken.ThrowIfCancellationRequested();
                if (headers.Count == 0)
                {
                    throw new InvalidDataException("The image contains no frame headers.");
                }

                var width = checked((int)headers.Max(image => Math.Max(image.Width, image.Page.Width)));
                var height = checked((int)headers.Max(image => Math.Max(image.Height, image.Page.Height)));
                AdmitCanvases(width, height, headers.Count,
                    !quantizeToRgba8 && headers.Any(image => image.Depth > 8) ? 16 : 8);
            }

            nativeInput.Position = 0;
            images.Read(nativeInput, settings);
            observed.ThrowIfSourceFailed();
            cancellationToken.ThrowIfCancellationRequested();
            if (corrupt is not null)
            {
                throw new InvalidDataException("The complete image contains corrupt frame data.", corrupt);
            }

            if (images.Count == 0)
            {
                throw new InvalidDataException("The image contains no decoded frames.");
            }

            return CopySequence(images, format, quantizeToRgba8, cancellationToken);
        }
        catch (MagickException error)
        {
            observed.ThrowIfSourceFailed();
            cancellationToken.ThrowIfCancellationRequested();
            throw new InvalidDataException("The complete image cannot be normalized: " + error.Message, error);
        }
    }

    /// <summary>Applies the existing frame-plus-scratch accounting to a finite complete-sequence storage allowance.</summary>
    /// <remarks>
    ///     The aggregate limit is Array.MaxLength bytes, including two additional canvas buffers. It is a managed
    ///     decoded-pixel ceiling, not a native/process limit. Native headers are checked before complete decoding;
    ///     actual frames are checked again. No successful truncated prefix substitutes for the full image.
    /// </remarks>
    internal static void AdmitCanvases(int width, int height, int count, int bits)
    {
        if (!ImageFramePolicy.FitsDimensions(width, height, CompletePolicy.MaximumPixels,
                CompletePolicy.MaximumEdge) || count <= 0)
        {
            throw new InvalidDataException("The complete image has invalid canvas dimensions or frame count.");
        }

        var bytes = checked((long)width * height * (bits / 2));
        if (count > CompletePolicy.MaximumFrames || (long)count + 2 > CompletePolicy.MaximumDecodedBytes / bytes)
        {
            throw new NotSupportedException("The complete image exceeds the aggregate decoded-pixel allowance.");
        }
    }

    /// <summary>Converts a reconstructed grayscale-profiled PNG patch before RGBA8 quantization and composition.</summary>
    internal static byte[] DecodeProfiledPngPatch(Stream encoded, int width, int height, byte[] profile,
        CancellationToken cancellationToken)
    {
        using var image = new MagickImage();
        image.Progress += (_, progress) => progress.Cancel = cancellationToken.IsCancellationRequested;
        try
        {
            image.Read(encoded, new MagickReadSettings { Format = MagickFormat.Png });
            cancellationToken.ThrowIfCancellationRequested();
            if (image.Width != width || image.Height != height)
            {
                throw new InvalidDataException("The profiled PNG frame changed dimensions during decoding.");
            }

            image.SetProfile(new ColorProfile(profile));
            if (!image.TransformColorSpace(ColorProfiles.SRGB))
            {
                throw new InvalidDataException("The PNG profile cannot be converted to active sRGB.");
            }

            cancellationToken.ThrowIfCancellationRequested();
            return CopyPixels(image, width, height, 8, cancellationToken);
        }
        catch (MagickException error)
        {
            cancellationToken.ThrowIfCancellationRequested();
            throw new InvalidDataException("The PNG color profile cannot be applied.", error);
        }
    }

    /// <summary>Selects one valid PNG color space, retains metadata and copies every displayed canvas.</summary>
    private static PngImageSequence CopySequence(MagickImageCollection images, MagickFormat format, bool quantize,
        CancellationToken cancellationToken)
    {
        var originalProfiles = new List<(int Frame, byte[] Profile)>();
        var sourceProfiles = new List<(int Frame, string Name, byte[] Data)>();
        var originalPages = images.Select((image, index) => new
        {
            frame = index,
            width = image.Width,
            height = image.Height,
            pageWidth = image.Page.Width,
            pageHeight = image.Page.Height,
            x = image.Page.X,
            y = image.Page.Y,
            densityX = image.Density.X,
            densityY = image.Density.Y,
            densityUnits = image.Density.Units.ToString()
        }).ToArray();
        long metadataBytes = 0;
        var attributes = new List<(int Frame, string Orientation, Dictionary<string, string> Values)>();
        for (var index = 0; index < images.Count; index++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var values = new Dictionary<string, string>(StringComparer.Ordinal);
            foreach (var name in images[index].AttributeNames)
            {
                cancellationToken.ThrowIfCancellationRequested();
                if (name is "date:create" or "date:modify" or "date:timestamp")
                {
                    // Native image-object/file bookkeeping is not authored source metadata.
                    continue;
                }

                if (images[index].GetAttribute(name) is { } value)
                {
                    metadataBytes = checked(metadataBytes + Encoding.UTF8.GetByteCount(name) +
                                            Encoding.UTF8.GetByteCount(value));
                    if (metadataBytes > PngColorProfile.MaximumProfileBytes)
                    {
                        throw new NotSupportedException("Image metadata exceeds the sixteen-MiB allowance.");
                    }

                    values.Add(name, value);
                }
            }

            attributes.Add((index, images[index].Orientation.ToString(), values));
            foreach (var name in images[index].ProfileNames)
            {
                var data = images[index].GetProfile(name)?.ToByteArray();
                if (data is null)
                {
                    continue;
                }

                metadataBytes = checked(metadataBytes + data.Length);
                if (metadataBytes > PngColorProfile.MaximumProfileBytes)
                {
                    throw new NotSupportedException("Image profiles exceed the sixteen-MiB metadata allowance.");
                }

                sourceProfiles.Add((index, name, data));
            }

            if (images[index].GetColorProfile() is { } profile)
            {
                originalProfiles.Add((index, profile.ToByteArray()));
            }
        }

        var gray = images.All(image => image.ColorSpace is ColorSpace.Gray or ColorSpace.LinearGray);
        var profilesDiffer = originalProfiles.Count > 0 &&
                             (originalProfiles.Count != images.Count || originalProfiles.Any(item =>
                                 !item.Profile.AsSpan().SequenceEqual(originalProfiles[0].Profile)));
        var convert = profilesDiffer ||
                      images.Any(image => image.ColorSpace is not (ColorSpace.sRGB or ColorSpace.Gray)) ||
                      (quantize && gray);
        var unprofiledCmyk =
            images.Any(image => image.ColorSpace == ColorSpace.CMYK && image.GetColorProfile() is null);
        foreach (var image in images)
        {
            image.Progress += (_, progress) => progress.Cancel = cancellationToken.IsCancellationRequested;
            cancellationToken.ThrowIfCancellationRequested();
            if (convert && image.GetColorProfile() is not null)
            {
                if (!image.TransformColorSpace(ColorProfiles.SRGB))
                {
                    throw new InvalidDataException("An image profile cannot be converted to active sRGB.");
                }
            }
            else if (convert)
            {
                image.ColorSpace = ColorSpace.sRGB;
            }
        }

        cancellationToken.ThrowIfCancellationRequested();
        if (format is MagickFormat.Gif or MagickFormat.WebP)
        {
            images.Coalesce();
        }

        cancellationToken.ThrowIfCancellationRequested();
        var width = checked((int)images.Max(image => image.Width));
        var height = checked((int)images.Max(image => image.Height));
        var bits = !quantize && images.Any(image => image.Depth > 8) ? 16 : 8;
        AdmitCanvases(width, height, images.Count, bits);
        var alpha = images.Any(image => image.HasAlpha || image.Width != width || image.Height != height);
        var color = (!convert && gray, alpha) switch
        {
            (true, true) => 4, (true, false) => 0, (false, true) => 6, _ => 2
        };
        var result = new PngImageSequence
        {
            Width = width,
            Height = height,
            BitsPerSample = bits,
            SourceBitDepth = (byte)bits,
            SourceColorType = (byte)color,
            HasAnimation = images.Count > 1,
            AnimateRootFrame = true,
            RepeatCount = format is MagickFormat.Gif or MagickFormat.WebP ? checked(images[0].AnimationIterations) : 1
        };
        AddMetadata(result, images[0], sourceProfiles, format, cancellationToken);
        AddText(result, "Multitool source attributes", WriteMetadataJson(writer =>
        {
            writer.WriteStartObject();
            writer.WriteString("policy",
                "Native-decoder exposed attributes and orientation; source container bytes are not reproduced by this metadata.");
            writer.WriteStartArray("frames");
            foreach (var item in attributes)
            {
                cancellationToken.ThrowIfCancellationRequested();
                writer.WriteStartObject();
                writer.WriteNumber("frame", item.Frame);
                writer.WriteString("orientation", item.Orientation);
                writer.WriteStartObject("values");
                foreach (var pair in item.Values)
                {
                    writer.WriteString(pair.Key, pair.Value);
                }

                writer.WriteEndObject();
                writer.WriteEndObject();
            }

            writer.WriteEndArray();
            writer.WriteEndObject();
        }, cancellationToken));
        if (format == MagickFormat.Tiff)
        {
            AddText(result, "Multitool source pages", WriteMetadataJson(writer =>
            {
                writer.WriteStartObject();
                writer.WriteString("policy",
                    "Original page dimensions, offsets and density; PNG frames use a common canvas with transparent right/bottom padding.");
                writer.WriteStartArray("pages");
                foreach (var page in originalPages)
                {
                    cancellationToken.ThrowIfCancellationRequested();
                    writer.WriteStartObject();
                    writer.WriteNumber("frame", page.frame);
                    writer.WriteNumber("width", page.width);
                    writer.WriteNumber("height", page.height);
                    writer.WriteNumber("pageWidth", page.pageWidth);
                    writer.WriteNumber("pageHeight", page.pageHeight);
                    writer.WriteNumber("x", page.x);
                    writer.WriteNumber("y", page.y);
                    writer.WriteNumber("densityX", page.densityX);
                    writer.WriteNumber("densityY", page.densityY);
                    writer.WriteString("densityUnits", page.densityUnits);
                    writer.WriteEndObject();
                }

                writer.WriteEndArray();
                writer.WriteEndObject();
            }, cancellationToken));
        }

        if (convert)
        {
            PngColorProfile.AddActiveProfile(result, ColorProfiles.SRGB.ToByteArray(), cancellationToken);
            if (originalProfiles.Count > 0)
            {
                PngColorProfile.AddProvenance(result, originalProfiles, null, cancellationToken);
            }
        }
        else if (originalProfiles.Count > 0)
        {
            PngColorProfile.AddActiveProfile(result, originalProfiles[0].Profile, cancellationToken);
        }

        if (unprofiledCmyk)
        {
            AddText(result, "Multitool color conversion",
                "Unprofiled CMYK converted to sRGB using native sample conversion; no source device profile was inferred.");
        }

        foreach (var image in images)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var (numerator, denominator) =
                Delay(checked(image.AnimationDelay), checked((uint)image.AnimationTicksPerSecond));
            result.Frames.Add(new PngImageFrame
            {
                Pixels = CopyPixels(image, width, height, bits, cancellationToken),
                DelayNumerator = numerator,
                DelayDenominator = denominator
            });
        }

        cancellationToken.ThrowIfCancellationRequested();
        return result;
    }

    /// <summary>Copies straight channels in bounded rows, leaving any larger page canvas transparent.</summary>
    private static byte[] CopyPixels(IMagickImage<ushort> image, int width, int height, int bits,
        CancellationToken cancellationToken)
    {
        var pixelBytes = bits / 2;
        _ = StaticImagePixels.RequiredBytes(width, height, pixelBytes, 0);
        var result = new byte[checked(width * height * pixelBytes)];
        using var pixels = image.GetPixels();
        for (var y = 0; y < image.Height; y++)
        {
            for (var x = 0; x < image.Width; x += 4096)
            {
                cancellationToken.ThrowIfCancellationRequested();
                var count = Math.Min(4096, checked((int)image.Width) - x);
                var target = result.AsSpan(checked((y * width + x) * pixelBytes), count * pixelBytes);
                if (bits == 8)
                {
                    var data = pixels.ToByteArray(x, y, (uint)count, 1, PixelMapping.RGBA)
                               ?? throw new InvalidDataException("The native image has no RGBA samples.");
                    data.CopyTo(target);
                }
                else
                {
                    var data = pixels.ToShortArray(x, y, (uint)count, 1, "RGBA")
                               ?? throw new InvalidDataException("The native image has no RGBA sample words.");
                    for (var channel = 0; channel < data.Length; channel++)
                    {
                        BinaryPrimitives.WriteUInt16LittleEndian(target.Slice(channel * 2, 2), data[channel]);
                    }
                }
            }
        }

        return result;
    }

    /// <summary>Preserves exact rational timing when PNG's two sixteen-bit fields can represent it.</summary>
    private static (ushort Numerator, ushort Denominator) Delay(uint delay, uint ticks)
    {
        if (delay == 0)
        {
            return (0, ticks is > 0 and <= ushort.MaxValue ? (ushort)ticks : (ushort)100);
        }

        if (ticks == 0)
        {
            ticks = 100;
        }

        var a = delay;
        var b = ticks;
        while (b != 0)
        {
            (a, b) = (b, a % b);
        }

        delay /= a;
        ticks /= a;
        if (delay > ushort.MaxValue || ticks > ushort.MaxValue)
        {
            throw new NotSupportedException(
                "The source frame delay cannot be represented exactly by PNG timing fields.");
        }

        return ((ushort)delay, (ushort)ticks);
    }

    /// <summary>Retains standard active metadata and exact other/per-page profiles as identified provenance.</summary>
    private static void AddMetadata(PngImageSequence result, IMagickImage<ushort> root,
        List<(int Frame, string Name, byte[] Data)> profiles, MagickFormat format, CancellationToken cancellationToken)
    {
        var provenance = new List<(int Frame, string Name, byte[] Data)>();
        foreach (var item in profiles)
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (item.Name.Equals("icc", StringComparison.OrdinalIgnoreCase) ||
                item.Name.Equals("icm", StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            if (item.Frame == 0 && item.Name.Equals("exif", StringComparison.OrdinalIgnoreCase))
            {
                result.Metadata.Add(("eXIf", item.Data.AsSpan().StartsWith("Exif\0\0"u8) ? item.Data[6..] : item.Data));
            }
            else if (item.Frame == 0 && item.Name.Equals("xmp", StringComparison.OrdinalIgnoreCase))
            {
                AddText(result, "XML:com.adobe.xmp", Encoding.UTF8.GetString(item.Data));
            }
            else
            {
                provenance.Add(item);
            }
        }

        if (provenance.Count > 0)
        {
            AddText(result, "Multitool original image metadata", WriteMetadataJson(writer =>
            {
                writer.WriteStartArray();
                foreach (var item in provenance)
                {
                    cancellationToken.ThrowIfCancellationRequested();
                    writer.WriteStartObject();
                    writer.WriteNumber("frame", item.Frame);
                    writer.WriteString("name", item.Name);
                    writer.WriteBase64String("base64", item.Data);
                    writer.WriteEndObject();
                }

                writer.WriteEndArray();
            }, cancellationToken));
        }

        var orientation = checked((ushort)root.Orientation);
        if (orientation is >= 1 and <= 8 && !result.Metadata.Any(chunk => chunk.Type == "eXIf"))
        {
            // A decoder may expose TIFF orientation as a property rather than an EXIF profile.
            // Preserve its active interpretation without auto-orienting the actual samples.
            byte[] exif =
            [
                (byte)'I', (byte)'I', 42, 0, 8, 0, 0, 0, 1, 0,
                0x12, 1, 3, 0, 1, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0
            ];
            BinaryPrimitives.WriteUInt16LittleEndian(exif.AsSpan(18), orientation);
            result.Metadata.Add(("eXIf", exif));
        }

        if (root.GetAttribute("comment") is { Length: > 0 } comment)
        {
            AddText(result, "Comment", comment);
        }

        var density = root.Density;
        var unit = density.Units == DensityUnit.Undefined ? (byte)0 : (byte)1;
        var scale = density.Units switch
        {
            DensityUnit.PixelsPerInch => 100d / 2.54, DensityUnit.PixelsPerCentimeter => 100d, _ => 1d
        };
        var densityX = density.X * scale;
        var densityY = density.Y * scale;
        if (format == MagickFormat.Bmp &&
            (densityX <= 0 || densityY <= 0 || densityX > int.MaxValue || densityY > int.MaxValue))
        {
            // Preserve the previous BMP decoder's 96-dpi default when either signed pels/m field is missing.
            // The native decoder exposes negative signed fields as uint values. Keep its original facts in
            // source provenance; this fallback controls only the established normalized PNG density policy.
            densityX = densityY = 3780;
            unit = 1;
        }

        if (densityX > 0 && densityY > 0)
        {
            var data = new byte[9];
            BinaryPrimitives.WriteUInt32BigEndian(data, checked((uint)Math.Round(densityX)));
            BinaryPrimitives.WriteUInt32BigEndian(data.AsSpan(4), checked((uint)Math.Round(densityY)));
            data[8] = unit;
            result.Metadata.Add(("pHYs", data));
        }
    }

    /// <summary>Writes the known provenance schema without reflection-based serialization or runtime type discovery.</summary>
    /// <param name="write">Writes one complete JSON value from the already bounded metadata.</param>
    /// <param name="cancellationToken">Cancels before writing and before returning the owned text.</param>
    /// <returns>The UTF-8 JSON value under the existing text metadata allowance.</returns>
    private static string WriteMetadataJson(Action<Utf8JsonWriter> write, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        using var output = new MemoryStream();
        using (var writer = new Utf8JsonWriter(output))
        {
            write(writer);
        }

        cancellationToken.ThrowIfCancellationRequested();
        if (output.Length > PngColorProfile.MaximumProfileBytes * 2)
        {
            throw new NotSupportedException("Image text exceeds the bounded metadata allowance.");
        }

        return Encoding.UTF8.GetString(output.GetBuffer(), 0, checked((int)output.Length));
    }

    /// <summary>Writes an identified UTF-8 metadata value without making it an active color profile.</summary>
    private static void AddText(PngImageSequence result, string keyword, string value)
    {
        var data = Encoding.UTF8.GetBytes(keyword + "\0\0\0\0\0" + value);
        if (data.Length > PngColorProfile.MaximumProfileBytes * 2)
        {
            throw new NotSupportedException("Image text exceeds the bounded metadata allowance.");
        }

        result.Metadata.Add(("iTXt", data));
    }
}
