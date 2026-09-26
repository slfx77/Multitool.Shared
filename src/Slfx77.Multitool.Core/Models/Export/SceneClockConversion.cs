// SPDX-License-Identifier: 0BSD
namespace Slfx77.Multitool.Core.Models.Export;

/// <summary>Retimes numeric source channels through composed controller clocks without changing their source data.</summary>
/// <remarks>Interpolation, normalized angular error and destination unit-knot requirements are independent policies.
/// Clock partitioning preserves the intermediate Float32 result between outer and inner maps. Admission covers
/// channel-sensitive clock arithmetic and separate key-time displacement; destination storage and playback arithmetic
/// remain the caller's responsibility. Work and numeric scratch are bounded before width-sized arrays are allocated.</remarks>
public static class SceneClockConversion
{
    /// <summary>Maximum displacement of an emitted key from its mapped time, in output Float32 ULP.</summary>
    public const double MaximumKeyTimeErrorUlp = 2;
    /// <summary>Unit-length tolerance for destinations that require normalized inserted cubic quaternion knots.</summary>
    public const double UnitTolerance = 1e-6;
    /// <summary>Maximum number of generated keys and intermediate clock pieces.</summary>
    public const int MaximumKeys = 2_097_152;
    /// <summary>Default bound on intermediate and final numeric key arrays, excluding runtime object overhead.</summary>
    public const long MaximumNumericBytes = 128L * 1024 * 1024;

    /// <summary>Admits clock arithmetic against analytic curve sensitivity before emitting its keys.</summary>
    /// <param name="times">Strictly increasing lowered source times.</param>
    /// <param name="values">Values in the lowered channel layout.</param>
    /// <param name="width">Number of components per key value.</param>
    /// <param name="interpolation">LINEAR, STEP or CUBICSPLINE.</param>
    /// <param name="sphericalRotation">Use shortest-path spherical LINEAR interpolation instead of component interpolation.</param>
    /// <param name="angularRotation">Measure normalized quaternion angular error; independent of raw component interpolation.</param>
    /// <param name="requireUnitRotationKeys">Require newly inserted cubic quaternion values to be unit length.</param>
    /// <param name="clipClock">The outer source clock, or identity.</param>
    /// <param name="trackClock">The inner source clock, or identity.</param>
    /// <param name="window">The admitted clip output window and repeat policy.</param>
    /// <param name="precision">The channel domain and its remaining conversion allowance.</param>
    /// <param name="token">Cancels bounds, partitioning and emission.</param>
    /// <param name="maximumKeys">Caps both clock partitioning and derived emission before key arrays are allocated.</param>
    /// <param name="maximumNumericBytes">Caps intermediate and final numeric arrays; object overhead is not included.</param>
    /// <returns>Output keys, independent key-time error, output interpolation and clock-induced value error.</returns>
    /// <exception cref="ArgumentException">A source or policy argument is malformed.</exception>
    /// <exception cref="NotSupportedException">The error, work, numeric storage or destination knot policy cannot be satisfied.</exception>
    /// <exception cref="OperationCanceledException">Validation, partitioning or emission is canceled.</exception>
    public static (float[] Times, float[] Values, double ErrorUlp, SceneInterpolation Interpolation, double ValueError)
        RetimeKeys(IReadOnlyList<float> times, IReadOnlyList<float> values, int width,
        SceneInterpolation interpolation, bool sphericalRotation, bool angularRotation, bool requireUnitRotationKeys,
        SceneAnimationClock? clipClock, SceneAnimationClock? trackClock,
        (double Seconds, bool Repeats, bool Commensurate) window, SceneClockPrecision precision, CancellationToken token,
        int maximumKeys = MaximumKeys, long maximumNumericBytes = MaximumNumericBytes)
    {
        var result = RetimeCore(times, values, width, interpolation, null, false, sphericalRotation, angularRotation,
            requireUnitRotationKeys, clipClock, trackClock, window, precision, maximumKeys, maximumNumericBytes, token);
        return (result.Times, result.Values, result.ErrorUlp, result.Interpolation, result.ValueError);
    }

