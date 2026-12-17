// SPDX-License-Identifier: 0BSD

namespace Slfx77.Multitool.Core.Models.Export;

/// <summary>
///     Converts raw B-spline components to analytic STEP, LINEAR or CUBICSPLINE keys with continuous precision
///     bounds.
/// </summary>
/// <remarks>
///     The reference is the exact-real B-spline on the original decoded Float32 controls.
///     Bounds include analytic basis conversion, emitted Float32 values and derivatives, and rational-knot time
///     displacement.
///     Destination playback clocks, interpolation arithmetic and quaternion normalization require separate admission.
///     Signed source times and all one-through-four component amplitudes remain unchanged in meaning.
/// </remarks>
public static class SceneBSplineComponentConversion
{
    /// <summary>The maximum derived key count for one conversion; destinations may impose a smaller aggregate budget.</summary>
    public const int MaximumKeys = 2_097_152;

    /// <summary>Counts numeric keys and bounds their continuous absolute Euclidean error without allocating output buffers.</summary>
    /// <param name="curve">One through four unnormalized numeric components over a finite increasing signed source domain.</param>
    /// <param name="cancellationToken">Cancels before admission and during the constant-scratch analytic span traversal.</param>
    /// <returns>The absolute conversion error, conservative relative-error denominator and exact derived key count.</returns>
    /// <remarks>
    ///     Magnitude is at least one and uses lower bounds on absolute analytic Bezier control components,
    ///     retaining the transform scale precision convention. All widths, including four, remain numeric:
    ///     quaternion normalization and sign handling belong exclusively to the rotation conversion path.
    /// </remarks>
    /// <exception cref="ArgumentNullException">The source curve is null.</exception>
    /// <exception cref="OperationCanceledException">
    ///     Conversion is canceled; the source is unchanged and no partial output is
    ///     published.
    /// </exception>
    /// <exception cref="NotSupportedException">The key-count, Float32 value or timeline domain cannot be represented.</exception>
    public static (double Error, double Magnitude, int KeyCount) Analyze(SceneBSplineCurve curve,
        CancellationToken cancellationToken = default)
    {
        var count = NumericKeyCount(curve, cancellationToken);
        var analysis = Traverse(curve, null, null, cancellationToken);
        return (analysis.Error, analysis.Magnitude, count);
    }

    /// <summary>Emits numeric STEP, LINEAR or CUBICSPLINE keys using the same analytic traversal as numeric admission.</summary>
    /// <param name="curve">One through four unchanged source components; signed times remain available to a later clock stage.</param>
    /// <param name="cancellationToken">Cancels before allocation and during construction of unpublished output.</param>
    /// <returns>Owned key times and numeric components with STEP for degree zero, LINEAR for one, and CUBICSPLINE otherwise.</returns>
    /// <remarks>
    ///     Key count and flattened value extent are checked before either output buffer is allocated.
    ///     Four-component values are never normalized or hemisphere-adjusted.
    /// </remarks>
    /// <exception cref="ArgumentNullException">The source curve is null.</exception>
    /// <exception cref="OperationCanceledException">
    ///     Conversion is canceled; the source is unchanged and no partial output is
    ///     published.
    /// </exception>
    /// <exception cref="NotSupportedException">The key-count, Float32 value or timeline domain cannot be represented.</exception>
    /// <exception cref="OverflowException">The flattened derived value extent exceeds the managed array domain.</exception>
    public static (float[] Times, float[] Values, SceneInterpolation Interpolation) Lower(
        SceneBSplineCurve curve, CancellationToken cancellationToken = default)
    {
        var count = NumericKeyCount(curve, cancellationToken);
        var valueCount = checked(count * curve.ComponentCount * (curve.Degree >= 2 ? 3 : 1));
        cancellationToken.ThrowIfCancellationRequested();
        var times = new float[count];
        var values = new float[valueCount];
        Traverse(curve, times, values, cancellationToken);
        return (times, values, curve.Degree switch
        {
            0 => SceneInterpolation.Step, 1 => SceneInterpolation.Linear, _ => SceneInterpolation.CubicSpline
        });
    }

    /// <summary>Checks the shared derived-key budget and signed timeline before traversal or output allocation.</summary>
    private static int NumericKeyCount(SceneBSplineCurve curve, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        ArgumentNullException.ThrowIfNull(curve);
        SceneBSplineTimeline.RequireDomain(curve);
        var count = checked(curve.ControlPointCount - curve.Degree + 1);
        if (count < 2 || count > MaximumKeys)
        {
            throw new NotSupportedException("Numeric spline conversion exceeds the supported key-count domain.");
        }

        return count;
    }

