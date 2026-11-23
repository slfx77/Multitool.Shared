// SPDX-License-Identifier: 0BSD

using System.Collections.ObjectModel;
using System.Globalization;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Models.Export;
using Slfx77.Multitool.Media.Blender.Package;
using static Slfx77.Multitool.Media.Blender.BlendAdmissionRows;

namespace Slfx77.Multitool.Media.Blender;

/// <summary>Selects image packing and classifies image content and sampler behavior without decoding pixels.</summary>
internal static class BlendImageFidelity
{
    /// <summary>Selects packing for every image and appends its content, format and pixel-qualification rows.</summary>
    /// <returns>One packing choice per source image, in source order; no pixels are decoded and no payload is written here.</returns>
    internal static ReadOnlyCollection<BlenderPackageImagePacking> AddImageRows(ModelDocument document,
        List<ModelFidelityRow> rows, CancellationToken cancellationToken)
    {
        var packing = new BlenderPackageImagePacking[document.Images.Count];
        for (var index = 0; index < document.Images.Count; index++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var image = document.Images[index];
            var target = new SceneElementRef(SceneElementKind.Image, index);
            if (image.Source is not { } source)
            {
                packing[index] = BlenderPackageImagePacking.LegacyPng;
                rows.Add(Row(target, "packing", ModelFidelityOutcome.Exact, BlendReasonCodes.ImageLegacyPng,
                    F(
                        $"Legacy PNG image '{Clip(image.Name)}' ({image.ByteLength} bytes) packed unchanged and loaded with images.load then pack().")));
                continue;
            }

            if (source.Original is not { } original)
            {
                if (source.Derivation?.Payload is { } produced)
                {
                    packing[index] = BlenderPackageImagePacking.Derivation;
                    rows.Add(Row(target, "packing", ModelFidelityOutcome.Converted, BlendReasonCodes.ImageDerived,
                        F(
                            $"Produced image '{Clip(image.Name)}' from recipe '{Clip(source.Derivation.Recipe)}' packed as its {Clip(produced.Container)} payload ({produced.ByteLength} bytes).")));
                }
                else
                {
                    packing[index] = BlenderPackageImagePacking.Missing;
                    rows.Add(Row(target, "missing", ModelFidelityOutcome.Degraded, BlendReasonCodes.ImageMissing,
                        F(
                            $"Image '{Clip(image.Name)}' ({Clip(source.Container)}) has no content: {Clip(source.MissingReason ?? "no reason recorded")}. Its bindings keep mt_native and build no image node.")));
                }

                continue;
            }

            var readable = IsBlenderReadableContainer(original.Container);
            if (source.Descriptor.IsCube == true)
            {
                packing[index] = readable || source.StandardPayload is null
                    ? BlenderPackageImagePacking.Original
                    : BlenderPackageImagePacking.StandardPayload;
                rows.Add(Row(target, "packing", ModelFidelityOutcome.Degraded, BlendReasonCodes.ImageCubeMap,
                    F($"Cube map '{Clip(image.Name)}' ({Clip(original.Container)}) is packed but not wired in cut 1.")));
            }
            else if (BlendImageFormatAdmission.Select(source, cancellationToken) is { } imageFormat)
            {
                packing[index] = imageFormat.Packing;
                var fallback = imageFormat.Packing == BlenderPackageImagePacking.StandardPayload;
                if (imageFormat.Packing == BlenderPackageImagePacking.Derivation)
                {
                    rows.Add(Row(target, "packing", ModelFidelityOutcome.Approximated,
                        "image-bc5-snorm-float32",
                        "The adapter's source-bound signed BC5 Float32 derivation is packed as FLOAT EXR; original DDS bytes remain in the source snapshot. The 2^-25 bound applies only to decoded R/G components against the declared canonical rational BC5 palette, not to hardware decoding or rendered normal direction.",
                        new ModelFidelityBounds("BC5 signed decoded component versus canonical rational palette",
                            "signed-component",
                            BlendSnormImageAdmission.ComponentBound, BlendSnormImageAdmission.ComponentBound)));
                    rows.Add(Row(target, "nativePixels", ModelFidelityOutcome.Degraded,
                        BlendReasonCodes.ImagePixelsUnqualified, imageFormat.Detail));
                    if (source.Descriptor.MipLevels.Count > 1)
                    {
                        rows.Add(Row(target, "mipLevels", ModelFidelityOutcome.Degraded,
                            "image-bc5-authored-mips-retained",
                            "Only source level zero is packed as FLOAT EXR. Authored lower levels remain in the original DDS snapshot; Blender filtering and regenerated mip levels do not reproduce the authored chain. Sampling error is unbounded."));
                    }

                    continue;
                }

                rows.Add(Row(target, "packing", fallback ? ModelFidelityOutcome.Converted : ModelFidelityOutcome.Exact,
                    fallback ? BlendReasonCodes.ImageStandardPayload : BlendReasonCodes.ImageOriginal,
                    fallback
                        ? F(
                            $"The reader's supplied HALF EXR of '{Clip(image.Name)}' is packed; its original DDS remains in the source snapshot. Note: {Clip(source.StandardPayload!.Note)}; evidence: {Clip(source.StandardPayload.Evidence)}.")
                        : F(
                            $"Original {Clip(original.Container)} bytes of '{Clip(image.Name)}' ({original.ByteLength} bytes, sha256 {original.Sha256}) are retained unchanged; byte retention does not qualify native pixels.")));
                rows.Add(Row(target, "nativePixels", ModelFidelityOutcome.Degraded,
                    fallback ? BlendReasonCodes.ImagePixelsUnqualified : BlendReasonCodes.ImageFormatUnsupported,
                    imageFormat.Detail));
            }
            else if (readable)
            {
                packing[index] = BlenderPackageImagePacking.Original;
                rows.Add(Row(target, "packing", ModelFidelityOutcome.Exact, BlendReasonCodes.ImageOriginal,
                    F(
                        $"Original {Clip(original.Container)} bytes of '{Clip(image.Name)}' ({original.ByteLength} bytes, sha256 {original.Sha256}) packed unchanged.")));
            }
            else if (source.StandardPayload is { } standard)
            {
                packing[index] = BlenderPackageImagePacking.StandardPayload;
                rows.Add(Row(target, "packing", ModelFidelityOutcome.Converted, BlendReasonCodes.ImageStandardPayload,
                    F(
                        $"Original {Clip(original.Container)} of '{Clip(image.Name)}' is not loadable; the reader's lossless {Clip(standard.Payload.Container)} payload is packed ({Clip(standard.Note)}; evidence: {Clip(standard.Evidence)}).")));
            }
            else if (source.Derivation?.Payload is { } recovery)
            {
                packing[index] = BlenderPackageImagePacking.Derivation;
                rows.Add(Row(target, "packing", ModelFidelityOutcome.Degraded, BlendReasonCodes.ImageRecovery,
                    F(
                        $"Original {Clip(original.Container)} of '{Clip(image.Name)}' is not loadable; the recovery output of recipe '{Clip(source.Derivation.Recipe)}' is packed as {Clip(recovery.Container)}{(source.Derivation.Reason is null ? "" : " (" + Clip(source.Derivation.Reason) + ")")}.")));
            }
            else
            {
                packing[index] = BlenderPackageImagePacking.Original;
                rows.Add(Row(target, "packing", ModelFidelityOutcome.Degraded,
                    BlendReasonCodes.ImageContainerUnsupported,
                    F(
                        $"Original {Clip(original.Container)} of '{Clip(image.Name)}' is packed, but Blender's image loader does not read that container and no lossless substitute exists.")));
            }
        }

        return Array.AsReadOnly(packing);
    }

