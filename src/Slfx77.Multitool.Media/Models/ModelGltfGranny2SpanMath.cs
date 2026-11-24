// SPDX-License-Identifier: 0BSD

namespace Slfx77.Multitool.Media.Models;

/// <summary>
///     Turns one Granny 2 knot span, given by its three quadratic Bernstein controls, into the two keys of a glTF
///     CUBICSPLINE segment, and evaluates such segments by the glTF rule.
/// </summary>
/// <remarks>
///     A quadratic is a cubic, so a numeric span is its own Hermite segment. A rotation span b(u) is multiplied by the
///     linear scalar s(u) = (1 - u) / |b(0)| + u / |b(1)|. Both key values are then unit, and the cubic s(u) b(u) has
///     the direction of b(u) at every u. glTF normalizes after interpolation and the source after blending, so both
///     give the same rotation. Tangents are per second. All arithmetic is binary64; Float32 storage belongs to the
///     caller.
/// </remarks>
internal static class ModelGltfGranny2SpanMath
{
    /// <summary>The smallest blended quaternion length a rotation span may have at an eighth of its interval.</summary>
    internal const double MinimumRotationNorm = .5;

    /// <summary>Writes the Hermite keys of a quadratic numeric span.</summary>
    /// <param name="p0">The first Bernstein control, the value at the span start.</param>
    /// <param name="p1">The middle Bernstein control.</param>
    /// <param name="p2">The last Bernstein control, the value at the span end.</param>
    /// <param name="seconds">The span length in seconds.</param>
    /// <param name="startValue">Receives the value at the span start.</param>
    /// <param name="outTangent">Receives the outgoing tangent of the start key, per second.</param>
    /// <param name="inTangent">Receives the incoming tangent of the end key, per second.</param>
    /// <param name="endValue">Receives the value at the span end.</param>
    /// <exception cref="ArgumentOutOfRangeException">The span length is not finite and positive.</exception>
    /// <exception cref="ArgumentException">The spans do not all have the width of the first control.</exception>
    internal static void NumericHermite(ReadOnlySpan<double> p0, ReadOnlySpan<double> p1, ReadOnlySpan<double> p2,
        double seconds, Span<double> startValue, Span<double> outTangent, Span<double> inTangent,
        Span<double> endValue)
    {
        RequireShape(p0, p1, p2, startValue, outTangent, inTangent, endValue, seconds);
        for (var lane = 0; lane < p0.Length; lane++)
        {
            startValue[lane] = p0[lane];
            outTangent[lane] = 2 * (p1[lane] - p0[lane]) / seconds;
            inTangent[lane] = 2 * (p2[lane] - p1[lane]) / seconds;
            endValue[lane] = p2[lane];
        }
    }

    /// <summary>Writes unit Hermite keys whose cubic keeps the direction of a quadratic quaternion span.</summary>
    /// <param name="p0">The first Bernstein control, XYZW.</param>
    /// <param name="p1">The middle Bernstein control, XYZW.</param>
    /// <param name="p2">The last Bernstein control, XYZW.</param>
    /// <param name="seconds">The span length in seconds.</param>
    /// <param name="startValue">Receives the unit value at the span start.</param>
    /// <param name="outTangent">Receives the outgoing tangent of the start key, per second.</param>
    /// <param name="inTangent">Receives the incoming tangent of the end key, per second.</param>
    /// <param name="endValue">Receives the unit value at the span end.</param>
    /// <returns>
    ///     False, with nothing written, when the blend comes closer to zero than <see cref="MinimumRotationNorm" /> at
    ///     an eighth of the span or is not finite.
    /// </returns>
    /// <exception cref="ArgumentOutOfRangeException">The span length is not finite and positive.</exception>
    /// <exception cref="ArgumentException">A control or destination does not have four lanes.</exception>
    internal static bool RotationHermite(ReadOnlySpan<double> p0, ReadOnlySpan<double> p1, ReadOnlySpan<double> p2,
        double seconds, Span<double> startValue, Span<double> outTangent, Span<double> inTangent,
        Span<double> endValue)
    {
        RequireShape(p0, p1, p2, startValue, outTangent, inTangent, endValue, seconds);
        if (p0.Length != 4)
        {
            throw new ArgumentException("A rotation span needs four-lane controls.", nameof(p0));
        }

        if (!(MinimumNorm(p0, p1, p2) >= MinimumRotationNorm))
        {
            return false;
        }

        var first = 1 / Length(p0);
        var last = 1 / Length(p2);
        for (var lane = 0; lane < 4; lane++)
        {
            var h0 = first * p0[lane];
            var h1 = (last * p0[lane] + 2 * first * p1[lane]) / 3;
            var h2 = (first * p2[lane] + 2 * last * p1[lane]) / 3;
            var h3 = last * p2[lane];
            startValue[lane] = h0;
            outTangent[lane] = 3 * (h1 - h0) / seconds;
            inTangent[lane] = 3 * (h3 - h2) / seconds;
            endValue[lane] = h3;
        }

        return true;
    }

