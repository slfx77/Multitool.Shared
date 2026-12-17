// SPDX-License-Identifier: 0BSD

namespace Slfx77.Multitool.Core.Models.Export;

/// <summary>Shares outward interval arithmetic and bounded continuous raw-quaternion Bézier norm certification.</summary>
internal static class SceneQuaternionNormProof
{
    /// <summary>The admitted SO(3) conversion error, excluding separately qualified destination arithmetic.</summary>
    internal const double MaximumAngularErrorDegrees = 0.1;

    /// <summary>The bounded total number of source and subdivision nodes.</summary>
    internal const int MaximumProofNodes = 4_194_304;

    /// <summary>The bounded number of midpoint subdivisions in one source span.</summary>
    internal const int MaximumDepth = 32;

    private static readonly double AllowedRadians = Down(Down(Down(Math.PI) / 180) * Down(MaximumAngularErrorDegrees));

    /// <summary>Converts the outward angular bound to degrees and refuses a result above the admission limit.</summary>
    internal static double AngularDegrees(double error, double minimum)
    {
        var radians = AngularError(error, minimum);
        var degrees = radians == 0 ? 0 : Up(Up(radians * 180) / Down(Math.PI));
        if (!double.IsFinite(degrees) || degrees > MaximumAngularErrorDegrees)
        {
            throw new NotSupportedException("Raw quaternion conversion exceeds its 0.1-degree angular allowance.");
        }

        return degrees;
    }

    /// <summary>Uses the convex hull to certify one entire interval or subdivides it analytically.</summary>
    internal static (double Minimum, double Maximum) Visit(ReadOnlySpan<Bounds> controls, double error, int depth,
        ref int nodes, CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        if (++nodes > MaximumProofNodes)
        {
            throw new NotSupportedException("Quaternion norm certification exceeds its bounded proof work.");
        }

        var minimum = MinimumNorm(controls);
        var maximum = MaximumNorm(controls);
        if (minimum > 0 && AngularError(error, minimum) <= AllowedRadians)
        {
            return (minimum, maximum);
        }

        // An endpoint cannot be removed by subdivision. Its upper norm can prove that this
        // conservative angular criterion cannot succeed, avoiding a full inconclusive tree.
        if (error > 0 && (AngularError(error, UpperNorm(controls[..4])) > AllowedRadians ||
                          AngularError(error, UpperNorm(controls[12..16])) > AllowedRadians))
        {
            throw new NotSupportedException(
                "Raw quaternion normalization cannot certify the component error near a small source norm.");
        }

        if (depth == MaximumDepth)
        {
            throw new NotSupportedException(
                "A raw quaternion spline reaches zero or its positive norm cannot be certified within the depth bound.");
        }

        Span<Bounds> left = stackalloc Bounds[16];
        Span<Bounds> right = stackalloc Bounds[16];
        Split(controls, left, right);
        var first = Visit(left, error, depth + 1, ref nodes, token);
        var last = Visit(right, error, depth + 1, ref nodes, token);
        return (Math.Min(first.Minimum, last.Minimum), Math.Max(first.Maximum, last.Maximum));
    }

    /// <summary>Bounds the distance from the origin to the componentwise box containing the Bézier hull.</summary>
    private static double MinimumNorm(ReadOnlySpan<Bounds> controls)
    {
        var squared = 0d;
        for (var component = 0; component < 4; component++)
        {
            var lower = controls[component].Lower;
            var upper = controls[component].Upper;
            for (var point = 1; point < 4; point++)
            {
                lower = Math.Min(lower, controls[point * 4 + component].Lower);
                upper = Math.Max(upper, controls[point * 4 + component].Upper);
            }

            var distance = lower > 0 ? lower : upper < 0 ? -upper : 0;
            squared = Math.Max(0, Down(squared + Math.Max(0, Down(distance * distance))));
        }

        return squared == 0 ? 0 : Math.Max(0, Down(Math.Sqrt(squared)));
    }

    /// <summary>Bounds all norms in a Bézier hull by its largest control-vector norm.</summary>
    private static double MaximumNorm(ReadOnlySpan<Bounds> controls)
    {
        var result = 0d;
        for (var point = 0; point < 4; point++)
        {
            result = Math.Max(result, UpperNorm(controls.Slice(point * 4, 4)));
        }

        return result;
    }

