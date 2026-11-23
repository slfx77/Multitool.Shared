// SPDX-License-Identifier: 0BSD

using System.Globalization;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Models.Export;

namespace Slfx77.Multitool.Media.Models;

/// <summary>Lowers declared reflection culling per placement without mutating shared source geometry.</summary>
internal static class ModelGltfReflectedFaces
{
    /// <summary>Reserves original-index feature identities before final material and transform preparation.</summary>
    /// <param name="source">The source declaration and original node domain.</param>
    /// <param name="draw">The admitted primitive selection, including hidden and omitted placements.</param>
    /// <param name="token">Cancels per placement and primitive.</param>
    /// <returns>Pending rows resolved against the actual emitted coordinate and affine parents.</returns>
    internal static IEnumerable<ModelFidelityRow> Plan(ModelDocument source, ModelGltfDrawPlan draw,
        CancellationToken token)
    {
        if (source.ReflectedFaces is null)
        {
            yield break;
        }

        for (var node = 0; node < source.Nodes.Count; node++)
        {
            token.ThrowIfCancellationRequested();
            if (draw.NodeMeshIndices[node] is null || source.Nodes[node].MeshIndex is not { } mesh)
            {
                continue;
            }

            foreach (var primitive in draw.KeptPrimitiveIndices[mesh])
            {
                token.ThrowIfCancellationRequested();
                yield return Row(node, primitive, "visibility", null, "reflected-face-pending",
                    "Final emitted materials, coordinate/affine parents and all retained scale curves determine instance culling.");
                yield return Row(node, primitive, "normals", null, "reflected-face-normals-pending",
                    "Reflection visibility and the effect of index reversal on shading are accounted separately.");
            }
        }
    }

    /// <summary>Rebinds negative fixed-sign placements to reusable reversed-index variants and resolves every reserved row.</summary>
    /// <param name="source">The original declaration and feature identities.</param>
    /// <param name="derived">The ordinary document after material, animation, affine and coordinate lowering.</param>
    /// <param name="draw">The exact original-to-derived mesh and primitive mapping.</param>
    /// <param name="fidelity">The planned report receiving resolved rows.</param>
    /// <param name="token">Cancels hierarchy checks and index copying before publication.</param>
    /// <returns>A derived document sharing all unchanged buffers, or the input when no indices change.</returns>
    internal static ModelDocument Apply(ModelDocument source, ModelDocument derived, ModelGltfDrawPlan draw,
        ModelGltfFidelityResolution fidelity, CancellationToken token)
    {
        if (source.ReflectedFaces is not { } declaration)
        {
            return derived;
        }

        var parity = ModelGltfReflectionParity.Evaluate(derived, token);
        var presentation = FacingDescendants(source, token);
        var variants = new Dictionary<int, int>();
        var meshes = new List<SceneMesh>(derived.Meshes);
        var nodes = derived.Nodes.ToArray();
        for (var nodeIndex = 0; nodeIndex < source.Nodes.Count; nodeIndex++)
        {
            token.ThrowIfCancellationRequested();
            if (draw.NodeMeshIndices[nodeIndex] is not { } outputMesh ||
                source.Nodes[nodeIndex].MeshIndex is not { } sourceMesh)
            {
                continue;
            }

            var mesh = derived.Meshes[outputMesh];
            var reverse = declaration.Rule == SceneReflectedFaceRule.DrawnWinding && parity[nodeIndex] < 0 &&
                          !presentation[nodeIndex];
            var anyReversed = false;
            for (var ordinal = 0; ordinal < mesh.Primitives.Count; ordinal++)
            {
                token.ThrowIfCancellationRequested();
                var original = draw.KeptPrimitiveIndices[sourceMesh][ordinal];
                var primitive = mesh.Primitives[ordinal];
                var material = primitive.MaterialIndex is { } index ? derived.Materials[index] : null;
                var applies = primitive.Indices.Count != 0 && material is { DoubleSided: false };
                var visibility = Visibility(nodeIndex, original, primitive, material, declaration.Rule,
                    source.Nodes[nodeIndex].SkinIndex is not null, parity[nodeIndex], presentation[nodeIndex]);
                fidelity.Replace(visibility);
                fidelity.Replace(Normals(nodeIndex, original, primitive, material,
                    reverse && applies, visibility.Outcome == ModelFidelityOutcome.Degraded));
                if (reverse && applies)
                {
                    fidelity.Replace(new ModelFidelityRow(
                        new SceneElementRef(SceneElementKind.Primitive, sourceMesh, original), "geometry/triangles",
                        ModelFidelityOutcome.Converted, "geometry.reflection-instance-winding",
                        "At least one retained placement exchanges each prepared triangle's second and third indices in a shared mesh variant. This composes with any material-front reversal; other placements retain their independently admitted winding. Vertex identities and triangle membership remain unchanged. Exact placement handling is reported by the node reflection rows."));
                }

                anyReversed |= reverse && applies;
            }

            if (!anyReversed)
            {
                continue;
            }

            if (!variants.TryGetValue(outputMesh, out var variant))
            {
                variant = meshes.Count;
                variants.Add(outputMesh, variant);
                meshes.Add(Reverse(mesh, derived.Materials, token));
            }

            nodes[nodeIndex] = Rebind(nodes[nodeIndex], variant);
        }

        if (variants.Count == 0)
        {
            return derived;
        }

        return new ModelDocument(derived.SourceFormat, derived.Name, derived.Scenes, nodes, meshes,
            derived.Materials, derived.Images, derived.Samplers, derived.Animations, derived.DefaultSceneIndex,
            derived.SourceIdentity, derived.ExtrasJson, derived.Skins, derived.Diagnostics, derived.Units,
            derived.SourceBasis, derived.NativeStates, derived.LayerSets, derived.Palettes,
            derived.Cameras) { SourceProvenance = derived.SourceProvenance };
    }