    /// <summary>Finds the smallest length of a quadratic blend at the nine eighths of its span.</summary>
    /// <param name="p0">The first Bernstein control.</param>
    /// <param name="p1">The middle Bernstein control.</param>
    /// <param name="p2">The last Bernstein control.</param>
    /// <returns>The smallest length, or NaN when a control is not finite.</returns>
    internal static double MinimumNorm(ReadOnlySpan<double> p0, ReadOnlySpan<double> p1, ReadOnlySpan<double> p2)
    {
        if (p1.Length != p0.Length || p2.Length != p0.Length)
        {
            throw new ArgumentException("The three controls must have the same width.", nameof(p1));
        }

        var minimum = double.PositiveInfinity;
        for (var eighth = 0; eighth <= 8; eighth++)
        {
            var u = eighth / 8d;
            var first = (1 - u) * (1 - u);
            var middle = 2 * u * (1 - u);
            var last = u * u;
            double squared = 0;
            for (var lane = 0; lane < p0.Length; lane++)
            {
                var value = first * p0[lane] + middle * p1[lane] + last * p2[lane];
                squared += value * value;
            }

            minimum = Math.Min(minimum, Math.Sqrt(squared));
        }

        return minimum;
    }

    /// <summary>Multiplies each XYZW control on the right by a constant quaternion, in place.</summary>
    /// <param name="controls">Whole four-lane quaternions; each control q becomes the Hamilton product q m.</param>
    /// <param name="constant">The constant m, XYZW, which acts before each control.</param>
    /// <exception cref="ArgumentException">A control or the constant is not a whole quaternion.</exception>
    internal static void MultiplyRight(Span<double> controls, ReadOnlySpan<double> constant)
    {
        if (controls.Length % 4 != 0)
        {
            throw new ArgumentException("The controls must be whole four-lane quaternions.", nameof(controls));
        }

        if (constant.Length != 4)
        {
            throw new ArgumentException("The constant must be one four-lane quaternion.", nameof(constant));
        }

        double mx = constant[0], my = constant[1], mz = constant[2], mw = constant[3];
        for (var offset = 0; offset < controls.Length; offset += 4)
        {
            double x = controls[offset], y = controls[offset + 1], z = controls[offset + 2], w = controls[offset + 3];
            controls[offset] = w * mx + x * mw + y * mz - z * my;
            controls[offset + 1] = w * my - x * mz + y * mw + z * mx;
            controls[offset + 2] = w * mz + x * my - y * mx + z * mw;
            controls[offset + 3] = w * mw - x * mx - y * my - z * mz;
        }
    }

