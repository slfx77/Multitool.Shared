// SPDX-License-Identifier: 0BSD

using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Models.Export;

namespace Slfx77.Multitool.Media.Models;

/// <summary>Retains the exact source occurrence whose scalar selector needs independent alpha preparation.</summary>
internal sealed class ModelGltfScalarAlphaPlan
{
    /// <summary>Records an already algebraically admitted scalar occurrence without acquiring pixels or source owners.</summary>
    /// <param name="materialIndex">The original material identity.</param>
    /// <param name="sourceLayerIndex">The original unique specular layer ordinal.</param>
    /// <param name="sourceLayer">The immutable source layer; its binding, channel and algebra stay authoritative.</param>
    internal ModelGltfScalarAlphaPlan(int materialIndex, int sourceLayerIndex, SceneTextureLayer sourceLayer)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(materialIndex);
        ArgumentOutOfRangeException.ThrowIfNegative(sourceLayerIndex);
        ArgumentNullException.ThrowIfNull(sourceLayer);
        if (sourceLayer.Role != SceneTextureLayerRole.Specular || !Enum.IsDefined(sourceLayer.Swizzle.Alpha))
        {
            throw new ArgumentException("Scalar alpha preparation requires a declared specular channel.",
                nameof(sourceLayer));
        }

        MaterialIndex = materialIndex;
        SourceLayerIndex = sourceLayerIndex;
        SourceLayer = sourceLayer;
    }

    /// <summary>The unchanged source material index.</summary>
    internal int MaterialIndex { get; }

    /// <summary>The original occurrence, independent of equal image bindings on other roles.</summary>
    internal int SourceLayerIndex { get; }

    /// <summary>The unchanged source declaration used by static and animated occurrence proofs.</summary>
    internal SceneTextureLayer SourceLayer { get; }

    /// <summary>The independent image, sampler and UV operation.</summary>
    internal SceneTextureBinding Binding => SourceLayer.Binding;

    /// <summary>The exact source component or constant to copy into alpha.</summary>
    internal SceneTextureChannel Channel => SourceLayer.Swizzle.Alpha;

    /// <summary>Creates the stable material evidence before or after actual channel preparation.</summary>
    /// <param name="prepared">Whether the complete pixel operation has succeeded.</param>
    /// <returns>A pending or resolved row that makes no source decoding or filtering equivalence claim.</returns>
    internal ModelFidelityRow Fidelity(bool prepared)
    {
        return new ModelFidelityRow(new SceneElementRef(SceneElementKind.Material, MaterialIndex),
            "specular-map/alpha", prepared ? ModelFidelityOutcome.Converted : null,
            prepared ? "specular-map.channel-to-alpha" : "specular-map.alpha-pending",
            prepared
                ? "The declared scalar component is copied exactly into alpha at its own decoded dimensions and sample precision. RGB and the independent sampler, coordinates and transform are retained. Source decoding, mip-chain and runtime filtering evidence remain separate."
                : "The declared scalar component requires independent alpha preparation at its own dimensions and sample precision; no normal-map carrier or resampling is used.");
    }
}
