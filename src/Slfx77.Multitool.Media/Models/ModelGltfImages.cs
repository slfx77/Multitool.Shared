// SPDX-License-Identifier: 0BSD

using System.Numerics;
using Slfx77.Multitool.Core.Media;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Models.Export;
using Slfx77.Multitool.Media.Images;

namespace Slfx77.Multitool.Media.Models;

/// <summary>
///     Prepares explicitly interpreted source images for glTF using one shared PNG encoder and existing portable
///     decoders.
/// </summary>
internal static class ModelGltfImages
{
    private const double NormalZError = 0.5 / 255;

    /// <summary>Plans encoded preservation or level-zero conversion without decoding pixels or copying a complete payload.</summary>
    /// <param name="image">The exact immutable source image in the document.</param>
    /// <param name="sourceImageIndex">Its original document index, independent of its display name.</param>
    /// <param name="cancellationToken">Cancels encoded structural checks and metadata traversal.</param>
    /// <returns>A supported metadata recipe or an explicit limitation, with pending conversion measurements.</returns>
    internal static ModelGltfImagePlan Plan(SceneImage image, int sourceImageIndex,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(image);
        ArgumentOutOfRangeException.ThrowIfNegative(sourceImageIndex);
        cancellationToken.ThrowIfCancellationRequested();
        try
        {
            return PlanCore(image, sourceImageIndex, cancellationToken);
        }
        catch (Exception error) when (error is InvalidDataException or NotSupportedException or OverflowException)
        {
            var code = error is InvalidDataException ? "image.invalid-source" : "image.unsupported";
            var description = error.Message.Length <= 2048 ? error.Message : error.Message[..2048];
            return new ModelGltfImagePlan(image, sourceImageIndex, null, "unsupported", 0, 0, 0, 0, 0, null, null, code,
                code, description,
                [Row(sourceImageIndex, "pixels", ModelFidelityOutcome.Degraded, code, description)]);
        }
    }

    /// <summary>Applies one admitted recipe without retaining intermediate pixels after PNG encoding.</summary>
    /// <param name="plan">The exact immutable image recipe.</param>
    /// <param name="maximumWorkingBytes">Inclusive source and conversion memory admission.</param>
    /// <param name="cancellationToken">Cancels decoding and encoding before a complete result exists.</param>
    /// <returns>The prepared PNG and its resolved original-image feature rows.</returns>
    internal static ModelGltfImageResult Apply(ModelGltfImagePlan plan, long maximumWorkingBytes,
        CancellationToken cancellationToken = default)
    {
        return Apply(plan, maximumWorkingBytes, false, cancellationToken);
    }

    /// <summary>Applies one admitted recipe and resolves its fidelity rows without mutating encoded source images.</summary>
    /// <param name="plan">The exact plan retaining its immutable source payload.</param>
    /// <param name="maximumWorkingBytes">
    ///     Inclusive working-byte admission for source retention and conservative simultaneous
    ///     allocations.
    /// </param>
    /// <param name="retainPreparedPixels">
    ///     Retains already decoded DDS/TGA pixels at their prepared width for another admitted consumer;
    ///     never narrows DDS16/signed normals or forces PNG-copy decoding.
    /// </param>
    /// <param name="cancellationToken">Cancels decoding, normalization and PNG encoding.</param>
    /// <returns>A PNG-only image with no native source object, unused mips or display rules.</returns>
    /// <exception cref="NotSupportedException">The plan describes unsupported source semantics.</exception>
    /// <exception cref="InvalidDataException">
    ///     The byte budget is insufficient or actual decoding/encoding contradicts the
    ///     plan.
    /// </exception>
    /// <remarks>
    ///     Budget admission covers retained source payloads, bounded encoded input copies, raw RGBA, optional normal
    ///     output, decoder/encoder buffers and multiple simultaneous encoded copies. The shared process memory gate remains
    ///     responsible for unrelated allocations and library pools. This helper does not claim a process-wide memory ceiling.
    /// </remarks>
    internal static ModelGltfImageResult Apply(ModelGltfImagePlan plan, long maximumWorkingBytes,
        bool retainPreparedPixels, CancellationToken cancellationToken = default)
    {
        Admit(plan, maximumWorkingBytes, cancellationToken);
        if (plan.Recipe == "png-copy")
        {
            var preserved = new SceneImage(plan.Source.Name, plan.Content);
            cancellationToken.ThrowIfCancellationRequested();
            return new ModelGltfImageResult(preserved, plan.Fidelity);
        }

        var wide = plan.CanPreparePixels16;
        byte[] png;
        ModelFidelityRow[] rows;
        DecodedImage? retainedPixels = null;
        Rgba16Image? retainedPixels16 = null;
        if (wide)
        {
            var prepared = PreparePixels16(plan, maximumWorkingBytes, cancellationToken);
            png = PngExporter.Encode(prepared.Image, cancellationToken);
            rows = prepared.Fidelity.ToArray();
            if (retainPreparedPixels)
            {
                retainedPixels16 = prepared.Image;
            }
        }
        else
        {
            var prepared = PreparePixels(plan, maximumWorkingBytes, cancellationToken);
            png = PngExporter.Encode(prepared.Image, cancellationToken);
            rows = prepared.Fidelity.ToArray();
            if (retainPreparedPixels)
            {
                retainedPixels = prepared.Image;
            }
        }

        if (png.LongLength > plan.MaximumPngBytes)
        {
            throw new InvalidDataException("The PNG encoder exceeded its admitted encoded-output bound.");
        }

        if (plan.Recipe != "dds-snorm-normal-to-png16")
        {
            ReplaceRow(rows, "pixels", Row(plan.SourceImageIndex, "pixels", ModelFidelityOutcome.Converted,
                "image.level-zero-png", wide
                    ? "Selected level-zero unsigned sixteen-bit RGBA samples are encoded as PNG16 exactly, including transparent RGB, without color-space conversion or alpha rewriting."
                    : "Selected level-zero samples are encoded as PNG; shared integer component expansion is retained without color-space conversion."));
        }

        var output = new SceneImage(plan.Source.Name, png);
        cancellationToken.ThrowIfCancellationRequested();
        return new ModelGltfImageResult(output, rows, retainedPixels, retainedPixels16);
    }

