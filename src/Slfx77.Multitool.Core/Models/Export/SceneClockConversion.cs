// SPDX-License-Identifier: 0BSD

namespace Slfx77.Multitool.Core.Models.Export;

/// <summary>Retimes numeric source channels through composed controller clocks without changing their source data.</summary>
/// <remarks>
///     Interpolation, normalized angular error and destination unit-knot requirements are independent policies.
///     Clock partitioning preserves the intermediate Float32 result between outer and inner maps. Admission covers
///     channel-sensitive clock arithmetic and separate key-time displacement; destination storage and playback arithmetic
///     remain the caller's responsibility. Work and numeric scratch are bounded before width-sized arrays are allocated.
///     A policy with a visual time tier (<see cref="SceneClockPrecision.WithVisualTime" />) draws a span as a smooth
///     affine
///     retime instead of exact held steps where its certified source-time error is within the tier and no narrower span
///     can
///     meet the value allowance; the result's <see cref="SceneClockTimeTier" /> states what the tier admitted.
/// </remarks>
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

    /// <summary>The refusal reason when a clip's derived clock output window is not a finite Float32 time.</summary>
    public const string UnrepresentableWindowMessage = "The clock output window is not a finite Float32 time.";

    private const int MaximumWindowRepetitions = 64;
    private const double CommensurateTolerance = 1e-6;

    /// <summary>
    ///     Chooses a clip's output window from its declared clocks: one clip-clock period, or a common window for
    ///     per-track clocks.
    /// </summary>
    /// <param name="clip">The source clip; its keys and clocks are read and never changed.</param>
    /// <param name="token">Cancels track traversal.</param>
    /// <returns>
    ///     The window in seconds, whether any clock in it repeats, and whether every repeating period divides the
    ///     window.
    /// </returns>
    /// <remarks>
    ///     The window is the clocks' own declared interval, not an inferred playback period. With a clip clock it is
    ///     that clock's <see cref="SceneClockMap.Extent" />: one interval for Loop, out and back for Reverse, and the time a
    ///     Clamp clock takes to reach its far endpoint; nested track clocks repeat with it. Without one, keyed tracks
    ///     contribute their clock's extent or, when unclocked, their last key time or spline stop. Matrix tracks contribute
    ///     <see cref="MatrixSourceExtent" />, including original Granny 2 channel knots. The window is then the smallest
    ///     multiple, up to 64, of the longest repeating period that covers every
    ///     extent and that each repeating period divides to within one part in a million; otherwise it is the longest extent
    ///     and Commensurate is false. Matrix tracks take part so that a destination animating them receives a window; the
    ///     GLB writer refuses matrix clips before choosing one, so its windows are the same as before this API moved to Core.
    ///     The value is returned unchecked; <see cref="PlaybackWindowFailure" /> states when it cannot be written.
    /// </remarks>
    /// <exception cref="ArgumentNullException">The clip is null.</exception>
    /// <exception cref="OperationCanceledException">Traversal is canceled.</exception>
    public static (double Seconds, bool Repeats, bool Commensurate) PlaybackWindow(SceneAnimation clip,
        CancellationToken token)
    {
        ArgumentNullException.ThrowIfNull(clip);
        token.ThrowIfCancellationRequested();
        if (clip.Clock is { } clipClock)
        {
            return (SceneClockMap.Extent(clipClock), SceneClockMap.Repeats(clipClock), true);
        }

        double extent = 0;
        var periods = new List<double>();
        foreach (var track in clip.TransformTracks)
        {
            token.ThrowIfCancellationRequested();
            if (track.State != SceneAnimationChannelState.Keyed)
            {
                continue;
            }

            AccumulateWindow(track.Clock, track.Times.Count == 0 ? 0 : track.Times[^1],
                track.GrannyCurve?.Times[^1] ?? track.Spline?.StopSeconds,
                ref extent, periods);
        }

        foreach (var track in clip.EulerRotationTracks)
        {
            token.ThrowIfCancellationRequested();
            if (track.X.State != SceneAnimationChannelState.Keyed &&
                track.Y.State != SceneAnimationChannelState.Keyed &&
                track.Z.State != SceneAnimationChannelState.Keyed)
            {
                continue;
            }

            var last = Math.Max(AxisStop(track.X), Math.Max(AxisStop(track.Y), AxisStop(track.Z)));
            AccumulateWindow(track.Clock, last, null, ref extent, periods);
        }

        foreach (var track in clip.MorphTracks)
        {
            token.ThrowIfCancellationRequested();
            AccumulateWindow(track.Clock, track.Times.Count == 0 ? 0 : track.Times[^1], null, ref extent, periods);
        }

        foreach (var track in clip.MorphTargetTracks)
        {
            token.ThrowIfCancellationRequested();
            var weight = track.Weight;
            if (weight.State != SceneAnimationChannelState.Keyed)
            {
                continue;
            }

            AccumulateWindow(track.Clock, weight.Times.Count == 0 ? 0 : weight.Times[^1], weight.Spline?.StopSeconds,
                ref extent, periods);
        }

        foreach (var track in clip.PropertyTracks)
        {
            token.ThrowIfCancellationRequested();
            var curve = track.Curve;
            if (curve.State != SceneAnimationChannelState.Keyed)
            {
                continue;
            }

            AccumulateWindow(track.Clock, curve.Times.Count == 0 ? 0 : curve.Times[^1], curve.Spline?.StopSeconds,
                ref extent, periods);
        }

        foreach (var track in clip.MatrixTracks)
        {
            token.ThrowIfCancellationRequested();
            AccumulateWindow(track.Clock, MatrixSourceExtent(track, token), null, ref extent, periods);
        }

        if (periods.Count == 0)
        {
            return (extent, false, true);
        }

        var longest = periods.Max();
        var need = Math.Max(extent, longest);
        for (var count = 1; count <= MaximumWindowRepetitions; count++)
        {
            token.ThrowIfCancellationRequested();
            var candidate = count * longest;
            if (candidate < need * (1 - 1e-12))
            {
                continue;
            }

            if (periods.TrueForAll(period => DividesWindow(candidate, period)))
            {
                return (candidate, true, true);
            }
        }

        return (need, true, false);
    }

    /// <summary>Finds a matrix track's candidate source extent without inventing keys or changing its sampling policy.</summary>
    /// <param name="track">The immutable matrix track, including an optional typed native source.</param>
    /// <param name="token">Cancels before source metadata is read.</param>
    /// <returns>The nonnegative maximum source endpoint, or zero when no positive extent can be inferred.</returns>
    /// <exception cref="ArgumentNullException">The track is null.</exception>
    /// <exception cref="OperationCanceledException">The request is canceled.</exception>
    /// <remarks>
    ///     Raw Granny 2 uses the last original knot of each non-singleton channel; its generic CurveDurationSeconds
    ///     is not the native sampler's duration policy. Singleton and absent channels impose no finite source-time limit
    ///     and contribute zero. Ordinary matrix keys, legacy quadratic duration and Granny 1 stop retain their existing
    ///     extent rules. This is a candidate, not proof that every channel admits the interval from zero to the result:
    ///     differing domains and positive source starts must still be checked after clock mapping. Playback resolvers
    ///     retain explicit authored duration and clock-period policy separately. Costs O(1) time and space; the three
    ///     scale rows share exact knot bits, so only their first row is needed.
    /// </remarks>
    public static double MatrixSourceExtent(SceneMatrixTrack track, CancellationToken token = default)
    {
        token.ThrowIfCancellationRequested();
        ArgumentNullException.ThrowIfNull(track);
        if (track.Granny2Srt is { } source)
        {
            var extent = Math.Max(Granny2SourceStop(source.Translation), Granny2SourceStop(source.Rotation));
            return source.ScaleRows.Count == 0 ? extent : Math.Max(extent, Granny2SourceStop(source.ScaleRows[0]));
        }

        var last = track.GrannySrt?.StopSeconds ?? (track.Times.Count == 0 ? 0 : track.Times[^1]);
        return Math.Max(0, Math.Max(last, track.CurveDurationSeconds));
    }

    /// <summary>Reads the native terminal knot only when the channel has a finite multi-control sampling domain.</summary>
    /// <param name="curve">An optional original numeric or quaternion channel.</param>
    /// <returns>A nonnegative candidate extent; singleton and absent channels contribute zero.</returns>
    private static float Granny2SourceStop(SceneGrannyCurve? curve)
    {
        return curve is { ControlPointCount: > 1 } ? Math.Max(0, curve.Times[^1]) : 0;
    }

    /// <summary>States why a window from <see cref="PlaybackWindow" /> cannot be written as output time.</summary>
    /// <param name="window">The derived window.</param>
    /// <returns>
    ///     <see cref="UnrepresentableWindowMessage" /> for a nonfinite window or one beyond the Float32 range;
    ///     otherwise null. Incommensurate periods are not a failure: the window is then the longest extent.
    /// </returns>
    public static string? PlaybackWindowFailure((double Seconds, bool Repeats, bool Commensurate) window)
    {
        return !double.IsFinite(window.Seconds) || window.Seconds > float.MaxValue
            ? UnrepresentableWindowMessage
            : null;
    }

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
    /// <returns>
    ///     Output keys, independent key-time error, output interpolation and the complete clock-induced value error,
    ///     including any spans admitted by a visual time tier. Use <see cref="RetimeKeysWithEvidence" /> to retain the
    ///     independent time-tier certificate.
    /// </returns>
    /// <exception cref="ArgumentException">A source or policy argument is malformed.</exception>
    /// <exception cref="NotSupportedException">
    ///     The error, work, numeric storage or destination knot policy cannot be
    ///     satisfied.
    /// </exception>
    /// <exception cref="OperationCanceledException">Validation, partitioning or emission is canceled.</exception>
    public static (float[] Times, float[] Values, double ErrorUlp, SceneInterpolation Interpolation, double ValueError)
        RetimeKeys(IReadOnlyList<float> times, IReadOnlyList<float> values, int width,
            SceneInterpolation interpolation, bool sphericalRotation, bool angularRotation,
            bool requireUnitRotationKeys,
            SceneAnimationClock? clipClock, SceneAnimationClock? trackClock,
            (double Seconds, bool Repeats, bool Commensurate) window, SceneClockPrecision precision,
            CancellationToken token,
            int maximumKeys = MaximumKeys, long maximumNumericBytes = MaximumNumericBytes)
    {
        var result = RetimeKeysWithEvidence(times, values, width, interpolation, sphericalRotation, angularRotation,
            requireUnitRotationKeys, clipClock, trackClock, window, precision, token, maximumKeys, maximumNumericBytes);
        return (result.Times, result.Values, result.ErrorUlp, result.Interpolation,
            Math.Max(result.ValueError, result.TimeTier.ValueError));
    }

    /// <summary>Retimes keys and retains separate channel-allowance and visual-time certificates.</summary>
    /// <param name="times">Strictly increasing lowered source times.</param>
    /// <param name="values">Values in the lowered channel layout.</param>
    /// <param name="width">Number of components per key value.</param>
    /// <param name="interpolation">LINEAR, STEP or CUBICSPLINE.</param>
    /// <param name="sphericalRotation">Use shortest-path spherical LINEAR interpolation instead of component interpolation.</param>
    /// <param name="angularRotation">Measure normalized quaternion angular error independently of component interpolation.</param>
    /// <param name="requireUnitRotationKeys">Require newly inserted cubic quaternion values to be unit length.</param>
    /// <param name="clipClock">The outer source clock, or identity.</param>
    /// <param name="trackClock">The inner source clock, or identity.</param>
    /// <param name="window">The admitted clip output window and repeat policy.</param>
    /// <param name="precision">The channel allowance and optional visual time tier.</param>
    /// <param name="token">Cancels bounds, partitioning and emission.</param>
    /// <param name="maximumKeys">Caps clock partitioning and derived emission before key arrays are allocated.</param>
    /// <param name="maximumNumericBytes">Caps intermediate and final numeric arrays; object overhead is excluded.</param>
    /// <returns>
    ///     Output keys, key-time error, interpolation, the value error admitted within the channel allowance,
    ///     and the independent certificate for spans admitted by the visual time tier.
    /// </returns>
    /// <exception cref="ArgumentException">A source or policy argument is malformed.</exception>
    /// <exception cref="NotSupportedException">Error, work, storage or destination knot requirements cannot be satisfied.</exception>
    /// <exception cref="OperationCanceledException">Validation, partitioning or emission is canceled.</exception>
    public static (float[] Times, float[] Values, double ErrorUlp, SceneInterpolation Interpolation, double ValueError,
        SceneClockTimeTier TimeTier)
        RetimeKeysWithEvidence(IReadOnlyList<float> times, IReadOnlyList<float> values, int width,
            SceneInterpolation interpolation, bool sphericalRotation, bool angularRotation,
            bool requireUnitRotationKeys,
            SceneAnimationClock? clipClock, SceneAnimationClock? trackClock,
            (double Seconds, bool Repeats, bool Commensurate) window, SceneClockPrecision precision,
            CancellationToken token,
            int maximumKeys = MaximumKeys, long maximumNumericBytes = MaximumNumericBytes)
    {
        var result = RetimeCore(times, values, width, interpolation, null, false, sphericalRotation, angularRotation,
            requireUnitRotationKeys, clipClock, trackClock, window, precision, maximumKeys, maximumNumericBytes, token);
        return (result.Times, result.Values, result.ErrorUlp, result.Interpolation, result.ValueError, result.TimeTier);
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
    /// <returns>
    ///     Retimed numeric buffers and an optional policy per output interval. Adjacent Float32 bridges
    ///     are LINEAR, with no representable interior instant. A singleton cubic hold is returned as STEP. The value error
    ///     includes spans admitted by a visual time tier. Use <see cref="RetimeSegmentsWithEvidence" /> to retain its
    ///     independent certificate.
    /// </returns>
    /// <exception cref="NotSupportedException">A mixed STEP policy, clock bound or destination domain cannot be represented.</exception>
    /// <exception cref="ArgumentException">The policy list or numeric input is malformed.</exception>
    /// <exception cref="OperationCanceledException">The caller canceled before publication.</exception>
    public static (float[] Times, float[] Values, double ErrorUlp, SceneInterpolation Interpolation, double ValueError,
        SceneInterpolation[]? SegmentInterpolations) RetimeSegments(
            IReadOnlyList<float> times, IReadOnlyList<float> values, int width, SceneInterpolation interpolation,
            IReadOnlyList<SceneInterpolation>? segmentInterpolations,
            bool sphericalRotation, bool angularRotation, bool requireUnitRotationKeys,
            SceneAnimationClock? clipClock, SceneAnimationClock? trackClock,
            (double Seconds, bool Repeats, bool Commensurate) window, SceneClockPrecision precision,
            CancellationToken token,
            int maximumKeys = MaximumKeys, long maximumNumericBytes = MaximumNumericBytes)
    {
        var result = RetimeSegmentsWithEvidence(times, values, width, interpolation, segmentInterpolations,
            sphericalRotation, angularRotation, requireUnitRotationKeys, clipClock, trackClock, window, precision,
            token,
            maximumKeys, maximumNumericBytes);
        return (result.Times, result.Values, result.ErrorUlp, result.Interpolation,
            Math.Max(result.ValueError, result.TimeTier.ValueError), result.SegmentInterpolations);
    }

    /// <summary>Retimes independently controlled cubic intervals and retains the visual-time certificate.</summary>
    /// <param name="times">Strictly increasing signed source times.</param>
    /// <param name="values">Key-major values or cubic in/value/out tuples; overrides keep this layout.</param>
    /// <param name="width">The component width, including sixteen for raw matrices.</param>
    /// <param name="interpolation">Uniform payload layout and default interpolation.</param>
    /// <param name="segmentInterpolations">Optional Times.Count-1 LINEAR/CUBICSPLINE policies for a cubic layout.</param>
    /// <param name="sphericalRotation">Use spherical evaluation on LINEAR rotation intervals.</param>
    /// <param name="angularRotation">Measure quaternion angular rather than ordinary component error.</param>
    /// <param name="requireUnitRotationKeys">Require inserted cubic quaternion knots to be unit length.</param>
    /// <param name="clipClock">The outer clock, or identity.</param>
    /// <param name="trackClock">The inner clock, or identity.</param>
    /// <param name="window">The finite output interval and repeat declaration.</param>
    /// <param name="precision">The channel allowance and optional visual time tier.</param>
    /// <param name="token">Cancels validation, partitioning, emission and policy publication.</param>
    /// <param name="maximumKeys">Bound on clock pieces and generated keys.</param>
    /// <param name="maximumNumericBytes">Numeric collector and output allowance, including policy arrays.</param>
    /// <returns>
    ///     Retimed buffers, optional outgoing interval policies, and separate channel-allowance and time-tier errors.
    ///     Adjacent Float32 bridges are LINEAR; a singleton cubic hold is returned as STEP.
    /// </returns>
    /// <exception cref="NotSupportedException">A mixed STEP policy, clock bound or destination domain cannot be represented.</exception>
    /// <exception cref="ArgumentException">The policy list or numeric input is malformed.</exception>
    /// <exception cref="OperationCanceledException">The caller canceled before publication.</exception>
    public static (float[] Times, float[] Values, double ErrorUlp, SceneInterpolation Interpolation, double ValueError,
        SceneInterpolation[]? SegmentInterpolations, SceneClockTimeTier TimeTier) RetimeSegmentsWithEvidence(
            IReadOnlyList<float> times, IReadOnlyList<float> values, int width, SceneInterpolation interpolation,
            IReadOnlyList<SceneInterpolation>? segmentInterpolations,
            bool sphericalRotation, bool angularRotation, bool requireUnitRotationKeys,
            SceneAnimationClock? clipClock, SceneAnimationClock? trackClock,
            (double Seconds, bool Repeats, bool Commensurate) window, SceneClockPrecision precision,
            CancellationToken token,
            int maximumKeys = MaximumKeys, long maximumNumericBytes = MaximumNumericBytes)
    {
        return RetimeCore(times, values, width, interpolation, segmentInterpolations, true, sphericalRotation,
            angularRotation,
            requireUnitRotationKeys, clipClock, trackClock, window, precision, maximumKeys, maximumNumericBytes, token);
    }

    /// <summary>Shares exact clock traversal and emission between ordinary channels and explicitly tracked interval policies.</summary>
    /// <remarks>
    ///     Policy tracking is opt-in so legacy uniform destinations retain their original keys, tangents and admission.
    ///     Input buffers are borrowed without mutation; all returned numeric and policy arrays are privately owned.
    ///     A positive visual time tier refuses an inexact affine candidate above its time bound unless the channel-error
    ///     certificate is exactly zero or the source curve is provably constant. Remaining candidates are first tried against
    ///     the channel allowance. Only then, with a visual
    ///     time tier, is a candidate admitted by the tier: at once where subdividing cannot tighten its bound (its
    ///     time-perturbed source range holds no interior source key, both source ends have one Float32 spacing and sign, so
    ///     every narrower span has the same derivative hull and the same rounding term, and it is not an angular channel,
    ///     whose normalization hull can tighten), and otherwise only where bisection stops being useful: the held-step floor,
    ///     or a span whose composed Float32 source values number at most 64. A channel that bisection can
    ///     certify within the allowance is therefore never replaced by a coarser tier approximation. The tier needs a finite
    ///     bound, refuses an exact-only policy, and never admits a certified time error above its time bound, so a visible
    ///     staircase keeps its exact held steps.
    /// </remarks>
    private static (float[] Times, float[] Values, double ErrorUlp, SceneInterpolation Interpolation, double ValueError,
        SceneInterpolation[]? SegmentInterpolations, SceneClockTimeTier TimeTier) RetimeCore(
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
        {
            throw new ArgumentOutOfRangeException(nameof(maximumKeys));
        }

        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(maximumNumericBytes);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(width);
        if (!double.IsFinite(window.Seconds) || window.Seconds < 0 || window.Seconds > float.MaxValue)
        {
            throw new NotSupportedException("The clock output window is not a finite nonnegative Float32 time.");
        }

        if (interpolation is not (SceneInterpolation.Step or SceneInterpolation.Linear
            or SceneInterpolation.CubicSpline))
        {
            throw new NotSupportedException(
                "Clock lowering requires a channel already lowered to LINEAR, STEP or CUBICSPLINE.");
        }

        if ((sphericalRotation || angularRotation || requireUnitRotationKeys) && width != 4)
        {
            throw new ArgumentException("Rotation policies require four components.", nameof(width));
        }

        if (sphericalRotation && !angularRotation)
        {
            throw new ArgumentException("Spherical interpolation requires the angular clock-error metric.",
                nameof(angularRotation));
        }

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
        {
            throw new NotSupportedException("The clock curve exceeds its bounded numeric working-payload allowance.");
        }

        ValidateSource(times, values, width, parts, token);
        if (!precision.Admits(0))
        {
            throw new NotSupportedException(
                "The preceding source-curve conversion exceeds the channel-value allowance before clock lowering.");
        }

        var curve = new SceneLoweredCurve(times, values, width, interpolation, sphericalRotation,
            segmentInterpolations);
        var bounds = new SceneClockCurveBounds(times, values, width, interpolation, sphericalRotation, angularRotation,
            token, segmentInterpolations);
        double valueError = 0, tierTime = 0, tierValue = 0, tierBound = 0;
        var tierSpans = 0;
        bool? constantCurve = null;

        // <summary>Converts a conservative source-time perturbation bound into the captured channel precision domain.</summary>
        // <param name="minimum">The smallest ideal source time reached by the candidate span.</param>
        // <param name="maximum">The largest ideal source time reached by the candidate span.</param>
        // <param name="perturbation">The nonnegative absolute source-time error in seconds.</param>
        // <returns>The clock-induced component or angular error under the current precision policy.</returns>
        // <remarks>The captured cancellation token is checked during curve-bound traversal; source samples are not modified.</remarks>
        double Error(double minimum, double maximum, double perturbation)
        {
            return precision.Error(bounds.Error(minimum, maximum, perturbation, token), angularRotation);
        }

        // <summary>Admits an eligible visual-time fallback and accumulates its diagnostic maxima and accepted-span count.</summary>
        // <param name="minimum">The smallest ideal source time reached by the candidate span.</param>
        // <param name="maximum">The largest ideal source time reached by the candidate span.</param>
        // <param name="perturbation">The candidate's nonnegative absolute source-time error.</param>
        // <param name="error">The candidate's already computed channel-error bound.</param>
        // <returns>True when approximation is allowed, the time error fits the visual tier and the full-tier bound is finite.</returns>
        // <remarks>Rejected candidates leave the accumulators unchanged. Full-tier curve traversal observes the captured token.</remarks>
        bool Tier(double minimum, double maximum, double perturbation, double error)
        {
            if (precision.VisualTimeSeconds is not { } visual || precision.RequireExact || !(perturbation <= visual) ||
                !double.IsFinite(error))
            {
                return false;
            }

            var bound = Error(minimum, maximum, visual);
            if (!double.IsFinite(bound))
            {
                return false;
            }

            tierTime = Math.Max(tierTime, perturbation);
            tierValue = Math.Max(tierValue, error);
            tierBound = Math.Max(tierBound, Math.Max(bound, error));
            tierSpans++;
            return true;
        }

        var pieces = interpolation == SceneInterpolation.Step
            ? SceneClockMap.EnumerateStep(clipClock, trackClock, window.Seconds, curve, maximumKeys, token)
            : SceneClockMap.Enumerate(clipClock, trackClock, window.Seconds, maximumKeys,
                (minimum, maximum, perturbation) =>
                {
                    var error = Error(minimum, maximum, perturbation);
                    // A small value change does not authorize smoothing a perceptible clock staircase. Outward
                    // interval rounding can give a constant curve a positive bound, so prove that case independently.
                    // A null or zero tier keeps ordinary value-based admission.
                    if (precision.VisualTimeSeconds is { } visual && visual > 0 && perturbation > visual && error > 0 &&
                        !(constantCurve ??= IsConstant(curve, token)))
                    {
                        return false;
                    }

                    if (precision.Admits(error))
                    {
                        valueError = Math.Max(valueError, error);
                        return true;
                    }

                    return !angularRotation && Indivisible(curve, minimum, maximum, perturbation) &&
                           Tier(minimum, maximum, perturbation, error);
                }, trackSegmentPolicies,
                precision.VisualTimeSeconds is null
                    ? null
                    : (minimum, maximum, perturbation) =>
                        Tier(minimum, maximum, perturbation, Error(minimum, maximum, perturbation)), token);
        // Certification may subdivide one affine clock line to tighten its local value bounds. Those proof
        // boundaries are not source discontinuities or authored keys; retaining them as output knots can create
        // needless sub-frame intervals. Keep the accumulated certificates while removing identical continuations.
        SceneClockPieceCoalescer.Coalesce(pieces, token);
        // A held piece contributes its two end keys; any other piece its two end keys and the authored keys strictly
        // inside its source range, exactly the keys Emit pushes for it (a colliding key is replaced, never added to).
        // The final exact composed-clock value can add one more key when the window ends at a wrap. Charging every
        // piece every authored key instead would refuse a channel split into many narrow pieces, each carrying a few.
        long needed = pieces.Count == 0 ? 0 : 1;
        foreach (var piece in pieces)
        {
            token.ThrowIfCancellationRequested();
#pragma warning disable S1244 // A hold piece is constructed with an exact zero slope.
            if (piece.Slope == 0)
            {
                needed += 2;
                continue;
            }
#pragma warning restore S1244
            var first = curve.UpperBound(Math.Min(piece.SourceStart, piece.SourceStop));
            var inside = curve.UpperBound(Math.BitDecrement(Math.Max(piece.SourceStart, piece.SourceStop))) - first;
            needed += Math.Max(0, inside) + 2L;
        }

        if (needed > maximumKeys)
        {
            throw new NotSupportedException(SceneClockMap.BudgetMessage);
        }

        var outputEnd = (float)window.Seconds;
        var clipEnd = clipClock?.Map(outputEnd) ?? outputEnd;
        var sourceEnd = trackClock?.Map(clipEnd) ?? clipEnd;
        var result = Emit(curve, pieces, window.Repeats, requireUnitRotationKeys, sourceEnd, trackSegmentPolicies,
            clipClock, trackClock, token);
        if (!double.IsFinite(result.ErrorUlp) || result.ErrorUlp > MaximumKeyTimeErrorUlp)
        {
            throw new NotSupportedException(
                "The output clock keys exceed the independent two-ULP time-placement bound.");
        }

        var tier = new SceneClockTimeTier(precision.VisualTimeSeconds ?? 0, tierTime, tierValue, tierBound, tierSpans);
        return (result.Times, result.Values, result.ErrorUlp, result.Interpolation, valueError,
            result.SegmentInterpolations, tier);
    }

    /// <summary>Proves that all source intervals have the same component values.</summary>
    /// <param name="curve">The validated lowered source curve.</param>
    /// <param name="token">Cancels key and component traversal.</param>
    /// <returns>True for identical key values and zero active cubic tangents; unused handles do not affect the proof.</returns>
    /// <remarks>
    ///     This permits constant output above the visual time threshold even when outward interval arithmetic
    ///     reports a positive derivative enclosure for equal values.
    /// </remarks>
    /// <exception cref="OperationCanceledException">The caller canceled traversal.</exception>
    private static bool IsConstant(SceneLoweredCurve curve, CancellationToken token)
    {
        for (var key = 0; key + 1 < curve.Count; key++)
        {
            token.ThrowIfCancellationRequested();
            var cubic = curve.SegmentInterpolation(key) == SceneInterpolation.CubicSpline;
            for (var component = 0; component < curve.Width; component++)
            {
                if ((component & 255) == 0)
                {
                    token.ThrowIfCancellationRequested();
                }

                if (!curve.Component(key, component).Equals(curve.Component(key + 1, component)))
                {
                    return false;
                }

                if (cubic && (!curve.TangentComponent(key, component, true).Equals(0d) ||
                              !curve.TangentComponent(key + 1, component, false).Equals(0d)))
                {
                    return false;
                }
            }
        }

        return true;
    }

    /// <summary>Whether no narrower span can tighten a candidate's clock-value bound.</summary>
    /// <param name="curve">The lowered source curve.</param>
    /// <param name="minimum">The smallest reached ideal source time.</param>
    /// <param name="maximum">The largest reached ideal source time.</param>
    /// <param name="perturbation">The certified source-time error.</param>
    /// <returns>
    ///     True when the source range widened by the perturbation holds no interior source key, so every narrower
    ///     span touches the same key interval and derivative hull (the holds before the first key and after the last move at
    ///     zero speed and add nothing), and both ends are on one side of zero with one Float32 spacing, so the clock's
    ///     rounding term cannot shrink either. This is a stopping rule for bisection, not a soundness condition: the admitted
    ///     bound is still computed for the span itself.
    /// </returns>
    private static bool Indivisible(SceneLoweredCurve curve, double minimum, double maximum, double perturbation)
    {
        var high = Math.BitIncrement(maximum + perturbation);
        for (var key = curve.UpperBound(Math.BitDecrement(minimum - perturbation));
             key < curve.Count && curve.Time(key) < high;
             key++)
        {
            if (key > 0 && key < curve.Count - 1)
            {
                return false;
            }
        }

        return minimum >= 0 == maximum >= 0 && Spacing(Math.Abs(minimum)).Equals(Spacing(Math.Abs(maximum)));
    }

    /// <summary>The distance from a magnitude, rounded to Float32, to the next larger Float32 value.</summary>
    private static double Spacing(double magnitude)
    {
        var value = (float)magnitude;
        return float.IsFinite(value) ? (double)MathF.BitIncrement(value) - value : double.PositiveInfinity;
    }

    /// <summary>Emits output keys for every piece, joining pieces and applying the wrap and collision rules.</summary>
    /// <remarks>
    ///     Each piece contributes a key at its start, its authored keys strictly inside its source range, and,
    ///     for LINEAR and CUBICSPLINE, a key at its end. STEP pieces need no end key because the next piece's start key
    ///     takes over at that instant. Values are one-sided in the direction time runs, so a STEP span played backwards
    ///     holds the key before each authored key, and CUBICSPLINE tangents are the slope times the source derivative.
    /// </remarks>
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
                if (!step && piece.OutputStop > piece.OutputStart)
                {
                    keys.Push(piece.OutputStop, (double[])held.Clone(), null, null, true, SceneInterpolation.Linear);
                }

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
            while (last < curve.Count && curve.Time(last) < high)
            {
                last++;
            }

            for (var ordinal = 0; ordinal < last - first; ordinal++)
            {
                if ((ordinal & 1023) == 0)
                {
                    token.ThrowIfCancellationRequested();
                }

                var key = rising ? first + ordinal : last - 1 - ordinal;
                var exact = piece.OutputStart + (curve.Time(key) - piece.SourceStart) / slope;
                var rounded = (float)exact;
                if (trackSegmentPolicies && keys.Count > 0 && rounded <= keys.LastTime &&
                    !(rounded.Equals(keys.LastTime) && SceneClockSampling.Map(clipClock, trackClock, rounded)
                        .Equals((float)curve.Time(key))))
                {
                    // A source predecessor can lie between the mapped instants on opposite sides of a Loop
                    // wrap. Its ideal output rounds onto an already occupied sample, although the next actual
                    // source value skips that predecessor entirely. Sample the next output float instead.
                    var following = MathF.BitIncrement(keys.LastTime);
                    if (!(following < piece.OutputStop))
                    {
                        continue;
                    }

                    if (ordinal + 1 < last - first)
                    {
                        var nextKey = rising ? key + 1 : key - 1;
                        var nextOutput = (float)(piece.OutputStart + (curve.Time(nextKey) - piece.SourceStart) / slope);
                        if (following > nextOutput)
                        {
                            continue;
                        }
                    }

                    var sampled = SceneClockSampling.Map(clipClock, trackClock, following);
                    keys.Push(exact, Value(curve, sampled, false),
                        cubic ? Scaled(curve, sampled, rising, slope) : null,
                        cubic ? Scaled(curve, sampled, !rising, slope) : null,
                        true, curve.InterpolationAt(sampled, !rising), following);
                    continue;
                }

                var value = new double[width];
                if (step && !rising)
                {
                    curve.Value(curve.Time(key), true, value);
                }
                else
                {
                    curve.KeyValue(key, value);
                }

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
            {
                keys.Push(piece.OutputStop, Value(curve, piece.SourceStop, rising),
                    cubic ? Scaled(curve, piece.SourceStop, rising, slope) : null, null, true,
                    SceneInterpolation.Linear);
            }
        }

        if (pieces.Count != 0)
        {
            // A piece ends at a one-sided limit. An inner loop can wrap exactly when an outer clamp starts
            // holding, so the final value must come from the actual composed clocks at emitted output time.
            // Push preserves the preceding limit within the existing key-time bound when values differ.
            var final = pieces[^1];
            keys.Push(final.OutputStop, Value(curve, sourceEnd, false), null, null, true, SceneInterpolation.Linear);
        }

        if (!repeats)
        {
            keys.TrimHolds(token);
        }

        var arrays = keys.ToArrays(rotation, UnitTolerance, token);
        if (!cubic || arrays.Times.Length != 1)
        {
            return (arrays.Times, arrays.Values, arrays.ErrorUlp, curve.Interpolation,
                keys.SegmentInterpolations(token));
        }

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
        for (var component = 0; component < derivative.Length; component++)
        {
            derivative[component] *= slope;
        }

        return derivative;
    }

    /// <summary>Adds one keyed track's extent and, when its clock repeats, its period.</summary>
    /// <param name="clock">The track clock, or null for a track that plays its own keys.</param>
    /// <param name="lastKey">The last authored key or resolved source extent.</param>
    /// <param name="stop">An additional source endpoint that can extend the unclocked timeline.</param>
    /// <param name="extent">The running longest extent.</param>
    /// <param name="periods">The repeating clock periods found so far.</param>
    private static void AccumulateWindow(SceneAnimationClock? clock, double lastKey, float? stop, ref double extent,
        List<double> periods)
    {
        if (clock is null)
        {
            extent = Math.Max(extent, Math.Max(lastKey, stop ?? lastKey));
            return;
        }

        var clockExtent = SceneClockMap.Extent(clock);
        extent = Math.Max(extent, clockExtent);
        if (SceneClockMap.Repeats(clock))
        {
            periods.Add(clockExtent);
        }
    }

    /// <summary>Whether a positive period divides a window to within one part in a million.</summary>
    private static bool DividesWindow(double window, double period)
    {
        var ratio = window / period;
        return Math.Abs(ratio - Math.Round(ratio)) <= CommensurateTolerance * Math.Max(1, ratio);
    }

    /// <summary>Returns one independently keyed axis endpoint, while constants contribute no timeline.</summary>
    private static float AxisStop(SceneCurve curve)
    {
        return curve.State != SceneAnimationChannelState.Keyed
            ? 0
            : Math.Max(curve.Times.Count == 0 ? 0 : curve.Times[^1], curve.Spline?.StopSeconds ?? 0);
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
        {
            throw new NotSupportedException("A lowered channel's key payload does not match its key count.");
        }

        for (var index = 0; index < times.Count; index++)
        {
            if ((index & 1023) == 0)
            {
                token.ThrowIfCancellationRequested();
            }

            if (!float.IsFinite(times[index]) || (index > 0 && times[index] <= times[index - 1]))
            {
                throw new ArgumentException("Source key times must be finite and strictly increasing.", nameof(times));
            }
        }

        for (var index = 0; index < values.Count; index++)
        {
            if ((index & 1023) == 0)
            {
                token.ThrowIfCancellationRequested();
            }

            if (!float.IsFinite(values[index]))
            {
                throw new ArgumentException("Source key values and tangents must be finite.", nameof(values));
            }
        }
    }
}
