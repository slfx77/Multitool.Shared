// SPDX-License-Identifier: 0BSD

using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Models.Export;
using static Slfx77.Multitool.Media.Blender.BlendGrannySrtDestinationArithmetic;

#pragma warning disable S1244 // Exact affine constants, zero derivatives and zero certified errors are structural conditions.

namespace Slfx77.Multitool.Media.Blender;

/// <summary>Produces exactly the LINEAR/STEP matrix buffers whose native evaluation this certificate encloses.</summary>
/// <remarks>
/// The admitted destination is Blender 5.1.1, unmodified scalar F-curves at 32 fps with CONSTANT extrapolation,
/// as created by import_model.py. Native key search uses a Float32 1e-4-frame tolerance; see
/// https://github.com/blender/blender/blob/v5.1.1/source/blender/blenkernel/intern/fcurve.cc .
/// Any nearby key can win the binary search. The variation bound therefore covers the full snap window,
/// including dense keys and STEP jumps, rather than assuming nearest-key selection. Float32 frame input
/// rounding is included. Retimed cubics become certified endpoint chords before import, avoiding assumptions
/// about native Bezier root solving. No source/clock metadata, importer schema or ordinary curve path changes.
/// Bounds apply before action blending, hierarchy composition, object factorization and vertex evaluation.
/// </remarks>
internal static class BlendGrannySrtDestinationCertificate
{
    internal const double MaximumNormalizedChordError = 1e-6;
    private const int Width = 16;

    /// <summary>Certifies source, clock and native destination losses without recursive lowering or sampled fitting.</summary>
    /// <param name="curve">The source-owned typed SRT channel with its original clip context.</param>
    /// <param name="token">Cancels conversion and each bounded traversal before publishing any buffers.</param>
    /// <returns>The final emitted controls, independent error charges and complete finite local enclosures.</returns>
    /// <exception cref="NotSupportedException">The shape, finite arithmetic, chord allowance or work budget cannot be certified.</exception>
    internal static BlendGrannySrtDestinationResult Analyze(BlendAnimationCurve curve, CancellationToken token)
    {
        var source = BlendAnimationGrannySrtCurves.Source(curve, token);
        IReadOnlyList<float> times = source.Times, values = source.Values;
        IReadOnlyList<SceneInterpolation>? segments = BlendAnimationGrannySrtCurves.Segments(source, token);
        var interpolation = SceneInterpolation.Linear;
        var clockError = 0d;
        if (BlendAnimationClockCurves.HasClock(curve))
        {
            var clock = BlendAnimationGrannySrtCurves.LowerClock(curve, source, token);
            times = clock.Times;
            values = clock.Values;
            segments = clock.SegmentInterpolations;
            interpolation = clock.Interpolation;
            var error = clock.TimeTier.Used ? Math.Max(clock.ValueError, clock.TimeTier.ValueError) : clock.ValueError;
            clockError = Add(Divide(error, clock.Precision.Factor), BlendAnimationGrannySrtCurves.ClockBridgeError(source, token));
        }
        return Prepare(source, times, values, interpolation, segments, clockError, token, curve.PlaybackDurationSeconds);
    }