    /// <summary>Prepares admitted DDS16 or explicitly declared signed-BC5 normal samples without RGBA8 narrowing.</summary>
    /// <param name="plan">The exact source-bound higher-precision recipe.</param>
    /// <param name="maximumWorkingBytes">The complete inclusive preparation and encoding allowance.</param>
    /// <param name="cancellationToken">Cancels admission, decoding and signed-normal reconstruction.</param>
    /// <returns>Owned RGBA16 with exact integer conversion or measured signed-normal quantization rows.</returns>
    /// <exception cref="NotSupportedException">The source has no admitted sixteen-bit preparation path.</exception>
    internal static ModelGltfPixel16Result PreparePixels16(ModelGltfImagePlan plan, long maximumWorkingBytes,
        CancellationToken cancellationToken = default)
    {
        Admit(plan, maximumWorkingBytes, cancellationToken);
        if (!plan.CanPreparePixels16)
        {
            throw new NotSupportedException("The selected image has no admitted RGBA16 preparation path.");
        }

        var rows = plan.Fidelity.ToArray();
        Rgba16Image image;
        if (plan.Recipe == "dds-snorm-normal-to-png16")
        {
            var decoded = DdsImageDecoder.DecodeRgbaFloat(plan.Content,
                checked((long)plan.Width * plan.Height * 16), cancellationToken);
            var prepared = ModelGltfSignedNormalPixels.Prepare(decoded, plan.Normal!.PositiveZ, cancellationToken);
            image = prepared.Image;
            foreach (var feature in new[] { "pixels", "pixels/signed-store" })
            {
                ReplaceRow(rows, feature, Row(plan.SourceImageIndex, feature, ModelFidelityOutcome.Approximated,
                    "image.signed-normal-png16-quantized",
                    "Decoded signed Float32 R/G and declared reconstructed Z are mapped to PNG16 without RGBA8 narrowing or color transfer. The measured error covers stored normal components only; runtime filtering and mip behavior are not bounded.",
                    SignedNormalBounds(prepared.MaximumError)));
            }

            ReplaceRow(rows, "display/0/normal-z", Row(plan.SourceImageIndex, "display/0/normal-z",
                ModelFidelityOutcome.Approximated, "image.signed-normal-z-quantized",
                "The declared signed-RG hemisphere supplies Z. Its PNG16 store error is measured against binary64 reconstruction; this does not establish source rendering or filtering parity.",
                SignedNormalBounds(prepared.MaximumZError)));
        }
        else
        {
            image = DdsImageDecoder.DecodeRgba16(plan.Content, checked((long)plan.Width * plan.Height * 8),
                cancellationToken);
            ReplaceRow(rows, "pixels", Row(plan.SourceImageIndex, "pixels", ModelFidelityOutcome.Converted,
                "image.level-zero-rgba16",
                "Selected unsigned sixteen-bit RGBA samples are retained exactly without color transfer or alpha rewriting."));
        }

        if (image.Width != plan.Width || image.Height != plan.Height)
        {
            throw new InvalidDataException("Decoded image dimensions differ from the admitted header.");
        }

        cancellationToken.ThrowIfCancellationRequested();
        return new ModelGltfPixel16Result(image, Array.AsReadOnly(rows));
    }

