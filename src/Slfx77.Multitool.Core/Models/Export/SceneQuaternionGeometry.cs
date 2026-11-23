// SPDX-License-Identifier: 0BSD

using System.Numerics;

namespace Slfx77.Multitool.Core.Models.Export;

/// <summary>Shares the outward quaternion geometry enclosures used by every quaternion export certificate.</summary>
/// <remarks>
///     These were the private helpers of Media's GLB cubic quaternion certificate; the SA6 Squad certificate
///     (2026-09-26) factored them out with byte-identical bodies so both certificates prove their terms the same way, and
///     the
///     Blender Squad slice moved them to Core over <see cref="SceneClockInterval" /> so the GLB and Blender destinations
///     share
///     one copy. Every operation rounds outward through the shared interval arithmetic.
/// </remarks>
public static class SceneQuaternionGeometry
{
    /// <summary>Bounds tan(phi/2) for two unit-vector enclosures, refusing an unproved common hemisphere.</summary>
    /// <param name="a">The first four-component enclosure.</param>
    /// <param name="b">The second four-component enclosure.</param>
    /// <returns>
    ///     An outward upper bound on the half-angle tangent, or positive infinity when the dot product is not
    ///     provably positive or the sum's norm is not provably nonzero.
    /// </returns>
    public static double HalfAngleTangent(ReadOnlySpan<SceneClockInterval> a, ReadOnlySpan<SceneClockInterval> b)
    {
        var dot = SceneClockInterval.Exact(0);
        Span<SceneClockInterval> sum = stackalloc SceneClockInterval[4];
        for (var c = 0; c < 4; c++)
        {
            dot += a[c] * b[c];
            sum[c] = a[c] + b[c];
        }

        if (!(dot.Low > 0))
        {
            return double.PositiveInfinity;
        }

        var denominator = Norm(sum);
        return denominator.Low > 0 ? (DifferenceNorm(a, b) / denominator).High : double.PositiveInfinity;
    }

    /// <summary>Bounds the norm below for every convex combination of the supplied vectors.</summary>
    /// <param name="vectors">Consecutive four-component enclosures whose convex hull is bounded.</param>
    /// <param name="reference">The projection direction, which need not be unit length.</param>
    /// <returns>
    ///     The smallest outward lower bound of the projections onto the normalized reference, or negative infinity
    ///     when the reference norm is not provably positive.
    /// </returns>
    public static double ProjectionMinimum(ReadOnlySpan<SceneClockInterval> vectors,
        ReadOnlySpan<SceneClockInterval> reference)
    {
        var referenceNorm = Norm(reference);
        if (!(referenceNorm.Low > 0))
        {
            return double.NegativeInfinity;
        }

        var minimum = double.PositiveInfinity;
        for (var offset = 0; offset < vectors.Length; offset += 4)
        {
            var dot = SceneClockInterval.Exact(0);
            for (var c = 0; c < 4; c++)
            {
                dot += vectors[offset + c] * reference[c];
            }

            minimum = Math.Min(minimum, (dot / referenceNorm).Low);
        }

        return minimum;
    }

    /// <summary>Encloses a four-vector's Euclidean norm without assuming independent squared occurrences.</summary>
    /// <param name="vector">The four-component enclosure.</param>
    /// <returns>The outward norm enclosure.</returns>
    public static SceneClockInterval Norm(ReadOnlySpan<SceneClockInterval> vector)
    {
        var sum = SceneClockInterval.Exact(0);
        for (var c = 0; c < 4; c++)
        {
            sum += vector[c].Square();
        }

        return sum.Sqrt();
    }

    /// <summary>Encloses a vector distance, including both endpoint uncertainties.</summary>
    /// <param name="a">The first four-component enclosure.</param>
    /// <param name="b">The second four-component enclosure.</param>
    /// <returns>The outward enclosure of the Euclidean distance.</returns>
    public static SceneClockInterval DifferenceNorm(ReadOnlySpan<SceneClockInterval> a,
        ReadOnlySpan<SceneClockInterval> b)
    {
        Span<SceneClockInterval> difference = stackalloc SceneClockInterval[4];
        for (var c = 0; c < 4; c++)
        {
            difference[c] = a[c] - b[c];
        }

        return Norm(difference);
    }

    /// <summary>Encloses mathematical normalization after proving a positive norm.</summary>
    /// <param name="source">The four-component enclosure to normalize.</param>
    /// <param name="destination">Receives the four normalized component enclosures.</param>
    /// <exception cref="NotSupportedException">The norm is not provably positive and finite.</exception>
    public static void Normalize(ReadOnlySpan<SceneClockInterval> source, Span<SceneClockInterval> destination)
    {
        var length = Norm(source);
        for (var c = 0; c < 4; c++)
        {
            destination[c] = source[c] / length;
        }
    }

    /// <summary>Encloses the mathematical unit direction of the exact emitted Float32 components.</summary>
    /// <param name="quaternion">The emitted Float32 quaternion.</param>
    /// <param name="destination">Receives the four normalized component enclosures.</param>
    /// <exception cref="NotSupportedException">The quaternion is zero or nonfinite.</exception>
    public static void QuaternionIntervals(Quaternion quaternion, Span<SceneClockInterval> destination)
    {
        Span<SceneClockInterval> raw = stackalloc SceneClockInterval[4];
        raw[0] = SceneClockInterval.Exact(quaternion.X);
        raw[1] = SceneClockInterval.Exact(quaternion.Y);
        raw[2] = SceneClockInterval.Exact(quaternion.Z);
        raw[3] = SceneClockInterval.Exact(quaternion.W);
        Normalize(raw, destination);
    }

    /// <summary>Chooses normalized Float32 components; their entire rounding error is checked independently.</summary>
    /// <param name="source">Four component enclosures whose deterministic centers are normalized in double.</param>
    /// <returns>The centers divided by their double length, each rounded to Float32.</returns>
    /// <exception cref="NotSupportedException">The centers have no finite nonzero length.</exception>
    public static Quaternion RoundQuaternion(ReadOnlySpan<SceneClockInterval> source)
    {
        var x = source[0].Center();
        var y = source[1].Center();
        var z = source[2].Center();
        var w = source[3].Center();
        var length = Math.Sqrt(x * x + y * y + z * z + w * w);
        if (!(length > 0) || !double.IsFinite(length))
        {
            throw new NotSupportedException("Quaternion spline endpoint normalization has no finite nonzero value.");
        }

        return new Quaternion((float)(x / length), (float)(y / length), (float)(z / length), (float)(w / length));
    }
}
