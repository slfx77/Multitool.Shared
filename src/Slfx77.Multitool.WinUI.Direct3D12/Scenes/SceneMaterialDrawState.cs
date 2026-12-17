// SPDX-License-Identifier: 0BSD

using System.Numerics;
using Slfx77.Multitool.Core.Models;

namespace Slfx77.Multitool.WinUI.Direct3D12.Scenes;

/// <summary>Copies the published pose's factors into the existing native material shader domain.</summary>
/// <param name="BaseColor">Linear RGB and alpha, without clamping or changing the material's alpha mode.</param>
/// <param name="Emission">Linear emission after the independently sampled strength is applied.</param>
/// <param name="SpecularColor">The independent dielectric specular RGB factor.</param>
internal readonly record struct SceneMaterialDrawState(Vector4 BaseColor, Vector3 Emission, Vector3 SpecularColor)
{
    /// <summary>Reads one complete pose without allocating or changing immutable source materials.</summary>
    /// <param name="pose">The same published pose supplying geometry, normals and visibility.</param>
    /// <param name="materialIndex">Original material identity, or null for the existing native default surface.</param>
    /// <returns>Finite factors suitable for the existing shader constants.</returns>
    /// <exception cref="InvalidOperationException">The pose has not been published.</exception>
    /// <exception cref="InvalidDataException">A sampled factor or multiplied emission exceeds the shader's finite domain.</exception>
    internal static SceneMaterialDrawState Read(ScenePoseWorkspace pose, int? materialIndex)
    {
        ArgumentNullException.ThrowIfNull(pose);
        if (!pose.HasPose)
        {
            throw new InvalidOperationException("Material drawing requires a published pose.");
        }

        if (materialIndex is not { } index)
        {
            return new SceneMaterialDrawState(Vector4.One, Vector3.Zero, Vector3.One);
        }

        var material = pose.GetMaterial(index);
        var emission = material.EmissiveColor * material.EmissiveStrength;
        if (!Finite(new Vector3(material.BaseColor.X, material.BaseColor.Y, material.BaseColor.Z)) ||
            !float.IsFinite(material.BaseColor.W) || !Finite(material.SpecularColor) || !Finite(emission))
        {
            throw new InvalidDataException("Animated material factors exceed the native finite shader domain.");
        }

        return new SceneMaterialDrawState(material.BaseColor, emission, material.SpecularColor);
    }

    /// <summary>Checks all selected draws before opening a GPU upload or command recording transaction.</summary>
    /// <param name="pose">The complete pose selected for the next frame.</param>
    /// <param name="cancellationToken">Cancellation checked per draw and after traversal.</param>
    /// <remarks>Time is linear in draw instances, with constant auxiliary storage; shared materials may be checked again.</remarks>
    internal static void Validate(ScenePoseWorkspace pose, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(pose);
        foreach (var instance in pose.Instances)
        {
            cancellationToken.ThrowIfCancellationRequested();
            Read(pose, pose.Document.Meshes[instance.MeshIndex].Primitives[instance.PrimitiveIndex].MaterialIndex);
        }

        cancellationToken.ThrowIfCancellationRequested();
    }

    /// <summary>Tests the three shader components without conversion, normalization or allocation.</summary>
    /// <param name="value">The sampled or multiplied linear factor.</param>
    /// <returns>Whether each component can be stored as a finite shader float.</returns>
    private static bool Finite(Vector3 value)
    {
        return float.IsFinite(value.X) && float.IsFinite(value.Y) && float.IsFinite(value.Z);
    }
}