    /// <summary>Retimes cubic payloads with independent LINEAR interval overrides and retains destination bridge policies.</summary>
    /// <param name="times">Strictly increasing signed source times.</param>
    /// <param name="values">Key-major values or cubic in/value/out tuples; overrides never change this layout.</param>
    /// <param name="width">The component width, including sixteen for raw matrices.</param>
    /// <param name="interpolation">Uniform payload layout and default interpolation.</param>
    /// <param name="segmentInterpolations">Optional Times.Count-1 LINEAR/CUBICSPLINE policies for a cubic layout.</param>
    /// <param name="sphericalRotation">Use spherical evaluation on LINEAR rotation intervals.</param>
    /// <param name="angularRotation">Measure quaternion angular rather than ordinary component error.</param>
    /// <param name="requireUnitRotationKeys">Require inserted cubic quaternion knots to be unit length.</param>
    /// <param name="clipClock">The outer clock, or identity.</param>
    /// <param name="trackClock">The inner clock, or identity.</param>
    /// <param name="window">The finite output interval and repeat declaration.</param>
    /// <param name="precision">The remaining channel error policy.</param>
    /// <param name="token">Cancels validation, partitioning, emission and policy publication.</param>
    /// <param name="maximumKeys">Bound on clock pieces and generated keys.</param>
    /// <param name="maximumNumericBytes">Numeric collector and output allowance, including policy arrays.</param>
    /// <returns>Retimed numeric buffers and an optional policy per output interval. Adjacent Float32 bridges
    /// are LINEAR, with no representable interior instant. A singleton cubic hold is returned as STEP.</returns>
    /// <exception cref="NotSupportedException">A mixed STEP policy, clock bound or destination domain cannot be represented.</exception>
    /// <exception cref="ArgumentException">The policy list or numeric input is malformed.</exception>
    /// <exception cref="OperationCanceledException">The caller canceled before publication.</exception>
    public static (float[] Times, float[] Values, double ErrorUlp, SceneInterpolation Interpolation, double ValueError,
        SceneInterpolation[]? SegmentInterpolations) RetimeSegments(
        IReadOnlyList<float> times, IReadOnlyList<float> values, int width, SceneInterpolation interpolation,
        IReadOnlyList<SceneInterpolation>? segmentInterpolations,
        bool sphericalRotation, bool angularRotation, bool requireUnitRotationKeys,
        SceneAnimationClock? clipClock, SceneAnimationClock? trackClock,
        (double Seconds, bool Repeats, bool Commensurate) window, SceneClockPrecision precision, CancellationToken token,
        int maximumKeys = MaximumKeys, long maximumNumericBytes = MaximumNumericBytes) =>
        RetimeCore(times, values, width, interpolation, segmentInterpolations, true, sphericalRotation, angularRotation,
            requireUnitRotationKeys, clipClock, trackClock, window, precision, maximumKeys, maximumNumericBytes, token);

