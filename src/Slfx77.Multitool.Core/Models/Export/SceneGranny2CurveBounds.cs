// SPDX-License-Identifier: 0BSD

using Bound = Slfx77.Multitool.Core.Models.Export.SceneClockInterval;

namespace Slfx77.Multitool.Core.Models.Export;

/// <summary>Encloses qualified Granny 2 numeric and quaternion sampling without replacing source controls.</summary>
/// <remarks>
/// The interval endpoints are stored Float32 source times after any playback-clock mapping. A complete result
/// encloses every successful finite sampler output in that interval, including the actual PC24/PC53 operations
/// and explicit Float32 stores. These are runtime value ranges, not smooth derivatives, interpolation error,
/// or proof that all interior evaluations are defined. In particular, PC24 rejects nonzero binary64-subnormal
/// intermediates. Export admission must separately establish definedness, clock, pose finalization, hierarchy,
/// deformation and destination error. A selector crossing must be partitioned using the retained boundaries.
/// </remarks>
public static class SceneGranny2CurveBounds
{
    /// <summary>Encloses the raw numeric sampler on one unchanged native selector interval.</summary>
    /// <param name="curve">The immutable one-to-four-component source curve.</param>
    /// <param name="startSeconds">Finite inclusive stored source time.</param>
    /// <param name="stopSeconds">Finite inclusive stored source time, at least the start.</param>
    /// <param name="precision">The qualified PC24 or PC53 operation policy.</param>
    /// <param name="destination">At least ComponentCount slots; trailing slots remain unchanged.</param>
    /// <param name="cancellationToken">Cancels before computation and atomic publication.</param>
    /// <exception cref="ArgumentException">The destination is too short.</exception>
    /// <exception cref="ArgumentNullException">The source is null.</exception>
    /// <exception cref="ArgumentOutOfRangeException">Time or precision is outside the qualified domain.</exception>
    /// <exception cref="NotSupportedException">The interval crosses a selector or an enclosed divisor contains zero.</exception>
    /// <exception cref="ArithmeticException">Required endpoint arithmetic or a source divisor is invalid.</exception>
    /// <exception cref="OperationCanceledException">Cancellation leaves the destination unchanged.</exception>
    /// <remarks>Costs O(log(control count) + component count) time and constant stack space.</remarks>
    public static void EncloseNumeric(SceneGrannyCurve curve, float startSeconds, float stopSeconds,
        SceneGranny2Precision precision, Span<Bound> destination, CancellationToken cancellationToken = default)
    {
        var selected = Validate(curve, startSeconds, stopSeconds, precision, destination.Length, false, cancellationToken);
        Span<Bound> result = stackalloc Bound[4];
        if (curve.ControlPointCount == 1 || curve.Degree == 0)
            Copy(curve, selected, result);
        else
        {
            Span<float> controls = stackalloc float[12];
            for (var control = 0; control <= curve.Degree; control++)
            {
                var offset = Math.Max(0, selected - curve.Degree + control) * curve.ComponentCount;
                for (var lane = 0; lane < curve.ComponentCount; lane++)
                    controls[control * curve.ComponentCount + lane] = curve.ControlPoints[offset + lane];
            }
            Blend(curve, selected, startSeconds, stopSeconds, controls, result, new SceneGranny2BoundArithmetic(precision));
            for (var lane = 0; lane < curve.ComponentCount; lane++) result[lane] = SceneGranny2BoundArithmetic.Store(result[lane]);
        }
        cancellationToken.ThrowIfCancellationRequested();
        result[..curve.ComponentCount].CopyTo(destination);
    }