    /// <summary>Classifies one drawn instance against its effective output culling and proven mesh-node sign.</summary>
    /// <param name="node">The original placement index.</param>
    /// <param name="primitive">The original primitive ordinal.</param>
    /// <param name="geometry">The prepared primitive.</param>
    /// <param name="material">The effective material, or unknown source behavior.</param>
    /// <param name="rule">The explicit source reflection policy.</param>
    /// <param name="skinned">Whether this placement binds a skin.</param>
    /// <param name="parity">The fixed output sign, or zero when unproved.</param>
    /// <param name="facing">Whether source facing affects this placement.</param>
    /// <returns>Converted, inapplicable, or explicitly bounded unsupported visibility evidence.</returns>
    private static ModelFidelityRow Visibility(int node, int primitive, ScenePrimitive geometry,
        SceneMaterial? material,
        SceneReflectedFaceRule rule, bool skinned, int parity, bool facing)
    {
        if (geometry.Indices.Count == 0 || material is { DoubleSided: true })
        {
            return Row(node, primitive, "visibility", ModelFidelityOutcome.Metadata, "reflected-face-inapplicable",
                "This retained primitive has no triangles or draws both sides; the declaration adds no face-rejection behavior.");
        }

        var limitation = material is null
            ? "The source has no material establishing its face-rejection behavior."
            : rule == SceneReflectedFaceRule.AuthoredFront && skinned
                ? "AuthoredFront under skin deformation needs per-triangle orientation analysis; mesh-node or joint determinant signs do not establish it."
                : rule == SceneReflectedFaceRule.DrawnWinding && parity == 0
                    ? "The emitted mesh-node transform is singular or its sign is not proven constant across rest and every retained clip. Scale crossings, clip sign changes and unproved cubic hulls require dynamic face handling."
                    : rule == SceneReflectedFaceRule.DrawnWinding && facing
                        ? "Camera-dependent source facing is retained only as a static pose by this writer. Its reflection-culling behavior has not been lowered."
                        : null;
        if (limitation is not null)
        {
            return Row(node, primitive, "visibility", ModelFidelityOutcome.Degraded, "reflected-face-unlowered",
                limitation +
                " Ordinary GLB culling remains. The bound is a worst-case visibility fraction, not a rendered measurement.",
                new ModelFidelityBounds("reflected single-sided visibility mismatch", "fraction", 0, 1));
        }

        return rule == SceneReflectedFaceRule.AuthoredFront
            ? Row(node, primitive, "visibility", ModelFidelityOutcome.Converted, "reflected-face-authored-front",
                "Rigid AuthoredFront uses glTF's native mesh-node handedness compensation. Existing material winding conversion is retained; animation and presentation losses are reported separately.")
            : Row(node, primitive, "visibility", ModelFidelityOutcome.Converted, "reflected-face-drawn-winding",
                parity < 0
                    ? "This placement uses a shared index-reversed mesh variant to cancel glTF's negative mesh-node compensation. Final coordinate/affine parents and every emitted clip are included. Vertex, morph and complete skin channels are retained; no joint sign is used to infer deformed triangle orientation. Other geometry, animation, presentation and shading losses remain separate."
                    : "The final mesh-node sign stays positive at rest and throughout every emitted clip, so glTF's winding convention already implements DrawnWinding. No reflection-specific index change is required. This is face-rule handling, not a geometry, animation or shading fidelity certificate.");
    }

