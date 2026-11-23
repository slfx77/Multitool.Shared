using System.Numerics;

namespace Slfx77.Multitool.WinUI.Direct3D12.Scenes;

/// <summary>Conservative six-plane clipping for the renderer's row-vector Direct3D clip coordinates.</summary>
/// <remarks>
///     Like Bethesda's frustum, this tests inward half-spaces against an AABB's positive vertex.
///     It uses the actual world-to-clip matrix without normalized-plane loss or game-specific margins.
///     It can retain boxes outside near a corner; it never claims exact frustum intersection.
/// </remarks>
internal readonly struct SceneClipVolume
{
    private readonly SceneClipPlane _left, _right, _bottom, _top, _near, _far;

    /// <summary>Extracts -w ≤ x,y ≤ w and 0 ≤ z ≤ w from one native frame's matrix.</summary>
    /// <param name="viewProjection">The exact row-vector world-to-clip matrix used by the shader.</param>
    internal SceneClipVolume(Matrix4x4 viewProjection)
    {
        var x = new Vector4(viewProjection.M11, viewProjection.M21, viewProjection.M31, viewProjection.M41);
        var y = new Vector4(viewProjection.M12, viewProjection.M22, viewProjection.M32, viewProjection.M42);
        var z = new Vector4(viewProjection.M13, viewProjection.M23, viewProjection.M33, viewProjection.M43);
        var w = new Vector4(viewProjection.M14, viewProjection.M24, viewProjection.M34, viewProjection.M44);
        _left = new SceneClipPlane(w, x);
        _right = new SceneClipPlane(w, -x);
        _bottom = new SceneClipPlane(w, y);
        _top = new SceneClipPlane(w, -y);
        _near = new SceneClipPlane(Vector4.Zero, z);
        _far = new SceneClipPlane(w, -z);
    }

    /// <summary>Retains boundary-touching, intersecting, empty, invalid or uncertain bounds.</summary>
    /// <param name="minimum">Inclusive lower coordinates in the shader's world space.</param>
    /// <param name="maximum">Inclusive upper coordinates in the same space.</param>
    /// <returns>False only when a finite ordered box is wholly outside a clip half-space.</returns>
    internal bool MayIntersect(Vector3 minimum, Vector3 maximum)
    {
        if (!Finite(minimum) || !Finite(maximum) || minimum.X > maximum.X ||
            minimum.Y > maximum.Y || minimum.Z > maximum.Z)
        {
            return true;
        }

        return _left.MayIntersect(minimum, maximum) && _right.MayIntersect(minimum, maximum) &&
               _bottom.MayIntersect(minimum, maximum) && _top.MayIntersect(minimum, maximum) &&
               _near.MayIntersect(minimum, maximum) && _far.MayIntersect(minimum, maximum);
    }

    /// <summary>Checks whether all components can represent a finite shader position.</summary>
    /// <param name="value">Endpoint to inspect.</param>
    /// <returns>True for three finite coordinates.</returns>
    private static bool Finite(Vector3 value)
    {
        return float.IsFinite(value.X) && float.IsFinite(value.Y) && float.IsFinite(value.Z);
    }
}