    /// <summary>Certifies the actual post-clock buffers; also provides a focused seam for arithmetic regression tests.</summary>
    /// <param name="source">The independently bounded source approximation.</param><param name="times">Playback seconds.</param>
    /// <param name="values">Sixteen values per key, or incoming/value/outgoing cubic tuples.</param>
    /// <param name="interpolation">The input buffer layout and default outgoing policy.</param>
    /// <param name="segments">Optional explicit outgoing policies.</param><param name="clockError">Already proved absolute clock error.</param>
    /// <param name="token">Cancels private preparation.</param>
    /// <param name="playbackDurationSeconds">Full playback extent, including an endpoint-held tail; null uses the last key.</param>
    /// <returns>Immutable final keys and complete error evidence, only after every admission check passes.</returns>
    internal static BlendGrannySrtDestinationResult Prepare(SceneGranny1SrtComponentConversionResult source,
        IReadOnlyList<float> times, IReadOnlyList<float> values, SceneInterpolation interpolation,
        IReadOnlyList<SceneInterpolation>? segments, double clockError, CancellationToken token,
        float? playbackDurationSeconds = null)
    {
        token.ThrowIfCancellationRequested();
        var cubic = interpolation == SceneInterpolation.CubicSpline;
        if (times.Count is < 1 or > SceneGranny1SrtComponentConversion.MaximumKeys ||
            values.Count != times.Count * Width * (cubic ? 3 : 1) ||
            (segments is not null && segments.Count != times.Count - 1) ||
            interpolation is not (SceneInterpolation.Linear or SceneInterpolation.Step or SceneInterpolation.CubicSpline) ||
            !double.IsFinite(clockError) || clockError < 0)
            throw new NotSupportedException("A Blender Granny SRT destination has an unsupported shape or work extent.");

        var outputTimes = new float[times.Count];
        var output = new float[times.Count * Width];
        var policies = new SceneInterpolation[times.Count - 1];
        for (var key = 0; key < times.Count; key++)
        {
            token.ThrowIfCancellationRequested();
            var time = times[key];
            if (!float.IsFinite(time) || time < 0 || time > BlendAnimationAdmission.MaximumDurationSeconds ||
                (key > 0 && time <= times[key - 1]))
                throw new NotSupportedException("A Blender Granny SRT destination requires increasing finite playback keys.");
            outputTimes[key] = time;
            for (var lane = 0; lane < Width; lane++)
            {
                var value = values[(key * (cubic ? 3 : 1) + (cubic ? 1 : 0)) * Width + lane];
                RequireLane(value, lane);
                output[key * Width + lane] = value;
            }
            if (key == policies.Length) continue;
            var mode = segments is null ? interpolation : segments[key];
            if (mode is not (SceneInterpolation.Linear or SceneInterpolation.Step or SceneInterpolation.CubicSpline) ||
                (mode == SceneInterpolation.CubicSpline && !cubic))
                throw new NotSupportedException("A Blender Granny SRT segment has an unsupported native policy.");
            policies[key] = mode == SceneInterpolation.Step ? SceneInterpolation.Step : SceneInterpolation.Linear;
        }

        var magnitude = Math.Max(source.Magnitude, MaximumMagnitude(output));
        var chordError = 0d;
        if (cubic)
            for (var key = 0; key < policies.Length; key++)
            {
                token.ThrowIfCancellationRequested();
                if ((segments is null ? interpolation : segments[key]) != SceneInterpolation.CubicSpline) continue;
                var span = Chord(values, key, times[key + 1] - (double)times[key], token);
                chordError = Math.Max(chordError, span.Error);
                magnitude = Math.Max(magnitude, span.Magnitude);
            }
        if (Divide(chordError, magnitude) > MaximumNormalizedChordError)
            throw new NotSupportedException("A retimed Granny SRT cubic exceeds the separate 1e-6 destination chord allowance.");

        var nativeErrors = new double[Width];
        for (var key = 0; key < policies.Length; key++)
        {
            token.ThrowIfCancellationRequested();
            if (policies[key] != SceneInterpolation.Linear) continue;
            var duration = ((double)times[key + 1] - times[key]) * BlendAnimationAdmission.FramesPerSecond;
            // Native fuzzy lookup returns a key before easing for every frame in these spans.
            // Their full displacement remains in snapError; direct-load flushing is charged below.
            if (UsesOnlyKeyLoads(duration)) continue;
            for (var lane = 0; lane < Width; lane++)
                nativeErrors[lane] = Math.Max(nativeErrors[lane], Linear(output[key * Width + lane], output[(key + 1) * Width + lane], duration));
        }
        // Direct STEP/endpoint loads can also flush a stored subnormal. Normal constants are exact.
        for (var index = 0; index < output.Length; index++)
            if (Math.Abs((double)output[index]) is > 0 and < MinimumNormal)
                nativeErrors[index % Width] = Math.Max(nativeErrors[index % Width], MinimumNormal);

        var evaluationError = nativeErrors.Max();
        var playbackEnd = playbackDurationSeconds ?? times[^1];
        if (!float.IsFinite(playbackEnd) || playbackEnd < times[^1] || playbackEnd > BlendAnimationAdmission.MaximumDurationSeconds)
            throw new NotSupportedException("A Blender Granny SRT playback window does not contain its complete key extent.");
        var timeError = PlaybackTimeError(playbackEnd);
        var snapError = Variation(outputTimes, output, policies, timeError, token);
        var sourceError = Math.Max(source.MaximumAbsoluteComponentError, source.MaximumAbsoluteBridgeError);
        var complete = Add(Add(sourceError, clockError), Add(chordError, Add(evaluationError, snapError)));
        if (!double.IsFinite(complete)) throw new NotSupportedException("A Granny SRT complete local error is nonfinite.");
        var sourceEnvelope = Envelope(source.Values, Enumerable.Repeat(sourceError, Width).ToArray());
        var destinationEnvelope = Envelope(output, nativeErrors);
        token.ThrowIfCancellationRequested();
        return new BlendGrannySrtDestinationResult(source, Array.AsReadOnly(outputTimes), Array.AsReadOnly(output),
            Array.AsReadOnly(policies), sourceEnvelope, destinationEnvelope, sourceError, clockError, chordError,
            evaluationError, snapError, timeError, magnitude, complete);
    }

