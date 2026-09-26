// SPDX-License-Identifier: 0BSD
using System.Globalization;
using System.Text.Json.Nodes;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Models.Export;

namespace Slfx77.Multitool.Media.Models;

/// <summary>Lowers source B-splines through analytic spans with explicit continuous precision bounds.</summary>
internal static class ModelGltfBSpline
{
    /// <summary>Admits derived curves before allocation, retaining source-indexed precision or failure evidence.</summary>
    internal static ModelFidelityRow Plan(SceneTransformTrack track, int clipIndex, int trackIndex,
        double outputFactor, ModelGltfSplineBudget splineBudget, List<string> limitations, CancellationToken token)
    {
        var target = new SceneElementRef(SceneElementKind.Animation, clipIndex);
        var feature = "animation/transform-tracks/" + trackIndex.ToString(CultureInfo.InvariantCulture) + "/spline";
        try
        {
            var curve = track.Spline!;
            double error;
            int keyCount;
            ModelFidelityBounds bounds;
            string handling;
            if (track.Property == SceneTransformProperty.Rotation)
            {
                var analysis = ModelGltfQuaternionSpline.Analyze(curve, token);
                if (!analysis.IsSupported) throw new NotSupportedException(analysis.Reason ?? "Spline rotation conversion has no supported continuous error bound.");
                error = analysis.MaximumErrorDegrees;
                keyCount = analysis.KeyCount;
                bounds = new("normalized spline rotation", "degrees", 0.1, error);
                handling = "Component-normalized source rotations become bounded adaptive spherical keys (STEP for degree zero). No source control is normalized or replaced.";
            }
            else
            {
                var analysis = AnalyzeNumeric(curve, token);
                keyCount = analysis.KeyCount;
                var translation = track.Property == SceneTransformProperty.Translation;
                error = translation ? UpperProduct(analysis.Error, outputFactor) : UpperQuotient(analysis.Error, analysis.Magnitude);
                bounds = translation ? new("local spline translation after output-unit scale", "meters", 0.0005, error)
                    : new("local spline scale components / max(1, largest absolute analytic Bezier control component)", "ratio", 0.000001, error);
                handling = "Analytic knot spans become STEP, LINEAR or CUBICSPLINE keys. The continuous Bernstein bound includes value/derivative precision and rational-knot time displacement. The local-component bound excludes amplification by parent transforms or geometry.";
            }
            if (!bounds.IsWithinLimit) throw new NotSupportedException("Spline conversion exceeds its declared local-component precision bound.");
            splineBudget.Reserve(keyCount);
#pragma warning disable S1244 // Exact zero distinguishes algebraically unchanged output from a declared nonzero precision bound.
            return new(target, feature, error == 0 ? ModelFidelityOutcome.Converted : ModelFidelityOutcome.Approximated,
                "animation.bspline-converted", handling + " Only the bounded source descriptor remains in GLB metadata; exact controls remain in the source document and exact dump.", bounds);
#pragma warning restore S1244
        }
        catch (Exception exception) when (exception is NotSupportedException or ArithmeticException or InvalidDataException)
        {
            limitations.Add(exception.Message);
            return new(target, feature, ModelFidelityOutcome.Degraded, "animation.bspline-unrepresentable", exception.Message);
        }
    }

    /// <summary>Allocates only the admitted derived keys and leaves source controls and their encoding unchanged.</summary>
    internal static SceneTransformTrack Lower(SceneTransformTrack track, CancellationToken token)
    {
        var curve = track.Spline!;
        if (track.Property == SceneTransformProperty.Rotation)
        {
            var result = ModelGltfQuaternionSpline.Emit(curve, token);
            return new(track.NodeIndex, track.Property, result.Times, result.Values, result.Interpolation);
        }
        var numeric = LowerNumeric(curve, token);
        return new(track.NodeIndex, track.Property, numeric.Times, numeric.Values, numeric.Interpolation);
    }

    /// <summary>Counts numeric keys and bounds their continuous absolute Euclidean error without allocating output buffers.</summary>
    /// <param name="curve">One through four unnormalized numeric components over a finite increasing signed source domain.</param>
    /// <param name="token">Cancels before admission and during the constant-scratch analytic span traversal.</param>
    /// <returns>The absolute conversion error, conservative relative-error denominator and exact derived key count.</returns>
    /// <remarks>Magnitude is at least one and uses lower bounds on absolute analytic Bezier control components,
    /// retaining the transform scale precision convention. All widths, including four, remain numeric:
    /// quaternion normalization and sign handling belong exclusively to the rotation conversion path.</remarks>
    /// <exception cref="NotSupportedException">The key-count, Float32 value or timeline domain cannot be represented.</exception>
    internal static (double Error, double Magnitude, int KeyCount) AnalyzeNumeric(SceneBSplineCurve curve, CancellationToken token)
    {
        var count = NumericKeyCount(curve, token);
        var analysis = Traverse(curve, null, null, token);
        return (analysis.Error, analysis.Magnitude, count);
    }

