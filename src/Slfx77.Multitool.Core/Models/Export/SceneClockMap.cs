// SPDX-License-Identifier: 0BSD

namespace Slfx77.Multitool.Core.Models.Export;

#pragma warning disable S1244 // Boundaries are compared exactly because each is produced by the same closed-form expression on both sides; a tolerance would merge distinct pieces or miss a zero-length interval.
/// <summary>
///     Enumerates the exact affine pieces of <see cref="SceneAnimationClock.Map" /> and of its clip-then-track
///     composition.
/// </summary>
/// <remarks>
///     Each clock maps its input piecewise affinely: slope +f inside a Clamp interval and zero outside it; slope +f
///     between Loop wraps, where the position jumps back to the start; slope +f and -f alternating at Reverse turnarounds.
///     Breakpoints are solved in closed form from frequency, phase, start and stop, so a long window is not stepped
///     through and positions reached at a boundary carry the clock's exact start or stop. The enumeration mirrors
///     <see cref="SceneAnimationClock.Map" />, including its start-anchored Reverse and its positive-modulo Loop; the
///     tests
///     compare the two directly. The evaluator rounds the clip clock's output to Float32 before the track clock maps it.
///     Large visible rounding is represented by exact held runs; ordinary affine spans require the caller's independent
///     curve-sensitive error certificate. A clock that <see cref="SceneClockExactness" /> proves exactly affine on the
///     Float32
///     inputs a span reaches contributes no Float32 rounding to that certificate, and at most its binary64 arithmetic
///     slack,
///     so an exact clock such as a unit-frequency Loop from zero admits whole cycles at any channel allowance. A clock's
///     unused range does not set the arithmetic tolerance. Actual pre-modulo cycle cells split discontinuities before
///     bisection, including the initial held prefix of a descending Loop. Where bisection reaches the held-step floor, or
///     a
///     span's composed Float32 source values are as few, an optional second callback lets a writer's visual time tier
///     admit
///     the certified affine span instead of exact held steps.
/// </remarks>
public static class SceneClockMap
{
    /// <summary>The refusal reason when a window needs more pieces or keys than the derived-key budget allows.</summary>
    public const string BudgetMessage = "The clock window needs more output keys than the derived-key budget allows.";

    /// <summary>The refusal reason when the held steps that reproduce a rounded clip-clock output exceed the budget.</summary>
    public const string RoundingBudgetMessage =
        "Reproducing the rounded source clock within the declared channel bound needs more held steps or subdivision work than the derived-key budget allows.";

    /// <summary>The reached-timeline heuristic that selects exact held runs before curve-sensitive certification.</summary>
    /// <remarks>
    ///     This is not an admission bound. Spans below this trigger still require the independent channel-error
    ///     certificate passed to <c>Enumerate</c>. Neither this trigger nor that value bound replaces the separate
    ///     emitted-key displacement bound.
    /// </remarks>
    public const double MaximumIntermediateErrorUlp = 2;

    /// <summary>A clock proven exact on its reached inputs contributes no rounding.</summary>
    private const int ProvenExact = 0;

    /// <summary>A clock proven exact on its reached inputs is charged only its binary64 arithmetic slack.</summary>
    private const int ProvenSlack = 1;

    /// <summary>A clock without a proof is charged its conservative Float32 and binary64 bound.</summary>
    private const int Unproven = 2;

    /// <summary>Whether the clock repeats its interval for ever: a nondegenerate Loop or Reverse with nonzero frequency.</summary>
    /// <param name="clock">The source clock.</param>
    /// <returns>True for a repeating cycle; Clamp, zero-length intervals and zero frequency hold instead.</returns>
    public static bool Repeats(SceneAnimationClock clock)
    {
        return clock.Cycle != SceneAnimationCycle.Clamp && clock.StopSeconds > clock.StartSeconds &&
               clock.Frequency != 0;
    }

    /// <summary>The output time after which a clock started at input zero either holds or repeats.</summary>
    /// <param name="clock">The source clock.</param>
    /// <returns>
    ///     For Clamp, when the input reaches the far endpoint (zero if it starts there); for Loop, one interval;
    ///     for Reverse, one interval out and back; zero for a zero-length interval or zero frequency.
    /// </returns>
    public static double Extent(SceneAnimationClock clock)
    {
        double frequency = clock.Frequency,
            phase = clock.PhaseSeconds,
            start = clock.StartSeconds,
            stop = clock.StopSeconds;
        var length = stop - start;
        if (length == 0 || frequency == 0)
        {
            return 0;
        }

        if (clock.Cycle == SceneAnimationCycle.Clamp)
        {
            return Math.Max(0, ((frequency > 0 ? stop : start) - phase) / frequency);
        }

        return (clock.Cycle == SceneAnimationCycle.Loop ? length : 2 * length) / Math.Abs(frequency);
    }