    /// <summary>Bounds each exact cubic minus its endpoint chord by its two interior Bernstein controls.</summary>
    /// <returns>An outward component error and complete cubic-control magnitude, with exact affine border preserved.</returns>
    private static (double Error, double Magnitude) Chord(IReadOnlyList<float> values, int key, double duration,
        CancellationToken token)
    {
        var error = 0d;
        var magnitude = 1d;
        var third = SceneClockInterval.Around(duration, Math.ScaleB(duration, -52)) / SceneClockInterval.Exact(3);
        for (var lane = 0; lane < Width; lane++)
        {
            token.ThrowIfCancellationRequested();
            var left = values[(key * 3 + 1) * Width + lane];
            var right = values[((key + 1) * 3 + 1) * Width + lane];
            var outgoing = values[(key * 3 + 2) * Width + lane];
            var incoming = values[(key + 1) * 3 * Width + lane];
            if (!float.IsFinite(outgoing) || !float.IsFinite(incoming) ||
                ((lane & 3) == 3 && (outgoing != 0 || incoming != 0)))
                throw new NotSupportedException("A Granny SRT cubic has a nonfinite derivative or nonaffine border.");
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
            magnitude = Math.Max(magnitude, Math.Max(Math.Max(p0.Magnitude(), p3.Magnitude()), Math.Max(p1.Magnitude(), p2.Magnitude())));
        }
        if (!double.IsFinite(error) || !double.IsFinite(magnitude))
            throw new NotSupportedException("A Granny SRT cubic has no finite analytic destination enclosure.");
        return (error, magnitude);
    }

    /// <summary>Includes frame input rounding, subnormal flushing and the native fuzzy comparison's own rounding.</summary>
    private static double PlaybackTimeError(float lastSeconds)
    {
        var comparison = Divide(Add(KeySearchFrames, MinimumNormal), 1 - UnitRoundoff);
        var frameError = Round((double)lastSeconds * BlendAnimationAdmission.FramesPerSecond);
        return Divide(Add(comparison, Add(frameError, MinimumNormal)), BlendAnimationAdmission.FramesPerSecond);
    }

