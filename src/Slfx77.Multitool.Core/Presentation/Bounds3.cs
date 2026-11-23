using System.Numerics;

namespace Slfx77.Multitool.Core.Presentation;

/// <summary>Finite axis-aligned bounds in explicit document coordinates and units.</summary>
public sealed class Bounds3
{
    /// <summary>Retains ordered finite endpoints and calculates a sphere around the representable center.</summary>
    /// <param name="minimum">Inclusive lower coordinates.</param>
    /// <param name="maximum">Inclusive upper coordinates.</param>
    /// <exception cref="ArgumentOutOfRangeException">An endpoint is non-finite or the endpoints are reversed.</exception>
    public Bounds3(Vector3 minimum, Vector3 maximum)
    {
        CameraMath.RequireFinite(minimum, nameof(minimum));
        CameraMath.RequireFinite(maximum, nameof(maximum));
        if (minimum.X > maximum.X || minimum.Y > maximum.Y || minimum.Z > maximum.Z)
        {
            throw new ArgumentOutOfRangeException(nameof(maximum));
        }

        Minimum = minimum;
        Maximum = maximum;
        Center = new Vector3((float)(((double)minimum.X + maximum.X) / 2),
            (float)(((double)minimum.Y + maximum.Y) / 2), (float)(((double)minimum.Z + maximum.Z) / 2));
        // Measure from the rounded center: the mathematical midpoint may be between two floats.
        var x = Math.Max((double)maximum.X - Center.X, (double)Center.X - minimum.X);
        var y = Math.Max((double)maximum.Y - Center.Y, (double)Center.Y - minimum.Y);
        var z = Math.Max((double)maximum.Z - Center.Z, (double)Center.Z - minimum.Z);
        Radius = Math.Sqrt(x * x + y * y + z * z);
    }

    /// <summary>Gets the inclusive lower coordinates.</summary>
    public Vector3 Minimum { get; }

    /// <summary>Gets the inclusive upper coordinates.</summary>
    public Vector3 Maximum { get; }

    /// <summary>Gets the midpoint rounded once to document Float32 coordinates.</summary>
    public Vector3 Center { get; }

    /// <summary>Gets the sphere radius around Center, including endpoint rounding, in document units.</summary>
    public double Radius { get; }
}