    /// <summary>Enumerates the source time of one track over the output window, applying the clip clock first.</summary>
    /// <param name="clip">The optional clip clock; null is the identity.</param>
    /// <param name="track">The optional track clock applied to the clip clock's output; null is the identity.</param>
    /// <param name="window">The finite nonnegative output window in seconds.</param>
    /// <param name="maximumPieces">The refusal limit on the number of pieces.</param>
    /// <param name="token">Cancels long enumerations.</param>
    /// <param name="admitTimeError">
    ///     For each continuous affine candidate, certifies the complete channel error over
    ///     its reached source interval and the stated source-time perturbation. Null preserves the analytic map-only
    ///     inspection API and provides no channel-value certificate.
    /// </param>
    /// <param name="sampleFinalClock">
    ///     Enumerate held fallback runs by the final composed Float32 source value,
    ///     retaining narrow source transitions stretched by an inner clock without expanding every outer value.
    /// </param>
    /// <returns>Contiguous pieces covering [0, window] in increasing output time.</returns>
    /// <exception cref="NotSupportedException">The window requires too many pieces or held steps for the budget.</exception>
    /// <exception cref="OperationCanceledException">The caller canceled traversal.</exception>
    public static List<SceneClockPiece> Enumerate(SceneAnimationClock? clip, SceneAnimationClock? track, double window,
        int maximumPieces, CancellationToken token, Func<double, double, double, bool>? admitTimeError = null,
        bool sampleFinalClock = false)
    {
        return Enumerate(clip, track, window, maximumPieces, admitTimeError, sampleFinalClock, null, token);
    }

    /// <summary>Enumerates composed source time with an additional admission callback at the held-step floor.</summary>
    /// <param name="clip">The optional outer clock; null is identity.</param>
    /// <param name="track">The optional inner clock; null is identity.</param>
    /// <param name="window">The finite nonnegative output window in seconds.</param>
    /// <param name="maximumPieces">The refusal limit on pieces.</param>
    /// <param name="token">Cancels long enumerations.</param>
    /// <param name="admitTimeError">
    ///     Certifies the channel error of a continuous affine candidate's reached source range
    ///     and time perturbation. Null retains map-only inspection and ignores the floor callback.
    /// </param>
    /// <param name="sampleFinalClock">
    ///     Enumerate held runs by the final composed Float32 source value, preserving narrow
    ///     source transitions without expanding every outer value.
    /// </param>
    /// <param name="admitAtFloor">
    ///     Consulted only with <paramref name="admitTimeError" />, for a continuous affine
    ///     candidate whose source-time error is certified, which <paramref name="admitTimeError" /> refused, and which
    ///     bisection can no longer usefully divide: at most 64 output instants, clip values or composed Float32 source values,
    ///     or no representable midpoint. Returning true keeps the affine span instead of its exact held steps or further
    ///     bisection. It receives the same reached source interval and time error. Null keeps exact held steps and
    ///     bisection, as before this parameter existed.
    /// </param>
    /// <returns>Contiguous pieces covering [0, window] in increasing output time.</returns>
    /// <exception cref="NotSupportedException">
    ///     The window would need more than <paramref name="maximumPieces" /> pieces,
    ///     held steps for a rounded clip-clock output included.
    /// </exception>
    /// <exception cref="OperationCanceledException">The caller canceled traversal.</exception>
    public static List<SceneClockPiece> Enumerate(SceneAnimationClock? clip, SceneAnimationClock? track, double window,
        int maximumPieces, Func<double, double, double, bool>? admitTimeError,
        bool sampleFinalClock, Func<double, double, double, bool>? admitAtFloor, CancellationToken token)
    {
        if (!double.IsFinite(window) || window < 0)
        {
            throw new NotSupportedException("The clock output window is not a finite nonnegative time.");
        }

        var outer = new List<SceneClockPiece>();
        if (clip is null)
        {
            outer.Add(new SceneClockPiece(0, window, 0, window, 1));
        }
        else
        {
            Append(clip, 0, window, 0, 1, outer, maximumPieces, token);
        }

        if (track is null && admitTimeError is null)
        {
            return outer;
        }

        var result = new List<SceneClockPiece>();
        long visits = 0;
        // Every certified span proves the same two clocks, so their range-independent proof quantities are scaled once.
        var clipBasis = admitTimeError is null || clip is null ? null : SceneClockExactness.Basis(clip);
        var trackBasis = admitTimeError is null || track is null ? null : SceneClockExactness.Basis(track);
        foreach (var piece in outer)
        {
            token.ThrowIfCancellationRequested();
            var visibleRounding = clip is not null && track is not null && RoundingIsVisible(track, piece);
            if (admitTimeError is null && visibleRounding)
            {
                AppendSteps(clip, track, piece, result, maximumPieces, sampleFinalClock, token);
            }
            else if (admitTimeError is null)
            {
                Append(track!, piece.OutputStart, piece.OutputStop, piece.SourceStart, piece.Slope, result,
                    maximumPieces, token);
            }
            else
            {
                var composed = new List<SceneClockPiece>();
                if (track is null)
                {
                    composed.Add(piece);
                }
                else
                {
                    try
                    {
                        Append(track, piece.OutputStart, piece.OutputStop, piece.SourceStart, piece.Slope, composed,
                            maximumPieces, token);
                    }
                    catch (NotSupportedException exception) when (visibleRounding &&
                                                                  SceneBoundResourceFailure
                                                                      .IsResourceFailure(exception))
                    {
                        throw SceneBoundResourceFailure.Create(RoundingBudgetMessage, exception);
                    }
                }

                foreach (var inner in composed)
                {
                    AppendCertified(clip, track, clipBasis, trackBasis, piece, inner, admitTimeError, admitAtFloor,
                        result,
                        maximumPieces, 0, ref visits, sampleFinalClock, token);
                }
            }
        }

        return result;
    }