    /// <summary>Separates stored normal preservation from unqualified reflected lighting or inferred flat normals.</summary>
    /// <param name="node">The original placement index.</param>
    /// <param name="primitive">The original primitive ordinal.</param>
    /// <param name="geometry">The prepared normal policy.</param>
    /// <param name="material">The effective lighting and culling policy.</param>
    /// <param name="reversed">Whether this placement actually reverses indices.</param>
    /// <param name="unresolved">Whether its visibility remains unlowered.</param>
    /// <returns>Normal retention or a conservative unqualified direction bound, separate from visibility.</returns>
    private static ModelFidelityRow Normals(int node, int primitive, ScenePrimitive geometry, SceneMaterial? material,
        bool reversed, bool unresolved)
    {
        if (material is { Unlit: true } || geometry.Indices.Count == 0 || material is { DoubleSided: true })
        {
            return Row(node, primitive, "normals", ModelFidelityOutcome.Metadata, "reflected-face-normals-inapplicable",
                "The primitive is unlit, empty or needs no reflection-specific culling conversion; no reflection shading change is introduced.");
        }

        if (reversed || unresolved)
        {
            return Row(node, primitive, "normals", ModelFidelityOutcome.Degraded, "reflected-face-normal-unqualified",
                geometry.NormalMode == SceneNormalMode.Flat
                    ? "GLB derives flat normals from the final face indices; reflected face reversal can reverse that direction. General reflected lighting is not qualified. The 180-degree bound is conservative, not a rendered measurement."
                    : "Authored normals, tangents and morph channels retain their exact prepared values. General reflected lighting and normal-map behavior are not qualified. The 180-degree direction bound is conservative, not a rendered measurement.",
                new ModelFidelityBounds("reflected shading-normal direction", "degrees", 0, 180));
        }

        return Row(node, primitive, "normals", ModelFidelityOutcome.Exact, "reflected-face-normals-unchanged",
            "No reflection-specific index or shading-channel change is required. Other material and normal preparation remains accounted by its own rows.");
    }

    /// <summary>Marks facing descendants once so static GLB placement is not mistaken for source camera-dependent culling.</summary>
    /// <param name="source">The structurally validated original hierarchy and facing declarations.</param>
    /// <param name="token">Cancels node and edge traversal.</param>
    /// <returns>Whether each original node inherits source facing.</returns>
    private static bool[] FacingDescendants(ModelDocument source, CancellationToken token)
    {
        var result = new bool[source.Nodes.Count];
        var pending = new Stack<int>();
        for (var index = 0; index < source.Nodes.Count; index++)
        {
            token.ThrowIfCancellationRequested();
            var node = source.Nodes[index];
            if (node.Billboard is not null || node.Presentation is { Billboard: not SceneBillboardMode.None })
            {
                pending.Push(index);
            }
        }

        while (pending.TryPop(out var index))
        {
            token.ThrowIfCancellationRequested();
            if (result[index])
            {
                continue;
            }

            result[index] = true;
            foreach (var child in source.Nodes[index].Children)
            {
                token.ThrowIfCancellationRequested();
                pending.Push(child);
            }
        }

        return result;
    }

