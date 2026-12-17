using System.Numerics;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Presentation;

namespace Slfx77.Multitool.Core.Inspection;

/// <summary>Owned selection bounds and their exact placement, independent of the source pose lifetime.</summary>
public sealed class SceneSelectionBounds
{
    private readonly Matrix4x4 _inverse;

    /// <summary>Retains a finite oriented box or an explicitly identified world-axis fallback.</summary>
    /// <param name="bounds">Local bounds for an oriented box, or actual world bounds for a fallback.</param>
    /// <param name="transform">The finite invertible local-to-world matrix; world bounds require identity.</param>
    /// <param name="usesWorldBounds">Whether singular/unrepresentable local conversion required actual world-axis bounds.</param>
    /// <exception cref="ArgumentNullException">Bounds are null.</exception>
    /// <exception cref="ArgumentException">The transform is invalid or contradicts the world-bounds flag.</exception>
    public SceneSelectionBounds(Bounds3 bounds, Matrix4x4 transform, bool usesWorldBounds)
    {
        ArgumentNullException.ThrowIfNull(bounds);
        if (usesWorldBounds && transform != Matrix4x4.Identity)
        {
            throw new ArgumentException("World-axis selection bounds require an identity transform.",
                nameof(transform));
        }

        if (!SceneAffineTransform.TryInvert(transform, out _inverse))
        {
            throw new ArgumentException("Selection bounds require a finite invertible affine transform.",
                nameof(transform));
        }

        Bounds = bounds;
        Transform = transform;
        UsesWorldBounds = usesWorldBounds;
    }

    /// <summary>The immutable bounds in the coordinate system selected by UsesWorldBounds.</summary>
    public Bounds3 Bounds { get; }

    /// <summary>The row-vector transform applied to every box corner.</summary>
    public Matrix4x4 Transform { get; }

    /// <summary>Whether real world-axis bounds replaced an unavailable oriented basis; no synthetic cube is introduced.</summary>
    public bool UsesWorldBounds { get; }

    /// <summary>Tests an eye or other world point against the exact oriented box using its cached inverse.</summary>
    /// <param name="position">A finite world-space point.</param>
    /// <returns>Whether the point lies inside the inclusive local bounds; an unrepresentable local point is outside.</returns>
    /// <exception cref="ArgumentOutOfRangeException">The supplied point is nonfinite.</exception>
    public bool ContainsWorldPoint(Vector3 position)
    {
        if (!IsFinite(position))
        {
            throw new ArgumentOutOfRangeException(nameof(position));
        }

        var local = Vector3.Transform(position, _inverse);
        return IsFinite(local) && local.X >= Bounds.Minimum.X && local.X <= Bounds.Maximum.X &&
               local.Y >= Bounds.Minimum.Y && local.Y <= Bounds.Maximum.Y &&
               local.Z >= Bounds.Minimum.Z && local.Z <= Bounds.Maximum.Z;
    }

    /// <summary>Checks a computed coordinate without widening bounds or fabricating a replacement point.</summary>
    /// <param name="position">The source or transformed coordinate.</param>
    /// <returns>Whether every component is finite.</returns>
    internal static bool IsFinite(Vector3 position)
    {
        return float.IsFinite(position.X) && float.IsFinite(position.Y) && float.IsFinite(position.Z);
    }
}