    /// <summary>Enumerates exact STEP-value runs without enumerating every rounded intermediate clock value.</summary>
    /// <remarks>
    ///     Within one pair of cycle cells, source time and the selected authored key index are monotone.
    ///     Bisection finds the first representable instant selecting a different key, including backwards playback and
    ///     rounded transitions. Only actual key changes consume output pieces; a long hold costs constant work.
    /// </remarks>
    public static List<SceneClockPiece> EnumerateStep(SceneAnimationClock? clip, SceneAnimationClock? track,
        double window, SceneLoweredCurve curve, int maximumPieces, CancellationToken token)
    {
        if (!double.IsFinite(window) || window < 0 || window > float.MaxValue)
        {
            throw new NotSupportedException("The clock output window is not a finite nonnegative Float32 time.");
        }

        var result = new List<SceneClockPiece>();
        var last = SceneClockSampling.Last(window);
        if (last < 0)
        {
            var held = SceneClockSampling.Map(clip, track, 0);
            Add(result, new SceneClockPiece(0, window, held, held, 0), maximumPieces);
            return result;
        }

        double start = 0;
        foreach (var range in SceneClockSampling.MonotoneRanges(clip, track, 0, last, maximumPieces, token))
        {
            var instant = range.First;

            // <summary>Selects the held STEP key after mapping an output instant through the captured clip and track clocks.</summary>
            // <param name="seconds">The Float32 output instant within the current monotone clock range.</param>
            // <returns>The last key at or before the mapped source time, clamped to key zero before the first key.</returns>
            // <remarks>Borrows the existing curve and clocks; cancellation is checked by the surrounding enumeration.</remarks>
            int Key(float seconds)
            {
                return Math.Max(0, curve.UpperBound(SceneClockSampling.Map(clip, track, seconds)) - 1);
            }

            while (true)
            {
                token.ThrowIfCancellationRequested();
                var next = SceneClockSampling.NextChange(instant, range.Last, Key, token);
                var end = next is { } change ? change : range.Last < last ? MathF.BitIncrement(range.Last) : window;
                var held = (double)SceneClockSampling.Map(clip, track, instant);
                Add(result, new SceneClockPiece(start, end, held, held, 0), maximumPieces);
                start = end;
                if (next is not { } following)
                {
                    break;
                }

                instant = following;
            }
        }

        return result;
    }

    /// <summary>Retains an affine span only with a channel-sensitive bound; otherwise subdivides or emits exact runs.</summary>
    /// <remarks>
    ///     Subdivision is bounded by the derived-key budget times four and by the complete Float32 exponent
    ///     range. Tiny rejected spans use exact clock samples, unless the optional floor callback admits the span's
    ///     certified time error instead; that callback is also asked, before bisecting further, when the span's composed
    ///     Float32 source values number at most 64. The callbacks are invoked only after clock discontinuities have been
    ///     excluded;
    ///     their bound must cover every source key segment touched by the stated time perturbation. The bases are the clip's
    ///     and track's <see cref="SceneClockExactnessBasis" />, null where the clock is null.
    /// </remarks>
    private static void AppendCertified(SceneAnimationClock? clip, SceneAnimationClock? track,
        SceneClockExactnessBasis? clipBasis, SceneClockExactnessBasis? trackBasis, SceneClockPiece outer,
        SceneClockPiece piece, Func<double, double, double, bool> admitTimeError,
        Func<double, double, double, bool>? admitAtFloor, List<SceneClockPiece> output, int maximumPieces, int depth,
        ref long visits, bool sampleFinalClock, CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        if (++visits > (long)maximumPieces * 4 || depth > 384)
        {
            throw SceneBoundResourceFailure.Create(RoundingBudgetMessage);
        }

        if (outer.Slope == 0 || track is { Frequency: 0 } ||
            (track is not null && track.StartSeconds.Equals(track.StopSeconds)) ||
            !(piece.OutputStop > piece.OutputStart))
        {
            var held = SceneClockSampling.Map(clip, track, SceneClockSampling.First(piece.OutputStart));
            Add(output, new SceneClockPiece(piece.OutputStart, piece.OutputStop, held, held, 0), maximumPieces);
            return;
        }

        var certified = TryTimeError(clip, track, clipBasis, trackBasis, outer, piece, out var error);
        var sourceMinimum = Math.Min(piece.SourceStart, piece.SourceStop);
        var sourceMaximum = Math.Max(piece.SourceStart, piece.SourceStop);
        if (certified && admitTimeError(sourceMinimum, sourceMaximum, error))
        {
            Add(output, piece, maximumPieces);
            return;
        }

        var first = SceneClockSampling.First(piece.OutputStart);
        var last = SceneClockSampling.Last(piece.OutputStop);
        var a = outer.SourceStart + outer.Slope * (piece.OutputStart - outer.OutputStart);
        var b = outer.SourceStart + outer.Slope * (piece.OutputStop - outer.OutputStart);
        var instants = (long)BitConverter.SingleToInt32Bits(last) - BitConverter.SingleToInt32Bits(first) + 1;
        var clipValues = Math.Abs(Ordinal((float)a) - Ordinal((float)b)) + 3;
        var sourceValues = sampleFinalClock && first <= last
            ? Math.Abs(Ordinal(SceneClockSampling.Map(clip, track, first)) -
                       Ordinal(SceneClockSampling.Map(clip, track, last))) + 3
            : long.MaxValue;
        var middle = (float)(piece.OutputStart + (piece.OutputStop - piece.OutputStart) / 2);
        var atFloor = instants <= 64 || clipValues <= 64 || sourceValues <= 64 ||
                      !(middle > piece.OutputStart && middle < piece.OutputStop);
        // A writer's visual time tier may keep the certified affine span instead of reproducing the rounded clock step by
        // step: at the held-step floor, and wherever the span's composed Float32 source values are this few. A track clock
        // near output zero crosses billions of Float32 output instants that all round to a handful of source values, so
        // bisecting by output instants there would only multiply identical tier spans.
        if (certified && admitAtFloor is not null &&
            (atFloor || (first <= last && Math.Abs(Ordinal(SceneClockSampling.Map(clip, track, first)) -
                                                   Ordinal(SceneClockSampling.Map(clip, track, last))) + 3 <= 64)) &&
            admitAtFloor(sourceMinimum, sourceMaximum, error))
        {
            Add(output, piece, maximumPieces);
            return;
        }

        if (atFloor)
        {
            AppendSteps(clip, track, piece, output, maximumPieces, sampleFinalClock, token);
            return;
        }

        var sourceMiddle = piece.SourceStart + piece.Slope * (middle - piece.OutputStart);
        AppendCertified(clip, track, clipBasis, trackBasis, outer,
            new SceneClockPiece(piece.OutputStart, middle, piece.SourceStart, sourceMiddle, piece.Slope),
            admitTimeError, admitAtFloor, output, maximumPieces, depth + 1, ref visits, sampleFinalClock, token);
        AppendCertified(clip, track, clipBasis, trackBasis, outer,
            new SceneClockPiece(middle, piece.OutputStop, sourceMiddle, piece.SourceStop, piece.Slope),
            admitTimeError, admitAtFloor, output, maximumPieces, depth + 1, ref visits, sampleFinalClock, token);
    }

