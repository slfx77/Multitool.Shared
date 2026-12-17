using System.Numerics;
using Slfx77.Multitool.Core.Presentation;

namespace Slfx77.Multitool.Core.Inspection;

/// <summary>Binary64 scalar adaptation of the attributed Bethesda Möller–Trumbore intersection flow.</summary>
/// <remarks>
///     Uses closed computed barycentric/clip comparisons and no donor-unit epsilon. Computed
///     zero determinant is a miss, not an exact-predicate or watertight rasterizer guarantee.
/// </remarks>
internal static class SceneTriangleIntersection
{
    /// <summary>Tests one ordered posed triangle without normalizing the retained ray direction.</summary>
    /// <param name="ray">Finite validated camera ray with a closed positive distance interval.</param>
    /// <param name="a">First original indexed world position.</param>
    /// <param name="b">Second original indexed world position.</param>
    /// <param name="c">Third original indexed world position.</param>
    /// <param name="faces">Ordered world-winding admission, independent of material visibility.</param>
    /// <param name="distance">Finite admitted ray parameter on success; zero on a miss.</param>
    /// <param name="position">Owned finite barycentric point on success; zero on a miss.</param>
    /// <returns>True for one nondegenerate admitted geometric intersection.</returns>
    /// <exception cref="ArithmeticException">Input positions or result arithmetic are non-finite.</exception>
    internal static bool TryIntersect(CameraRay ray, Vector3 a, Vector3 b, Vector3 c,
        InspectionTriangleFaces faces, out double distance, out Vector3 position)
    {
        distance = 0;
        position = default;
        RequireFinite(a);
        RequireFinite(b);
        RequireFinite(c);
        var e1x = (double)b.X - a.X;
        var e1y = (double)b.Y - a.Y;
        var e1z = (double)b.Z - a.Z;
        var e2x = (double)c.X - a.X;
        var e2y = (double)c.Y - a.Y;
        var e2z = (double)c.Z - a.Z;
        var dx = (double)ray.Direction.X;
        var dy = (double)ray.Direction.Y;
        var dz = (double)ray.Direction.Z;
        var px = dy * e2z - dz * e2y;
        var py = dz * e2x - dx * e2z;
        var pz = dx * e2y - dy * e2x;
        var determinant = e1x * px + e1y * py + e1z * pz;
        if (!double.IsFinite(determinant))
        {
            throw new ArithmeticException("Triangle determinant is not finite.");
        }

        if (determinant == 0 || (faces == InspectionTriangleFaces.Front && determinant < 0) ||
            (faces == InspectionTriangleFaces.Back && determinant > 0))
        {
            return false;
        }

        var sx = (double)ray.Origin.X - a.X;
        var sy = (double)ray.Origin.Y - a.Y;
        var sz = (double)ray.Origin.Z - a.Z;
        var u = sx * px + sy * py + sz * pz;
        var qx = sy * e1z - sz * e1y;
        var qy = sz * e1x - sx * e1z;
        var qz = sx * e1y - sy * e1x;
        var v = dx * qx + dy * qy + dz * qz;
        var t = e2x * qx + e2y * qy + e2z * qz;
        if (!double.IsFinite(u) || !double.IsFinite(v) || !double.IsFinite(t))
        {
            throw new ArithmeticException("Triangle numerators are not finite.");
        }

        if (determinant < 0)
        {
            determinant = -determinant;
            u = -u;
            v = -v;
            t = -t;
        }

        if (u < 0 || v < 0 || u + v > determinant)
        {
            return false;
        }

        var hit = t / determinant;
        if (!double.IsFinite(hit))
        {
            throw new ArithmeticException("Triangle distance is not finite.");
        }

        if (hit < ray.MinimumDistance || hit > ray.MaximumDistance)
        {
            return false;
        }

        u /= determinant;
        v /= determinant;
        var point = new Vector3((float)(a.X + u * e1x + v * e2x),
            (float)(a.Y + u * e1y + v * e2y), (float)(a.Z + u * e1z + v * e2z));
        RequireFinite(point);
        distance = hit;
        position = point;
        return true;
    }

    /// <summary>Rejects non-finite geometry instead of clamping or publishing undefined evidence.</summary>
    /// <param name="value">An input or copied output position.</param>
    /// <exception cref="ArithmeticException">Any coordinate is non-finite.</exception>
    private static void RequireFinite(Vector3 value)
    {
        if (!float.IsFinite(value.X) || !float.IsFinite(value.Y) || !float.IsFinite(value.Z))
        {
            throw new ArithmeticException("Inspection positions must be finite.");
        }
    }
}
