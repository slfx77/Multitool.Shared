// SPDX-License-Identifier: 0BSD

using System.Numerics;
using Slfx77.Multitool.Core.Models;

namespace Slfx77.Multitool.WinUI.Direct3D12.Scenes;

/// <summary>Samples an application's animated vertex colors and texture addresses once per staged pose.</summary>
/// <param name="presentationTimeSeconds">Absolute time from the published pose, including independent timelines.</param>
/// <returns>The immutable sample for this upload, or null to use all authored values.</returns>
/// <remarks>
///     The application owns its format-specific animation data. Snapshot any settings here so that all
///     placements in a frame use the same choices. Sampling runs on the renderer's thread and must also
///     tolerate concurrent offscreen captures. Keep the original document and its vertex order unchanged.
/// </remarks>
public delegate NativeSceneSurfaceFrame? NativeSceneSurfaceAnimation(double presentationTimeSeconds);

/// <summary>Supplies a complete source-ordered surface for an affected primitive.</summary>
/// <param name="meshIndex">Original mesh ordinal.</param>
/// <param name="primitiveIndex">Primitive ordinal within that mesh.</param>
/// <returns>One value per vertex, or empty to keep the authored values. Repeated placements share the same sample.</returns>
public delegate ReadOnlyMemory<NativeSceneSurfaceVertex> NativeSceneSurfaceFrame(int meshIndex, int primitiveIndex);

/// <summary>A sampled vertex tint and primary texture coordinate before the material's layer transforms.</summary>
/// <param name="Color">Finite RGB in the source vertex's color space. The original alpha is preserved.</param>
/// <param name="TexCoord">Finite primary coordinates. Additional texture sets remain independent.</param>
public readonly record struct NativeSceneSurfaceVertex(Vector3 Color, Vector2 TexCoord)
{
    /// <summary>Applies only surface attributes. Positions, normals and coverage remain source-owned.</summary>
    internal SceneVertex Apply(SceneVertex source)
    {
        if (!float.IsFinite(Color.X) || !float.IsFinite(Color.Y) || !float.IsFinite(Color.Z) ||
            !float.IsFinite(TexCoord.X) || !float.IsFinite(TexCoord.Y))
        {
            throw new ArgumentException("Sampled vertex colors and texture coordinates must be finite.");
        }

        return source with { Color = new Vector4(Color, source.Color.W), TexCoord = TexCoord };
    }
}
