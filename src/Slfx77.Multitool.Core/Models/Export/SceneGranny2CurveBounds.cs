// SPDX-License-Identifier: 0BSD

using Bound = Slfx77.Multitool.Core.Models.Export.SceneClockInterval;
using Domain = Slfx77.Multitool.Core.Models.Export.SceneGranny2DomainInterval;

namespace Slfx77.Multitool.Core.Models.Export;

/// <summary>Encloses qualified Granny 2 numeric and quaternion sampling without replacing source controls.</summary>
/// <remarks>
///     The interval endpoints are stored Float32 source times after any playback-clock mapping. A complete result
///     encloses every successful finite sampler output in that interval, including the actual PC24/PC53 operations
///     and explicit Float32 stores. These are runtime value ranges, not smooth derivatives or interpolation error.
///     The Defined methods additionally prove finite evaluation for every stored Float32
///     source time in the interval, and can conservatively refuse when that proof is unavailable. In particular,
///     PC24 rejects nonzero binary64-subnormal intermediates. Export admission must separately establish clocks,
///     pose finalization, hierarchy, deformation and destination error. A selector crossing must be partitioned
///     using the retained boundaries; the successful-value methods alone do not prove interior definedness.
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
        Compute(curve, startSeconds, stopSeconds, precision, destination, false, false, cancellationToken);
    }

    /// <summary>Encloses numeric sampling and proves finite evaluation at every stored Float32 time on one stable selector.</summary>
    /// <param name="curve">The immutable one-to-four-component source curve.</param>
    /// <param name="startSeconds">Finite inclusive stored source time.</param>
    /// <param name="stopSeconds">Finite inclusive stored source time, at least the start.</param>
    /// <param name="precision">The qualified PC24 or PC53 operation policy.</param>
    /// <param name="destination">At least ComponentCount slots; trailing slots remain unchanged.</param>
    /// <param name="cancellationToken">Cancels before computation and atomic publication.</param>
    /// <exception cref="ArgumentException">The destination is too short.</exception>
    /// <exception cref="ArgumentNullException">The source is null.</exception>
    /// <exception cref="ArgumentOutOfRangeException">Time or precision is outside the qualified domain.</exception>
    /// <exception cref="NotSupportedException">
    ///     A selector changes or finite evaluation cannot be proved throughout the
    ///     interval.
    /// </exception>
    /// <exception cref="ArithmeticException">Required endpoint arithmetic or a source divisor is invalid.</exception>
    /// <exception cref="OperationCanceledException">Cancellation leaves the destination unchanged.</exception>
    /// <remarks>
    ///     Uses the same graph as EncloseNumeric, including singleton windows. Conservative refusal does not
    ///     establish a source failure. This proves source evaluation, not smooth interpolation or destination error.
    ///     Costs O(log(control count) + component count) time and constant stack space.
    /// </remarks>
    public static void EncloseNumericDefined(SceneGrannyCurve curve, float startSeconds, float stopSeconds,
        SceneGranny2Precision precision, Span<Bound> destination, CancellationToken cancellationToken = default)
    {
        Compute(curve, startSeconds, stopSeconds, precision, destination, false, true, cancellationToken);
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
        Compute(curve, startSeconds, stopSeconds, precision, destination, true, false, cancellationToken);
    }

    /// <summary>Encloses quaternion sampling and proves finite evaluation at every stored Float32 time on one stable selector.</summary>
    /// <param name="curve">The immutable four-component XYZW source.</param>
    /// <param name="startSeconds">Finite inclusive stored source time.</param>
    /// <param name="stopSeconds">Finite inclusive stored source time, at least the start.</param>
    /// <param name="precision">The qualified PC24 or PC53 operation policy.</param>
    /// <param name="destination">At least four slots; trailing slots remain unchanged.</param>
    /// <param name="cancellationToken">Cancels before computation and atomic publication.</param>
    /// <exception cref="ArgumentException">The source width is not four or the destination is too short.</exception>
    /// <exception cref="ArgumentNullException">The source is null.</exception>
    /// <exception cref="ArgumentOutOfRangeException">Time or precision is outside the qualified domain.</exception>
    /// <exception cref="NotSupportedException">
    ///     A selector changes or finite evaluation cannot be proved throughout the
    ///     interval.
    /// </exception>
    /// <exception cref="ArithmeticException">Required endpoint arithmetic or a source divisor is invalid.</exception>
    /// <exception cref="OperationCanceledException">Cancellation leaves the destination unchanged.</exception>
    /// <remarks>
    ///     Uses the same graph as EncloseQuaternion, including retained register W and singleton windows.
    ///     Conservative refusal does not establish a source failure. This excludes later pose accumulation and
    ///     smooth interpolation or destination error. After complete admission, narrow PC24 domains can retain
    ///     normalization correlation by visiting every eligible register tuple. Costs O(log(control count) + K)
    ///     time for K at most 256 and constant stack space; no tuple storage survives the call.
    /// </remarks>
    public static void EncloseQuaternionDefined(SceneGrannyCurve curve, float startSeconds, float stopSeconds,
        SceneGranny2Precision precision, Span<Bound> destination, CancellationToken cancellationToken = default)
    {
        Compute(curve, startSeconds, stopSeconds, precision, destination, true, true, cancellationToken);
    }

    /// <summary>Returns a bounded source-time partition retaining exact knots and their Float32 successors.</summary>
    /// <param name="curve">The unchanged numeric or quaternion source.</param>
    /// <param name="startSeconds">Finite inclusive stored source time.</param>
    /// <param name="stopSeconds">Finite inclusive stored source time, at least the start.</param>
    /// <param name="precision">The explicit qualified operation policy.</param>
    /// <param name="cancellationToken">Cancels distinct-knot traversal and publication.</param>
    /// <returns>
    ///     Sorted unique endpoints and in-window knot/successor pairs; an adjacent crossing still needs discrete
    ///     treatment.
    /// </returns>
    /// <exception cref="ArgumentNullException">The source is null.</exception>
    /// <exception cref="ArgumentOutOfRangeException">The domain or precision is invalid.</exception>
    /// <exception cref="NotSupportedException">The complete partition exceeds the existing conversion key budget.</exception>
    /// <exception cref="OperationCanceledException">No partial partition is returned.</exception>
    /// <remarks>
    ///     Visits distinct knots with logarithmic jumps over duplicate runs. Costs O(B log(N) + B log(B))
    ///     time and O(B) space for N source controls and at most MaximumKeys returned boundaries.
    /// </remarks>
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

    /// <summary>Runs the shared ordered sampler graph with optional proof of every enclosed arithmetic operation.</summary>
    private static void Compute(SceneGrannyCurve curve, float start, float stop, SceneGranny2Precision precision,
        Span<Bound> destination, bool quaternion, bool requireDefinedDomain, CancellationToken token)
    {
        var selected = Validate(curve, start, stop, precision, destination.Length, quaternion, token);
        Span<Domain> result = stackalloc Domain[4];
        if (curve.ControlPointCount == 1 || curve.Degree == 0)
        {
            Copy(curve, selected, result);
        }
        else
        {
            Span<float> controls = stackalloc float[12];
            if (quaternion)
            {
                SceneGranny2QuaternionSampler.Gather(curve, selected, controls,
                    new SceneGrannyCurveArithmetic(precision == SceneGranny2Precision.Pc24));
            }
            else
            {
                for (var control = 0; control <= curve.Degree; control++)
                {
                    var offset = Math.Max(0, selected - curve.Degree + control) * curve.ComponentCount;
                    for (var lane = 0; lane < curve.ComponentCount; lane++)
                    {
                        controls[control * curve.ComponentCount + lane] = curve.ControlPoints[offset + lane];
                    }
                }
            }

            var arithmetic = new SceneGranny2DomainArithmetic(precision, requireDefinedDomain);
            Span<Domain> blended = stackalloc Domain[4];
            var weights = Blend(curve, selected, start, stop, controls, blended, arithmetic);
            for (var lane = 0; lane < curve.ComponentCount; lane++)
            {
                result[lane] = SceneGranny2DomainArithmetic.Store(blended[lane]);
            }

            if (start < stop)
            {
                // Run the original blend operations and stores before optional refinement.
                // Defined-domain mode checks their domain; quaternion finalization follows below.
                // Keep their grids while recovering weight correlation in non-singleton images only.
                for (var lane = 0; lane < curve.ComponentCount; lane++)
                {
                    blended[lane] = curve.Degree == 1
                        ? SceneGranny2BlendImages.Linear(blended[lane], weights.First, controls[lane],
                            controls[curve.ComponentCount + lane], precision)
                        : SceneGranny2BlendImages.Quadratic(blended[lane], weights.First, weights.Second,
                            controls[lane],
                            controls[curve.ComponentCount + lane], controls[2 * curve.ComponentCount + lane],
                            precision);
                    result[lane] = SceneGranny2DomainArithmetic.Store(blended[lane]);
                }
            }

            if (quaternion)
            {
                var norm = arithmetic.Add(arithmetic.Square(result[0]), arithmetic.Square(result[1]));
                norm = arithmetic.Add(norm, arithmetic.Square(result[2]));
                norm = arithmetic.Add(norm, arithmetic.Square(blended[3]));
                var factor = arithmetic.Multiply(arithmetic.Subtract(Domain.Exact(3), norm), Domain.Exact(.5));
                for (var lane = 0; lane < 4; lane++)
                {
                    result[lane] = SceneGranny2DomainArithmetic.Store(arithmetic.Multiply(factor, result[lane]));
                }

                if (requireDefinedDomain && start < stop)
                {
                    SceneGranny2SamplerImages.TryContract(blended, precision, result, token);
                }
            }
        }

        Span<Bound> output = stackalloc Bound[4];
        for (var lane = 0; lane < curve.ComponentCount; lane++)
        {
            output[lane] = result[lane].Range;
        }

        token.ThrowIfCancellationRequested();
        output[..curve.ComponentCount].CopyTo(destination);
    }


    /// <summary>Contracts a completely admitted quadratic pose before independently boxing its blend choices.</summary>
    /// <param name="source">The unchanged original pose track after definedness and sign admission.</param>
    /// <param name="start">Inclusive stored source time.</param>
    /// <param name="stop">Later inclusive stored source time on the same selector.</param>
    /// <param name="sampledDomain">Four complete sampler bounds from the original definedness proof.</param>
    /// <param name="original">Four admitted final pose lanes, changed only after complete optional evidence.</param>
    /// <param name="attemptedTuples">Whether the optional image spent native tuple work, including before late refusal.</param>
    /// <param name="token">Cancels original blend evaluation, each cell and each native tuple.</param>
    /// <returns>Whether the bounded complete-domain refinement succeeded.</returns>
    /// <remarks>Original controls are only read; unavailable optional evidence leaves the admitted pose unchanged.</remarks>
    internal static bool TryContractRoundedBlendPose(SceneGranny2SrtCurve source, float start, float stop,
        ReadOnlySpan<Bound> sampledDomain, Span<Bound> original, out bool attemptedTuples, CancellationToken token)
    {
        attemptedTuples = false;
        token.ThrowIfCancellationRequested();
        if (source.Rotation is not { Degree: 2, ControlPointCount: > 1 } curve || !(start < stop) ||
            source.SamplingPrecision != SceneGranny2Precision.Pc24)
        {
            return false;
        }

        try
        {
            var selected = Validate(curve, start, stop, source.SamplingPrecision, 4, true, token);
            Span<float> controls = stackalloc float[12];
            Span<Domain> blended = stackalloc Domain[4];
            SceneGranny2QuaternionSampler.Gather(curve, selected, controls, new SceneGrannyCurveArithmetic(true));
            var weights = Blend(curve, selected, start, stop, controls, blended,
                new SceneGranny2DomainArithmetic(source.SamplingPrecision, true));
            return SceneGranny2BlendImages.TryContractQuaternionPose(weights.First, weights.Second, controls,
                source, sampledDomain, original, out attemptedTuples, token);
        }
        catch (NotSupportedException)
        {
            token.ThrowIfCancellationRequested();
            return false;
        }
        catch (ArithmeticException)
        {
            token.ThrowIfCancellationRequested();
            return false;
        }
    }

    /// <summary>Admits a stable selector and destination before allocating result scratch.</summary>
    private static int Validate(SceneGrannyCurve curve, float start, float stop, SceneGranny2Precision precision,
        int capacity, bool quaternion, CancellationToken token)
    {
        var selected = ValidateDomain(curve, start, stop, precision, token);
        if (quaternion && curve.ComponentCount != 4)
        {
            throw new ArgumentException("A quaternion enclosure requires four components.", nameof(curve));
        }

        if (capacity < curve.ComponentCount)
        {
            throw new ArgumentException("The enclosure destination is too short.", nameof(capacity));
        }

        if (selected != SceneGranny2CurveWindow.Select(curve, stop, precision))
        {
            throw new NotSupportedException(
                "A Granny 2 enclosure crosses an original selector; partition at the knot and its Float32 successor.");
        }

        return selected;
    }

    /// <summary>Checks both stored-time endpoints without assuming generic Granny knot or duration semantics.</summary>
    private static int ValidateDomain(SceneGrannyCurve curve, float start, float stop, SceneGranny2Precision precision,
        CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        ArgumentNullException.ThrowIfNull(curve);
        if (!float.IsFinite(stop) || stop < start)
        {
            throw new ArgumentOutOfRangeException(nameof(stop));
        }

        var selected = SceneGranny2CurveWindow.Select(curve, start, precision);
        _ = SceneGranny2CurveWindow.Select(curve, stop, precision);
        return selected;
    }

    /// <summary>Copies a native held control without normalization or rounding.</summary>
    private static void Copy(SceneGrannyCurve curve, int selected, Span<Domain> destination)
    {
        for (var lane = 0; lane < curve.ComponentCount; lane++)
        {
            destination[lane] = Domain.Exact(curve.ControlPoints[selected * curve.ComponentCount + lane]);
        }
    }

    /// <summary>Encloses the ordered raw blend before its numeric store or quaternion normalization.</summary>
    /// <returns>The actual rounded fraction, or the actual mix and final weights, for optional correlation refinement.</returns>
    private static (Domain First, Domain Second) Blend(SceneGrannyCurve curve, int selected, float start, float stop,
        ReadOnlySpan<float> controls, Span<Domain> result, SceneGranny2DomainArithmetic arithmetic)
    {
        var time = Domain.StoredRange(start, stop);
        var previous = Domain.Exact(curve.Times[selected - 1]);
        var current = Domain.Exact(curve.Times[selected]);
        var divisor = arithmetic.Subtract(current, previous);
        // A zero original divisor is a source error, not an interval uncertainty.
        if (!(divisor.Low > 0))
        {
            throw new ArithmeticException("Granny 2 source requires a positive knot divisor.");
        }

        if (curve.Degree == 1)
        {
            var amount = arithmetic.Divide(arithmetic.Subtract(time, previous), divisor);
            var inverse = arithmetic.Subtract(Domain.Exact(1), amount);
            for (var lane = 0; lane < curve.ComponentCount; lane++)
            {
                result[lane] = arithmetic.Add(arithmetic.Multiply(inverse, Domain.Exact(controls[lane])),
                    arithmetic.Multiply(amount, Domain.Exact(controls[curve.ComponentCount + lane])));
            }

            return (amount, default);
        }

        var earlier = Domain.Exact(curve.Times[Math.Max(0, selected - 2)]);
        var next = Domain.Exact(curve.Times[Math.Min(curve.ControlPointCount - 1, selected + 1)]);
        var delta = SceneGranny2DomainArithmetic.Store(arithmetic.Subtract(time, previous));
        var u = SceneGranny2DomainArithmetic.Store(arithmetic.Divide(delta, divisor));
        var v = arithmetic.Divide(arithmetic.Subtract(time, earlier), arithmetic.Subtract(current, earlier));
        var mix = SceneGranny2DomainArithmetic.Store(arithmetic.Subtract(arithmetic.Add(u, v),
            arithmetic.Multiply(v, u)));
        var final = arithmetic.Multiply(arithmetic.Divide(delta, arithmetic.Subtract(next, previous)), u);
        var first = arithmetic.Subtract(Domain.Exact(1), mix);
        var second = arithmetic.Subtract(mix, final);
        for (var lane = 0; lane < curve.ComponentCount; lane++)
        {
            result[lane] = arithmetic.Add(arithmetic.Add(arithmetic.Multiply(first, Domain.Exact(controls[lane])),
                    arithmetic.Multiply(second, Domain.Exact(controls[curve.ComponentCount + lane]))),
                arithmetic.Multiply(final, Domain.Exact(controls[2 * curve.ComponentCount + lane])));
        }

        return (mix, final);
    }

    /// <summary>Finds the first later knot with logarithmic work even when duplicate runs are large.</summary>
    private static int After(IReadOnlyList<float> times, float value)
    {
        var lower = 0;
        var upper = times.Count;
        while (lower < upper)
        {
            var middle = lower + (upper - lower) / 2;
            if (times[middle] <= value)
            {
                lower = middle + 1;
            }
            else
            {
                upper = middle;
            }
        }

        return lower;
    }

    /// <summary>Adds an in-window finite value only after admitting its bounded set allocation.</summary>
    private static void Include(SortedSet<float> values, float value, float start, float stop)
    {
        if (!float.IsFinite(value) || value < start || value > stop || values.Contains(value))
        {
            return;
        }

        if (values.Count >= SceneMatrixComponentConversion.MaximumKeys)
        {
            throw new NotSupportedException("The Granny 2 selector partition exceeds the conversion key budget.");
        }

        values.Add(value);
    }
}