    /// <summary>Encloses raw quaternion sampling, retaining boundary-only sign alignment and approximate normalization.</summary>
    /// <param name="curve">The immutable four-component XYZW source.</param>
    /// <param name="startSeconds">Finite inclusive stored source time.</param>
    /// <param name="stopSeconds">Finite inclusive stored source time, at least the start.</param>
    /// <param name="precision">The qualified PC24 or PC53 operation policy.</param>
    /// <param name="destination">At least four slots; trailing slots remain unchanged.</param>
    /// <param name="cancellationToken">Cancels before computation and atomic publication.</param>
    /// <exception cref="ArgumentException">The source width is not four or the destination is too short.</exception>
    /// <exception cref="ArgumentNullException">The source is null.</exception>
    /// <exception cref="ArgumentOutOfRangeException">Time or precision is outside the qualified domain.</exception>
    /// <exception cref="NotSupportedException">The interval crosses a selector or an enclosed divisor contains zero.</exception>
    /// <exception cref="ArithmeticException">Required endpoint arithmetic or a source divisor is invalid.</exception>
    /// <exception cref="OperationCanceledException">Cancellation leaves the destination unchanged.</exception>
    /// <remarks>Costs O(log(control count)) time and constant stack space. This excludes later pose accumulation.</remarks>
    public static void EncloseQuaternion(SceneGrannyCurve curve, float startSeconds, float stopSeconds,
        SceneGranny2Precision precision, Span<Bound> destination, CancellationToken cancellationToken = default)
    {
        var selected = Validate(curve, startSeconds, stopSeconds, precision, destination.Length, true, cancellationToken);
        Span<Bound> result = stackalloc Bound[4];
        if (curve.ControlPointCount == 1 || curve.Degree == 0)
            Copy(curve, selected, result);
        else
        {
            Span<float> controls = stackalloc float[12];
            SceneGranny2QuaternionSampler.Gather(curve, selected, controls,
                new SceneGrannyCurveArithmetic(precision == SceneGranny2Precision.Pc24));
            var arithmetic = new SceneGranny2BoundArithmetic(precision);
            Span<Bound> blended = stackalloc Bound[4];
            Blend(curve, selected, startSeconds, stopSeconds, controls, blended, arithmetic);
            for (var lane = 0; lane < 4; lane++) result[lane] = SceneGranny2BoundArithmetic.Store(blended[lane]);
            var norm = arithmetic.Add(arithmetic.Square(result[0]), arithmetic.Square(result[1]));
            norm = arithmetic.Add(norm, arithmetic.Square(result[2]));
            norm = arithmetic.Add(norm, arithmetic.Square(blended[3]));
            var factor = arithmetic.Multiply(arithmetic.Subtract(Bound.Exact(3), norm), Bound.Exact(.5));
            for (var lane = 0; lane < 4; lane++)
                result[lane] = SceneGranny2BoundArithmetic.Store(arithmetic.Multiply(factor, result[lane]));
        }
        cancellationToken.ThrowIfCancellationRequested();
        result.CopyTo(destination);
    }

    /// <summary>Returns a bounded source-time partition retaining exact knots and their Float32 successors.</summary>
    /// <param name="curve">The unchanged numeric or quaternion source.</param>
    /// <param name="startSeconds">Finite inclusive stored source time.</param>
    /// <param name="stopSeconds">Finite inclusive stored source time, at least the start.</param>
    /// <param name="precision">The explicit qualified operation policy.</param>
    /// <param name="cancellationToken">Cancels distinct-knot traversal and publication.</param>
    /// <returns>Sorted unique endpoints and in-window knot/successor pairs; an adjacent crossing still needs discrete treatment.</returns>
    /// <exception cref="ArgumentNullException">The source is null.</exception>
    /// <exception cref="ArgumentOutOfRangeException">The domain or precision is invalid.</exception>
    /// <exception cref="NotSupportedException">The complete partition exceeds the existing conversion key budget.</exception>
    /// <exception cref="OperationCanceledException">No partial partition is returned.</exception>
    /// <remarks>Visits distinct knots with logarithmic jumps over duplicate runs. Costs O(B log(N) + B log(B))
    /// time and O(B) space for N source controls and at most MaximumKeys returned boundaries.</remarks>
    public static float[] Boundaries(SceneGrannyCurve curve, float startSeconds, float stopSeconds,
        SceneGranny2Precision precision, CancellationToken cancellationToken = default)
    {
        ValidateDomain(curve, startSeconds, stopSeconds, precision, cancellationToken);
        var values = new SortedSet<float> { startSeconds, stopSeconds };
        if (curve.ControlPointCount != 1)
        {
            var index = SceneGranny2CurveWindow.Select(curve, startSeconds, precision);
            while (index < curve.ControlPointCount && curve.Times[index] <= stopSeconds)
            {
                cancellationToken.ThrowIfCancellationRequested();
                var knot = curve.Times[index];
                Include(values, knot, startSeconds, stopSeconds);
                Include(values, MathF.BitIncrement(knot), startSeconds, stopSeconds);
                index = After(curve.Times, knot);
            }
        }
        var result = values.ToArray();
        cancellationToken.ThrowIfCancellationRequested();
        return result;
    }

    /// <summary>Admits a stable selector and destination before allocating result scratch.</summary>
    private static int Validate(SceneGrannyCurve curve, float start, float stop, SceneGranny2Precision precision,
        int capacity, bool quaternion, CancellationToken token)
    {
        var selected = ValidateDomain(curve, start, stop, precision, token);
        if (quaternion && curve.ComponentCount != 4)
            throw new ArgumentException("A quaternion enclosure requires four components.", nameof(curve));
        if (capacity < curve.ComponentCount) throw new ArgumentException("The enclosure destination is too short.", nameof(capacity));
        if (selected != SceneGranny2CurveWindow.Select(curve, stop, precision))
            throw new NotSupportedException("A Granny 2 enclosure crosses an original selector; partition at the knot and its Float32 successor.");
        return selected;
    }

