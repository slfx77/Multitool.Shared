using System.Numerics;
using Slfx77.Multitool.Core.Models;

namespace Slfx77.Multitool.WinUI.Direct3D12.Scenes;

/// <summary>
///     Rejects incomplete material preparation and shading or face-culling features that the native renderer cannot
///     honor.
/// </summary>
/// <remarks>
///     Checks the exact document and selected draw domain retained by a validated pose workspace.
///     Admission does not evaluate a pose, decode images, allocate native resources or change material data.
///     Default lit materials retain Lambert lighting. Explicit metallic-roughness materials use the native BRDF.
/// </remarks>
public static class NativeSceneMaterialAdmission
{
    /// <summary>Checks selected material capabilities before source lowering or pose allocation.</summary>
    /// <param name="document">Owned source whose complete structure is validated without interpreting source materials.</param>
    /// <param name="sceneIndex">The original scene selecting reachable placements and their materials.</param>
    /// <param name="cancellationToken">Cancels structure validation and selected-node traversal.</param>
    /// <exception cref="ArgumentNullException">The document is null.</exception>
    /// <exception cref="ArgumentOutOfRangeException">The selected scene does not exist.</exception>
    /// <exception cref="InvalidDataException">Source structure is invalid.</exception>
    /// <exception cref="NotSupportedException">
    ///     A selected draw needs source preparation, an unsupported shader feature or
    ///     per-face skin-culling analysis.
    /// </exception>
    /// <exception cref="OperationCanceledException">Admission was canceled.</exception>
    /// <remarks>
    ///     This is material admission only. Success does not establish source lowering, pose compatibility,
    ///     image decodability or GPU readiness. Unreferenced materials do not enter the selected capability check.
    ///     After structural validation, traversal takes linear time in reachable nodes, edges and primitives;
    ///     auxiliary space is linear in document nodes and selected draw priorities. No pixels, poses or native resources are
    ///     allocated.
    /// </remarks>
    public static void Validate(ModelDocument document, int sceneIndex, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(document);
        cancellationToken.ThrowIfCancellationRequested();
        if ((uint)sceneIndex >= (uint)document.Scenes.Count)
        {
            throw new ArgumentOutOfRangeException(nameof(sceneIndex));
        }

        SceneValidation.ValidateStructure(document, cancellationToken);
        ValidateSkyTransmission(document, sceneIndex, cancellationToken);
        NativeSceneDrawOrderAdmission.Validate(document, sceneIndex, cancellationToken);
        var visited = new bool[document.Nodes.Count];
        var pending = new Stack<int>(document.Scenes[sceneIndex].RootNodeIndices);
        while (pending.TryPop(out var nodeIndex))
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (visited[nodeIndex])
            {
                continue;
            }

            visited[nodeIndex] = true;
            var node = document.Nodes[nodeIndex];
            if (node.MeshIndex is { } meshIndex)
            {
                foreach (var primitive in document.Meshes[meshIndex].Primitives)
                {
                    cancellationToken.ThrowIfCancellationRequested();
                    ValidateReflectionCulling(document, node.SkinIndex is not null, primitive, nodeIndex);
                    if (primitive.MaterialIndex is { } materialIndex)
                    {
                        ValidateMaterial(document.Materials[materialIndex], materialIndex);
                        ValidateClearcoatNormal(document.Materials[materialIndex], primitive, materialIndex);
                        NativeSceneRenderStateAdmission.ValidateDraw(document.Materials[materialIndex], primitive,
                            materialIndex);
                    }
                }
            }

            foreach (var child in node.Children)
            {
                pending.Push(child);
            }
        }