    /// <summary>Bounds displacement by smooth total slope plus all STEP variation in any overlapping snap window.</summary>
    /// <remarks>Two pointers and outward prefix sums make dense-key handling O(16 n), without a closest-key assumption.</remarks>
    private static double Variation(float[] times, float[] values,
        SceneInterpolation[] policies, double timeError, CancellationToken token)
    {
        var slope = 0d;
        var prefix = new SceneClockInterval[times.Length];
        prefix[0] = SceneClockInterval.Exact(0);
        for (var key = 0; key < policies.Length; key++)
        {
            token.ThrowIfCancellationRequested();
            var change = 0d;
            for (var lane = 0; lane < Width; lane++)
                change = Math.Max(change, (SceneClockInterval.Exact(values[(key + 1) * Width + lane]) -
                    SceneClockInterval.Exact(values[key * Width + lane])).Magnitude());
            if (policies[key] == SceneInterpolation.Linear)
            {
                var duration = (SceneClockInterval.Exact(times[key + 1]) - SceneClockInterval.Exact(times[key])).Low;
                slope = Math.Max(slope, Divide(change, duration));
                prefix[key + 1] = prefix[key];
            }
            else prefix[key + 1] = prefix[key] + SceneClockInterval.Exact(change);
        }
        var stepError = 0d;
        var first = 1;
        var window = Multiply(2, timeError);
        for (var last = 1; last < times.Length; last++)
        {
            token.ThrowIfCancellationRequested();
            while (first < last && (SceneClockInterval.Exact(times[last]) - SceneClockInterval.Exact(times[first])).Low > window) first++;
            stepError = Math.Max(stepError, (prefix[last] - prefix[first - 1]).High);
        }
        var range = 0d;
        for (var lane = 0; lane < Width; lane++)
        {
            var low = (double)values[lane];
            var high = low;
            for (var key = 1; key < times.Length; key++)
            {
                low = Math.Min(low, values[key * Width + lane]);
                high = Math.Max(high, values[key * Width + lane]);
            }
            if (high > low) range = Math.Max(range, (SceneClockInterval.Exact(high) - SceneClockInterval.Exact(low)).High);
        }
        return Math.Min(range, Add(Multiply(slope, timeError), stepError));
    }

    /// <summary>Encloses all exact stored chords and STEP values, widened by the complete applicable runtime error.</summary>
    private static SceneAffineMatrixEnvelope Envelope(IReadOnlyList<float> values, double[] errors)
    {
        var lanes = new SceneClockInterval[Width];
        for (var lane = 0; lane < Width; lane++)
        {
            if ((lane & 3) == 3)
            {
                lanes[lane] = SceneClockInterval.Exact(lane == 15 ? 1 : 0);
                continue;
            }
            var low = (double)values[lane];
            var high = low;
            for (var key = 1; key < values.Count / Width; key++)
            {
                low = Math.Min(low, values[key * Width + lane]);
                high = Math.Max(high, values[key * Width + lane]);
            }
            var center = low * .5 + high * .5;
            var radius = Math.Max((SceneClockInterval.Exact(center) - SceneClockInterval.Exact(low)).Magnitude(),
                (SceneClockInterval.Exact(high) - SceneClockInterval.Exact(center)).Magnitude());
            lanes[lane] = radius == 0 && errors[lane] == 0 ? SceneClockInterval.Exact(center) :
                SceneClockInterval.Around(center, Add(radius, errors[lane]));
        }
        return new SceneAffineMatrixEnvelope(lanes);
    }

    /// <summary>Refuses malformed components rather than silently projecting perspective into an affine certificate.</summary>
    private static void RequireLane(float value, int lane)
    {
        if (!float.IsFinite(value) || ((lane & 3) == 3 && value != (lane == 15 ? 1 : 0)))
            throw new NotSupportedException("A Blender Granny SRT destination requires finite affine matrix components.");
    }

    /// <summary>Returns the finite Float32 key magnitude without changing its normalization floor.</summary>
    private static double MaximumMagnitude(IReadOnlyList<float> values)
    {
        var maximum = 1d;
        foreach (var value in values) maximum = Math.Max(maximum, Math.Abs((double)value));
        return maximum;
    }
}
#pragma warning restore S1244