    /// <summary>Checks both stored-time endpoints without assuming generic Granny knot or duration semantics.</summary>
    private static int ValidateDomain(SceneGrannyCurve curve, float start, float stop, SceneGranny2Precision precision,
        CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        ArgumentNullException.ThrowIfNull(curve);
        if (!float.IsFinite(stop) || stop < start) throw new ArgumentOutOfRangeException(nameof(stop));
        var selected = SceneGranny2CurveWindow.Select(curve, start, precision);
        _ = SceneGranny2CurveWindow.Select(curve, stop, precision);
        return selected;
    }

    /// <summary>Copies a native held control without normalization or rounding.</summary>
    private static void Copy(SceneGrannyCurve curve, int selected, Span<Bound> destination)
    {
        for (var lane = 0; lane < curve.ComponentCount; lane++)
            destination[lane] = Bound.Exact(curve.ControlPoints[selected * curve.ComponentCount + lane]);
    }

    /// <summary>Encloses the ordered raw blend before its numeric store or quaternion normalization.</summary>
    private static void Blend(SceneGrannyCurve curve, int selected, float start, float stop,
        ReadOnlySpan<float> controls, Span<Bound> result, SceneGranny2BoundArithmetic arithmetic)
    {
        var time = Bound.FromBounds(start, stop);
        var previous = Bound.Exact(curve.Times[selected - 1]);
        var current = Bound.Exact(curve.Times[selected]);
        var divisor = arithmetic.Subtract(current, previous);
        // A zero original divisor is a source error, not an interval uncertainty.
        if (!(divisor.Low > 0)) throw new ArithmeticException("Granny 2 source requires a positive knot divisor.");
        if (curve.Degree == 1)
        {
            var amount = arithmetic.Divide(arithmetic.Subtract(time, previous), divisor);
            var inverse = arithmetic.Subtract(Bound.Exact(1), amount);
            for (var lane = 0; lane < curve.ComponentCount; lane++)
                result[lane] = arithmetic.Add(arithmetic.Multiply(inverse, Bound.Exact(controls[lane])),
                    arithmetic.Multiply(amount, Bound.Exact(controls[curve.ComponentCount + lane])));
            return;
        }
        var earlier = Bound.Exact(curve.Times[Math.Max(0, selected - 2)]);
        var next = Bound.Exact(curve.Times[Math.Min(curve.ControlPointCount - 1, selected + 1)]);
        var delta = SceneGranny2BoundArithmetic.Store(arithmetic.Subtract(time, previous));
        var u = SceneGranny2BoundArithmetic.Store(arithmetic.Divide(delta, divisor));
        var v = arithmetic.Divide(arithmetic.Subtract(time, earlier), arithmetic.Subtract(current, earlier));
        var mix = SceneGranny2BoundArithmetic.Store(arithmetic.Subtract(arithmetic.Add(u, v), arithmetic.Multiply(v, u)));
        var final = arithmetic.Multiply(arithmetic.Divide(delta, arithmetic.Subtract(next, previous)), u);
        var first = arithmetic.Subtract(Bound.Exact(1), mix);
        var second = arithmetic.Subtract(mix, final);
        for (var lane = 0; lane < curve.ComponentCount; lane++)
            result[lane] = arithmetic.Add(arithmetic.Add(arithmetic.Multiply(first, Bound.Exact(controls[lane])),
                    arithmetic.Multiply(second, Bound.Exact(controls[curve.ComponentCount + lane]))),
                arithmetic.Multiply(final, Bound.Exact(controls[2 * curve.ComponentCount + lane])));
    }

    /// <summary>Finds the first later knot with logarithmic work even when duplicate runs are large.</summary>
    private static int After(IReadOnlyList<float> times, float value)
    {
        var lower = 0;
        var upper = times.Count;
        while (lower < upper)
        {
            var middle = lower + (upper - lower) / 2;
            if (times[middle] <= value) lower = middle + 1;
            else upper = middle;
        }
        return lower;
    }

    /// <summary>Adds an in-window finite value only after admitting its bounded set allocation.</summary>
    private static void Include(SortedSet<float> values, float value, float start, float stop)
    {
        if (!float.IsFinite(value) || value < start || value > stop || values.Contains(value)) return;
        if (values.Count >= SceneMatrixComponentConversion.MaximumKeys)
            throw new NotSupportedException("The Granny 2 selector partition exceeds the conversion key budget.");
        values.Add(value);
    }
}
