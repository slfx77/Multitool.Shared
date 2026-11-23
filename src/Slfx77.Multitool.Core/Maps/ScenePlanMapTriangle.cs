using System.Numerics;

namespace Slfx77.Multitool.Core.Maps;

/// <summary>Owns one bounded projected triangle and copied scalar world evidence for map inspection.</summary>
internal sealed class ScenePlanMapTriangle
{
    private readonly Vector3 _a;
    private readonly double _area;
    private readonly Vector3 _b;
    private readonly double _bx;
    private readonly double _by;
    private readonly Vector3 _c;
    private readonly double _cx;
    private readonly double _cy;
    private readonly double _depthA;
    private readonly double _depthB;
    private readonly double _depthC;
    private readonly MapPoint _origin;
    private readonly double _scale;

    /// <summary>Copies one evaluated triangle, projects its footprint, and marks numerically collapsed areas as bounds.</summary>
    internal ScenePlanMapTriangle(int occurrence, int primitive, int triangle, Vector3 a, Vector3 b, Vector3 c,
        MapCoordinateSpace coordinates, (double X, double Y, double Z) normal)
    {
        if (!coordinates.TryFromWorld(a, out var pa) || !coordinates.TryFromWorld(b, out var pb) ||
            !coordinates.TryFromWorld(c, out var pc))
        {
            throw new ArithmeticException("Scene geometry cannot be represented in the map coordinate frame.");
        }

        OccurrenceIndex = occurrence;
        PrimitiveIndex = primitive;
        TriangleIndex = triangle;
        _a = a;
        _b = b;
        _c = c;
        _origin = pa;
        _depthA = Depth(a, normal);
        _depthB = Depth(b, normal);
        _depthC = Depth(c, normal);
        _scale = Math.Max(Math.Max(Math.Abs(pb.X - pa.X), Math.Abs(pb.Y - pa.Y)),
            Math.Max(Math.Abs(pc.X - pa.X), Math.Abs(pc.Y - pa.Y)));
        if (_scale > 0)
        {
            _bx = (pb.X - pa.X) / _scale;
            _by = (pb.Y - pa.Y) / _scale;
            _cx = (pc.X - pa.X) / _scale;
            _cy = (pc.Y - pa.Y) / _scale;
            _area = _bx * _cy - _by * _cx;
        }

        IsBoundsFallback = Math.Abs(_area) <= 1e-12;
        var extent = new ScenePlanMapBounds();
        extent.Add(pa);
        extent.Add(pb);
        extent.Add(pc);
        Bounds = extent.GetBounds()!.Value;
        Shape = IsBoundsFallback
            ? new MapShape(MapShapeKind.Rectangle,
                [new MapPoint(Bounds.X, Bounds.Y), new MapPoint(Bounds.Right, Bounds.Bottom)],
                new Vector4(.85f, .6f, .25f, 1), strokeWidth: 1)
            : new MapShape(MapShapeKind.Polygon, [pa, pb, pc], new Vector4(.56f, .68f, .74f, .9f),
                new Vector4(.15f, .32f, .38f, .22f), .5f);
    }

    /// <summary>Gets the unchanged node-placement ordinal from the 3D inspection domain.</summary>
    internal int OccurrenceIndex { get; }

    /// <summary>Gets the original primitive index within the placed mesh.</summary>
    internal int PrimitiveIndex { get; }

    /// <summary>Gets the original triangle ordinal within its primitive.</summary>
    internal int TriangleIndex { get; }

    /// <summary>Gets whether the projected area requires a labeled numerical bounds fallback.</summary>
    internal bool IsBoundsFallback { get; }

    /// <summary>Gets positive projected bounds, including numerical padding for collapsed axes.</summary>
    internal MapRectangle Bounds { get; }

    /// <summary>Gets the immutable footprint shared with the document's vector layer.</summary>
    internal MapShape Shape { get; }

    /// <summary>Tests the actual footprint, using view tolerance only for explicitly labeled degenerate bounds.</summary>
    /// <returns>True with interpolated world evidence for a triangle, or null position for a conservative bounds hit.</returns>
    internal bool TryHit(MapInspectionContext context, out double depth, out Vector3? position)
    {
        depth = default;
        position = null;
        var point = context.Point;
        if (IsBoundsFallback)
        {
            if (point.X < Bounds.X - context.Tolerance || point.X > Bounds.Right + context.Tolerance ||
                point.Y < Bounds.Y - context.Tolerance || point.Y > Bounds.Bottom + context.Tolerance)
            {
                return false;
            }

            depth = Math.Max(_depthA, Math.Max(_depthB, _depthC));
            return true;
        }

        if (!Bounds.Contains(point))
        {
            return false;
        }

        var px = (point.X - _origin.X) / _scale;
        var py = (point.Y - _origin.Y) / _scale;
        var b = (px * _cy - py * _cx) / _area;
        var c = (_bx * py - _by * px) / _area;
        var a = 1 - b - c;
        if (a < -1e-12 || b < -1e-12 || c < -1e-12)
        {
            return false;
        }

        a = Math.Clamp(a, 0, 1);
        b = Math.Clamp(b, 0, 1);
        c = Math.Clamp(c, 0, 1);
        var sum = a + b + c;
        a /= sum;
        b /= sum;
        c /= sum;
        depth = a * _depthA + b * _depthB + c * _depthC;
        position = new Vector3((float)(a * _a.X + b * _b.X + c * _c.X),
            (float)(a * _a.Y + b * _b.Y + c * _c.Y), (float)(a * _a.Z + b * _b.Z + c * _c.Z));
        return true;
    }

    /// <summary>Measures signed world depth along cross(vertical, horizontal), retaining double precision.</summary>
    private static double Depth(Vector3 point, (double X, double Y, double Z) normal)
    {
        return point.X * normal.X + point.Y * normal.Y + point.Z * normal.Z;
    }
}