    /// <summary>Decodes admitted PNG/DDS/TGA pixels once for optional material-dependent processing before PNG encoding.</summary>
    /// <param name="plan">
    ///     The admitted image plan; PNG or DDS samples above eight bits require precision-preserving encoded
    ///     preparation.
    /// </param>
    /// <param name="maximumWorkingBytes">The inclusive byte budget for the complete preparation, including later encoding.</param>
    /// <param name="cancellationToken">Cancels admission, decoding and declared normal reconstruction.</param>
    /// <returns>Owned RGBA8 pixels and resolved preparation rows without another source owner or encoded output.</returns>
    /// <exception cref="NotSupportedException">The recipe is unsupported or requires preserving PNG/DDS channel precision.</exception>
    /// <exception cref="InvalidDataException">The budget is insufficient or decoding contradicts the admitted metadata.</exception>
    internal static ModelGltfPixelResult PreparePixels(ModelGltfImagePlan plan, long maximumWorkingBytes,
        CancellationToken cancellationToken = default)
    {
        Admit(plan, maximumWorkingBytes, cancellationToken, true);
        var rows = plan.Fidelity.ToArray();

        var pixelBytes = checked((long)plan.Width * plan.Height * 4);
        var decoded = plan.Recipe == "dds-to-png"
            ? DdsImageDecoder.Decode(plan.Content, pixelBytes, cancellationToken)
            : DecodeStandardImage(plan, cancellationToken);
        if (decoded.Width != plan.Width || decoded.Height != plan.Height)
        {
            throw new InvalidDataException("Decoded image dimensions differ from the admitted header.");
        }

        if (plan.Normal is { } normal)
        {
            var pixels = decoded.Pixels.ToArray();
            var measured = ReconstructNormalZ(pixels, normal.PositiveZ, cancellationToken);
            decoded = new DecodedImage(plan.Width, plan.Height, pixels);
            ReplaceRow(rows, "display/0/normal-z", Row(plan.SourceImageIndex, "display/0/normal-z",
                ModelFidelityOutcome.Approximated, "image.normal-z-quantized",
                "Unsigned R/G and alpha are retained. The declared hemisphere supplies Z; only its unsigned byte quantization is bounded.",
                new ModelFidelityBounds("normalized-z-quantization", "normalized-channel", NormalZError, measured)));
        }

        ReplaceRow(rows, "pixels", Row(plan.SourceImageIndex, "pixels", ModelFidelityOutcome.Converted,
            "image.level-zero-rgba", plan.Recipe == "png-copy"
                ? "PNG samples and palette transparency expand losslessly to RGBA8 without color-space conversion; integer sub-byte grayscale levels expand exactly and PNG encoding remains separate."
                : "Selected level-zero samples are decoded to RGBA8 through shared integer component expansion without color-space conversion; PNG encoding remains separate."));
        cancellationToken.ThrowIfCancellationRequested();
        return new ModelGltfPixelResult(decoded, rows);
    }

