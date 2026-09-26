// SPDX-License-Identifier: 0BSD
namespace Slfx77.Multitool.Core.Models.Export;

/// <summary>Certifies normalization of raw four-component B-spline conversion without replacing its component curves.</summary>
/// <remarks>
/// The reference is the exact-real open-uniform spline of the originally decoded Float32 controls, matching
/// <see cref="SceneBSplineSegments"/>. Source amplitudes, signed Int16 decoding and quaternion signs remain unchanged.
/// An outward-rounded Bézier subdivision proves a positive raw norm over every entire source span. Given a
/// continuous absolute Euclidean component error E, the normalized rotation error is at most 4E/minimumNorm
/// radians, admitted only below 0.1 degrees. This conservative inequality bounds twice the angle between raw
/// vectors when E/minimumNorm is below one half; the much smaller admission limit guarantees that premise.
/// It also guarantees the converted curve cannot reach zero. No sample grid participates in admission.
/// The supplied error must cover the destination component representation over the same source-time domain.
/// Passing SceneBSplineComponentConversion.Analyze.Error includes its Float32 values, derivatives and knot-time
/// displacement, but does not certify additional destination Bézier-handle quantization, runtime spline arithmetic,
/// time/frame mapping or quaternion normalization arithmetic. Those require independent bounds or qualification.
/// Degree-zero spans are independent held vectors: antipodal jumps are not interpolated or hemisphere-adjusted.
/// </remarks>
public static class SceneQuaternionBSplineAdmission
{
    /// <summary>The maximum certified SO(3) conversion error in degrees, excluding separately qualified runtime arithmetic.</summary>
    public const double MaximumAngularErrorDegrees = 0.1;
    /// <summary>The maximum number of source spans inspected; no output keys are created by this admission helper.</summary>
    public const int MaximumSpans = SceneBSplineCurve.MaximumControlPointCount;
    /// <summary>The maximum number of source and subdivision nodes inspected across the entire curve.</summary>
    public const int MaximumProofNodes = 4_194_304;
    /// <summary>The maximum number of midpoint subdivisions within one source knot span.</summary>
    public const int MaximumDepth = 32;

    private static readonly double AllowedRadians = Down(Down(Down(Math.PI) / 180) * Down(MaximumAngularErrorDegrees));

    /// <summary>Proves a bounded continuous angular error for an already bounded raw numeric conversion.</summary>
    /// <param name="curve">An immutable four-component source spline, including signed domains and degree-zero jumps.</param>
    /// <param name="absoluteComponentError">A finite nonnegative upper bound on the continuous Euclidean error of all
    /// four unnormalized output components together. Additional destination storage error may be included by the caller.</param>
    /// <param name="cancellationToken">Cancels source extraction and every subdivision before publishing an analysis.</param>
    /// <returns>Conservative global lower and upper raw source norms, the maximum angular bound in degrees, and work count.
    /// The norm bounds need not be tight. They describe source amplitudes, not normalized quaternions or destination amplitudes.</returns>
    /// <exception cref="ArgumentNullException">The curve is null.</exception>
    /// <exception cref="ArgumentOutOfRangeException">The component error is negative or nonfinite.</exception>
    /// <exception cref="NotSupportedException">The source is not four-dimensional, reaches or approaches zero, or the
    /// angular, depth or total work bound cannot be certified. No partial admission is returned.</exception>
    /// <exception cref="OperationCanceledException">The operation was canceled.</exception>
    public static (double MinimumNorm, double MaximumNorm, double MaximumAngularErrorDegrees, int ProofNodeCount)
        Analyze(SceneBSplineCurve curve, double absoluteComponentError, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        ArgumentNullException.ThrowIfNull(curve);
        if (!double.IsFinite(absoluteComponentError) || absoluteComponentError < 0)
            throw new ArgumentOutOfRangeException(nameof(absoluteComponentError));
        if (curve.ComponentCount != 4)
            throw new NotSupportedException("Quaternion component admission requires four source components.");
        var spans = curve.ControlPointCount - curve.Degree;
        if (spans is < 1 or > MaximumSpans)
            throw new NotSupportedException("Quaternion component admission exceeds its source-span bound.");

        Span<double> centers = stackalloc double[16];
        Span<double> errors = stackalloc double[16];
        Span<Bounds> controls = stackalloc Bounds[16];
        var minimum = double.PositiveInfinity;
        var maximum = 0d;
        var nodes = 0;
        for (var span = 0; span < spans; span++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            SceneBSplineSegments.GetCubicBezierSpan(curve, span, centers, errors, cancellationToken);
            for (var component = 0; component < 16; component++)
                controls[component] = Bounds.Around(centers[component], errors[component]);
            var result = Visit(controls, absoluteComponentError, 0, ref nodes, cancellationToken);
            minimum = Math.Min(minimum, result.Minimum);
            maximum = Math.Max(maximum, result.Maximum);
        }
        var radians = AngularError(absoluteComponentError, minimum);
        var degrees = radians == 0 ? 0 : Up(Up(radians * 180) / Down(Math.PI));
        // The degree conversion also rounds outward; leave no slightly-over-limit reported admission.
        if (!double.IsFinite(degrees) || degrees > MaximumAngularErrorDegrees)
            throw new NotSupportedException("Raw quaternion conversion exceeds its 0.1-degree angular allowance.");
        cancellationToken.ThrowIfCancellationRequested();
        return (minimum, maximum, degrees, nodes);
    }