    /// <summary>Shares exact clock traversal and emission between ordinary channels and explicitly tracked interval policies.</summary>
    /// <remarks>Policy tracking is opt-in so legacy uniform destinations retain their original keys, tangents and admission.
    /// Input buffers are borrowed without mutation; all returned numeric and policy arrays are privately owned.</remarks>
    private static (float[] Times, float[] Values, double ErrorUlp, SceneInterpolation Interpolation, double ValueError,
        SceneInterpolation[]? SegmentInterpolations) RetimeCore(
        IReadOnlyList<float> times, IReadOnlyList<float> values, int width, SceneInterpolation interpolation,
        IReadOnlyList<SceneInterpolation>? segmentInterpolations, bool trackSegmentPolicies,
        bool sphericalRotation, bool angularRotation, bool requireUnitRotationKeys,
        SceneAnimationClock? clipClock, SceneAnimationClock? trackClock,
        (double Seconds, bool Repeats, bool Commensurate) window, SceneClockPrecision precision,
        int maximumKeys, long maximumNumericBytes, CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        ArgumentNullException.ThrowIfNull(times);
        ArgumentNullException.ThrowIfNull(values);
        ArgumentNullException.ThrowIfNull(precision);
        if (maximumKeys is < 1 or > MaximumKeys)
            throw new ArgumentOutOfRangeException(nameof(maximumKeys));
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(maximumNumericBytes);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(width);
        if (!double.IsFinite(window.Seconds) || window.Seconds < 0 || window.Seconds > float.MaxValue)
            throw new NotSupportedException("The clock output window is not a finite nonnegative Float32 time.");
        if (interpolation is not (SceneInterpolation.Step or SceneInterpolation.Linear or SceneInterpolation.CubicSpline))
            throw new NotSupportedException("Clock lowering requires a channel already lowered to LINEAR, STEP or CUBICSPLINE.");
        if ((sphericalRotation || angularRotation || requireUnitRotationKeys) && width != 4)
            throw new ArgumentException("Rotation policies require four components.", nameof(width));
        if (sphericalRotation && !angularRotation)
            throw new ArgumentException("Spherical interpolation requires the angular clock-error metric.", nameof(angularRotation));
        var parts = interpolation == SceneInterpolation.CubicSpline ? 3 : 1;
        // The collector owns double values/tangents until the Float32 result has been copied. Include
        // both representations, spare numeric List capacity, and a temporary value/tangent set.
        // The fixed 48 bytes cover the collectors' initial four-element time capacities.
        var policyBytes = trackSegmentPolicies && interpolation == SceneInterpolation.CubicSpline ? 12 : 0;
        var bytesPerKey = checked(28L + (long)width * parts * (sizeof(double) + sizeof(float)) + policyBytes);
        var scratchBytes = checked(48L + (long)width * parts * sizeof(double) + (policyBytes == 0 ? 0 : 16));
        var byteKeyLimit = maximumNumericBytes <= scratchBytes ? 0 : (maximumNumericBytes - scratchBytes) / bytesPerKey;
        var arrayKeyLimit = int.MaxValue / (long)width / parts;
        maximumKeys = (int)Math.Min(maximumKeys, Math.Min(byteKeyLimit, arrayKeyLimit));
        if (maximumKeys < 1)
            throw new NotSupportedException("The clock curve exceeds its bounded numeric working-payload allowance.");
        ValidateSource(times, values, width, parts, token);
        if (!precision.Admits(0))
            throw new NotSupportedException("The preceding source-curve conversion exceeds the channel-value allowance before clock lowering.");
        var curve = new SceneLoweredCurve(times, values, width, interpolation, sphericalRotation, segmentInterpolations);
        var bounds = new SceneClockCurveBounds(times, values, width, interpolation, sphericalRotation, angularRotation, token, segmentInterpolations);
        double valueError = 0;
        var pieces = interpolation == SceneInterpolation.Step
            ? SceneClockMap.EnumerateStep(clipClock, trackClock, window.Seconds, curve, maximumKeys, token)
            : SceneClockMap.Enumerate(clipClock, trackClock, window.Seconds, maximumKeys, token,
                (minimum, maximum, perturbation) =>
                {
                    var error = precision.Error(bounds.Error(minimum, maximum, perturbation, token), angularRotation);
                    if (!precision.Admits(error)) return false;
                    valueError = Math.Max(valueError, error);
                    return true;
                }, sampleFinalClock: trackSegmentPolicies);
        // A held piece contributes its two end keys; any other piece may also carry every authored key.
        // The final exact composed-clock value can add one more key when the window ends at a wrap.
        long needed = pieces.Count == 0 ? 0 : 1;
        foreach (var piece in pieces)
        {
            token.ThrowIfCancellationRequested();
#pragma warning disable S1244 // A hold piece is constructed with an exact zero slope.
            needed += piece.Slope == 0 ? 2 : (long)curve.Count + 2;
#pragma warning restore S1244
        }
        if (needed > maximumKeys)
            throw new NotSupportedException(SceneClockMap.BudgetMessage);
        var outputEnd = (float)window.Seconds;
        var clipEnd = clipClock?.Map(outputEnd) ?? outputEnd;
        var sourceEnd = trackClock?.Map(clipEnd) ?? clipEnd;
        var result = Emit(curve, pieces, window.Repeats, requireUnitRotationKeys, sourceEnd, trackSegmentPolicies, clipClock, trackClock, token);
        if (!double.IsFinite(result.ErrorUlp) || result.ErrorUlp > MaximumKeyTimeErrorUlp)
            throw new NotSupportedException("The output clock keys exceed the independent two-ULP time-placement bound.");
        return (result.Times, result.Values, result.ErrorUlp, result.Interpolation, valueError, result.SegmentInterpolations);
    }