    /// <summary>Emits numeric STEP, LINEAR or CUBICSPLINE keys using the same analytic traversal as numeric admission.</summary>
    /// <param name="curve">One through four unchanged source components; signed times remain available to a later clock stage.</param>
    /// <param name="token">Cancels before allocation and during construction of unpublished output.</param>
    /// <returns>Owned key times and numeric components with STEP for degree zero, LINEAR for one, and CUBICSPLINE otherwise.</returns>
    /// <remarks>Key count and flattened value extent are checked before either output buffer is allocated.
    /// Four-component values are never normalized or hemisphere-adjusted.</remarks>
    /// <exception cref="NotSupportedException">The key-count, Float32 value or timeline domain cannot be represented.</exception>
    /// <exception cref="OverflowException">The flattened derived value extent exceeds the managed array domain.</exception>
    internal static (float[] Times, float[] Values, SceneInterpolation Interpolation) LowerNumeric(
        SceneBSplineCurve curve, CancellationToken token)
    {
        var count = NumericKeyCount(curve, token);
        var valueCount = checked(count * curve.ComponentCount * (curve.Degree >= 2 ? 3 : 1));
        token.ThrowIfCancellationRequested();
        var times = new float[count];
        var values = new float[valueCount];
        Traverse(curve, times, values, token);
        return (times, values, curve.Degree switch
        {
            0 => SceneInterpolation.Step, 1 => SceneInterpolation.Linear, _ => SceneInterpolation.CubicSpline
        });
    }

    /// <summary>Checks the shared derived-key budget and signed timeline before traversal or output allocation.</summary>
    private static int NumericKeyCount(SceneBSplineCurve curve, CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        ArgumentNullException.ThrowIfNull(curve);
        ModelGltfSplineTimeline.RequireDomain(curve);
        var count = checked(curve.ControlPointCount - curve.Degree + 1);
        if (count < 2 || count > ModelGltfSplineBudget.MaximumKeys)
            throw new NotSupportedException("Numeric spline conversion exceeds the supported key-count domain.");
        return count;
    }

    /// <summary>Retains bounded source representation metadata without copying a second control-point payload into GLB.</summary>
    internal static JsonObject Descriptor(SceneBSplineCurve curve) => new()
    {
        ["degree"] = curve.Degree, ["componentCount"] = curve.ComponentCount,
        ["controlPointCount"] = curve.ControlPointCount, ["startSeconds"] = curve.StartSeconds,
        ["stopSeconds"] = curve.StopSeconds, ["isQuantized"] = curve.IsQuantized,
        ["bias"] = curve.Bias, ["multiplier"] = curve.Multiplier
    };

