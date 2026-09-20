using Slfx77.Multitool.Core.Models;

namespace Slfx77.Multitool.WinUI.Direct3D12.Scenes;

/// <summary>Rejects selected material features that the native material shader cannot render.</summary>
/// <remarks>Checks the exact document and selected draw domain retained by a validated pose workspace.
/// Admission does not evaluate a pose, decode images, allocate native resources or change material data.
/// Default lit materials retain Lambert lighting. Explicit metallic-roughness materials use the native BRDF.</remarks>
public static class NativeSceneMaterialAdmission
{
    /// <summary>Requires every material used by the selected scene to fit the implemented native shader.</summary>
    /// <param name="pose">Validated source and selected instances; no published pose is required.</param>
    /// <param name="cancellationToken">Cancellation checked before admission and for each selected draw.</param>
    /// <exception cref="ArgumentNullException">The pose is null.</exception>
    /// <exception cref="NotSupportedException">A selected material requires an unimplemented lighting map or factor.</exception>
    /// <exception cref="OperationCanceledException">Admission is canceled.</exception>
    /// <remarks>Only selected materials are inspected. Unreferenced materials and materials used solely
    /// by another scene do not prevent preparation. Time is linear in selected draws; auxiliary space
    /// is constant on success. The failure message allocates space proportional to its material label.</remarks>
    public static void Validate(ScenePoseWorkspace pose, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(pose);
        cancellationToken.ThrowIfCancellationRequested();
        var document = pose.Document;
        foreach (var instance in pose.Instances)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var primitive = document.Meshes[instance.MeshIndex].Primitives[instance.PrimitiveIndex];
            if (primitive.MaterialIndex is not { } materialIndex) continue;
            var material = document.Materials[materialIndex];
            if (UnsupportedFeature(material, primitive) is { } feature)
                throw new NotSupportedException(
                    $"Native scene material {materialIndex} ('{material.Name}') requires {feature}. " +
                    "Native materials support unlit, Lambert and explicit metallic-roughness lighting with authored normal maps.");
        }
        cancellationToken.ThrowIfCancellationRequested();
    }

    /// <summary>Identifies the first unsupported active material feature without simplifying the source.</summary>
    /// <param name="material">An immutable material from the workspace's validated document.</param>
    /// <param name="primitive">The selected source geometry, including authored tangent and morph data.</param>
    /// <returns>A diagnostic feature description, or null for the implemented native profile.</returns>
    private static string? UnsupportedFeature(SceneMaterial material, ScenePrimitive primitive)
    {
        if (material.EmissiveStrength != 1f)
            return "nondefault emissive strength (EmissiveStrength)";
        if (material.NormalTexture is not null)
        {
            if (primitive.Tangents is null) return "normal texture mapping without an authored tangent basis";
        }
        if (material.LightingModel == SceneLightingModel.Lambert)
        {
            if (material.MetallicRoughnessTexture is not null) return "metallic-roughness texture mapping in the Lambert profile";
            if (material.SpecularTexture is not null) return "specular texture mapping in the Lambert profile";
            if (material.SpecularColorTexture is not null) return "specular color texture mapping in the Lambert profile";
            if (!material.Unlit)
            {
                if (material.MetallicFactor != 0f) return "metallic lighting (MetallicFactor) in the Lambert profile";
                if (material.RoughnessFactor != 1f) return "roughness-dependent lighting (RoughnessFactor) in the Lambert profile";
                if (material.SpecularFactor != 1f) return "specular lighting (SpecularFactor) in the Lambert profile";
                if (material.SpecularColorFactor != System.Numerics.Vector3.One)
                    return "specular color lighting (SpecularColorFactor) in the Lambert profile";
            }
        }
        return null;
    }
}
