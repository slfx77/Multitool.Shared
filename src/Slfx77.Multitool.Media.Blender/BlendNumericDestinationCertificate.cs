// SPDX-License-Identifier: 0BSD

using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Models.Export;
using static Slfx77.Multitool.Media.Blender.BlendGrannySrtDestinationArithmetic;

#pragma warning disable S1244 // Exact constant controls, zero derivatives and zero certified errors are structural conditions.

namespace Slfx77.Multitool.Media.Blender;

/// <summary>Produces exactly the LINEAR/STEP scalar or vector buffers whose native evaluation this certificate encloses.</summary>
/// <remarks>
///     The admitted destination is Blender 5.1.1, unmodified scalar F-curves at 32 fps with CONSTANT extrapolation,
///     as created by import_model.py. Native key search uses a Float32 1e-4-frame tolerance; see
///     https://github.com/blender/blender/blob/v5.1.1/source/blender/blenkernel/intern/fcurve.cc .
///     Any nearby key can win the binary search. The variation bound therefore covers the full snap window,
///     including dense keys and STEP jumps, rather than assuming nearest-key selection. Float32 frame input
///     rounding is included. Retimed cubics become certified endpoint chords before import, avoiding assumptions
///     about native Bezier root solving. No source/clock metadata, importer schema or ordinary curve path changes. Cubic
///     chord loss is
///     retained separately and does not authorize replacing an existing ordinary cubic channel.
///     Bounds apply before action blending, hierarchy composition, object factorization and vertex evaluation.
/// </remarks>
internal static class BlendNumericDestinationCertificate
{
    /// <summary>Maximum emitted numeric keys, shared with the existing matrix converter.</summary>
    internal const int MaximumKeys = SceneMatrixComponentConversion.MaximumKeys;

    /// <summary>A lower bound, in seconds, on the stored-key distance that the native Float32 fuzzy comparison always matches.</summary>
    /// <remarks>
    ///     An exact frame distance at most the threshold times one minus the unit roundoff rounds to at most the
    ///     threshold, and flushing only moves a difference toward zero, so such a key certainly passes the comparison.
    /// </remarks>
    internal static readonly double CertainKeySearchSeconds = (SceneClockInterval.Exact(KeySearchFrames) *
                                                               SceneClockInterval.Exact(1 - UnitRoundoff) /
                                                               SceneClockInterval.Exact(BlendAnimationAdmission
                                                                   .FramesPerSecond))
        .Low;