    /// <summary>Evaluates one glTF CUBICSPLINE segment at a fraction of its interval.</summary>
    /// <param name="startValue">The value of the start key.</param>
    /// <param name="outTangent">The outgoing tangent of the start key, per second.</param>
    /// <param name="inTangent">The incoming tangent of the end key, per second.</param>
    /// <param name="endValue">The value of the end key.</param>
    /// <param name="seconds">The segment length in seconds, which scales both tangents.</param>
    /// <param name="amount">The fraction of the segment, from zero to one.</param>
    /// <param name="result">Receives the interpolated components, not normalized.</param>
    internal static void Hermite(ReadOnlySpan<double> startValue, ReadOnlySpan<double> outTangent,
        ReadOnlySpan<double> inTangent, ReadOnlySpan<double> endValue, double seconds, double amount,
        Span<double> result)
    {
        var squared = amount * amount;
        var cubed = squared * amount;
        var start = 2 * cubed - 3 * squared + 1;
        var outgoing = (cubed - 2 * squared + amount) * seconds;
        var end = -2 * cubed + 3 * squared;
        var incoming = (cubed - squared) * seconds;
        for (var lane = 0; lane < result.Length; lane++)
        {
            result[lane] = start * startValue[lane] + outgoing * outTangent[lane] + end * endValue[lane] +
                           incoming * inTangent[lane];
        }
    }

    /// <summary>Interpolates two rotations along the shortest arc, as a glTF LINEAR rotation channel does.</summary>
    /// <param name="first">The rotation at the segment start, XYZW.</param>
    /// <param name="second">The rotation at the segment end, XYZW.</param>
    /// <param name="amount">The fraction of the segment, from zero to one.</param>
    /// <param name="result">Receives the unit rotation.</param>
    /// <returns>Whether the result has a finite nonzero length.</returns>
    internal static bool Slerp(ReadOnlySpan<double> first, ReadOnlySpan<double> second, double amount,
        Span<double> result)
    {
        double dot = 0;
        for (var lane = 0; lane < 4; lane++)
        {
            dot += first[lane] * second[lane];
        }

        var sign = dot < 0 ? -1d : 1d;
        dot = Math.Abs(dot) / (Length(first) * Length(second));
        double start, end;
        if (dot > 1 - 1e-12)
        {
            start = 1 - amount;
            end = amount;
        }
        else
        {
            var angle = Math.Acos(dot);
            var sine = Math.Sin(angle);
            start = Math.Sin((1 - amount) * angle) / sine;
            end = Math.Sin(amount * angle) / sine;
        }

        for (var lane = 0; lane < 4; lane++)
        {
            result[lane] = start * first[lane] + sign * end * second[lane];
        }

        return Normalize(result);
    }

    /// <summary>Scales components to unit length in place.</summary>
    /// <param name="value">The components.</param>
    /// <returns>Whether the length was finite and nonzero; otherwise the components are unchanged.</returns>
    internal static bool Normalize(Span<double> value)
    {
        var length = Length(value);
        if (!(length > 0) || !double.IsFinite(length))
        {
            return false;
        }

        for (var lane = 0; lane < value.Length; lane++)
        {
            value[lane] /= length;
        }

        return true;
    }

    /// <summary>The Euclidean length of a vector of components.</summary>
    private static double Length(ReadOnlySpan<double> value)
    {
        double squared = 0;
        foreach (var component in value)
        {
            squared += component * component;
        }

        return Math.Sqrt(squared);
    }

    /// <summary>Checks the widths of a span's controls and destinations and its length.</summary>
    private static void RequireShape(ReadOnlySpan<double> p0, ReadOnlySpan<double> p1, ReadOnlySpan<double> p2,
        Span<double> startValue, Span<double> outTangent, Span<double> inTangent, Span<double> endValue,
        double seconds)
    {
        if (!double.IsFinite(seconds) || seconds <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(seconds), "A span needs a finite positive length.");
        }

        var width = p0.Length;
        if (width == 0 || p1.Length != width || p2.Length != width || startValue.Length != width ||
            outTangent.Length != width || inTangent.Length != width || endValue.Length != width)
        {
            throw new ArgumentException("The controls and destinations must have the same width.", nameof(p0));
        }
    }
}