    /// <summary>Selects explicit payload ownership, validates container declarations and prepares small fidelity records.</summary>
    /// <param name="image">The immutable original scene image.</param>
    /// <param name="index">Its unchanged document image index.</param>
    /// <param name="cancellationToken">Cancels encoded inspection before any pixel conversion.</param>
    /// <returns>The selected payload recipe, resource admission and pending fidelity.</returns>
    private static ModelGltfImagePlan PlanCore(SceneImage image, int index, CancellationToken cancellationToken)
    {
        var source = image.Source;
        SceneImagePayload? payload = null;
        SceneTextureDescriptor? descriptor = null;
        var selection = "legacy";
        if (source is not null)
        {
            if (source.Origin == SceneImageOrigin.Derived)
            {
                payload = source.Derivation?.Payload ??
                          throw new NotSupportedException("A derived image has no explicit produced payload.");
                descriptor = source.Derivation!.Descriptor!;
                selection = "derived";
            }
            else
            {
                payload = source.Original ??
                          throw new NotSupportedException("Image content is unresolved: " + source.MissingReason);
                descriptor = source.Descriptor;
                selection = "original";
                if (!IsContainer(payload.Container, "png") && source.StandardPayload is { } standard &&
                    (IsContainer(standard.Payload.Container, "png") || IsContainer(standard.Payload.Container, "dds")))
                {
                    payload = standard.Payload;
                    descriptor = standard.Descriptor;
                    selection = "standard";
                }

                if (!IsContainer(payload.Container, "png") && !IsContainer(payload.Container, "dds") &&
                    !IsContainer(payload.Container, "tga") && source.Derivation?.Payload is { } recovery)
                {
                    payload = recovery;
                    descriptor = source.Derivation.Descriptor!;
                    selection = "recovery";
                }

                ValidateSurfaceDomain(source.Descriptor);
                ValidateAlpha(source.Descriptor);
            }

            ValidateSurface(descriptor);
        }

        var bytes = payload is null ? image.LegacyContent : payload.Content;
        var container = payload?.Container ?? "PNG";
        var recipe = IsContainer(container, "png")
            ? "png-copy"
            : IsContainer(container, "dds")
                ? "dds-to-png"
                : IsContainer(container, "tga")
                    ? "tga-to-png"
                    : throw new NotSupportedException(
                        "The image has no supported original, lossless standard or explicit produced PNG/DDS/TGA representation.");
        DdsImageInfo? dds = null;
        string? pixelLimitationCode = null;
        var signedNormal = source?.DisplayTransforms.Count == 1 &&
                           source.DisplayTransforms[0] is SceneNormalZReconstruction { InputSigned: true };
        (int Width, int Height) dimensions;
        if (recipe == "png-copy")
        {
            var png = ModelGltfImageHeaders.Png(bytes, cancellationToken);
            dimensions = (png.Width, png.Height);
            ValidatePngDescriptor(descriptor, png.BitDepth, png.ColorType);
            if (png.BitDepth > 8)
            {
                pixelLimitationCode = "image.png-higher-precision";
            }
        }
        else if (recipe == "tga-to-png")
        {
            dimensions = ModelGltfImageHeaders.Tga(bytes, cancellationToken);
        }
        else
        {
            dds = signedNormal
                ? DdsImageDecoder.InspectBc5Snorm(bytes, cancellationToken)
                : DdsImageDecoder.Inspect(bytes, cancellationToken);
            if (dds.AlphaMode is SceneAlphaMeaning.Premultiplied or SceneAlphaMeaning.Auxiliary)
            {
                throw new NotSupportedException(
                    "DDS alpha interpretation requires explicit material-dependent lowering.");
            }

            var layout = dds.Layout;
            if (signedNormal)
            {
                if (descriptor?.ColorSpace == SceneColorSpace.Srgb)
                {
                    throw new NotSupportedException("Signed normal data cannot also declare an sRGB color transfer.");
                }

                recipe = "dds-snorm-normal-to-png16";
                pixelLimitationCode = "image.signed-normal-higher-precision";
            }
            else if (dds.FormatId == DdsImageFormatIds.Rgba16Unorm)
            {
                recipe = "dds16-to-png";
                pixelLimitationCode = "image.dds-higher-precision";
            }
            else if (layout.BitsPerPixel > 32 || BitOperations.PopCount(layout.RedMask) > 8 ||
                     BitOperations.PopCount(layout.GreenMask) > 8 ||
                     BitOperations.PopCount(layout.BlueMask) > 8 || BitOperations.PopCount(layout.AlphaMask) > 8)
            {
                throw new NotSupportedException(
                    "DDS components wider than eight bits require higher-precision PNG preparation.");
            }

            dimensions = (dds.Width, dds.Height);
        }

        ValidateDimensions(descriptor, dimensions.Width, dimensions.Height);
        if (selection == "standard")
        {
            ValidateDimensions(source!.Descriptor, dimensions.Width, dimensions.Height);
        }

        if (descriptor?.BitsPerPixel is { } bits && dds is not null && bits != dds.BitsPerPixel)
        {
            throw new InvalidDataException(
                "The selected DDS bits-per-pixel declaration disagrees with its encoded header.");
        }

        SceneNormalZReconstruction? normal = null;
        if (source?.DisplayTransforms.Count > 0)
        {
            if (source.DisplayTransforms.Count != 1 ||
                source.DisplayTransforms[0] is not SceneNormalZReconstruction declared ||
                (declared.InputSigned ? recipe != "dds-snorm-normal-to-png16" : dds?.Compression != "BC5"))
            {
                throw new NotSupportedException(
                    "Image preparation requires one explicit BC5 normal-Z rule matching its signed or unsigned storage; other display rules need material-dependent lowering.");
            }

            normal = declared;
        }

        var rows = new List<ModelFidelityRow>
        {
            Row(index, "pixels",
                recipe == "png-copy"
                    ? selection == "standard" ? ModelFidelityOutcome.Converted : ModelFidelityOutcome.Exact
                    : null,
                recipe == "png-copy" ? "image.png-preserved" : "image.pixel-preparation-pending",
                recipe == "png-copy"
                    ? "The selected complete PNG is preserved byte-for-byte, including its palette and encoded metadata."
                    : "The admitted selected level zero still requires shared pixel decoding and PNG encoding.")
        };
        if (signedNormal)
        {
            rows.Add(Row(index, "pixels/signed-decode", ModelFidelityOutcome.Approximated,
                "image.bc5-snorm-float32-rounded",
                "The shared signed BC5 decoder rounds each rational R/G sample to Float32. The established signed-component store bound is 2^-25; this separate bound does not include nonlinear Z propagation or runtime filtering. Subsequent PNG16 errors reference those decoded Float32 samples.",
                new ModelFidelityBounds("bc5-snorm-float32-store", "signed-normal-component",
                    1d / 33554432, 1d / 33554432)));
            rows.Add(Row(index, "pixels/signed-store", null, "image.signed-normal-png16-pending",
                "PNG16 sample quantization must be measured independently of whether the initial PNG survives material-specific channel preparation and resource compaction.",
                SignedNormalBounds()));
        }

        if (selection == "standard")
        {
            rows.Add(Row(index, "representation", ModelFidelityOutcome.Converted, "image.reader-lossless-standard",
                "The reader supplied a lossless standard representation. Its encoded structure and known dimensions were checked; the reader owns equivalence with the original payload."));
        }

        if (selection is "derived" or "recovery")
        {
            rows.Add(Row(index, "derivation", ModelFidelityOutcome.Degraded, "image.produced-payload",
                "Uses an explicit produced payload with no established equivalence bound to original content. " +
                "Recipe: " + Bounded(source!.Derivation!.Recipe, 512) + ". Reason: " +
                Bounded(source.Derivation.Reason, 1024) +
                ". Original SHA-256: " + (source.Original?.Sha256 ?? "absent") + ". Selected SHA-256: " +
                payload!.Sha256 +
                ". Recipe names and diagnostic recovery counters are provenance, not executable or losslessness evidence."));
        }

        if (selection == "recovery")
        {
            rows.Add(Row(index, "recovery/diagnostics", ModelFidelityOutcome.Degraded, "image.reader-recovery",
                ModelGltfRecoveryDiagnostics.Describe(source!.Derivation!, cancellationToken)));
        }

        if (image.MipLevels.Count > 0 || source?.Descriptor.MipLevels.Any(mip => mip.Level > 0) == true ||
            descriptor?.MipLevels.Any(mip => mip.Level > 0) == true || dds?.DeclaredMipCount > 1)
        {
            rows.Add(Row(index, "mips", ModelFidelityOutcome.Degraded, "image.lower-mips-omitted",
                "Only level zero is carried. Authored, missing and unknown lower-mip declarations remain source evidence; no error bound is established for runtime regeneration."));
        }

        if (image.ExtrasJson is not null)
        {
            rows.Add(Row(index, "extras", ModelFidelityOutcome.Dropped, "image.source-extras-omitted",
                "The prepared image omits source extras instead of embedding native or unneeded payload metadata."));
        }

        if (normal is not null)
        {
            rows.Add(Row(index, "display/0/normal-z", null, "image.normal-z-pending",
                "The typed RG rule selects the component domain and Z hemisphere; output quantization must be measured during preparation.",
                signedNormal
                    ? SignedNormalBounds()
                    : new ModelFidelityBounds("normalized-z-quantization", "normalized-channel", NormalZError)));
        }

        var retained = RetainedBytes(image);
        var rgbaBytes = checked((long)dimensions.Width * dimensions.Height *
                                (recipe is "dds16-to-png" or "dds-snorm-normal-to-png16" ? 8 : 4));
        var floatBytes = signedNormal ? checked((long)dimensions.Width * dimensions.Height * 16) : 0;
        if (floatBytes > Array.MaxLength)
        {
            throw new NotSupportedException("Signed normal Float32 pixels exceed the managed array limit.");
        }

        var maximumPng = checked(rgbaBytes + dimensions.Height + rgbaBytes / 128 + 1024 * 1024);
        if (recipe == "png-copy")
        {
            maximumPng = Math.Max(bytes.Length, maximumPng);
        }

        if (rgbaBytes > Array.MaxLength)
        {
            if (recipe != "png-copy")
            {
                throw new NotSupportedException("Prepared RGBA pixels exceed the managed array limit.");
            }

            pixelLimitationCode ??= "image.pixel-array-limit";
        }

        // Eight pixel-sized buffers cover decoder storage, normal output, filters and IDAT staging; six PNG-sized
        // buffers cover compressed staging, growing memory-stream capacities, returned bytes and SceneImage's copy.
        var requiredPixels =
            checked(retained + bytes.Length + floatBytes + 8 * rgbaBytes + 6 * maximumPng + 8L * 1024 * 1024);
        var required = recipe == "png-copy" ? checked(retained + bytes.Length) : requiredPixels;
        cancellationToken.ThrowIfCancellationRequested();
        return new ModelGltfImagePlan(image, index, payload, recipe, dimensions.Width, dimensions.Height, required,
            requiredPixels, maximumPng,
            normal, dds, null, pixelLimitationCode,
            "Prepare the explicit selected level-zero image through shared PNG handling.", rows);
    }