    /// <summary>Scans analytic spans in constant scratch space, optionally emitting the same admitted values.</summary>
    private static (double Error, double Magnitude) Traverse(SceneBSplineCurve curve, float[]? times,
        float[]? values, CancellationToken cancellationToken)
    {
        SceneBSplineTimeline.RequireDomain(curve);
        var spans = curve.ControlPointCount - curve.Degree;
        var width = curve.ComponentCount;
        var cubic = curve.Degree >= 2;
        Span<double> points = stackalloc double[16];
        Span<double> errors = stackalloc double[16];
        Span<double> next = stackalloc double[16];
        Span<double> pointErrors = stackalloc double[16];
        Span<double> deltas = stackalloc double[4];
        var maximumShapeError = 0d;
        var maximumTimeError = 0d;
        var maximumSpeed = 0d;
        var magnitude = 1d;
        var originalInterval =
            Math.BitDecrement(Math.BitDecrement((double)curve.StopSeconds - curve.StartSeconds) / spans);
        for (var span = 0; span < spans; span++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var start = SceneBSplineTimeline.Time(curve, span, spans);
            var end = SceneBSplineTimeline.Time(curve, span + 1, spans);
            if (!float.IsFinite(start) || !float.IsFinite(end) || end <= start)
            {
                throw new NotSupportedException(
                    "Spline knots collapse or overflow in Float32 seconds; no keys are deduplicated.");
            }

            if (curve.Degree == 0 && (!SceneBSplineTimeline.IsExact(curve, start, span, spans) ||
                                      !SceneBSplineTimeline.IsExact(curve, end, span + 1, spans)))
            {
                throw new NotSupportedException(
                    "A discontinuous spline knot is not exactly representable in Float32 seconds.");
            }

            maximumTimeError = Math.Max(maximumTimeError, Math.Max(SceneBSplineTimeline.ErrorBound(curve, span, spans),
                SceneBSplineTimeline.ErrorBound(curve, span + 1, spans)));
            SceneBSplineSegments.GetCubicBezierSpan(curve, span, points, errors, cancellationToken);
            if (span + 1 < spans)
            {
                SceneBSplineSegments.GetCubicBezierSpan(curve, span + 1, next, cancellationToken);
            }
            else
            {
                points.CopyTo(next);
            }

            var interval = (double)end - start;
            var lastOffset = span + 1 < spans ? 0 : width * 3;
            pointErrors.Clear();
            for (var component = 0; component < width; component++)
            {
                var first = Number(points[component]);
                var last = curve.Degree == 0 ? first : Number(next[lastOffset + component]);
                var outgoing = cubic ? Derivative(points[width + component] - points[component], interval) : 0;
                var incoming = cubic
                    ? Derivative(points[3 * width + component] - points[2 * width + component], interval)
                    : 0;
                if (values is not null)
                {
                    var stride = cubic ? width * 3 : width;
                    values[span * stride + (cubic ? width : 0) + component] = first;
                    values[(span + 1) * stride + (cubic ? width : 0) + component] = last;
                    if (cubic)
                    {
                        values[span * stride + 2 * width + component] = outgoing;
                        values[(span + 1) * stride + component] = incoming;
                    }
                }

                if (curve.Degree == 0)
                {
                    continue;
                }

                var firstError = AddError(first, points[component], errors[component]);
                var lastError = AddError(last, points[3 * width + component], errors[3 * width + component]);
                var oneError = cubic
                    ? TangentError(first, outgoing, interval, points[width + component], errors[width + component])
                    : 0;
                var twoError = cubic
                    ? TangentError(last, -incoming, interval, points[2 * width + component],
                        errors[2 * width + component])
                    : 0;
                pointErrors[component] = firstError;
                pointErrors[width + component] = oneError;
                pointErrors[2 * width + component] = twoError;
                pointErrors[3 * width + component] = lastError;
            }

            if (curve.Degree != 0)
            {
                for (var point = 0; point < 4; point++)
                {
                    maximumShapeError = Math.Max(maximumShapeError, Norm(pointErrors.Slice(point * width, width)));
                    for (var component = 0; component < width; component++)
                    {
                        var offset = point * width + component;
                        // A lower bound in the denominator keeps the claimed relative-error bound conservative.
                        magnitude = Math.Max(magnitude, LowerAbsolute(points[offset], errors[offset]));
                    }
                }

                for (var point = 0; point < 3; point++)
                {
                    for (var component = 0; component < width; component++)
                    {
                        var offset = point * width + component;
                        deltas[component] = Up(Up(Math.Abs(points[offset + width] - points[offset])) +
                                               Up(errors[offset] + errors[offset + width]));
                    }

                    maximumSpeed = Math.Max(maximumSpeed,
                        UpperQuotient(UpperProduct(3, Norm(deltas[..width])), originalInterval));
                }
            }

            if (times is not null)
            {
                times[span] = start;
                times[span + 1] = end;
            }
        }

        cancellationToken.ThrowIfCancellationRequested();
        return (curve.Degree == 0 ? 0 : Up(maximumShapeError + UpperProduct(maximumSpeed, maximumTimeError)),
            magnitude);
    }

