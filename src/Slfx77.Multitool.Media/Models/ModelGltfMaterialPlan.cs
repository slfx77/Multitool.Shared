// SPDX-License-Identifier: 0BSD

using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Models.Export;

namespace Slfx77.Multitool.Media.Models;

/// <summary>
///     Retains a source material, admitted ordinary fields and explicit remaining conversions without decoding
///     images.
/// </summary>
internal sealed class ModelGltfMaterialPlan
{
    /// <summary>Freezes the material decision and its source-indexed evidence.</summary>
    /// <param name="source">The unchanged original material.</param>
    /// <param name="materialIndex">Its index in the original document.</param>
    /// <param name="portableMaterial">The proposed ordinary fields, without source form, render state or extras.</param>
    /// <param name="normalMapPlan">Optional normal-channel recipe whose pixel changes must finish before publication.</param>
    /// <param name="requiresDocumentLightingApproximation">
    ///     Whether lit Phong/Blinn-Phong requires the writer's one document
    ///     lighting row.
    /// </param>
    /// <param name="fidelity">Owned fixed-key rows, including normal-map preparation evidence.</param>
    /// <param name="limitations">Owned blocking rows; degraded but admitted defaults need not block writing.</param>
    /// <param name="blendPlan">Optional RGB blend recipe resolved separately for each primitive's color domain.</param>
    /// <param name="scalarAlphaPlan">Optional independent scalar-channel conversion retaining its source occurrence.</param>
    /// <param name="approximatesPhongSpecularStrength">Whether static source strength is approximated by HDR F0 color.</param>
    internal ModelGltfMaterialPlan(SceneMaterial source, int materialIndex, SceneMaterial portableMaterial,
        ModelGltfNormalMapPlan? normalMapPlan, bool requiresDocumentLightingApproximation,
        IReadOnlyList<ModelFidelityRow> fidelity, IReadOnlyList<ModelFidelityRow> limitations,
        ModelGltfBlendPlan? blendPlan = null, ModelGltfScalarAlphaPlan? scalarAlphaPlan = null,
        bool approximatesPhongSpecularStrength = false)
    {
        Source = source;
        MaterialIndex = materialIndex;
        PortableMaterial = portableMaterial;
        NormalMapPlan = normalMapPlan;
        RequiresDocumentLightingApproximation = requiresDocumentLightingApproximation;
        Fidelity = fidelity;
        Limitations = limitations;
        BlendPlan = blendPlan;
        ScalarAlphaPlan = scalarAlphaPlan;
        ApproximatesPhongSpecularStrength = approximatesPhongSpecularStrength;
    }

    /// <summary>The original source material, retained without mutation or attached live resources.</summary>
    internal SceneMaterial Source { get; }

    /// <summary>The original material index, independent of its display name.</summary>
    internal int MaterialIndex { get; }

    /// <summary>The candidate ordinary material with source form, render state and extras removed; admission is separate.</summary>
    internal SceneMaterial PortableMaterial { get; }

    /// <summary>The optional normal recipe; downward green requires a prepared output image.</summary>
    internal ModelGltfNormalMapPlan? NormalMapPlan { get; }

    /// <summary>The optional scalar rewrite, sampled independently of every normal binding.</summary>
    internal ModelGltfScalarAlphaPlan? ScalarAlphaPlan { get; }

    /// <summary>The optional transmission/emission recipe; vertex-dependent preparation is still required.</summary>
    internal ModelGltfBlendPlan? BlendPlan { get; }

    /// <summary>Whether the enclosing writer must account once for lit source Phong/Blinn-Phong becoming PBR.</summary>
    internal bool RequiresDocumentLightingApproximation { get; }

    /// <summary>Whether static Phong strength is approximated through F0 color; coupled specular animation is not admitted.</summary>
    internal bool ApproximatesPhongSpecularStrength { get; }

    /// <summary>Whether every material conversion is implemented, apart from separately planned normal and scalar pixels.</summary>
    internal bool IsSupported => Limitations.Count == 0;

    /// <summary>Every fixed-key decision, including admitted degraded defaults and pixel preparation rows.</summary>
    internal IReadOnlyList<ModelFidelityRow> Fidelity { get; }

    /// <summary>The exact feature rows that prevent application of this candidate.</summary>
    internal IReadOnlyList<ModelFidelityRow> Limitations { get; }
}