    /// <summary>Rejects nonsurface, tiled and unsupported alpha declarations rather than reinterpreting native storage.</summary>
    /// <param name="descriptor">The selected payload's own storage declaration.</param>
    private static void ValidateSurface(SceneTextureDescriptor descriptor)
    {
        ValidateSurfaceDomain(descriptor);
        if (descriptor.Layout is { } layout && !layout.Equals("linear", StringComparison.OrdinalIgnoreCase) &&
            !layout.Equals("row-major", StringComparison.OrdinalIgnoreCase))
        {
            throw new NotSupportedException(
                "The selected image layout requires explicit untile or re-containerization evidence.");
        }

        ValidateAlpha(descriptor);
    }

    /// <summary>
    ///     Preserves the original surface domain while allowing a reader to provide independently untiled standard
    ///     storage.
    /// </summary>
    /// <param name="descriptor">Original or selected storage metadata, retaining unknown domain fields.</param>
    private static void ValidateSurfaceDomain(SceneTextureDescriptor descriptor)
    {
        if (descriptor.IsCube == true || descriptor.Depth > 1 || descriptor.ArrayLayers > 1)
        {
            throw new NotSupportedException("Image preparation requires one two-dimensional image surface.");
        }
    }

    /// <summary>Requires deliberate lowering for premultiplied or auxiliary alpha instead of treating it as straight opacity.</summary>
    /// <param name="descriptor">The explicit alpha declaration for the original or selected payload.</param>
    private static void ValidateAlpha(SceneTextureDescriptor descriptor)
    {
        if (descriptor.AlphaMeaning is SceneAlphaMeaning.Premultiplied or SceneAlphaMeaning.Auxiliary)
        {
            throw new NotSupportedException(
                "Image alpha interpretation requires explicit material-dependent lowering.");
        }
    }

