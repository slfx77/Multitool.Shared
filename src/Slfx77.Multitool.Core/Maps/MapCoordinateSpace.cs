using System.Numerics;

namespace Slfx77.Multitool.Core.Maps;

/// <summary>Identifies map units and an optional explicit affine plane in a three-dimensional world.</summary>
/// <remarks>Axes retain their scale and direction; no implicit axis flip or conversion of units is applied.</remarks>
public sealed class MapCoordinateSpace
{
    private readonly double _axisDot;
    private readonly double _determinant;
    private readonly double _horizontalLengthSquared;
    private readonly double _verticalLengthSquared;

    /// <summary>Retains stable world/cell identifiers and either a complete independent plane basis or no world mapping.</summary>
    /// <exception cref="ArgumentException">
    ///     An identifier is empty, the optional basis is incomplete, or its axes are
    ///     dependent.
    /// </exception>
    /// <exception cref="ArgumentOutOfRangeException">A supplied vector is not finite.</exception>
    public MapCoordinateSpace(string worldId, string? cellId, string units,
        Vector3? worldOrigin = null, Vector3? horizontalAxis = null, Vector3? verticalAxis = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(worldId);
        ArgumentException.ThrowIfNullOrWhiteSpace(units);
        if (cellId is not null)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(cellId);
        }

        if (worldOrigin.HasValue != horizontalAxis.HasValue || worldOrigin.HasValue != verticalAxis.HasValue)
        {
            throw new ArgumentException("A world mapping requires origin and both axes.", nameof(worldOrigin));
        }

        if (worldOrigin is { } origin && horizontalAxis is { } horizontal && verticalAxis is { } vertical)
        {
            MapValidation.Vector(origin, nameof(worldOrigin));
            MapValidation.Vector(horizontal, nameof(horizontalAxis));
            MapValidation.Vector(vertical, nameof(verticalAxis));
            _horizontalLengthSquared = Dot(horizontal, horizontal);
            _verticalLengthSquared = Dot(vertical, vertical);
            _axisDot = Dot(horizontal, vertical);
            _determinant = _horizontalLengthSquared * _verticalLengthSquared - _axisDot * _axisDot;
            if (_horizontalLengthSquared <= 0 || _verticalLengthSquared <= 0 ||
                _determinant <= _horizontalLengthSquared * _verticalLengthSquared * 1e-12)
            {
                throw new ArgumentException("The map axes must be nonzero and independent.", nameof(verticalAxis));
            }
        }