    /// <summary>Scans analytic spans in constant scratch space, optionally emitting the same admitted values.</summary>
    private static (double Error, double Magnitude) Traverse(SceneBSplineCurve curve, float[]? times,
        float[]? values, CancellationToken token)
    {
        ModelGltfSplineTimeline.RequireDomain(curve);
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
        var originalInterval = Math.BitDecrement(Math.BitDecrement((double)curve.StopSeconds - curve.StartSeconds) / spans);
        for (var span = 0; span < spans; span++)
        {
            token.ThrowIfCancellationRequested();
            var start = ModelGltfSplineTimeline.Time(curve, span, spans);
            var end = ModelGltfSplineTimeline.Time(curve, span + 1, spans);
            if (!float.IsFinite(start) || !float.IsFinite(end) || end <= start)
                throw new NotSupportedException("Spline knots collapse or overflow in Float32 seconds; no keys are deduplicated.");
            if (curve.Degree == 0 && (!ModelGltfSplineTimeline.IsExact(curve, start, span, spans) ||
                !ModelGltfSplineTimeline.IsExact(curve, end, span + 1, spans)))
                throw new NotSupportedException("A discontinuous spline knot is not exactly representable in Float32 seconds.");
            maximumTimeError = Math.Max(maximumTimeError, Math.Max(ModelGltfSplineTimeline.ErrorBound(curve, span, spans),
                ModelGltfSplineTimeline.ErrorBound(curve, span + 1, spans)));
            SceneBSplineSegments.GetCubicBezierSpan(curve, span, points, errors, token);
            if (span + 1 < spans) SceneBSplineSegments.GetCubicBezierSpan(curve, span + 1, next, token);
            else points.CopyTo(next);
            var interval = (double)end - start;
            var lastOffset = span + 1 < spans ? 0 : width * 3;
            pointErrors.Clear();
            for (var component = 0; component < width; component++)
            {
                var first = Number(points[component]);
                var last = curve.Degree == 0 ? first : Number(next[lastOffset + component]);
                var outgoing = cubic ? Derivative(points[width + component] - points[component], interval) : 0;
                var incoming = cubic ? Derivative(points[3 * width + component] - points[2 * width + component], interval) : 0;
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
                if (curve.Degree == 0) continue;
                var firstError = AddError(first, points[component], errors[component]);
                var lastError = AddError(last, points[3 * width + component], errors[3 * width + component]);
                var oneError = cubic ? TangentError(first, outgoing, interval, points[width + component], errors[width + component]) : 0;
                var twoError = cubic ? TangentError(last, -incoming, interval, points[2 * width + component], errors[2 * width + component]) : 0;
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
                        deltas[component] = Up(Up(Math.Abs(points[offset + width] - points[offset])) + Up(errors[offset] + errors[offset + width]));
                    }
                    maximumSpeed = Math.Max(maximumSpeed, UpperQuotient(UpperProduct(3, Norm(deltas[..width])), originalInterval));
                }
            }
            if (times is not null) { times[span] = start; times[span + 1] = end; }
        }
        token.ThrowIfCancellationRequested();
        return (curve.Degree == 0 ? 0 : Up(maximumShapeError + UpperProduct(maximumSpeed, maximumTimeError)), magnitude);
    }

    /// <summary>Bounds a reconstructed cubic control including arithmetic used to assess the exact emitted derivative.</summary>
    private static double TangentError(float endpoint, float tangent, double interval, double original, double sourceError)
    {
        var product = interval * tangent;
        var offset = product / 3;
        var reconstructed = endpoint + offset;
        var arithmetic = Up(UpperProduct(Ulp(interval), Math.Abs(tangent)) + Ulp(product));
        arithmetic = Up(UpperQuotient(arithmetic, 3) + Up(Ulp(offset) + Ulp(reconstructed)));
        return Up(AddError(reconstructed, original, sourceError) + arithmetic);
    }

    /// <summary>Bounds the absolute difference from one enclosed source control, rounding each error operation upward.</summary>
    private static double AddError(double output, double source, double sourceError) => Up(Up(Math.Abs(output - source)) + sourceError);

    /// <summary>Bounds a component-error vector's Euclidean norm without squaring subnormal magnitudes to zero.</summary>
    /// <param name="components">Finite nonnegative component bounds.</param>
    /// <returns>An outward-rounded norm; zero only when every component bound is exactly zero.</returns>
    private static double Norm(ReadOnlySpan<double> components)
    {
        var scale = 0d;
        foreach (var component in components) scale = Math.Max(scale, component);
#pragma warning disable S1244 // Component errors are nonnegative; only exact zero permits omitting the scaled norm.
        if (scale == 0) return 0;
#pragma warning restore S1244
        var squared = 0d;
        foreach (var component in components)
        {
            var ratio = UpperQuotient(component, scale);
            squared = Up(squared + UpperProduct(ratio, ratio));
        }
        return UpperProduct(scale, Up(Math.Sqrt(squared)));
    }

    /// <summary>Bounds the absolute magnitude of an exact source component from below for conservative relative-error division.</summary>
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
        if (!float.IsFinite(result)) throw new NotSupportedException("A spline value cannot be represented as a finite Float32 key.");
        return result;
    }

    /// <summary>Converts a normalized Bezier control difference to a finite nonvanishing Float32 derivative.</summary>
    private static float Derivative(double difference, double interval)
    {
        var value = 3 * difference / interval;
        var result = Number(value);
#pragma warning disable S1244 // These are exact representational-zero predicates, not approximate equality comparisons.
        if (value != 0 && result == 0) throw new NotSupportedException("A spline derivative underflows Float32 seconds.");
#pragma warning restore S1244
        return result;
    }

    /// <summary>Rounds a nonnegative error upward, preserving an exactly zero error.</summary>
#pragma warning disable S1244 // Exact zero error is retained; positive errors receive a conservative outward step.
    private static double Up(double value) => value == 0 ? 0 : Math.BitIncrement(value);
#pragma warning restore S1244

    /// <summary>Bounds one binary64 arithmetic rounding by the larger adjacent spacing.</summary>
    private static double Ulp(double value) => Math.Max(Math.Abs(Math.BitIncrement(value) - value), Math.Abs(value - Math.BitDecrement(value)));
}