    /// <summary>
    ///     Checks known dimensions and level-zero absence against the selected encoded image without filling unknown
    ///     metadata.
    /// </summary>
    /// <param name="descriptor">Optional immutable source metadata.</param>
    /// <param name="width">The independently checked encoded width.</param>
    /// <param name="height">The independently checked encoded height.</param>
    private static void ValidateDimensions(SceneTextureDescriptor? descriptor, int width, int height)
    {
        if (descriptor is null)
        {
            return;
        }

        if ((descriptor.Width is { } declaredWidth && declaredWidth != width) ||
            (descriptor.Height is { } declaredHeight && declaredHeight != height) ||
            descriptor.MipLevels.Any(mip => mip.Level == 0 && mip.Presence == SceneTextureMipPresence.Missing))
        {
            throw new InvalidDataException(
                "The selected image descriptor contradicts the encoded level-zero dimensions or presence.");
        }
    }

    /// <summary>
    ///     Checks known PNG precision and channel declarations against encoded metadata without guessing missing source
    ///     values.
    /// </summary>
    /// <param name="descriptor">The selected payload's independent descriptor, if present.</param>
    /// <param name="bitDepth">The admitted PNG sample depth or palette-index width.</param>
    /// <param name="colorType">The admitted PNG stored color organization.</param>
    private static void ValidatePngDescriptor(SceneTextureDescriptor? descriptor, int bitDepth, int colorType)
    {
        if (descriptor is null)
        {
            return;
        }

        var (channels, count) = colorType switch
        {
            0 => (SceneTextureChannels.Luminance, 1),
            2 => (SceneTextureChannels.Rgb, 3),
            3 => (SceneTextureChannels.Indexed, 1),
            4 => (SceneTextureChannels.LuminanceAlpha, 2),
            6 => (SceneTextureChannels.Rgba, 4),
            _ => throw new InvalidDataException("PNG color metadata was not admitted.")
        };
        if ((descriptor.BitsPerPixel is { } declaredBits && declaredBits != bitDepth * count) ||
            (descriptor.Channels != SceneTextureChannels.Unknown && descriptor.Channels != channels))
        {
            throw new InvalidDataException(
                "The selected PNG channel or precision declaration disagrees with its encoded header.");
        }
    }