    /// <summary>Creates one additional index buffer per affected mesh, sharing all vertex and deformation payloads.</summary>
    /// <param name="mesh">The prepared reusable mesh.</param>
    /// <param name="materials">The effective output material domain.</param>
    /// <param name="token">Cancels primitive and triangle traversal.</param>
    /// <returns>A variant reversing only known single-sided primitives.</returns>
    private static SceneMesh Reverse(SceneMesh mesh, IReadOnlyList<SceneMaterial> materials, CancellationToken token)
    {
        var primitives = new ScenePrimitive[mesh.Primitives.Count];
        for (var index = 0; index < primitives.Length; index++)
        {
            token.ThrowIfCancellationRequested();
            var primitive = mesh.Primitives[index];
            primitives[index] = primitive.MaterialIndex is { } material && !materials[material].DoubleSided
                ? primitive.WithTriangleIndices(ModelGltfWinding.Indices(primitive.Indices, true, token))
                : primitive;
        }

        return new SceneMesh(mesh.Name, primitives, mesh.ExtrasJson, mesh.MorphWeights);
    }

    /// <summary>
    ///     Retains node identity, hierarchy, animation targets, skin and instance morph defaults while selecting a mesh
    ///     variant.
    /// </summary>
    /// <param name="node">The prepared node whose transform and children remain unchanged.</param>
    /// <param name="mesh">The replacement output mesh index.</param>
    /// <returns>The equivalent placement with its new mesh binding.</returns>
    private static SceneNode Rebind(SceneNode node, int mesh)
    {
        return node.Granny2Transform is { } granny2
            ? new SceneNode(node.Name, granny2, node.Children, mesh, node.ExtrasJson, node.SkinIndex,
                node.Presentation, node.MorphWeights, node.CameraIndex)
            {
                Visible = node.Visible, Billboard = node.Billboard, Role = node.Role,
                RestPoseProvenance = node.RestPoseProvenance, WorldComposition = node.WorldComposition,
                RigidSkinBinding = node.RigidSkinBinding
            }
            : node.LocalTrs is { } trs
                ? new SceneNode(node.Name, trs, node.Children, mesh, node.ExtrasJson, node.SkinIndex, node.Presentation,
                    node.MorphWeights, node.CameraIndex)
                {
                    Visible = node.Visible, Billboard = node.Billboard, Role = node.Role,
                    RestPoseProvenance = node.RestPoseProvenance, WorldComposition = node.WorldComposition,
                    RigidSkinBinding = node.RigidSkinBinding
                }
                : new SceneNode(node.Name, node.LocalTransform, node.Children, mesh, node.ExtrasJson, node.SkinIndex,
                    node.Presentation, node.MorphWeights, node.CameraIndex)
                {
                    Visible = node.Visible, Billboard = node.Billboard, Role = node.Role,
                    RestPoseProvenance = node.RestPoseProvenance, WorldComposition = node.WorldComposition,
                    RigidSkinBinding = node.RigidSkinBinding
                };
    }

    /// <summary>
    ///     Creates a unique original-node and original-primitive feature key, independent of labels and output mesh
    ///     variants.
    /// </summary>
    /// <param name="node">The original node index.</param>
    /// <param name="primitive">The original primitive ordinal.</param>
    /// <param name="suffix">The visibility or normals feature.</param>
    /// <param name="outcome">Resolved classification, or null while pending.</param>
    /// <param name="reason">The invariant handling code.</param>
    /// <param name="description">Concrete behavior and limits.</param>
    /// <param name="bounds">Optional conservative numerical evidence.</param>
    /// <returns>The original-indexed fidelity row.</returns>
    private static ModelFidelityRow Row(int node, int primitive, string suffix, ModelFidelityOutcome? outcome,
        string reason, string description, ModelFidelityBounds? bounds = null)
    {
        return new ModelFidelityRow(new SceneElementRef(SceneElementKind.Node, node),
            "reflectedFaces/primitive/" + primitive.ToString(CultureInfo.InvariantCulture) + "/" + suffix,
            outcome, reason, description, bounds);
    }
}