    /// <summary>Uses the convex hull of all component controls to certify one entire interval or subdivides it analytically.</summary>
    private static (double Minimum, double Maximum) Visit(ReadOnlySpan<Bounds> controls, double error, int depth,
        ref int nodes, CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        if (++nodes > MaximumProofNodes)
            throw new NotSupportedException("Quaternion norm certification exceeds its bounded proof work.");
        var minimum = MinimumNorm(controls);
        var maximum = MaximumNorm(controls);
        if (minimum > 0 && AngularError(error, minimum) <= AllowedRadians)
            return (minimum, maximum);

        // An endpoint cannot be removed by subdivision. Its upper norm proves that this global error
        // allowance cannot meet our conservative angular criterion, avoiding a full inconclusive tree.
        if (error > 0 && (AngularError(error, UpperNorm(controls[..4])) > AllowedRadians ||
            AngularError(error, UpperNorm(controls[12..16])) > AllowedRadians))
            throw new NotSupportedException("Raw quaternion normalization cannot certify the component error near a small source norm.");
        if (depth == MaximumDepth)
            throw new NotSupportedException("A raw quaternion spline reaches zero or its positive norm cannot be certified within the depth bound.");
        Span<Bounds> left = stackalloc Bounds[16];
        Span<Bounds> right = stackalloc Bounds[16];
        Split(controls, left, right);
        var first = Visit(left, error, depth + 1, ref nodes, token);
        var last = Visit(right, error, depth + 1, ref nodes, token);
        return (Math.Min(first.Minimum, last.Minimum), Math.Max(first.Maximum, last.Maximum));
    }

    /// <summary>Finds a lower distance from the origin to the componentwise box containing the entire Bézier convex hull.</summary>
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
        for (var point = 0; point < 4; point++) result = Math.Max(result, UpperNorm(controls.Slice(point * 4, 4)));
        return result;
    }

    /// <summary>Bounds the Euclidean norm of a four-component interval vector with outward arithmetic.</summary>
    private static double UpperNorm(ReadOnlySpan<Bounds> vector)
    {
        var squared = 0d;
        for (var component = 0; component < 4; component++)
        {
            var magnitude = Math.Max(Math.Abs(vector[component].Lower), Math.Abs(vector[component].Upper));
            squared = Up(squared + Up(magnitude * magnitude));
        }
        return Up(Math.Sqrt(squared));
    }

    /// <summary>Returns the conservative SO(3) angular bound only in the small-relative-error domain where it applies.</summary>
    private static double AngularError(double error, double minimum)
    {
        if (error == 0) return 0;
        if (!(minimum > 0)) return double.PositiveInfinity;
        var ratio = Up(error / minimum);
        return ratio < 0.5 ? Up(4 * ratio) : double.PositiveInfinity;
    }

    /// <summary>Splits all four component polynomials using midpoint de Casteljau interval arithmetic.</summary>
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
            left[component] = controls[component]; left[4 + component] = a;
            left[8 + component] = d; left[12 + component] = middle;
            right[component] = middle; right[4 + component] = e;
            right[8 + component] = c; right[12 + component] = controls[12 + component];
        }
    }

    /// <summary>Rounds a bound downward, including exact-zero intermediates whose real predecessor may be negative.</summary>
    private static double Down(double value) => Math.BitDecrement(value);
    /// <summary>Rounds upward, including zero products that may conceal an underflowed positive result.</summary>
    private static double Up(double value) => Math.BitIncrement(value);

    /// <summary>Retains the outward enclosure of one raw component through bounded midpoint subdivision.</summary>
    private readonly struct Bounds
    {
        /// <summary>Stores already enclosed finite component endpoints.</summary>
        private Bounds(double lower, double upper) { Lower = lower; Upper = upper; }
        /// <summary>The inclusive lower bound.</summary>
        internal double Lower { get; }
        /// <summary>The inclusive upper bound.</summary>
        internal double Upper { get; }
        /// <summary>Includes the source basis-conversion uncertainty and subtraction/addition rounding.</summary>
        internal static Bounds Around(double value, double error) => new(Down(value - error), Up(value + error));
        /// <summary>Encloses the exact mean of any two enclosed component values.</summary>
        internal static Bounds Midpoint(Bounds a, Bounds b) =>
            new(Down(Down(a.Lower + b.Lower) * 0.5), Up(Up(a.Upper + b.Upper) * 0.5));
    }
}