    /// <summary>Owns emitted LINEAR/STEP scalar or vector controls and bounds only their qualified Blender evaluation.</summary>
    /// <param name="times">Finite increasing playback seconds, copied before publication.</param>
    /// <param name="values">Component values per key, or incoming/value/outgoing cubic tuples.</param>
    /// <param name="components">One through sixteen independent scalar lanes per key.</param>
    /// <param name="interpolation">The input buffer layout and default outgoing policy.</param>
    /// <param name="segments">Optional explicit outgoing policies; cubic spans become measured endpoint chords.</param>
    /// <param name="token">Cancels private preparation.</param>
    /// <param name="playbackDurationSeconds">Full playback extent, including an endpoint-held tail; null uses the last key.</param>
    /// <returns>Immutable destination buffers and native bounds, without a source approximation or acceptance claim.</returns>
    /// <remarks>
    ///     Chord loss is measured, not silently accepted against a source-dependent threshold. Callers own that
    ///     decision and source correspondence. Work and storage are O(keys * components), bounded before allocation.
    ///     Caller collections must remain stable during the call. No partial buffers are returned after cancellation.
    /// </remarks>
    internal static BlendNumericDestinationResult Prepare(
        IReadOnlyList<float> times, IReadOnlyList<float> values, int components, SceneInterpolation interpolation,
        IReadOnlyList<SceneInterpolation>? segments, CancellationToken token,
        float? playbackDurationSeconds = null)
    {
        token.ThrowIfCancellationRequested();
        ArgumentNullException.ThrowIfNull(times);
        ArgumentNullException.ThrowIfNull(values);
        var cubic = interpolation == SceneInterpolation.CubicSpline;
        if (components is < 1 or > 16 || times.Count is < 1 or > MaximumKeys ||
            values.Count != times.Count * components * (cubic ? 3 : 1) ||
            (segments is not null && segments.Count != times.Count - 1) ||
            interpolation is not (SceneInterpolation.Linear or SceneInterpolation.Step
                or SceneInterpolation.CubicSpline))
        {
            throw new NotSupportedException("A Blender numeric destination has an unsupported shape or work extent.");
        }

        var outputTimes = new float[times.Count];
        var output = new float[times.Count * components];
        var policies = new SceneInterpolation[times.Count - 1];
        for (var key = 0; key < times.Count; key++)
        {
            token.ThrowIfCancellationRequested();
            var time = times[key];
            if (!float.IsFinite(time) || time < 0 || time > BlendAnimationAdmission.MaximumDurationSeconds ||
                (key > 0 && time <= times[key - 1]))
            {
                throw new NotSupportedException(
                    "A Blender numeric destination requires increasing finite playback keys.");
            }

            outputTimes[key] = time;
            for (var lane = 0; lane < components; lane++)
            {
                var value = values[(key * (cubic ? 3 : 1) + (cubic ? 1 : 0)) * components + lane];
                RequireLane(value);
                output[key * components + lane] = value;
            }

            if (key == policies.Length)
            {
                continue;
            }

            var mode = segments is null ? interpolation : segments[key];
            if (mode is not (SceneInterpolation.Linear or SceneInterpolation.Step or SceneInterpolation.CubicSpline) ||
                (mode == SceneInterpolation.CubicSpline && !cubic))
            {
                throw new NotSupportedException("A Blender numeric segment has an unsupported native policy.");
            }

            policies[key] = mode == SceneInterpolation.Step ? SceneInterpolation.Step : SceneInterpolation.Linear;
        }

        var magnitude = MaximumMagnitude(output, token);
        var chordError = 0d;
        if (cubic)
        {
            for (var key = 0; key < policies.Length; key++)
            {
                token.ThrowIfCancellationRequested();
                if ((segments is null ? interpolation : segments[key]) != SceneInterpolation.CubicSpline)
                {
                    continue;
                }

                var span = Chord(values, components, key, times[key + 1] - (double)times[key], token);
                chordError = Math.Max(chordError, span.Error);
                magnitude = Math.Max(magnitude, span.Magnitude);
            }
        }

        var nativeErrors = new double[components];
        for (var key = 0; key < policies.Length; key++)
        {
            token.ThrowIfCancellationRequested();
            if (policies[key] != SceneInterpolation.Linear)
            {
                continue;
            }

            var duration = ((double)times[key + 1] - times[key]) * BlendAnimationAdmission.FramesPerSecond;
            // Native fuzzy lookup returns a key before easing for every frame in these spans.
            // Their full displacement remains in snapError; direct-load flushing is charged below.
            if (UsesOnlyKeyLoads(duration))
            {
                continue;
            }

            for (var lane = 0; lane < components; lane++)
            {
                nativeErrors[lane] = Math.Max(nativeErrors[lane],
                    Linear(output[key * components + lane], output[(key + 1) * components + lane], duration));
            }
        }

        // Direct STEP/endpoint loads can also flush a stored subnormal. Normal constants are exact.
        for (var index = 0; index < output.Length; index++)
        {
            token.ThrowIfCancellationRequested();
            if (Math.Abs((double)output[index]) is > 0 and < MinimumNormal)
            {
                nativeErrors[index % components] = Math.Max(nativeErrors[index % components], MinimumNormal);
            }
        }

        var evaluationError = nativeErrors.Max();
        var playbackEnd = playbackDurationSeconds ?? times[^1];
        if (!float.IsFinite(playbackEnd) || playbackEnd < times[^1] ||
            playbackEnd > BlendAnimationAdmission.MaximumDurationSeconds)
        {
            throw new NotSupportedException(
                "A Blender numeric playback window does not contain its complete key extent.");
        }

        var timeError = PlaybackTimeError(playbackEnd);
        var snapError = Variation(outputTimes, output, components, policies, timeError, token);
        var destinationEnvelope = Envelope(output, nativeErrors, components, token);
        token.ThrowIfCancellationRequested();
        return new BlendNumericDestinationResult(outputTimes, output, components, policies, nativeErrors,
            destinationEnvelope,
            chordError, evaluationError, snapError, timeError, magnitude, playbackEnd);
    }

