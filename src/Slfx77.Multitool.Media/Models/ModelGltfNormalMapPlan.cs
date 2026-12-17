// SPDX-License-Identifier: 0BSD

using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Models.Export;

namespace Slfx77.Multitool.Media.Models;

/// <summary>Retains binding and channel decisions without decoded samples or a source document.</summary>
internal sealed class ModelGltfNormalMapPlan
{
    /// <summary>Freezes the admitted bindings, exact source interpretation and unresolved merge evidence.</summary>
    /// <param name="materialIndex">The original material identity used by fidelity rows.</param>
    /// <param name="normal">The normal image occurrence and sampling domain.</param>
    /// <param name="specular">The optional independent scalar source occurrence.</param>
    /// <param name="channel">The explicitly selected scalar channel, never inferred from its filename.</param>
    /// <param name="green">The source green convention and its evidence.</param>
    /// <param name="limitation">An unsupported binding reason, or null when pixel work may proceed.</param>
    /// <param name="fidelity">The fixed feature keys, including the pending pixel-size check.</param>
    internal ModelGltfNormalMapPlan(int materialIndex, SceneTextureBinding normal, SceneTextureBinding? specular,
        SceneTextureChannel channel, SceneNormalGreenConvention? green, string? limitation,
        IReadOnlyList<ModelFidelityRow> fidelity)
    {
        MaterialIndex = materialIndex;
        Normal = normal;
        Specular = specular;
        Channel = channel;
        Green = green;
        Limitation = limitation;
        Fidelity = fidelity;
    }

    /// <summary>The original material index, independent of display labels.</summary>
    internal int MaterialIndex { get; }

    /// <summary>The normal image and its immutable sampling policy.</summary>
    internal SceneTextureBinding Normal { get; }

    /// <summary>The optional independent specular source and sampling policy.</summary>
    internal SceneTextureBinding? Specular { get; }

    /// <summary>The scalar component to place in output alpha.</summary>
    internal SceneTextureChannel Channel { get; }

    /// <summary>The unchanged declared green convention, or no source evidence.</summary>
    internal SceneNormalGreenConvention? Green { get; }

    /// <summary>The concrete unsupported merge reason, or null when dimensions can be checked at application.</summary>
    internal string? Limitation { get; }

    /// <summary>Whether this exact sampling-domain merge is supported.</summary>
    internal bool IsSupported => Limitation is null;

    /// <summary>Whether an image rewrite is required; otherwise an existing encoded PNG can stay byte-identical.</summary>
    internal bool RequiresPixelChanges => Green?.Green == SceneNormalGreen.Down || Specular is not null;

    /// <summary>The metadata-only green decision and optional pending companion-packing row.</summary>
    internal IReadOnlyList<ModelFidelityRow> Fidelity { get; }
}