    /// <summary>Bounds the Euclidean norm of a four-component interval vector with outward arithmetic.</summary>
    internal static double UpperNorm(ReadOnlySpan<Bounds> vector)
    {
        var squared = 0d;
        for (var component = 0; component < 4; component++)
        {
            var magnitude = Math.Max(Math.Abs(vector[component].Lower), Math.Abs(vector[component].Upper));
            squared = Up(squared + Up(magnitude * magnitude));
        }

        return Up(Math.Sqrt(squared));
    }

    /// <summary>Returns the SO(3) angular bound only in the small-relative-error domain where it applies.</summary>
    private static double AngularError(double error, double minimum)
    {
        if (error == 0)
        {
            return 0;
        }

        if (!(minimum > 0))
        {
            return double.PositiveInfinity;
        }

        var ratio = Up(error / minimum);
        return ratio < 0.5 ? Up(4 * ratio) : double.PositiveInfinity;
    }

    /// <summary>Splits four component polynomials using midpoint de Casteljau interval arithmetic.</summary>
    private static void Split(ReadOnlySpan<Bounds> controls, Span<Bounds> left, Span<Bounds> right)
    {
        for (var component = 0; component < 4; component++)
        {
            var a = Bounds.Midpoint(controls[component], controls[4 + component]);
            var b = Bounds.Midpoint(controls[4 + component], controls[8 + component]);
            var c = Bounds.Midpoint(controls[8 + component], controls[12 + component]);
            var d = Bounds.Midpoint(a, b);
            var e = Bounds.Midpoint(b, c);
            var middle = Bounds.Midpoint(d, e);
            left[component] = controls[component];
            left[4 + component] = a;
            left[8 + component] = d;
            left[12 + component] = middle;
            right[component] = middle;
            right[4 + component] = e;
            right[8 + component] = c;
            right[12 + component] = controls[12 + component];
        }
    }

    /// <summary>Rounds down, including exact-zero intermediates whose real predecessor may be negative.</summary>
    internal static double Down(double value)
    {
        return Math.BitDecrement(value);
    }

    /// <summary>Rounds up, including zero products that may conceal an underflowed positive result.</summary>
    internal static double Up(double value)
    {
        return Math.BitIncrement(value);
    }

    /// <summary>Encloses one raw component through source construction and bounded midpoint subdivision.</summary>
    internal readonly struct Bounds
    {
        /// <summary>Stores already enclosed component endpoints.</summary>
        private Bounds(double lower, double upper)
        {
            Lower = lower;
            Upper = upper;
        }

        /// <summary>The inclusive lower bound.</summary>
        internal double Lower { get; }

        /// <summary>The inclusive upper bound.</summary>
        internal double Upper { get; }

        /// <summary>Preserves an exactly represented input field without introducing uncertainty.</summary>
        internal static Bounds Exact(double value)
        {
            return new Bounds(value, value);
        }

        /// <summary>Includes a source conversion uncertainty and subtraction/addition rounding.</summary>
        internal static Bounds Around(double value, double error)
        {
            return new Bounds(Down(value - error), Up(value + error));
        }

        /// <summary>Encloses the exact sum of two intervals.</summary>
        internal static Bounds Add(Bounds a, Bounds b)
        {
            return new Bounds(Down(a.Lower + b.Lower), Up(a.Upper + b.Upper));
        }

        /// <summary>Encloses the exact difference of two intervals, including Float32 key-time differences.</summary>
        internal static Bounds Subtract(Bounds a, Bounds b)
        {
            return new Bounds(Down(a.Lower - b.Upper), Up(a.Upper - b.Lower));
        }

        /// <summary>Encloses a product without assuming either input's sign.</summary>
        internal static Bounds Multiply(Bounds a, Bounds b)
        {
            var first = a.Lower * b.Lower;
            var second = a.Lower * b.Upper;
            var third = a.Upper * b.Lower;
            var last = a.Upper * b.Upper;
            return new Bounds(Down(Math.Min(Math.Min(first, second), Math.Min(third, last))),
                Up(Math.Max(Math.Max(first, second), Math.Max(third, last))));
        }

        /// <summary>Encloses division by an exact positive scalar.</summary>
        internal static Bounds Divide(Bounds value, double positiveDivisor)
        {
            return new Bounds(Down(value.Lower / positiveDivisor), Up(value.Upper / positiveDivisor));
        }

        /// <summary>Encloses the exact mean of any two enclosed component values.</summary>
        internal static Bounds Midpoint(Bounds a, Bounds b)
        {
            return new Bounds(Down(Down(a.Lower + b.Lower) * 0.5), Up(Up(a.Upper + b.Upper) * 0.5));
        }
    }
}