        WorldId = worldId;
        CellId = cellId;
        Units = units;
        WorldOrigin = worldOrigin;
        HorizontalAxis = horizontalAxis;
        VerticalAxis = verticalAxis;
    }

    /// <summary>Gets the adapter-defined world identity; it is not a display label.</summary>
    public string WorldId { get; }

    /// <summary>Gets an optional identity distinguishing local cell coordinate frames.</summary>
    public string? CellId { get; }

    /// <summary>Gets the explicitly supplied map-unit identifier.</summary>
    public string Units { get; }

    /// <summary>Gets the optional world position of map coordinate zero.</summary>
    public Vector3? WorldOrigin { get; }

    /// <summary>Gets world displacement corresponding to one horizontal map unit.</summary>
    public Vector3? HorizontalAxis { get; }

    /// <summary>Gets world displacement corresponding to one vertical map unit.</summary>
    public Vector3? VerticalAxis { get; }

    /// <summary>Gets whether the adapter supplied a complete world mapping.</summary>
    public bool HasWorldMapping => WorldOrigin.HasValue;

    /// <summary>Maps a point to world coordinates; returns false for absent mappings, invalid input, or Float32 overflow.</summary>
    public bool TryToWorld(MapPoint point, out Vector3 world)
    {
        world = default;
        if (WorldOrigin is not { } origin || HorizontalAxis is not { } horizontal || VerticalAxis is not { } vertical ||
            !double.IsFinite(point.X) || !double.IsFinite(point.Y))
        {
            return false;
        }

        var result = new Vector3((float)(origin.X + point.X * horizontal.X + point.Y * vertical.X),
            (float)(origin.Y + point.X * horizontal.Y + point.Y * vertical.Y),
            (float)(origin.Z + point.X * horizontal.Z + point.Y * vertical.Z));
        if (!float.IsFinite(result.X) || !float.IsFinite(result.Y) || !float.IsFinite(result.Z))
        {
            return false;
        }

        world = result;
        return true;
    }

    /// <summary>Projects a world position onto the explicit map plane, preserving scaled or skewed axes.</summary>
    /// <remarks>The normal component is intentionally discarded when focusing a 2D map from a 3D view.</remarks>
    /// <returns>False for absent mappings, non-finite input, or unrepresentable map coordinates.</returns>
    public bool TryFromWorld(Vector3 world, out MapPoint point)
    {
        point = default;
        if (WorldOrigin is not { } origin || HorizontalAxis is not { } horizontal || VerticalAxis is not { } vertical ||
            !float.IsFinite(world.X) || !float.IsFinite(world.Y) || !float.IsFinite(world.Z))
        {
            return false;
        }

        var dx = (double)world.X - origin.X;
        var dy = (double)world.Y - origin.Y;
        var dz = (double)world.Z - origin.Z;
        var horizontalDot = dx * horizontal.X + dy * horizontal.Y + dz * horizontal.Z;
        var verticalDot = dx * vertical.X + dy * vertical.Y + dz * vertical.Z;
        var result = new MapPoint(
            (horizontalDot * _verticalLengthSquared - verticalDot * _axisDot) / _determinant,
            (verticalDot * _horizontalLengthSquared - horizontalDot * _axisDot) / _determinant);
        if (!double.IsFinite(result.X) || !double.IsFinite(result.Y))
        {
            return false;
        }

        point = result;
        return true;
    }

    /// <summary>Moves a world point within the declared plane to new map coordinates while retaining its normal component.</summary>
    /// <param name="world">Finite starting world point, which may lie above or below the plane.</param>
    /// <param name="destination">Finite map coordinates in this exact frame.</param>
    /// <param name="moved">The translated world point on success; the starting point on failure.</param>
    /// <returns>False for absent mappings, invalid coordinates, or Float32 overflow.</returns>
    /// <remarks>Both original and destination normal offsets are the same; no terrain or floor height is inferred.</remarks>
    internal bool TryMoveInPlane(Vector3 world, MapPoint destination, out Vector3 moved)
    {
        moved = world;
        if (!double.IsFinite(destination.X) || !double.IsFinite(destination.Y) ||
            !TryFromWorld(world, out var current))
        {
            return false;
        }

        if (destination == current)
        {
            return true;
        }

        var horizontal = HorizontalAxis!.Value;
        var vertical = VerticalAxis!.Value;
        var dx = destination.X - current.X;
        var dy = destination.Y - current.Y;
        var result = new Vector3((float)(world.X + dx * horizontal.X + dy * vertical.X),
            (float)(world.Y + dx * horizontal.Y + dy * vertical.Y),
            (float)(world.Z + dx * horizontal.Z + dy * vertical.Z));
        if (!float.IsFinite(result.X) || !float.IsFinite(result.Y) || !float.IsFinite(result.Z))
        {
            return false;
        }

        moved = result;
        return true;
    }

    /// <summary>Compares explicit frame identities and mapping values without equating unrelated source generations.</summary>
    public bool HasSameFrame(MapCoordinateSpace other)
    {
        return other is not null &&
               string.Equals(WorldId, other.WorldId, StringComparison.Ordinal) &&
               string.Equals(CellId, other.CellId, StringComparison.Ordinal) &&
               string.Equals(Units, other.Units, StringComparison.Ordinal) &&
               WorldOrigin == other.WorldOrigin && HorizontalAxis == other.HorizontalAxis &&
               VerticalAxis == other.VerticalAxis;
    }

    /// <summary>Accumulates Float32 basis products in double precision to avoid intermediate overflow.</summary>
    private static double Dot(Vector3 left, Vector3 right)
    {
        return (double)left.X * right.X + (double)left.Y * right.Y + (double)left.Z * right.Z;
    }
}
