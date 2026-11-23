using System.Numerics;

namespace Slfx77.Multitool.Core.Inspection;

/// <summary>Owned immutable evidence for one selectable target from a provider's current query.</summary>
/// <remarks>
///     Providers own clipping, ranking, sidedness, alpha and original-index validation. A result
///     retains no vertex memory, callback or source lease. Its geometric evidence expires with the query
///     context even when its target remains selected.
/// </remarks>
public sealed class InspectionResult
{
    /// <summary>Validates finite scalar evidence without interpreting provider-specific visibility.</summary>
    /// <param name="target">Exact source/placement identity.</param>
    /// <param name="kind">Explicit hit provenance.</param>
    /// <param name="distance">Optional nonnegative finite ray distance in document units.</param>
    /// <param name="position">Optional finite hit position in document coordinates.</param>
    /// <param name="primitiveIndex">Optional original source primitive index.</param>
    /// <param name="triangleIndex">Optional original triangle ordinal within that primitive.</param>
    /// <exception cref="ArgumentNullException">The target is null.</exception>
    /// <exception cref="ArgumentOutOfRangeException">Evidence is non-finite, negative or has an undefined kind.</exception>
    public InspectionResult(InspectionTarget target, InspectionHitKind kind, double? distance = null,
        Vector3? position = null, int? primitiveIndex = null, int? triangleIndex = null)
    {
        ArgumentNullException.ThrowIfNull(target);
        if (kind is < InspectionHitKind.CollisionGeometry or > InspectionHitKind.MapCell)
        {
            throw new ArgumentOutOfRangeException(nameof(kind));
        }

        if (distance is { } length && (!double.IsFinite(length) || length < 0))
        {
            throw new ArgumentOutOfRangeException(nameof(distance));
        }

        if (position is { } point && (!float.IsFinite(point.X) || !float.IsFinite(point.Y) || !float.IsFinite(point.Z)))
        {
            throw new ArgumentOutOfRangeException(nameof(position));
        }

        if (primitiveIndex < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(primitiveIndex));
        }

        if (triangleIndex < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(triangleIndex));
        }

        Target = target;
        Kind = kind;
        Distance = distance;
        Position = position;
        PrimitiveIndex = primitiveIndex;
        TriangleIndex = triangleIndex;
    }

    /// <summary>Gets the exact selectable occurrence.</summary>
    public InspectionTarget Target { get; }

    /// <summary>Gets the provider's declared geometric or fallback provenance.</summary>
    public InspectionHitKind Kind { get; }

    /// <summary>Gets the optional ray distance in document units.</summary>
    public double? Distance { get; }

    /// <summary>Gets the optional copied position in document coordinates.</summary>
    public Vector3? Position { get; }

    /// <summary>Gets the optional original source primitive index.</summary>
    public int? PrimitiveIndex { get; }

    /// <summary>Gets the optional original triangle ordinal.</summary>
    public int? TriangleIndex { get; }
}
