// SPDX-License-Identifier: 0BSD

using System.Numerics;
using Bound = Slfx77.Multitool.Core.Models.Export.SceneClockInterval;

namespace Slfx77.Multitool.Media.Models;

/// <summary>Encloses XYZ quaternion composition and its continuous curvature without sampling a time grid.</summary>
internal static class ModelGltfEulerMath
{
    /// <summary>Encloses qZ times qY times qX for three exact-real angle intervals.</summary>
    /// <param name="angles">Three scalar angle enclosures in radians.</param>
    /// <param name="quaternion">Four destination XYZW enclosures.</param>
    internal static void Quaternion(ReadOnlySpan<Bound> angles, Span<Bound> quaternion)
    {
        SinCos(angles[0] / Bound.Exact(2), out var sx, out var cx);
        SinCos(angles[1] / Bound.Exact(2), out var sy, out var cy);
        SinCos(angles[2] / Bound.Exact(2), out var sz, out var cz);
        quaternion[0] = cz * cy * sx - sz * sy * cx;
        quaternion[1] = cz * sy * cx + sz * cy * sx;
        quaternion[2] = sz * cy * cx - cz * sy * sx;
        quaternion[3] = cz * cy * cx + sz * sy * sx;
    }

    /// <summary>Encloses sine/cosine with interval range reduction and Taylor remainder, independent of platform trigonometry.</summary>
    /// <param name="angle">The half-angle enclosure.</param>
    /// <param name="sine">The enclosed mathematical sine.</param>
    /// <param name="cosine">The enclosed mathematical cosine.</param>
    /// <exception cref="NotSupportedException">Argument reduction cannot retain useful precision within its bounded domain.</exception>
    private static void SinCos(Bound angle, out Bound sine, out Bound cosine)
    {
        if (!double.IsFinite(angle.Magnitude()) || angle.Magnitude() > 1_048_576)
        {
            throw new NotSupportedException("Euler trigonometric range reduction exceeds its certified angle domain.");
        }

        var quadrant = checked((int)Math.Round(angle.Center() / (Math.PI / 2)));
        // The true pi lies strictly between the neighboring binary64 values around Math.PI.
        var halfPi = Bound.Around(Math.PI, Math.BitIncrement(Math.PI) - Math.PI) / Bound.Exact(2);
        var reduced = angle - Bound.Exact(quadrant) * halfPi;
        var magnitude = reduced.Magnitude();
        if (!(magnitude <= 1))
        {
            throw new NotSupportedException("Euler endpoint uncertainty prevents certified trigonometric reduction.");
        }

        var squared = reduced.Square();
        var sineTerm = reduced;
        var cosineTerm = Bound.Exact(1);
        sine = sineTerm;
        cosine = cosineTerm;
        for (var index = 1; index <= 9; index++)
        {
            sineTerm = (Bound.Exact(0) - sineTerm * squared) / Bound.Exact(2 * index * (2 * index + 1));
            cosineTerm = (Bound.Exact(0) - cosineTerm * squared) / Bound.Exact((2 * index - 1) * 2 * index);
            sine += sineTerm;
            cosine += cosineTerm;
        }

        // |r| <= 1: both omitted Taylor tails are below 1/20!, including the cosine degree-18 remainder.
        var remainder = Bound.Around(0, Math.BitIncrement(1d / 2_432_902_008_176_640_000d));
        sine += remainder;
        cosine += remainder;
        var minusSine = Bound.Exact(0) - sine;
        var minusCosine = Bound.Exact(0) - cosine;
        (sine, cosine) = (quadrant & 3) switch
        {
            0 => (sine, cosine), 1 => (cosine, minusSine),
            2 => (minusSine, minusCosine), _ => (minusCosine, sine)
        };
    }

