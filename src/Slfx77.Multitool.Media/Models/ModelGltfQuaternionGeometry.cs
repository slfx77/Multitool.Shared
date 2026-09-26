// SPDX-License-Identifier: 0BSD
using System.Numerics;
using Bound = Slfx77.Multitool.Media.Models.ModelGltfQuaternionInterval;

namespace Slfx77.Multitool.Media.Models;

/// <summary>Shares the outward quaternion geometry enclosures used by every quaternion export certificate.</summary>
/// <remarks>These were the private helpers of <see cref="ModelGltfQuaternionSpline"/>; the SA6 Squad certificate
/// (2026-09-26) factored them here with byte-identical bodies so both certificates prove their terms the same way.</remarks>
internal static class ModelGltfQuaternionGeometry
{
    /// <summary>Bounds tan(phi/2) for two unit-vector enclosures, refusing an unproved common hemisphere.</summary>
    internal static double HalfAngleTangent(ReadOnlySpan<Bound> a, ReadOnlySpan<Bound> b)
    {
        var dot = Bound.Exact(0);
        Span<Bound> sum = stackalloc Bound[4];
        for (var c = 0; c < 4; c++) { dot += a[c] * b[c]; sum[c] = a[c] + b[c]; }
        if (!(dot.Low > 0)) return double.PositiveInfinity;
        var denominator = Norm(sum);
        return denominator.Low > 0 ? (DifferenceNorm(a, b) / denominator).High : double.PositiveInfinity;
    }

    /// <summary>Bounds the norm below for every convex combination of the supplied vectors.</summary>
    internal static double ProjectionMinimum(ReadOnlySpan<Bound> vectors, ReadOnlySpan<Bound> reference)
    {
        var referenceNorm = Norm(reference);
        if (!(referenceNorm.Low > 0)) return double.NegativeInfinity;
        var minimum = double.PositiveInfinity;
        for (var offset = 0; offset < vectors.Length; offset += 4)
        {
            var dot = Bound.Exact(0);
            for (var c = 0; c < 4; c++) dot += vectors[offset + c] * reference[c];
            minimum = Math.Min(minimum, (dot / referenceNorm).Low);
        }
        return minimum;
    }

    /// <summary>Encloses a four-vector's Euclidean norm without assuming independent squared occurrences.</summary>
    internal static Bound Norm(ReadOnlySpan<Bound> vector)
    {
        var sum = Bound.Exact(0);
        for (var c = 0; c < 4; c++) sum += vector[c].Square();
        return sum.Sqrt();
    }

    /// <summary>Encloses a vector distance, including both endpoint uncertainties.</summary>
    internal static Bound DifferenceNorm(ReadOnlySpan<Bound> a, ReadOnlySpan<Bound> b)
    {
        Span<Bound> difference = stackalloc Bound[4];
        for (var c = 0; c < 4; c++) difference[c] = a[c] - b[c];
        return Norm(difference);
    }

    /// <summary>Encloses mathematical normalization after proving a positive norm.</summary>
    internal static void Normalize(ReadOnlySpan<Bound> source, Span<Bound> destination)
    {
        var length = Norm(source);
        for (var c = 0; c < 4; c++) destination[c] = source[c] / length;
    }

    /// <summary>Encloses the mathematical unit direction of the exact emitted Float32 components.</summary>
    internal static void QuaternionIntervals(Quaternion quaternion, Span<Bound> destination)
    {
        Span<Bound> raw = stackalloc Bound[4];
        raw[0] = Bound.Exact(quaternion.X); raw[1] = Bound.Exact(quaternion.Y);
        raw[2] = Bound.Exact(quaternion.Z); raw[3] = Bound.Exact(quaternion.W);
        Normalize(raw, destination);
    }
}
