// SPDX-License-Identifier: 0BSD

using System.Numerics;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Models.Export;

namespace Slfx77.Multitool.Media.Blender;

/// <summary>Classifies source reflection-culling independently for each imported node and primitive instance.</summary>
/// <remarks>
///     Visibility follows the effective material cull state. A rigid determinant never establishes the orientation
///     of arbitrary skinned triangles. No source rule or rendering evidence is inferred from a display name or format.
/// </remarks>
internal static class BlendReflectedFaceAdmission
{
    /// <summary>Reports declared visibility handling and keeps unsupported skin, material and normal behavior explicit.</summary>
    /// <param name="document">The structurally validated document whose every imported instance is considered.</param>
    /// <param name="rows">Receives ordered node-targeted rows with primitive indices in their feature identities.</param>
    /// <param name="token">Cancels traversal per node and primitive.</param>
    /// <param name="outputRoot">The exact Blender conversion parent, or identity for a standalone classifier.</param>
    internal static void AddRows(ModelDocument document, List<ModelFidelityRow> rows,
        Matrix4x4? outputRoot = null, CancellationToken token = default)
    {
        if (document.ReflectedFaces is not { } declaration)
        {
            return;
        }

        var nonreflecting =
            BlendReflectedNormalQualification.Evaluate(document, outputRoot ?? Matrix4x4.Identity, token);
        for (var nodeIndex = 0; nodeIndex < document.Nodes.Count; nodeIndex++)
        {
            token.ThrowIfCancellationRequested();
            var node = document.Nodes[nodeIndex];
            if (node.MeshIndex is not { } meshIndex)
            {
                continue;
            }

            var primitives = document.Meshes[meshIndex].Primitives;
            for (var primitiveIndex = 0; primitiveIndex < primitives.Count; primitiveIndex++)
            {
                token.ThrowIfCancellationRequested();
                var primitive = primitives[primitiveIndex];
                var target = new SceneElementRef(SceneElementKind.Node, nodeIndex);
                var feature = FormattableString.Invariant($"reflectedFaces/primitive/{primitiveIndex}");
                var identity =
                    FormattableString.Invariant($"Node {nodeIndex}, mesh {meshIndex}, primitive {primitiveIndex}: ");
                if (node.Role == SceneNodeRole.NoDraw || primitive.Purpose == ScenePrimitivePurpose.NoDraw ||
                    (primitive.Faces?.CornerIndices.Count ?? primitive.Indices.Count) == 0)
                {
                    rows.Add(new ModelFidelityRow(target, feature, ModelFidelityOutcome.Metadata,
                        BlendReasonCodes.ReflectedFacesInapplicable,
                        identity +
                        "This instance has no drawn faces; reflection-culling does not affect its visibility."));
                    continue;
                }

                if (primitive.MaterialIndex is not { } materialIndex)
                {
                    rows.Add(new ModelFidelityRow(target, feature, ModelFidelityOutcome.Degraded,
                        BlendReasonCodes.ReflectedFacesMissingMaterial,
                        identity +
                        "No material is declared. The importer has no qualified default material for this reflection policy, so effective culling cannot be claimed. The visibility fraction is the conservative worst case, not a rendered measurement.",
                        VisibilityBound()));
                    continue;
                }

                var material = document.Materials[materialIndex];
                var (singleSided, reverse, hidden) = Culling(material);
                if (hidden || !singleSided)
                {
                    rows.Add(new ModelFidelityRow(target, feature, ModelFidelityOutcome.Metadata,
                        BlendReasonCodes.ReflectedFacesInapplicable,
                        identity + (hidden
                            ? "The effective cull mode excludes both orientations; no face is drawn."
                            : "The effective material draws both orientations; reflection does not change which side is admitted.")));
                    continue;
                }

                var prefix = identity +
                             FormattableString.Invariant(
                                 $"Declared {declaration.Rule}; base material winding reversal is {reverse}. ");
                if (node.SkinIndex is not null && declaration.Rule == SceneReflectedFaceRule.AuthoredFront)
                {
                    rows.Add(new ModelFidelityRow(target, feature, ModelFidelityOutcome.Degraded,
                        BlendReasonCodes.ReflectedFacesSkinnedAuthored,
                        prefix +
                        "The skin deforms vertex positions before culling. Authored-front preservation needs per-triangle deformation analysis; neither the mesh object's determinant nor uniform joint determinant signs prove it. That lowering is unsupported, and native deformed-winding culling remains. The visibility fraction is the conservative worst case, not a rendered measurement.",
                        VisibilityBound()));
                    continue;
                }

                var reason = node.SkinIndex is not null
                    ? BlendReasonCodes.ReflectedFacesSkinnedDrawn
                    : declaration.Rule == SceneReflectedFaceRule.DrawnWinding
                        ? BlendReasonCodes.ReflectedFacesRigidDrawn
                        : BlendReasonCodes.ReflectedFacesRigidAuthored;
                var description = node.SkinIndex is not null
                    ? "Geometry Nodes runs after deformation and compensates the evaluated final mesh-object determinant, including a reflected output root, so culling follows final drawn winding. No joint-determinant sign is used as a substitute for deformed geometry; the compensation composes with the existing material reversal by XOR."
                    : declaration.Rule == SceneReflectedFaceRule.DrawnWinding
                        ? "The evaluated final rigid-object determinant selects reflection compensation, composed with the material's existing winding reversal by XOR. Ancestor transforms, animation and billboard facing are included; the rest-pose sign is not frozen."
                        : "Blender's native rigid-object handedness compensation retains the authored front; the material's existing front-face and cull conversion remains in place.";
                rows.Add(new ModelFidelityRow(target, feature, ModelFidelityOutcome.Converted, reason, prefix +
                    description +
                    " This visibility construction is scoped to Blender 5.1.1 EEVEE and material preview, whose rigid object-handedness convention was measured. Cycles is not qualified. Source evidence and normal/shading qualification remain separate."));
                if (!(material.Source?.Unlit ?? material.Unlit))
                {
                    if (BlendReflectedNormalQualification.Applies(nonreflecting[nodeIndex], primitive))
                    {
                        rows.Add(new ModelFidelityRow(target, feature + "/normals", ModelFidelityOutcome.Metadata,
                            BlendReasonCodes.ReflectedFacesInapplicable,
                            identity +
                            "This rigid instance has a strictly positive final transform determinant at rest and throughout every clip, including ancestors and the output conversion root. No billboard or morph deformation is involved, so no reflection-specific normal loss applies. This does not qualify ordinary lighting, normal maps or source normal storage; their separate fidelity rows remain in force."));
                        continue;
                    }

                    rows.Add(new ModelFidelityRow(target, feature + "/normals", ModelFidelityOutcome.Degraded,
                        BlendReasonCodes.ReflectedFaceNormals,
                        identity +
                        "Reflection visibility handling is not a normal-preservation or shading certificate. The source normals and corner attributes must remain associated with their authored values through any evaluated face reversal; The native face-reversal graph captures and restores evaluated corner normals; float3 and flat-normal fixtures retain them exactly. General reflected lighting and normal-map behavior are not yet qualified. The normal-direction difference is conservatively bounded by 180 degrees, not a rendered measurement.",
                        new ModelFidelityBounds("reflected normal direction", "degrees", 0, 180)));
                }
            }
        }
    }