    /// <summary>
    ///     Recognizes only explicit standard container aliases; filenames and native recipe strings never choose a
    ///     decoder.
    /// </summary>
    /// <param name="container">The declared payload container.</param>
    /// <param name="format">The supported lowercase format identity.</param>
    /// <returns>Whether the declaration uses the format's name or a supported MIME alias.</returns>
    private static bool IsContainer(string container, string format)
    {
        return container.Equals(format, StringComparison.OrdinalIgnoreCase) ||
               container.Equals("image/" + format, StringComparison.OrdinalIgnoreCase) ||
               (format == "dds" && container.Equals("image/vnd-ms.dds", StringComparison.OrdinalIgnoreCase)) ||
               (format == "tga" && container.Equals("image/x-tga", StringComparison.OrdinalIgnoreCase));
    }

    /// <summary>Recognizes source content that does not exist, which <see cref="Plan" /> refuses as unresolved.</summary>
    /// <param name="image">The immutable source image.</param>
    /// <returns>
    ///     True for a source-form image that is not derived and has no original bytes; false for legacy PNG content,
    ///     present original bytes and derived images.
    /// </returns>
    /// <exception cref="ArgumentNullException">The image is null.</exception>
    internal static bool IsUnresolved(SceneImage image)
    {
        ArgumentNullException.ThrowIfNull(image);
        return image.Source is { Origin: not SceneImageOrigin.Derived, Original: null };
    }

    /// <summary>Names a source image for a material fidelity row without reading or decoding its payload.</summary>
    /// <param name="image">The immutable source image.</param>
    /// <returns>Its bounded label, any cube declaration, and its original SHA-256 or the reason its content is absent.</returns>
    /// <exception cref="ArgumentNullException">The image is null.</exception>
    internal static string Identity(SceneImage image)
    {
        ArgumentNullException.ThrowIfNull(image);
        var source = image.Source;
        var content = source switch
        {
            null => "legacy PNG content",
            { Original: { } original } => "original SHA-256 " + original.Sha256,
            { Origin: SceneImageOrigin.Derived } => "derived content",
            { } unresolved => "unresolved content: " + Bounded(unresolved.MissingReason, 1024)
        };
        return "'" + Bounded(image.Name, 512) + "' (" + (source?.Descriptor.IsCube == true ? "cube map, " : "") +
               content + ")";
    }

    /// <summary>Counts every retained encoded source and lower-level payload conservatively, including duplicate references.</summary>
    /// <param name="image">The retained immutable source whose payloads contribute to concurrent memory.</param>
    /// <returns>A checked sum of encoded payload sizes, without copying those payloads.</returns>
    internal static long RetainedBytes(SceneImage image)
    {
        long bytes = image.ByteLength;
        foreach (var mip in image.MipLevels)
        {
            bytes = checked(bytes + mip.ByteLength);
        }

        if (image.Source is { } source)
        {
            bytes = checked(bytes + (source.Original?.ByteLength ?? 0) +
                            (source.StandardPayload?.Payload.ByteLength ?? 0) +
                            (source.Derivation?.Payload?.ByteLength ?? 0));
        }

        return bytes;
    }

    /// <summary>Decodes the previously admitted complete static PNG/TGA with its existing Q16 workspace allowance.</summary>
    /// <param name="plan">The selected PNG/TGA recipe already admitted for lossless RGBA8 preparation.</param>
    /// <param name="cancellationToken">Cancels native decoding and bounded output-row copying.</param>
    /// <returns>Owned tightly packed RGBA8 in the decoded image's display orientation.</returns>
    private static DecodedImage DecodeStandardImage(ModelGltfImagePlan plan, CancellationToken cancellationToken)
    {
        using var stream = new MemoryStream(plan.Content.ToArray(), false);
        var format = plan.Recipe == "tga-to-png" ? "TGA" : "PNG";
        var allowance = checked((long)plan.Width * plan.Height * 32 + plan.Content.Length * 2L + 65536);
        // Planning already rejects APNG, incomplete PNG and unsupported TGA layouts. For every admitted
        // positive canvas, 24 bytes/pixel plus one RGBA row fits the existing 32-byte/pixel allowance.
        return StaticImagePixels.Decode(stream, format, plan.Width, plan.Height, allowance, cancellationToken);
    }

    /// <summary>Preserves raw R/G and alpha while quantizing the declared missing Z component and measuring its error.</summary>
    /// <param name="pixels">Private RGBA8 output to update; original encoded bytes remain untouched.</param>
    /// <param name="positiveZ">Whether the declared normal hemisphere is positive.</param>
    /// <param name="cancellationToken">Cancels between bounded groups of pixels.</param>
    /// <returns>The maximum observed normalized-channel error introduced by quantizing calculated Z.</returns>
    private static double ReconstructNormalZ(Span<byte> pixels, bool positiveZ, CancellationToken cancellationToken)
    {
        double observed = 0;
        for (var offset = 0; offset < pixels.Length; offset += 4)
        {
            if ((offset & 4095) == 0)
            {
                cancellationToken.ThrowIfCancellationRequested();
            }

            var x = 2 * (pixels[offset] / 255.0) - 1;
            var y = 2 * (pixels[offset + 1] / 255.0) - 1;
            var z = Math.Sqrt(Math.Max(0, 1 - x * x - y * y));
            var normalized = ((positiveZ ? z : -z) + 1) / 2;
            var scaled = normalized * 255;
            var quantized = (byte)Math.Clamp((int)Math.Round(scaled, MidpointRounding.AwayFromZero), 0, 255);
            pixels[offset + 2] = quantized;
            observed = Math.Max(observed, Math.Abs(quantized - scaled) / 255);
        }

        return observed;
    }