    /// <summary>Bounds the SO(3) distance from the exact Euler curve to its normalized quaternion endpoint chord.</summary>
    /// <param name="controls">Four key-major XYZ Bernstein controls over local u in [0,1].</param>
    /// <returns>An outward angular bound, or infinity when the chord is not yet sufficiently conditioned.</returns>
    /// <remarks>
    ///     For q = qZ qY qX, ||q''|| is at most sum |angle''|/2 + (sum |angle'|)^2/4.
    ///     Linear interpolation has vector error at most max ||q''||/8. The straight path from unit q to
    ///     its chord has norm at least 1-error, giving angular error at most 2 error/(1-error).
    /// </remarks>
    internal static double CurvatureError(ReadOnlySpan<Bound> controls)
    {
        var first = Bound.Exact(0);
        var second = Bound.Exact(0);
        for (var axis = 0; axis < 3; axis++)
        {
            var speed = 0d;
            var acceleration = 0d;
            for (var key = 0; key < 3; key++)
            {
                speed = Math.Max(speed,
                    (Bound.Exact(3) * (controls[(key + 1) * 3 + axis] - controls[key * 3 + axis])).Magnitude());
            }

            for (var key = 0; key < 2; key++)
            {
                acceleration = Math.Max(acceleration, (Bound.Exact(6) * (controls[(key + 2) * 3 + axis] -
                    Bound.Exact(2) * controls[(key + 1) * 3 + axis] + controls[key * 3 + axis])).Magnitude());
            }

            first += Bound.Exact(speed);
            second += Bound.Exact(acceleration);
        }

        var radius = (second / Bound.Exact(2) + first.Square() / Bound.Exact(4)) / Bound.Exact(8);
        if (!(radius.High < .5))
        {
            return double.PositiveInfinity;
        }

        return (Bound.Exact(2) * radius / (Bound.Exact(1) - radius)).High;
    }

    /// <summary>Bounds angular speed by the sum of independent Euler-axis speeds.</summary>
    /// <param name="controls">Four XYZ Bernstein controls.</param>
    /// <param name="duration">The positive source span duration.</param>
    /// <returns>A conservative radians-per-second speed valid across the entire span.</returns>
    internal static double Speed(ReadOnlySpan<Bound> controls, Bound duration)
    {
        var speed = Bound.Exact(0);
        for (var axis = 0; axis < 3; axis++)
        {
            var largest = 0d;
            for (var key = 0; key < 3; key++)
            {
                largest = Math.Max(largest,
                    (Bound.Exact(3) * (controls[(key + 1) * 3 + axis] - controls[key * 3 + axis])).Magnitude());
            }

            speed += Bound.Exact(largest) / duration;
        }

        return speed.High;
    }

    /// <summary>Splits exact Euler polynomials at one half using outward de Casteljau arithmetic.</summary>
    /// <param name="source">Four XYZ controls.</param>
    /// <param name="left">The first half's controls.</param>
    /// <param name="right">The second half's controls.</param>
    internal static void Split(ReadOnlySpan<Bound> source, Span<Bound> left, Span<Bound> right)
    {
        for (var axis = 0; axis < 3; axis++)
        {
            var a = (source[axis] + source[3 + axis]) / Bound.Exact(2);
            var b = (source[3 + axis] + source[6 + axis]) / Bound.Exact(2);
            var c = (source[6 + axis] + source[9 + axis]) / Bound.Exact(2);
            var d = (a + b) / Bound.Exact(2);
            var e = (b + c) / Bound.Exact(2);
            var middle = (d + e) / Bound.Exact(2);
            left[axis] = source[axis];
            left[3 + axis] = a;
            left[6 + axis] = d;
            left[9 + axis] = middle;
            right[axis] = middle;
            right[3 + axis] = e;
            right[6 + axis] = c;
            right[9 + axis] = source[9 + axis];
        }
    }

    /// <summary>Matches Core's Float32 axis rotations and double-precision final normalization for held values.</summary>
    /// <param name="x">The retained X angle.</param>
    /// <param name="y">The retained Y angle.</param>
    /// <param name="z">The retained Z angle.</param>
    /// <returns>The same normalized XYZW representation used by Core's Euler sampler.</returns>
    internal static Quaternion Held(float x, float y, float z)
    {
        var result = System.Numerics.Quaternion.CreateFromAxisAngle(Vector3.UnitZ, z) *
                     System.Numerics.Quaternion.CreateFromAxisAngle(Vector3.UnitY, y) *
                     System.Numerics.Quaternion.CreateFromAxisAngle(Vector3.UnitX, x);
        var length = Math.Sqrt((double)result.X * result.X + (double)result.Y * result.Y +
                               (double)result.Z * result.Z + (double)result.W * result.W);
        if (!(length > 0) || !double.IsFinite(length))
        {
            throw new NotSupportedException("Euler composition has no finite nonzero quaternion.");
        }

        return new Quaternion((float)(result.X / length), (float)(result.Y / length), (float)(result.Z / length),
            (float)(result.W / length));
    }
}
