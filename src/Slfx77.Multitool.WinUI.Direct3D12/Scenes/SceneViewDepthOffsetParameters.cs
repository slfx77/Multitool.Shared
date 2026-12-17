// SPDX-License-Identifier: 0BSD

using System.Numerics;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Presentation;

namespace Slfx77.Multitool.WinUI.Direct3D12.Scenes;

/// <summary>Admits explicit view-depth terms into the native forward-depth shader without modifying geometry.</summary>
internal static class SceneViewDepthOffsetParameters
{
    /// <summary>Prepares camera-coherent Float32 coefficients before command recording.</summary>
    /// <param name="offset">The immutable typed rule, or null for an ordinary surface.</param>
    /// <param name="camera">The acknowledged perspective or orthographic frame used by actual rasterization.</param>
    /// <returns>Perspective scale, additive distance, projection A/B; orthographic uses the second lane as depth offset.</returns>
    /// <exception cref="NotSupportedException">A required camera is absent or a coefficient is not representable.</exception>
    /// <remarks>
    ///     Perspective test depth is clamp(A + B / (scale*d + offset), 0, 1); nonpositive adjusted distance
    ///     maps to zero. Orthographic test depth is clamp(originalDepth + offset, 0, 1). Source clipping and
    ///     original hit unprojection are independent. Work and auxiliary storage are constant.
    /// </remarks>
    internal static Vector4 Create(SceneViewDepthOffset? offset, CameraFrame? camera)
    {
        if (offset is null)
        {
            return default;
        }

        if (camera is null)
        {
            throw new NotSupportedException("Explicit view-depth offsets require an acknowledged camera frame.");
        }

        var scale = (float)offset.PerspectiveScale;
        var addition = (float)offset.PerspectiveOffset;
        var orthographic = (float)offset.OrthographicOffset;
        if (!ShaderRepresentable(offset.PerspectiveScale, scale) || scale <= 0 ||
            !ShaderRepresentable(offset.PerspectiveOffset, addition) ||
            !ShaderRepresentable(offset.OrthographicOffset, orthographic))
        {
            throw new NotSupportedException(
                "View-depth coefficients cannot be represented by the native Float32 shader.");
        }

        return camera.Lens.IsPerspective
            ? new Vector4(scale, addition, -camera.Projection.M33, camera.Projection.M43)
            : new Vector4(1, orthographic, 0, 0);
    }

    /// <summary>Rejects nonfinite, denormal and erased nonzero terms before Direct3D Float32 arithmetic can flush them.</summary>
    /// <param name="source">The exact declared double coefficient.</param>
    /// <param name="shader">Its one-round Float32 value.</param>
    /// <returns>True for finite normal values or an exactly declared zero.</returns>
    private static bool ShaderRepresentable(double source, float shader)
    {
        return float.IsFinite(shader) && !float.IsSubnormal(shader) &&
               (source.CompareTo(0d) == 0 || shader.CompareTo(0f) != 0);
    }
}