    /// <summary>Bounds a reconstructed cubic control including arithmetic used to assess the exact emitted derivative.</summary>
    private static double TangentError(float endpoint, float tangent, double interval, double original,
        double sourceError)
    {
        var product = interval * tangent;
        var offset = product / 3;
        var reconstructed = endpoint + offset;
        var arithmetic = Up(UpperProduct(Ulp(interval), Math.Abs(tangent)) + Ulp(product));
        arithmetic = Up(UpperQuotient(arithmetic, 3) + Up(Ulp(offset) + Ulp(reconstructed)));
        return Up(AddError(reconstructed, original, sourceError) + arithmetic);
    }

    /// <summary>Bounds the absolute difference from one enclosed source control, rounding each error operation upward.</summary>
    private static double AddError(double output, double source, double sourceError)
    {
        return Up(Up(Math.Abs(output - source)) + sourceError);
    }

    /// <summary>Bounds a component-error vector's Euclidean norm without squaring subnormal magnitudes to zero.</summary>
    /// <param name="components">Finite nonnegative component bounds.</param>
    /// <returns>An outward-rounded norm; zero only when every component bound is exactly zero.</returns>
    private static double Norm(ReadOnlySpan<double> components)
    {
        var scale = 0d;
        foreach (var component in components)
        {
            scale = Math.Max(scale, component);
        }
#pragma warning disable S1244 // Component errors are nonnegative; only exact zero permits omitting the scaled norm.
        if (scale == 0)
        {
            return 0;
        }
#pragma warning restore S1244
        var squared = 0d;
        foreach (var component in components)
        {
            var ratio = UpperQuotient(component, scale);
            squared = Up(squared + UpperProduct(ratio, ratio));
        }

        return UpperProduct(scale, Up(Math.Sqrt(squared)));
    }

    /// <summary>
    ///     Bounds the absolute magnitude of an exact source component from below for conservative relative-error
    ///     division.
    /// </summary>
    /// <param name="center">The extracted finite component center.</param>
    /// <param name="error">Its conservative nonnegative absolute error.</param>
    /// <returns>A nonnegative lower bound; uncertain sign yields zero.</returns>
    private static double LowerAbsolute(double center, double error)
    {
        var difference = Math.Abs(center) - error;
        return difference <= 0 ? 0 : Math.Max(0, Math.BitDecrement(difference));
    }

    /// <summary>Rounds a nonnegative product upward even when a nonzero exact result underflows to double zero.</summary>
    /// <param name="left">The first nonnegative factor.</param>
    /// <param name="right">The second nonnegative factor.</param>
    /// <returns>Zero for an exact zero factor, otherwise a strictly positive upper enclosure.</returns>
#pragma warning disable S1244 // Exact zero factors have an exact zero product; all nonzero factors require an outward step even after underflow.
    private static double UpperProduct(double left, double right) =>
        left == 0 || right == 0 ? 0 : Math.BitIncrement(left * right);
#pragma warning restore S1244

    /// <summary>Rounds a nonnegative quotient upward without losing a nonzero subnormal result.</summary>
    /// <param name="numerator">The nonnegative numerator.</param>
    /// <param name="denominator">The finite strictly positive denominator.</param>
    /// <returns>Zero for a zero numerator, otherwise a strictly positive upper enclosure.</returns>
#pragma warning disable S1244 // Exact zero is preserved; a nonzero numerator must never lose its bound through representational underflow.
    private static double UpperQuotient(double numerator, double denominator) =>
        numerator == 0 ? 0 : Math.BitIncrement(numerator / denominator);
#pragma warning restore S1244

    /// <summary>Returns one finite Float32 key without silently overflowing its source value.</summary>
    private static float Number(double value)
    {
        var result = (float)value;
        if (!float.IsFinite(result))
        {
            throw new NotSupportedException("A spline value cannot be represented as a finite Float32 key.");
        }

        return result;
    }

    /// <summary>Converts a normalized Bezier control difference to a finite nonvanishing Float32 derivative.</summary>
    private static float Derivative(double difference, double interval)
    {
        var value = 3 * difference / interval;
        var result = Number(value);
#pragma warning disable S1244 // These are exact representational-zero predicates, not approximate equality comparisons.
        if (value != 0 && result == 0)
        {
            throw new NotSupportedException("A spline derivative underflows Float32 seconds.");
        }
#pragma warning restore S1244
        return result;
    }

    /// <summary>Rounds a nonnegative error upward, preserving an exactly zero error.</summary>
#pragma warning disable S1244 // Exact zero error is retained; positive errors receive a conservative outward step.
    private static double Up(double value) => value == 0 ? 0 : Math.BitIncrement(value);
#pragma warning restore S1244

    /// <summary>Bounds one binary64 arithmetic rounding by the larger adjacent spacing.</summary>
    private static double Ulp(double value)
    {
        return Math.Max(Math.Abs(Math.BitIncrement(value) - value), Math.Abs(value - Math.BitDecrement(value)));
    }
}