    /// <summary>Bounds source-time rounding on one affine span, excluding any possible Loop discontinuity.</summary>
    /// <remarks>
    ///     A clock that <see cref="SceneClockExactness.IsExact" /> proves exactly affine on the Float32 inputs it
    ///     actually evaluates contributes no rounding: the clip's inputs are the span's output instants, and the track's
    ///     are the clip's Float32 outputs at them, whose hull the ends give wherever the clip is monotone. When every clock
    ///     that contributes a bound is proven, the endpoint checks compare the proven map with the binary64 piece line
    ///     exactly. When that line misses an endpoint by its own binary64 residual, such as a rounded wrap time, the proven
    ///     clock is charged only its binary64 arithmetic slack, which is sound because both the map and the line are affine
    ///     on the span. An unproven clip with a nonzero bound makes the endpoint checks carry its propagated tolerance, so
    ///     they can no longer isolate the track line's residual; a proven track then keeps its binary64 slack from the
    ///     first attempt. If the slack also misses, the conservative bound used for unproven clocks is tried last, so the
    ///     proof never refuses a span the conservative bound admits. That last attempt is defensive: no span has been built
    ///     that needs it. Over about 550,000 randomized and targeted spans with a proven clock (about 73,000 admitted at
    ///     the slack), none did, and on the 27,157 spans that every present clock proved and the slack admitted, the
    ///     largest endpoint residual was 0.19 of the slack. The returned bound excludes the piece line's own binary64
    ///     evaluation residual of a few binary64 ULPs; the independent key-time placement bound covers it. The bases are
    ///     the clocks' <see cref="SceneClockExactnessBasis" />, null where the clock is null.
    /// </remarks>
    private static bool TryTimeError(SceneAnimationClock? clip, SceneAnimationClock? track,
        SceneClockExactnessBasis? clipBasis, SceneClockExactnessBasis? trackBasis,
        SceneClockPiece outer, SceneClockPiece piece, out double error)
    {
        var first = SceneClockSampling.First(piece.OutputStart);
        var last = SceneClockSampling.Last(piece.OutputStop);
        error = 0;
        if (!(first <= last))
        {
            return false;
        }

        if (clip?.Cycle == SceneAnimationCycle.Loop)
        {
            var length = (double)clip.StopSeconds - clip.StartSeconds;
            if (length > 0 &&
                SceneClockSampling.Cell((double)clip.Frequency * first + clip.PhaseSeconds - clip.StartSeconds,
                    length) !=
                SceneClockSampling.Cell((double)clip.Frequency * last + clip.PhaseSeconds - clip.StartSeconds, length))
            {
                return false;
            }
        }

        var clipExact = clipBasis is not null && SceneClockExactness.IsExactWithBasis(clipBasis, first, last);
        var trackExact = trackBasis is not null && TrackInputs(clip, clipExact, first, last) is { } inputs &&
                         SceneClockExactness.IsExactWithBasis(trackBasis, inputs.First, inputs.Last);
        if (!clipExact && !trackExact)
        {
            return TryTimeError(clip, track, outer, piece, first, last, Unproven, Unproven, out error);
        }

        for (var proof = ProvenExact; proof <= Unproven; proof++)
        {
            if (TryTimeError(clip, track, outer, piece, first, last, clipExact ? proof : Unproven,
                    trackExact ? proof : Unproven, out error))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>Returns the Float32 inputs a track clock evaluates over a span of output instants.</summary>
    /// <returns>
    ///     The instants themselves without a clip clock; otherwise the hull of the clip's outputs at the ends, or
    ///     null where the clip may turn inside the span: an unproven Reverse clip. A Clamp clip is monotone, and a Loop clip
    ///     is monotone inside the one cycle cell the caller has already checked.
    /// </returns>
    private static (float First, float Last)? TrackInputs(SceneAnimationClock? clip, bool clipExact, float first,
        float last)
    {
        if (clip is null)
        {
            return (first, last);
        }

        if (clip.Cycle == SceneAnimationCycle.Reverse && !clipExact)
        {
            return null;
        }

        var from = clip.Map(first);
        var to = clip.Map(last);
        return (Math.Min(from, to), Math.Max(from, to));
    }

    /// <summary>Bounds source-time rounding on one affine span with a stated proof level for each clock.</summary>
    private static bool TryTimeError(SceneAnimationClock? clip, SceneAnimationClock? track, SceneClockPiece outer,
        SceneClockPiece piece, float first, float last, int clipProof, int trackProof, out double error)
    {
        error = 0;
        var a = outer.SourceStart + outer.Slope * (piece.OutputStart - outer.OutputStart);
        var b = outer.SourceStart + outer.Slope * (piece.OutputStop - outer.OutputStart);
        var outerError = RoundingError(clip, a, b, piece.OutputStart, piece.OutputStop, clipProof);
        // The endpoint checks below allow the clip's propagated bound, so they cannot see the track piece line's own
        // binary64 residual; a proven track is charged its arithmetic slack instead of zero.
        var trackLevel = outerError > 0 && trackProof == ProvenExact ? ProvenSlack : trackProof;
        if (clip is not null &&
            (Math.Abs(clip.Map(first) - (outer.SourceStart + outer.Slope * (first - outer.OutputStart))) > outerError ||
             Math.Abs(clip.Map(last) - (outer.SourceStart + outer.Slope * (last - outer.OutputStart))) >
             outerError))
        {
            return false;
        }

        var propagated = track is null ? outerError :
            outerError == 0 ? 0 : Math.BitIncrement(Math.Abs((double)track.Frequency) * outerError);
        var combined = propagated + RoundingError(track, piece.SourceStart, piece.SourceStop, a, b, trackLevel);
        error = combined == 0 ? 0 : Math.BitIncrement(combined);
        if (track?.Cycle == SceneAnimationCycle.Loop && track.StopSeconds > track.StartSeconds)
        {
            // The stop belongs to the following piece or terminal key, not this sampled span. Testing its
            // one-sided limit would invent a crossing at every ordinary Loop endpoint. Use actual included
            // output instants, and widen only when upstream arithmetic has a nonzero uncertainty.
            var firstInput = outer.SourceStart + outer.Slope * (first - outer.OutputStart);
            var lastInput = outer.SourceStart + outer.Slope * (last - outer.OutputStart);
            var low = Math.Min(track.Frequency * firstInput + track.PhaseSeconds,
                track.Frequency * lastInput + track.PhaseSeconds);
            var high = Math.Max(track.Frequency * firstInput + track.PhaseSeconds,
                track.Frequency * lastInput + track.PhaseSeconds);
            if (propagated > 0)
            {
                low = Math.BitDecrement(low - propagated);
                high = Math.BitIncrement(high + propagated);
            }

            var length = (double)track.StopSeconds - track.StartSeconds;
            if (SceneClockSampling.Cell(low - track.StartSeconds, length) !=
                SceneClockSampling.Cell(high - track.StartSeconds, length))
            {
                return false;
            }
        }

        return double.IsFinite(error) &&
               Math.Abs(SceneClockSampling.Map(clip, track, first) -
                        (piece.SourceStart + piece.Slope * (first - piece.OutputStart))) <= error &&
               Math.Abs(SceneClockSampling.Map(clip, track, last) -
                        (piece.SourceStart + piece.Slope * (last - piece.OutputStart))) <= error;
    }

    /// <summary>Bounds one clock's final Float32 rounding and its finite binary64 arithmetic on the reached span.</summary>
    /// <remarks>
    ///     An identity or nonnegative power-of-two scale under Clamp maps finite Float32 inputs exactly, including
    ///     endpoint clipping. So does a clock that <see cref="SceneClockExactness.IsExact" /> proves exactly affine on the
    ///     Float32 inputs it reaches (<paramref name="proof" /> <see cref="ProvenExact" />): an exact map contributes neither
    ///     Float32 nor binary64 rounding. <see cref="ProvenSlack" /> keeps only the binary64 arithmetic term for such a clock.
    ///     Other clocks include conservative binary64 product, phase, modulo and endpoint arithmetic. Loop can deliberately
    ///     return the predecessor of its excluded stop and therefore uses a full Float32 spacing.
    /// </remarks>
    private static double RoundingError(SceneAnimationClock? clock, double sourceStart, double sourceStop,
        double inputStart, double inputStop, int proof)
    {
        if (clock is null || clock.StopSeconds.Equals(clock.StartSeconds) || clock.Frequency.Equals(0))
        {
            return 0;
        }

        var frequency = Math.Abs((double)clock.Frequency);
        if (clock.Cycle == SceneAnimationCycle.Clamp && clock.PhaseSeconds.Equals(0) && frequency >= 1 &&
            Math.ScaleB(1, Math.ILogB(frequency)).Equals(frequency))
        {
            return 0;
        }

        if (proof == ProvenExact)
        {
            return 0;
        }

        var magnitude = Math.Max(Math.Abs(sourceStart), Math.Abs(sourceStop));
        var rounding = proof == ProvenSlack
            ? 0
            : Spacing(magnitude) * (clock.Cycle == SceneAnimationCycle.Loop ? 1 : 0.5);
        var rawMagnitude = frequency * Math.Max(Math.Abs(inputStart), Math.Abs(inputStop)) +
                           Math.Abs(clock.PhaseSeconds);
        if (clock.Cycle != SceneAnimationCycle.Clamp)
        {
            rawMagnitude = Math.Max(rawMagnitude,
                Math.Max(Math.Abs((double)clock.StartSeconds), Math.Abs((double)clock.StopSeconds)));
        }

        var arithmetic = (Math.BitIncrement(rawMagnitude) - rawMagnitude) * 8;
        return Math.BitIncrement(rounding + arithmetic);
    }

    /// <summary>Whether intermediate rounding is coarse enough to select exact runs before testing a channel bound.</summary>
    /// <param name="track">The track clock applied to the rounded clip-clock output.</param>
    /// <param name="piece">One affine piece of the clip clock.</param>
    /// <returns>
    ///     True when movement exceeds the trigger relative to reached track times; unused declared endpoints are
    ///     excluded. False does not certify channel accuracy, particularly for narrow or high-slope authored spans.
    /// </returns>
    private static bool RoundingIsVisible(SceneAnimationClock track, SceneClockPiece piece)
    {
        double lower = track.StartSeconds, upper = track.StopSeconds;
        if (piece.Slope == 0 || !(piece.OutputStop > piece.OutputStart) || upper == lower || track.Frequency == 0)
        {
            return false;
        }

        // The piece is affine, so its largest magnitude, and with it the widest Float32 spacing, is at an end.
        var spacing = Spacing(Math.Max(Math.Abs(piece.SourceStart), Math.Abs(piece.SourceStop)));
        var movement = Math.Abs((double)track.Frequency) * spacing / 2;
        var first = track.Frequency * piece.SourceStart + track.PhaseSeconds;
        var last = track.Frequency * piece.SourceStop + track.PhaseSeconds;
        if (track.Cycle == SceneAnimationCycle.Clamp &&
            ((first <= lower && last <= lower) || (first >= upper && last >= upper)))
        {
            return false;
        }

        var reached = Math.Max(Math.Abs(Position(track, first)), Math.Abs(Position(track, last)));
        if (track.Cycle != SceneAnimationCycle.Clamp &&
            SceneClockSampling.Cell(first - lower, upper - lower) !=
            SceneClockSampling.Cell(last - lower, upper - lower))
        {
            reached = Math.Max(Math.Abs(lower), Math.Abs(upper));
        }

        return movement > MaximumIntermediateErrorUlp * Spacing(reached);
    }

    /// <summary>Lowers one affine clip piece as held steps of the track clock over the rounded clip-clock output.</summary>
    /// <remarks>
    ///     The evaluator samples T(round32(C(tau))). Actual pre-modulo cycle cells first divide a piece into
    ///     monotone ranges; distinct Float32 clip values then hold the track's local time over runs of representable output
    ///     instants. This preserves descending wrap prefixes even when mapped endpoints coincide. The instant at a piece's
    ///     stop belongs to the next piece, or to the window's final key. Opt-in final-clock runs include both
    ///     clocks' cycle cells and coalesce outer values that map to one final Float32 source instant.
    /// </remarks>
    private static void AppendSteps(SceneAnimationClock? clip, SceneAnimationClock? track, SceneClockPiece piece,
        List<SceneClockPiece> output, int maximumPieces, bool sampleFinalClock, CancellationToken token)
    {
        var first = SceneClockSampling.First(piece.OutputStart);
        var last = SceneClockSampling.Last(piece.OutputStop);
        if (!(first <= last))
        {
            // No representable player instant samples the interior. Its endpoint is still emitted separately.
            var held = SceneClockSampling.Map(clip, track, first);
            Add(output, new SceneClockPiece(piece.OutputStart, piece.OutputStop, held, held, 0), maximumPieces);
            return;
        }

        var start = piece.OutputStart;
        foreach (var range in SceneClockSampling.MonotoneRanges(clip, sampleFinalClock ? track : null, first, last,
                     maximumPieces, token))
        {
            // <summary>Evaluates only the captured clip clock for a held-run comparison.</summary>
            // <param name="seconds">The Float32 output instant.</param>
            // <returns>The clip clock's Float32 value, or the unchanged instant when no clip clock is present.</returns>
            float ClipValue(float seconds)
            {
                return clip?.Map(seconds) ?? seconds;
            }

            // <summary>Selects the intermediate or final clock value used to find the next held-run boundary.</summary>
            // <param name="seconds">The Float32 output instant within the current monotone range.</param>
            // <returns>The clip-then-track value when final sampling is enabled; otherwise only the clip value.</returns>
            // <remarks>Uses captured clocks without retaining new state; the caller owns cancellation checks.</remarks>
            float SampleValue(float seconds)
            {
                return sampleFinalClock ? SceneClockSampling.Map(clip, track, seconds) : ClipValue(seconds);
            }

            var steps = Math.Min(
                (long)BitConverter.SingleToInt32Bits(range.Last) - BitConverter.SingleToInt32Bits(range.First) + 1,
                Math.Abs(Ordinal(ClipValue(range.First)) - Ordinal(ClipValue(range.Last))) + 1);
            if (sampleFinalClock)
            {
                steps = Math.Min(steps,
                    Math.Abs(Ordinal(SampleValue(range.First)) - Ordinal(SampleValue(range.Last))) + 1);
            }

            if (steps > maximumPieces - output.Count)
            {
                throw SceneBoundResourceFailure.Create(RoundingBudgetMessage);
            }

            var instant = range.First;
            while (true)
            {
                token.ThrowIfCancellationRequested();
                var next = SceneClockSampling.NextChange(instant, range.Last, SampleValue, token);
                var end = next is { } change ? change :
                    range.Last < last ? MathF.BitIncrement(range.Last) : piece.OutputStop;
                var held = (double)SceneClockSampling.Map(clip, track, instant);
                if (output.Count >= maximumPieces)
                {
                    throw SceneBoundResourceFailure.Create(RoundingBudgetMessage);
                }

                output.Add(new SceneClockPiece(start, end, held, held, 0));
                start = end;
                if (next is not { } following)
                {
                    break;
                }

                instant = following;
            }
        }
    }

    /// <summary>A position on the Float32 number line that orders values of both signs, with both zeros equal.</summary>
    private static long Ordinal(float value)
    {
        var bits = BitConverter.SingleToInt32Bits(value);
        return bits >= 0 ? bits : -(long)(bits & int.MaxValue);
    }

    /// <summary>The distance from a magnitude, rounded to Float32, to the next larger Float32 value.</summary>
    private static double Spacing(double magnitude)
    {
        var value = (float)magnitude;
        return float.IsFinite(value) ? (double)MathF.BitIncrement(value) - value : double.PositiveInfinity;
    }

    /// <summary>Returns the position <see cref="SceneAnimationClock.Map" /> gives for an already scaled and shifted input.</summary>
    /// <param name="clock">The source clock.</param>
    /// <param name="local">Frequency times input plus phase, in double.</param>
    /// <returns>The source time in double, without the final Float32 rounding of <see cref="SceneAnimationClock.Map" />.</returns>
    public static double Position(SceneAnimationClock clock, double local)
    {
        double start = clock.StartSeconds, stop = clock.StopSeconds;
        var length = stop - start;
        if (length == 0)
        {
            return start;
        }

        if (clock.Cycle == SceneAnimationCycle.Clamp)
        {
            return Math.Clamp(local, start, stop);
        }

        if (clock.Cycle == SceneAnimationCycle.Loop)
        {
            return Math.Min(start + PositiveModulo(local - start, length), stop);
        }

        var offset = PositiveModulo(local - start, 2 * length);
        return offset <= length ? start + offset : stop - (offset - length);
    }

    /// <summary>Appends the pieces of one clock whose input moves affinely over an output interval.</summary>
    /// <param name="clock">The clock to apply.</param>
    /// <param name="start">The output start.</param>
    /// <param name="stop">The output stop, at least the start.</param>
    /// <param name="input">The clock input at the output start.</param>
    /// <param name="inputSlope">Clock input seconds per output second.</param>
    /// <param name="output">Receives pieces in increasing output time.</param>
    /// <param name="maximumPieces">The refusal limit on the total piece count.</param>
    /// <param name="token">Cancels long enumerations.</param>
    private static void Append(SceneAnimationClock clock, double start, double stop, double input, double inputSlope,
        List<SceneClockPiece> output, int maximumPieces, CancellationToken token)
    {
        double lower = clock.StartSeconds, upper = clock.StopSeconds;
        var length = upper - lower;
        var local = clock.Frequency * input + clock.PhaseSeconds;
        var rate = clock.Frequency * inputSlope;
        if (!(stop > start) || length == 0 || rate == 0)
        {
            var held = Position(clock, local);
            Add(output, new SceneClockPiece(start, stop, held, held, 0), maximumPieces);
            return;
        }

        if (clock.Cycle == SceneAnimationCycle.Clamp)
        {
            AppendClamp(start, stop, local, rate, lower, upper, output, maximumPieces);
        }
        else if (clock.Cycle == SceneAnimationCycle.Loop)
        {
            AppendLoop(start, stop, local, rate, lower, upper, output, maximumPieces, token);
        }
        else
        {
            AppendReverse(start, stop, local, rate, lower, upper, output, maximumPieces, token);
        }
    }

    /// <summary>Holds the near endpoint, follows the input inside the interval, then holds the far endpoint.</summary>
    private static void AppendClamp(double start, double stop, double local, double rate, double lower, double upper,
        List<SceneClockPiece> output, int maximumPieces)
    {
        var near = rate > 0 ? lower : upper;
        var far = rate > 0 ? upper : lower;
        var enter = start + (near - local) / rate;
        var leave = start + (far - local) / rate;
        var cursor = start;
        var entered = false;
        if (enter > start)
        {
            cursor = Math.Min(enter, stop);
            Add(output, new SceneClockPiece(start, cursor, near, near, 0), maximumPieces);
            if (!(cursor < stop))
            {
                return;
            }

            entered = true;
        }

        if (leave > cursor)
        {
            var end = Math.Min(leave, stop);
            var reached = end == leave;
            var from = entered ? near : Math.Clamp(local + rate * (cursor - start), lower, upper);
            var to = reached ? far : Math.Clamp(local + rate * (end - start), lower, upper);
            Add(output, new SceneClockPiece(cursor, end, from, to, rate), maximumPieces);
            cursor = end;
        }

        if (cursor < stop)
        {
            Add(output, new SceneClockPiece(cursor, stop, far, far, 0), maximumPieces);
        }
    }

    /// <summary>Follows the input between wraps; each wrap restarts at the interval start (or its stop when descending).</summary>
    private static void AppendLoop(double start, double stop, double local, double rate, double lower, double upper,
        List<SceneClockPiece> output, int maximumPieces, CancellationToken token)
    {
        var length = upper - lower;
        var period = length / Math.Abs(rate);
        var offset = PositiveModulo(local - lower, length);
        // Rising: the next wrap is (length - offset) away. Falling: the right limit at an exact wrap is the stop.
        var above = rate > 0 ? offset : offset == 0 ? length : offset;
        var first = start + (rate > 0 ? length - above : above) / Math.Abs(rate);
        Reserve(output, start, stop, first, period, maximumPieces);
        var from = lower + above;
        var end = Math.Min(first, stop);
        Add(output,
            new SceneClockPiece(start, end, from, end == first ? rate > 0 ? upper : lower : from + rate * (end - start),
                rate), maximumPieces);
        for (long cycle = 0;; cycle++)
        {
            if ((cycle & 1023) == 0)
            {
                token.ThrowIfCancellationRequested();
            }

            var wrap = first + cycle * period;
            if (!(wrap < stop))
            {
                break;
            }

            var next = first + (cycle + 1) * period;
            end = Math.Min(next, stop);
            var restart = rate > 0 ? lower : upper;
            Add(output,
                new SceneClockPiece(wrap, end, restart,
                    end == next ? rate > 0 ? upper : lower : restart + rate * (end - wrap), rate), maximumPieces);
        }
    }

    /// <summary>Follows the input out and back, turning at each endpoint without a discontinuity.</summary>
    private static void AppendReverse(double start, double stop, double local, double rate, double lower, double upper,
        List<SceneClockPiece> output, int maximumPieces, CancellationToken token)
    {
        var length = upper - lower;
        var speed = Math.Abs(rate);
        var half = length / speed;
        var offset = PositiveModulo(local - lower, 2 * length);
        bool rising;
        double from, toTurn;
        if (rate > 0)
        {
            rising = offset < length;
            from = rising ? lower + offset : upper - (offset - length);
            toTurn = (rising ? length - offset : 2 * length - offset) / speed;
        }
        else
        {
            // Falling offsets approach an exact multiple of two intervals from above.
            var right = offset == 0 ? 2 * length : offset;
            rising = right > length;
            from = rising ? upper - (right - length) : lower + right;
            toTurn = (rising ? right - length : right) / speed;
        }

        var first = start + toTurn;
        Reserve(output, start, stop, first, half, maximumPieces);
        var end = Math.Min(first, stop);
        var slope = rising ? speed : -speed;
        Add(output,
            new SceneClockPiece(start, end, from, end == first ? rising ? upper : lower : from + slope * (end - start),
                slope), maximumPieces);
        for (long turn = 0;; turn++)
        {
            if ((turn & 1023) == 0)
            {
                token.ThrowIfCancellationRequested();
            }

            var at = first + turn * half;
            if (!(at < stop))
            {
                break;
            }

            rising = !rising;
            var next = first + (turn + 1) * half;
            end = Math.Min(next, stop);
            slope = rising ? speed : -speed;
            var restart = rising ? lower : upper;
            Add(output,
                new SceneClockPiece(at, end, restart,
                    end == next ? rising ? upper : lower : restart + slope * (end - at), slope), maximumPieces);
        }
    }

    /// <summary>Refuses a repeating enumeration whose piece count would exceed the limit, before any piece is added.</summary>
    private static void Reserve(List<SceneClockPiece> output, double start, double stop, double first, double step,
        int maximumPieces)
    {
        var count = first >= stop ? 1d : 2 + Math.Floor((stop - first) / step);
        if (!double.IsFinite(count) || count > maximumPieces - output.Count)
        {
            throw SceneBoundResourceFailure.Create(BudgetMessage);
        }
    }

    /// <summary>Appends one piece, refusing output past the limit.</summary>
    private static void Add(List<SceneClockPiece> output, SceneClockPiece piece, int maximumPieces)
    {
        if (output.Count >= maximumPieces)
        {
            throw SceneBoundResourceFailure.Create(BudgetMessage);
        }

        output.Add(piece);
    }

    /// <summary>Returns a remainder in [0, modulus) for a finite value and a positive finite modulus.</summary>
    private static double PositiveModulo(double value, double modulus)
    {
        var remainder = value % modulus;
        if (remainder < 0)
        {
            remainder += modulus;
        }

        return remainder >= modulus ? 0 : remainder;
    }
}
#pragma warning restore S1244