    /// <summary>Whether a container label is a loader candidate; this does not qualify its encoded format or pixels.</summary>
    /// <param name="container">The reader's exact container label.</param>
    /// <returns>True for dds, png and tga, compared without case and with an optional leading dot.</returns>
    internal static bool IsBlenderReadableContainer(string container)
    {
        var label = container.Trim().TrimStart('.');
        return label.Equals("dds", StringComparison.OrdinalIgnoreCase) ||
               label.Equals("png", StringComparison.OrdinalIgnoreCase) ||
               label.Equals("tga", StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>Appends per-sampler wrap and filter rows, retaining anisotropy requests as metadata.</summary>
    internal static void AddSamplerRows(ModelDocument document, List<ModelFidelityRow> rows,
        CancellationToken cancellationToken)
    {
        for (var index = 0; index < document.Samplers.Count; index++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var sampler = document.Samplers[index];
            var target = new SceneElementRef(SceneElementKind.Sampler, index);
            rows.Add(Row(target, "wrap", ModelFidelityOutcome.Exact, BlendReasonCodes.SamplerWrapGroup,
                F($"Wrap U {sampler.WrapU}, V {sampler.WrapV} through the per-axis mt_sampler node group.")));
            var (outcome, reason, text) = ClassifyFilter(sampler);
            rows.Add(Row(target, "filter", outcome, reason,
                F($"Minification {sampler.MinFilter}, magnification {sampler.MagFilter}: {text}")));
            if (sampler.Anisotropy is { } anisotropy)
            {
                rows.Add(Row(target, "filter/anisotropy", ModelFidelityOutcome.Metadata,
                    BlendReasonCodes.SamplerAnisotropyMetadata,
                    F(
                        $"Authored anisotropy maximum {anisotropy.Maximum?.ToString(CultureInfo.InvariantCulture) ?? "unspecified"} is retained in mt_samplers and the original source snapshot. The image-node projection does not apply this request. Appearance loss is unbounded; rendered fidelity remains unqualified.")));
            }
        }
    }

    /// <summary>Classifies paired minification and magnification filters as linear, closest or metadata-only.</summary>
    /// <returns>The outcome, reason code and explanation for the image node interpolation rule.</returns>
    private static (ModelFidelityOutcome, string, string) ClassifyFilter(SceneSampler sampler)
    {
        // <summary>Recognizes Automatic and Linear as the filter values projected to linear image interpolation.</summary>
        static bool IsLinear(SceneTextureFilter filter)
        {
            return filter is SceneTextureFilter.Automatic or SceneTextureFilter.Linear;
        }

        if (IsLinear(sampler.MinFilter) && IsLinear(sampler.MagFilter))
        {
            return (ModelFidelityOutcome.Exact, BlendReasonCodes.SamplerFilterLinear, "linear image interpolation.");
        }

        if (sampler.MinFilter == SceneTextureFilter.Nearest && sampler.MagFilter == SceneTextureFilter.Nearest)
        {
            return (ModelFidelityOutcome.Exact, BlendReasonCodes.SamplerFilterClosest, "closest image interpolation.");
        }

        return (ModelFidelityOutcome.Metadata, BlendReasonCodes.SamplerFilterMetadata,
            "the image node has one interpolation and no mip control, so the declared filters are kept in mt_sampler.");
    }
}