    /// <summary>Bounds each exact cubic minus its endpoint chord by its two interior Bernstein controls.</summary>
    /// <returns>An outward component error and complete cubic-control magnitude.</returns>
    private static (double Error, double Magnitude) Chord(IReadOnlyList<float> values, int components, int key,
        double duration,
        CancellationToken token)
    {
        var error = 0d;
        var magnitude = 1d;
        var third = SceneClockInterval.Around(duration, Math.ScaleB(duration, -52)) / SceneClockInterval.Exact(3);
        for (var lane = 0; lane < components; lane++)
        {
            token.ThrowIfCancellationRequested();
            var left = values[(key * 3 + 1) * components + lane];
            var right = values[((key + 1) * 3 + 1) * components + lane];
            var outgoing = values[(key * 3 + 2) * components + lane];
            var incoming = values[(key + 1) * 3 * components + lane];
            if (!float.IsFinite(outgoing) || !float.IsFinite(incoming))
            {
                throw new NotSupportedException("A Blender numeric cubic has a nonfinite derivative.");
            }

            if (left == right && outgoing == 0 && incoming == 0)
            {
                magnitude = Math.Max(magnitude, Math.Abs((double)left));
                continue;
            }

            var p0 = SceneClockInterval.Exact(left);
            var p3 = SceneClockInterval.Exact(right);
            var p1 = p0 + SceneClockInterval.Exact(outgoing) * third;
            var p2 = p3 - SceneClockInterval.Exact(incoming) * third;
            var chord1 = (p0 * SceneClockInterval.Exact(2) + p3) / SceneClockInterval.Exact(3);
            var chord2 = (p0 + p3 * SceneClockInterval.Exact(2)) / SceneClockInterval.Exact(3);
            error = Math.Max(error, Math.Max((p1 - chord1).Magnitude(), (p2 - chord2).Magnitude()));
            magnitude = Math.Max(magnitude,
                Math.Max(Math.Max(p0.Magnitude(), p3.Magnitude()), Math.Max(p1.Magnitude(), p2.Magnitude())));
        }

        if (!double.IsFinite(error) || !double.IsFinite(magnitude))
        {
            throw new NotSupportedException("A Blender numeric cubic has no finite analytic destination enclosure.");
        }

        return (error, magnitude);
    }

    /// <summary>Includes frame input rounding, subnormal flushing and the native fuzzy comparison's own rounding.</summary>
    private static double PlaybackTimeError(float lastSeconds)
    {
        var comparison = Divide(Add(KeySearchFrames, MinimumNormal), 1 - UnitRoundoff);
        var frameError = Round((double)lastSeconds * BlendAnimationAdmission.FramesPerSecond);
        return Divide(Add(comparison, Add(frameError, MinimumNormal)), BlendAnimationAdmission.FramesPerSecond);
    }

    /// <summary>Frame-input rounding and subnormal flushing alone, in seconds, excluding the fuzzy key-search reach.</summary>
    /// <param name="lastSeconds">The admitted playback end; its frame bounds the rounding of every earlier frame.</param>
    /// <returns>An outward bound on how far the native evaluation frame can lie from an exact stored instant.</returns>
    internal static double FrameTimeError(float lastSeconds)
    {
        return Divide(Add(Round((double)lastSeconds * BlendAnimationAdmission.FramesPerSecond), MinimumNormal),
            BlendAnimationAdmission.FramesPerSecond);
    }