    /// <summary>Emits output keys for every piece, joining pieces and applying the wrap and collision rules.</summary>
    /// <remarks>Each piece contributes a key at its start, its authored keys strictly inside its source range, and,
    /// for LINEAR and CUBICSPLINE, a key at its end. STEP pieces need no end key because the next piece's start key
    /// takes over at that instant. Values are one-sided in the direction time runs, so a STEP span played backwards
    /// holds the key before each authored key, and CUBICSPLINE tangents are the slope times the source derivative.</remarks>
    private static (float[] Times, float[] Values, double ErrorUlp, SceneInterpolation Interpolation,
        SceneInterpolation[]? SegmentInterpolations) Emit(SceneLoweredCurve curve,
        List<SceneClockPiece> pieces, bool repeats, bool rotation, float sourceEnd, bool trackSegmentPolicies,
        SceneAnimationClock? clipClock, SceneAnimationClock? trackClock, CancellationToken token)
    {
        var width = curve.Width;
        var step = curve.Interpolation == SceneInterpolation.Step;
        var cubic = curve.Interpolation == SceneInterpolation.CubicSpline;
        var keys = new SceneClockKeyList(width, cubic, trackSegmentPolicies);
        foreach (var piece in pieces)
        {
            token.ThrowIfCancellationRequested();
#pragma warning disable S1244 // A hold piece is constructed with an exact zero slope; a tolerance would treat slow playback as a hold.
            var hold = piece.Slope == 0;
#pragma warning restore S1244
            if (hold || !(piece.OutputStop > piece.OutputStart))
            {
                var held = Value(curve, piece.SourceStart, false);
                keys.Push(piece.OutputStart, held, null, null, true, SceneInterpolation.Linear);
                if (!step && piece.OutputStop > piece.OutputStart) keys.Push(piece.OutputStop, (double[])held.Clone(), null, null, true, SceneInterpolation.Linear);
                continue;
            }
            var slope = piece.Slope;
            var rising = slope > 0;
            keys.Push(piece.OutputStart, Value(curve, piece.SourceStart, !rising), null,
                cubic ? Scaled(curve, piece.SourceStart, !rising, slope) : null, true,
                curve.InterpolationAt(piece.SourceStart, !rising));
            var low = Math.Min(piece.SourceStart, piece.SourceStop);
            var high = Math.Max(piece.SourceStart, piece.SourceStop);
            var first = curve.UpperBound(low);
            var last = first;
            while (last < curve.Count && curve.Time(last) < high) last++;
            for (var ordinal = 0; ordinal < last - first; ordinal++)
            {
                if ((ordinal & 1023) == 0) token.ThrowIfCancellationRequested();
                var key = rising ? first + ordinal : last - 1 - ordinal;
                var exact = piece.OutputStart + (curve.Time(key) - piece.SourceStart) / slope;
                var rounded = (float)exact;
                if (trackSegmentPolicies && keys.Count > 0 && rounded <= keys.LastTime &&
                    !(rounded.Equals(keys.LastTime) && SceneClockSampling.Map(clipClock, trackClock, rounded).Equals((float)curve.Time(key))))
                {
                    // A source predecessor can lie between the mapped instants on opposite sides of a Loop
                    // wrap. Its ideal output rounds onto an already occupied sample, although the next actual
                    // source value skips that predecessor entirely. Sample the next output float instead.
                    var following = MathF.BitIncrement(keys.LastTime);
                    if (!(following < piece.OutputStop)) continue;
                    if (ordinal + 1 < last - first)
                    {
                        var nextKey = rising ? key + 1 : key - 1;
                        var nextOutput = (float)(piece.OutputStart + (curve.Time(nextKey) - piece.SourceStart) / slope);
                        if (following > nextOutput) continue;
                    }
                    var sampled = SceneClockSampling.Map(clipClock, trackClock, following);
                    keys.Push(exact, Value(curve, sampled, false),
                        cubic ? Scaled(curve, sampled, rising, slope) : null,
                        cubic ? Scaled(curve, sampled, !rising, slope) : null,
                        true, curve.InterpolationAt(sampled, !rising), following);
                    continue;
                }
                var value = new double[width];
                if (step && !rising) curve.Value(curve.Time(key), true, value);
                else curve.KeyValue(key, value);
                double[]? incoming = null, outgoing = null;
                if (cubic)
                {
                    incoming = new double[width];
                    outgoing = new double[width];
                    curve.KeyTangent(key, !rising, incoming);
                    curve.KeyTangent(key, rising, outgoing);
                    for (var component = 0; component < width; component++)
                    {
                        incoming[component] *= slope;
                        outgoing[component] *= slope;
                    }
                }
                keys.Push(exact, value, incoming, outgoing, false,
                    curve.InterpolationAt(curve.Time(key), !rising));
            }
            if (!step)
                keys.Push(piece.OutputStop, Value(curve, piece.SourceStop, rising),
                    cubic ? Scaled(curve, piece.SourceStop, rising, slope) : null, null, true, SceneInterpolation.Linear);
        }
        if (pieces.Count != 0)
        {
            // A piece ends at a one-sided limit. An inner loop can wrap exactly when an outer clamp starts
            // holding, so the final value must come from the actual composed clocks at emitted output time.
            // Push preserves the preceding limit within the existing key-time bound when values differ.
            var final = pieces[^1];
            keys.Push(final.OutputStop, Value(curve, sourceEnd, false), null, null, true, SceneInterpolation.Linear);
        }
        if (!repeats) keys.TrimHolds(token);
        var arrays = keys.ToArrays(rotation, UnitTolerance, token);
        if (!cubic || arrays.Times.Length != 1)
            return (arrays.Times, arrays.Values, arrays.ErrorUlp, curve.Interpolation, keys.SegmentInterpolations(token));
        // One key is a hold. A portable cubic track requires two keys to describe a segment, and a hold has no
        // tangents to keep, so the value is written as a STEP key.
        var single = new float[width];
        Array.Copy(arrays.Values, width, single, 0, width);
        return (arrays.Times, single, arrays.ErrorUlp, SceneInterpolation.Step, null);
    }