    /// <summary>Resolves an existing pending feature without adding or losing its exact source identity.</summary>
    /// <param name="rows">The copied mutable row array for the active preparation.</param>
    /// <param name="feature">The exact existing feature identity.</param>
    /// <param name="replacement">The resolved row to substitute.</param>
    private static void ReplaceRow(ModelFidelityRow[] rows, string feature, ModelFidelityRow replacement)
    {
        for (var index = 0; index < rows.Length; index++)
        {
            if (rows[index].FeatureId == feature)
            {
                rows[index] = replacement;
                return;
            }
        }

        throw new InvalidOperationException("The image recipe is missing a required fidelity feature.");
    }

    /// <summary>Creates one fidelity row keyed by the original document image index.</summary>
    /// <param name="imageIndex">The unchanged original image index.</param>
    /// <param name="feature">The stable image feature identity.</param>
    /// <param name="outcome">The resolved classification, or null while conversion is pending.</param>
    /// <param name="code">The invariant reason code.</param>
    /// <param name="description">The bounded human-readable behavior and limitation.</param>
    /// <param name="bounds">An optional established domain-specific error budget.</param>
    /// <returns>A fidelity row belonging to that exact original image.</returns>
    private static ModelFidelityRow Row(int imageIndex, string feature, ModelFidelityOutcome? outcome, string code,
        string description, ModelFidelityBounds? bounds = null)
    {
        return new ModelFidelityRow(new SceneElementRef(SceneElementKind.Image, imageIndex), feature, outcome, code,
            description,
            bounds);
    }

    /// <summary>Names the stored signed-component quantization budget independently of filtering or source interpretation.</summary>
    /// <param name="observed">The measured maximum, or null while pixels remain unprepared.</param>
    /// <returns>A finite signed-sample store bound for PNG16 preparation.</returns>
    private static ModelFidelityBounds SignedNormalBounds(double? observed = null)
    {
        return new ModelFidelityBounds("signed-normal-sample-quantization", "signed-normal-component",
            ModelGltfSignedNormalPixels.MaximumComponentError, observed);
    }

    /// <summary>Checks cancellation, recipe support and total working-byte admission before an output allocation.</summary>
    /// <param name="plan">The exact immutable recipe.</param>
    /// <param name="maximumWorkingBytes">The caller's positive inclusive limit.</param>
    /// <param name="cancellationToken">Cancels before reading or allocating output state.</param>
    /// <param name="preparingPixels">Selects the separate RGBA8 support and working-byte requirement.</param>
    private static void Admit(ModelGltfImagePlan plan, long maximumWorkingBytes, CancellationToken cancellationToken,
        bool preparingPixels = false)
    {
        ArgumentNullException.ThrowIfNull(plan);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(maximumWorkingBytes);
        cancellationToken.ThrowIfCancellationRequested();
        if (!plan.IsSupported)
        {
            throw new NotSupportedException(plan.Description);
        }

        if (preparingPixels && !plan.CanPreparePixels)
        {
            throw new NotSupportedException(
                plan.PixelLimitationCode is "image.png-higher-precision" or "image.dds-higher-precision" or
                    "image.signed-normal-higher-precision"
                    ? "Sixteen-bit image channel rewriting requires an explicit higher-precision path."
                    : "Prepared RGBA pixels exceed the managed array limit.");
        }

        if ((preparingPixels ? plan.RequiredPixelWorkingBytes : plan.RequiredWorkingBytes) > maximumWorkingBytes)
        {
            throw new InvalidDataException(
                "Image preparation exceeds the working-byte budget before pixel allocation.");
        }
    }

    /// <summary>Limits diagnostic provenance without carrying arbitrary producer metadata into output rows.</summary>
    /// <param name="value">The optional original recipe or reason text.</param>
    /// <param name="maximumLength">The positive retained character bound.</param>
    /// <returns>The bounded original prefix, or an explicit unspecified label.</returns>
    private static string Bounded(string? value, int maximumLength)
    {
        return value is null ? "unspecified" : value.Length <= maximumLength ? value : value[..maximumLength];
    }
}