    /// <summary>Bounds displacement by smooth total slope plus all STEP variation in any overlapping snap window.</summary>
    /// <remarks>
    ///     Two pointers and outward prefix sums make dense-key handling O(components times keys), without a closest-key
    ///     assumption.
    /// </remarks>
    private static double Variation(float[] times, float[] values, int components,
        SceneInterpolation[] policies, double timeError, CancellationToken token)
    {
        var slope = 0d;
        var prefix = new SceneClockInterval[times.Length];
        prefix[0] = SceneClockInterval.Exact(0);
        for (var key = 0; key < policies.Length; key++)
        {
            token.ThrowIfCancellationRequested();
            var change = 0d;
            for (var lane = 0; lane < components; lane++)
            {
                change = Math.Max(change, (SceneClockInterval.Exact(values[(key + 1) * components + lane]) -
                                           SceneClockInterval.Exact(values[key * components + lane])).Magnitude());
            }

            if (policies[key] == SceneInterpolation.Linear)
            {
                var duration = (SceneClockInterval.Exact(times[key + 1]) - SceneClockInterval.Exact(times[key])).Low;
                slope = Math.Max(slope, Divide(change, duration));
                prefix[key + 1] = prefix[key];
            }
            else
            {
                prefix[key + 1] = prefix[key] + SceneClockInterval.Exact(change);
            }
        }

        var stepError = 0d;
        var first = 1;
        var window = Multiply(2, timeError);
        for (var last = 1; last < times.Length; last++)
        {
            token.ThrowIfCancellationRequested();
            while (first < last &&
                   (SceneClockInterval.Exact(times[last]) - SceneClockInterval.Exact(times[first])).Low >
                   window)
            {
                first++;
            }

            stepError = Math.Max(stepError, (prefix[last] - prefix[first - 1]).High);
        }

        var range = 0d;
        for (var lane = 0; lane < components; lane++)
        {
            var low = (double)values[lane];
            var high = low;
            for (var key = 1; key < times.Length; key++)
            {
                token.ThrowIfCancellationRequested();
                low = Math.Min(low, values[key * components + lane]);
                high = Math.Max(high, values[key * components + lane]);
            }

            if (high > low)
            {
                range = Math.Max(range, (SceneClockInterval.Exact(high) - SceneClockInterval.Exact(low)).High);
            }
        }

        return Math.Min(range, Add(Multiply(slope, timeError), stepError));
    }

    /// <summary>Encloses all exact stored chords and STEP values, widened by the complete applicable runtime error.</summary>
    /// <param name="values">Finite components per key, already validated by the owning converter.</param>
    /// <param name="errors">Finite nonnegative component-error bounds.</param>
    /// <param name="token">Cancels every key visit.</param>
    /// <param name="components">The validated number of independent lanes per key.</param>
    /// <returns>The original midpoint-radius enclosure shared by numeric destination and matrix source evidence.</returns>
    internal static SceneClockInterval[] Envelope(IReadOnlyList<float> values, IReadOnlyList<double> errors,
        int components, CancellationToken token)
    {
        var lanes = new SceneClockInterval[components];
        for (var lane = 0; lane < components; lane++)
        {
            token.ThrowIfCancellationRequested();
            var low = (double)values[lane];
            var high = low;
            for (var key = 1; key < values.Count / components; key++)
            {
                token.ThrowIfCancellationRequested();
                low = Math.Min(low, values[key * components + lane]);
                high = Math.Max(high, values[key * components + lane]);
            }

            var center = low * .5 + high * .5;
            var radius = Math.Max((SceneClockInterval.Exact(center) - SceneClockInterval.Exact(low)).Magnitude(),
                (SceneClockInterval.Exact(high) - SceneClockInterval.Exact(center)).Magnitude());
            var range = radius == 0 && errors[lane] == 0
                ? SceneClockInterval.Exact(center)
                : SceneClockInterval.Around(center, Add(radius, errors[lane]));
            lanes[lane] = SceneClockInterval.FromBounds(range.Low, range.High);
        }

        token.ThrowIfCancellationRequested();
        return lanes;
    }

    /// <summary>Refuses nonfinite components rather than constructing a meaningless numeric certificate.</summary>
    private static void RequireLane(float value)
    {
        if (!float.IsFinite(value))
        {
            throw new NotSupportedException("A Blender numeric destination requires finite numeric components.");
        }
    }

    /// <summary>Returns the finite Float32 key magnitude without changing its normalization floor.</summary>
    private static double MaximumMagnitude(IReadOnlyList<float> values, CancellationToken token)
    {
        var maximum = 1d;
        foreach (var value in values)
        {
            token.ThrowIfCancellationRequested();
            maximum = Math.Max(maximum, Math.Abs((double)value));
        }

        return maximum;
    }
}
#pragma warning restore S1244