        cancellationToken.ThrowIfCancellationRequested();
    }

    /// <summary>Requires every material used by the selected scene to fit the implemented native shader.</summary>
    /// <param name="pose">Validated source and selected instances; no published pose is required.</param>
    /// <param name="cancellationToken">Cancellation checked before admission and for each selected draw.</param>
    /// <exception cref="ArgumentNullException">The pose is null.</exception>
    /// <exception cref="NotSupportedException">
    ///     A selected draw requires source preparation, unimplemented shading or per-face
    ///     skin-culling analysis.
    /// </exception>
    /// <exception cref="OperationCanceledException">Admission is canceled.</exception>
    /// <remarks>
    ///     Only selected materials are inspected. Unreferenced materials and materials used solely
    ///     by another scene do not prevent preparation. Time is linear in selected draws; auxiliary space
    ///     also includes selected hierarchy traversal for declared ordering, using space linear in reachable nodes
    ///     and distinct selected priorities. The failure message allocates space proportional to its material label.
    /// </remarks>
    public static void Validate(ScenePoseWorkspace pose, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(pose);
        cancellationToken.ThrowIfCancellationRequested();
        var document = pose.Document;
        ValidateSkyTransmission(document, pose.SceneIndex, cancellationToken);
        NativeSceneDrawOrderAdmission.Validate(document, pose.SceneIndex, cancellationToken);
        foreach (var instance in pose.Instances)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var primitive = document.Meshes[instance.MeshIndex].Primitives[instance.PrimitiveIndex];
            ValidateReflectionCulling(document, instance.SkinIndex is not null, primitive, instance.NodeIndex);
            if (primitive.MaterialIndex is not { } materialIndex)
            {
                continue;
            }

            ValidateMaterial(document.Materials[materialIndex], materialIndex);
            ValidateClearcoatNormal(document.Materials[materialIndex], primitive, materialIndex);
            NativeSceneRenderStateAdmission.ValidateDraw(document.Materials[materialIndex], primitive, materialIndex);
        }

        cancellationToken.ThrowIfCancellationRequested();
    }

    /// <summary>Rejects transmission on camera-centered backgrounds, which have no prior opaque scene to sample.</summary>
    /// <param name="document">Exact validated source document.</param>
    /// <param name="sceneIndex">Selected root domain, including inherited sky presentation.</param>
    /// <param name="cancellationToken">Cancellation observed per visited node.</param>
    private static void ValidateSkyTransmission(ModelDocument document, int sceneIndex,
        CancellationToken cancellationToken)
    {
        if (!document.Nodes.Any(static node => node.Presentation?.IsSky == true) ||
            !document.Materials.Any(static material => material.TransmissionFactor > 0))
        {
            return;
        }

        var pending = new Stack<(int Node, bool Sky)>();
        foreach (var root in document.Scenes[sceneIndex].RootNodeIndices)
        {
            pending.Push((root, false));
        }

        while (pending.TryPop(out var item))
        {
            cancellationToken.ThrowIfCancellationRequested();
            var node = document.Nodes[item.Node];
            var sky = item.Sky || node.Presentation?.IsSky == true;
            if (sky && node.MeshIndex is { } mesh)
            {
                foreach (var primitive in document.Meshes[mesh].Primitives)
                {
                    if (primitive.MaterialIndex is { } material && document.Materials[material].TransmissionFactor > 0)
                    {
                        throw new NotSupportedException(
                            $"Native sky node {item.Node} requires an opaque scene before surface transmission.");
                    }
                }
            }

            foreach (var child in node.Children)
            {
                pending.Push((child, sky));
            }
        }
    }

    /// <summary>Rejects a single-sided authored-front guarantee when skin deformation can reverse individual triangles.</summary>
    /// <param name="document">The exact renderer-wide reflection-culling declaration.</param>
    /// <param name="skinned">Whether this selected draw deforms through joint transforms.</param>
    /// <param name="primitive">The original triangle draw and optional material controlling whether either side is culled.</param>
    /// <param name="nodeIndex">The original node used in the unsupported-capability diagnostic.</param>
    /// <remarks>
    ///     A two-sided material draws both sides, so this culling declaration does not require per-face
    ///     orientation compensation. Material and normal capabilities still pass through their ordinary admission.
    /// </remarks>
    private static void ValidateReflectionCulling(ModelDocument document, bool skinned, ScenePrimitive primitive,
        int nodeIndex)
    {
        var doubleSided = primitive.MaterialIndex is { } materialIndex && document.Materials[materialIndex].DoubleSided;
        if (primitive.Indices.Count != 0 && skinned && !doubleSided &&
            document.ReflectedFaces?.Rule == SceneReflectedFaceRule.AuthoredFront)
        {
            throw new NotSupportedException(
                $"Native scene node {nodeIndex} declares authored-front reflection culling for skinned geometry. " +
                "Per-triangle orientation through joint deformation is not implemented.");
        }
    }

    /// <summary>Rejects incomplete interpretation before checking the ordinary material summary's shader needs.</summary>
    /// <param name="material">The immutable material from either validated source or pose domain.</param>
    /// <param name="materialIndex">Its original document index for actionable diagnostics.</param>
    /// <exception cref="NotSupportedException">Preparation or shader support is incomplete.</exception>
    private static void ValidateMaterial(SceneMaterial material, int materialIndex)
    {
        if (material.Source?.RequiredPreparation is { } preparation)
        {
            throw new NotSupportedException(
                $"Native scene material {materialIndex} ('{material.Name}') requires source preparation " +
                $"[{preparation.Code}]: {preparation.Reason}");
        }

        SceneAnimatedMaterialSource.Validate(material, materialIndex);
        if (UnsupportedFeature(material) is { } feature)
        {
            throw new NotSupportedException(
                $"Native scene material {materialIndex} ('{material.Name}') requires {feature}. " +
                "Native materials support unlit, Lambert and explicit metallic-roughness lighting with normal maps.");
        }
    }

    /// <summary>Identifies the first unsupported active material feature without simplifying the source.</summary>
    /// <param name="material">An immutable material from the workspace's validated document.</param>
    /// <returns>A diagnostic feature description, or null for the implemented native profile.</returns>
    private static string? UnsupportedFeature(SceneMaterial material)
    {
        if (material.LightingModel is not (SceneLightingModel.Lambert or SceneLightingModel.MetallicRoughness))
        {
            return "source lighting-model lowering";
        }

        if (material.Unlit && (material.HasLightingMaps || material.EmissiveFactor != Vector3.Zero ||
                               material.EmissiveStrength != 1f || material.SpecularColorFactor != Vector3.One ||
                               material.IndexOfRefraction != 1.5f || material.TransmissionFactor != 0 ||
                               material.HasClearcoat))
        {
            return "lighting inputs that the unlit shader cannot consume";
        }

        if (material.LightingModel == SceneLightingModel.Lambert)
        {
            if (material.HasClearcoat)
            {
                return "clearcoat in the Lambert profile";
            }

            if (material.TransmissionFactor != 0 || material.TransmissionTexture is not null)
            {
                return "surface transmission in the Lambert profile";
            }

            if (material.MetallicRoughnessTexture is not null)
            {
                return "metallic-roughness texture mapping in the Lambert profile";
            }

            if (material.SpecularTexture is not null)
            {
                return "specular texture mapping in the Lambert profile";
            }

            if (material.SpecularColorTexture is not null)
            {
                return "specular color texture mapping in the Lambert profile";
            }

            if (!material.Unlit)
            {
                if (material.IndexOfRefraction != 1.5f)
                {
                    return "index of refraction lighting (IndexOfRefraction) in the Lambert profile";
                }

                if (material.MetallicFactor != 0f)
                {
                    return "metallic lighting (MetallicFactor) in the Lambert profile";
                }

                if (material.RoughnessFactor != 1f)
                {
                    return "roughness-dependent lighting (RoughnessFactor) in the Lambert profile";
                }

                if (material.SpecularFactor != 1f)
                {
                    return "specular lighting (SpecularFactor) in the Lambert profile";
                }

                if (material.SpecularColorFactor != Vector3.One)
                {
                    return "specular color lighting (SpecularColorFactor) in the Lambert profile";
                }
            }
        }

        return null;
    }

    /// <summary>Requires a coat normal's declared tangent space instead of inheriting the perturbed base normal.</summary>
    /// <param name="material">The exact selected material, including inactive authored maps.</param>
    /// <param name="primitive">The source tangent domain or base map permitting a derivative basis.</param>
    /// <param name="materialIndex">Original material identity for the capability failure.</param>
    /// <exception cref="NotSupportedException">No authored or base-map-qualified tangent space exists.</exception>
    private static void ValidateClearcoatNormal(SceneMaterial material, ScenePrimitive primitive, int materialIndex)
    {
        if (material.ClearcoatNormalTexture is not null && material.NormalTexture is null &&
            (primitive.Tangents is null || primitive.NormalMode != SceneNormalMode.Vertex))
        {
            throw new NotSupportedException(
                $"Native scene material {materialIndex} ('{material.Name}') requires authored normals and tangents " +
                "or a base normal map to define the clearcoat normal's tangent space.");
        }
    }
}
