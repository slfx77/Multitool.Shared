using Slfx77.Multitool.Core.Models;

namespace Slfx77.Multitool.WinUI.Direct3D12.Scenes;

/// <summary>Rejects selected material features that the native material shader cannot render.</summary>
/// <remarks>Checks the exact document and selected draw domain retained by a validated pose workspace.
/// Admission does not evaluate a pose, decode images, allocate native resources or change material data.
/// Default lit materials retain the existing Lambert profile; this is not a physically based renderer.</remarks>
internal static class NativeSceneMaterialAdmission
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
    internal static void Validate(ScenePoseWorkspace pose, CancellationToken cancellationToken = default)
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
            if (UnsupportedFeature(material, primitive, instance.SkinIndex is not null) is { } feature)
                throw new NotSupportedException(
                    $"Native scene material {materialIndex} ('{material.Name}') requires {feature}. " +
                    "The current native renderer supports base color, rigid authored normal maps, occlusion and Lambert or unlit lighting.");
        }
        cancellationToken.ThrowIfCancellationRequested();
    }

    /// <summary>Identifies the first unsupported active material feature without simplifying the source.</summary>
    /// <param name="material">An immutable material from the workspace's validated document.</param>
    /// <param name="primitive">The selected source geometry, including authored tangent and morph data.</param>
    /// <param name="skinned">Whether this placement deforms through joints.</param>
    /// <returns>A diagnostic feature description, or null for the implemented native profile.</returns>
    private static string? UnsupportedFeature(SceneMaterial material, ScenePrimitive primitive, bool skinned)
    {
        if (material.NormalTexture is not null)
        {
            if (primitive.Tangents is null) return "normal texture mapping without an authored tangent basis";
            if (skinned) return "skinned normal texture mapping";
            if (primitive.MorphTargets.Count != 0) return "morphed normal texture mapping";
        }
        if (material.MetallicRoughnessTexture is not null) return "metallic-roughness texture mapping";
        if (material.SpecularTexture is not null) return "specular texture mapping";
        if (!material.Unlit)
        {
            if (material.MetallicFactor != 0f) return "metallic lighting (MetallicFactor)";
            if (material.RoughnessFactor != 1f) return "roughness-dependent lighting (RoughnessFactor)";
            if (material.SpecularFactor != 1f) return "specular lighting (SpecularFactor)";
        }
        return null;
    }
}