    /// <summary>Mirrors the importer's effective culling precedence and the preexisting material winding reversal.</summary>
    /// <param name="material">The declared material; a missing material must be classified separately.</param>
    /// <returns>Whether one side is drawn, whether material conversion reverses corners, and whether both sides are culled.</returns>
    internal static (bool SingleSided, bool ReverseWinding, bool Hidden) Culling(SceneMaterial material)
    {
        var state = material.RenderState;
        if (state?.Cull is { } cull)
        {
            return cull switch
            {
                SceneCullMode.None => (false, false, false),
                SceneCullMode.FrontAndBack => (true, false, true),
                _ => (true, cull == SceneCullMode.Front != (state.FrontFace == SceneFaceWinding.Clockwise), false)
            };
        }

        if (state?.Stencil is { } stencil)
        {
            return (stencil.DrawMode != SceneStencilDrawMode.Both, stencil.DrawMode == SceneStencilDrawMode.Clockwise,
                false);
        }

        return (!material.DoubleSided, false, false);
    }

    /// <summary>States the full possible visibility mismatch without implying a rendered observation.</summary>
    /// <returns>Zero allowed mismatch and a worst-case difference of every reflected single-sided face.</returns>
    private static ModelFidelityBounds VisibilityBound()
    {
        return new ModelFidelityBounds("reflected single-sided visibility mismatch", "fraction", 0, 1);
    }
}