    /// <summary>Evaluates a one-sided value into a new buffer.</summary>
    private static double[] Value(SceneLoweredCurve curve, double seconds, bool fromBelow)
    {
        var value = new double[curve.Width];
        curve.Value(seconds, fromBelow, value);
        return value;
    }

    /// <summary>Evaluates a one-sided derivative scaled by the clock rate into a new buffer.</summary>
    private static double[] Scaled(SceneLoweredCurve curve, double seconds, bool fromBelow, double slope)
    {
        var derivative = new double[curve.Width];
        curve.Derivative(seconds, fromBelow, derivative);
        for (var component = 0; component < derivative.Length; component++) derivative[component] *= slope;
        return derivative;
    }

    /// <summary>Checks borrowed numeric buffers without allocation before analytic clock traversal.</summary>
    /// <param name="times">Source keys, which may have a signed origin.</param>
    /// <param name="values">Complete key-major component values and optional tangents.</param>
    /// <param name="width">Positive component width.</param>
    /// <param name="parts">One for ordinary values, three for cubic in/value/out tuples.</param>
    /// <param name="token">Cancels the bounded source scan.</param>
    private static void ValidateSource(IReadOnlyList<float> times, IReadOnlyList<float> values, int width, int parts,
        CancellationToken token)
    {
        if (times.Count == 0 || times.Count > int.MaxValue / (long)width / parts ||
            (long)times.Count * width * parts != values.Count)
            throw new NotSupportedException("A lowered channel's key payload does not match its key count.");
        for (var index = 0; index < times.Count; index++)
        {
            if ((index & 1023) == 0) token.ThrowIfCancellationRequested();
            if (!float.IsFinite(times[index]) || index > 0 && times[index] <= times[index - 1])
                throw new ArgumentException("Source key times must be finite and strictly increasing.", nameof(times));
        }
        for (var index = 0; index < values.Count; index++)
        {
            if ((index & 1023) == 0) token.ThrowIfCancellationRequested();
            if (!float.IsFinite(values[index]))
                throw new ArgumentException("Source key values and tangents must be finite.", nameof(values));
        }
    }
}
