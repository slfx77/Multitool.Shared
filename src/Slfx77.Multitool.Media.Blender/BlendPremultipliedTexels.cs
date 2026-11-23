// SPDX-License-Identifier: 0BSD

using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Media.Blender.Package;

namespace Slfx77.Multitool.Media.Blender;

/// <summary>Restates the importer's route-dependent image alpha interpretation for admission rows.</summary>
/// <remarks>
///     Image bytes are unchanged. The importer keeps separate datablocks when one source image is consumed in both
///     modes. A PREMUL route is not a rendered-fidelity certificate; its row remains degraded until a bound is
///     established.
/// </remarks>
internal static class BlendPremultipliedTexels
{
    /// <summary>The portable base-color slot's invariant fidelity feature.</summary>
    internal const string BaseColorSlot = "textures/baseColor";

    /// <summary>The Blender mode retaining independently stored channels.</summary>
    internal const string ChannelPacked = "CHANNEL_PACKED";

    /// <summary>The Blender mode interpreting associated color for the portable base-color blend.</summary>
    internal const string Premultiplied = "PREMUL";

    /// <summary>
    ///     Identifies the material's image-interpretation route, including portable fallback for unsupported equations
    ///     only when no explicit source layers consume the sample first.
    /// </summary>
    /// <param name="material">The source material.</param>
    /// <returns>
    ///     The alpha-consumption route; an enabled alpha test always requires stored channels. Explicit source
    ///     layers return NoBlend unless a test or render-state equation supplies the more specific stored-channel reason.
    /// </returns>
    /// <exception cref="ArgumentNullException">The material is null.</exception>
    internal static BlendImageAlphaRoute Route(SceneMaterial material)
    {
        ArgumentNullException.ThrowIfNull(material);
        if (material.RenderState?.AlphaTest is { Enabled: true })
        {
            return BlendImageAlphaRoute.AlphaTest;
        }

        if (material.RenderState?.Blend is { } blend)
        {
            if (!blend.Enabled)
            {
                return BlendImageAlphaRoute.NoBlend;
            }

            if (BlendGraphCompiler.Compile(blend).Class == BlendGraphClass.Affine)
            {
                return BlendImageAlphaRoute.RenderStateBlend;
            }
        }

        if (material.AlphaMode == SceneAlphaMode.Mask && material.RenderState?.AlphaTest is null)
        {
            return BlendImageAlphaRoute.AlphaTest;
        }

        if (material.Source is not null)
        {
            return BlendImageAlphaRoute.NoBlend;
        }

        return material.AlphaMode is SceneAlphaMode.Blend or SceneAlphaMode.Additive
            ? BlendImageAlphaRoute.PortableBlend
            : BlendImageAlphaRoute.NoBlend;
    }

    /// <summary>Reads the alpha declaration of the bytes the package actually stores.</summary>
    /// <param name="image">The source image.</param>
    /// <param name="packing">The selected original, standard or produced payload.</param>
    /// <returns>
    ///     True only for a present payload whose effective descriptor declares premultiplied alpha. Standard and
    ///     produced descriptors take precedence over the original descriptor, matching payloadDescriptor in the manifest.
    /// </returns>
    /// <exception cref="ArgumentNullException">The image is null.</exception>
    internal static bool DeclaresPremultiplied(SceneImage image, BlenderPackageImagePacking packing)
    {
        ArgumentNullException.ThrowIfNull(image);
        if (packing is BlenderPackageImagePacking.Missing or BlenderPackageImagePacking.LegacyPng ||
            image.Source is not { } source)
        {
            return false;
        }

        var descriptor = packing switch
        {
            BlenderPackageImagePacking.StandardPayload => source.StandardPayload?.Descriptor ?? source.Descriptor,
            BlenderPackageImagePacking.Derivation => source.Derivation?.Descriptor ?? source.Descriptor,
            _ => source.Descriptor
        };
        return descriptor.AlphaMeaning == SceneAlphaMeaning.Premultiplied;
    }

    /// <summary>Selects the datablock mode for one sample rather than changing every use of its source image.</summary>
    /// <param name="image">The source image.</param>
    /// <param name="packing">The package's payload choice.</param>
    /// <param name="route">The drawn material's alpha route.</param>
    /// <param name="portableBase">Whether this is a portable base slot without explicit source-layer algebra.</param>
    /// <param name="nonColor">Whether the sample reads data or its resolved datablock color space is Non-Color.</param>
    /// <returns>
    ///     PREMUL only for a declared premultiplied color sample read solely by the portable base blend;
    ///     CHANNEL_PACKED otherwise.
    /// </returns>
    internal static string Mode(SceneImage image, BlenderPackageImagePacking packing, BlendImageAlphaRoute route,
        bool portableBase, bool nonColor = false)
    {
        return portableBase && !nonColor && route == BlendImageAlphaRoute.PortableBlend &&
               DeclaresPremultiplied(image, packing)
            ? Premultiplied
            : ChannelPacked;
    }

    /// <summary>Describes the actual datablock mode and its evidence boundary for a texture row.</summary>
    /// <param name="image">The source image.</param>
    /// <param name="packing">The package's payload choice.</param>
    /// <param name="route">The drawn material's alpha route.</param>
    /// <param name="portableBase">Whether this is a portable base slot without explicit source-layer algebra.</param>
    /// <param name="sourceLayer">Whether explicit swizzles and layer equations consume this sample before blending.</param>
    /// <returns>A sentence beginning with a space; a missing image states that no datablock loads.</returns>
    internal static string Describe(SceneImage image, BlenderPackageImagePacking packing, BlendImageAlphaRoute route,
        bool portableBase, bool sourceLayer = false)
    {
        if (packing == BlenderPackageImagePacking.Missing)
        {
            return " The image is missing, so no datablock loads.";
        }

        if (!DeclaresPremultiplied(image, packing))
        {
            return
                " Loaded CHANNEL_PACKED: the stored payload does not declare premultiplied alpha, so its channels remain independent.";
        }

        if (sourceLayer)
        {
            return
                " Loaded CHANNEL_PACKED: explicit layer swizzles and color/alpha equations consume stored channels before blending. A layer role does not establish how its own alpha reaches the final blend; later layers may replace or reroute that alpha.";
        }

        if (Mode(image, packing, route, portableBase) == Premultiplied)
        {
            return
                " Loaded PREMUL for this portable base-color blend only; uses requiring stored channels receive a separate CHANNEL_PACKED datablock. The payload is unchanged. Blender's associated-alpha sampling and filtering have no established rendered error bound for this route; the color budget is 1/255 per normalized channel and the observed error remains unknown.";
        }

        return route switch
        {
            BlendImageAlphaRoute.AlphaTest =>
                " Loaded CHANNEL_PACKED: the alpha test reads stored channels without PREMUL reinterpretation.",
            BlendImageAlphaRoute.RenderStateBlend =>
                " Loaded CHANNEL_PACKED: the render-state equation reads the stored texel without PREMUL reinterpretation.",
            _ when !portableBase =>
                " Loaded CHANNEL_PACKED: this color or data input does not feed its own alpha into the portable base-color blend.",
            _ => " Loaded CHANNEL_PACKED: no drawn portable blend consumes this sample's alpha."
        };
    }
}
