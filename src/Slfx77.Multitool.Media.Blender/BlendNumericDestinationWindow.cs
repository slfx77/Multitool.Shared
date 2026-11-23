// SPDX-License-Identifier: 0BSD

#pragma warning disable S1244 // Exact stored times, constants and zero error select algebraic identities.

using System.Collections.ObjectModel;
using System.Diagnostics.CodeAnalysis;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Models.Export;

namespace Slfx77.Multitool.Media.Blender;

/// <summary>Encloses a common window of already prepared native scalar or vector F-curves without evaluating a source.</summary>
internal static class BlendNumericDestinationWindow
{
    /// <summary>Bounds ideal emitted chords over the native time reach, then includes each lane's arithmetic error.</summary>
    /// <param name="result">Immutable completed destination preparation.</param>
    /// <param name="first">Inclusive playback start.</param>
    /// <param name="last">Inclusive playback end.</param>
    /// <param name="token">Cancels bounded key work and publication.</param>
    /// <param name="chargeWork">Optional persistent admission before each actual unit of query work.</param>
    /// <returns>A complete native envelope, including both sides of every reachable STEP boundary.</returns>
    /// <remarks>
    ///     A single stored instant uses the native fuzzy key search directly; see EncloseInstant.
    ///     A narrow interval also uses only stored-key loads when one key certainly matches every frame in the complete
    ///     interval. Otherwise its original complete chord and native-error enclosure remains unchanged.
    ///     Work units are one per binary-search step, one per key visit (including a terminating upper-bound probe,
    ///     covering at most sixteen component lanes), one per scalar chord endpoint evaluation, and one per native-error
    ///     lane. Exact full-playback queries reuse the immutable complete runtime hull, charging one copy per retained
    ///     lane. Charges precede those operations; callback failures propagate unchanged and spent work is never reset.
    /// </remarks>
    internal static IReadOnlyList<SceneClockInterval> Enclose(BlendNumericDestinationResult result, float first,
        float last,
        CancellationToken token, Action<int>? chargeWork = null)
    {
        return EncloseCore(result, first, last, false, chargeWork, token);
    }

    /// <summary>Encloses validated affine controls without evaluating their already proved structural border.</summary>
    /// <param name="result">The affine wrapper produced only after matrix control and derivative validation.</param>
    /// <param name="first">Inclusive playback start.</param>
    /// <param name="last">Inclusive playback end.</param>
    /// <param name="token">Cancels key work and final affine publication.</param>
    /// <param name="chargeWork">Persistent admission before each operation that remains necessary.</param>
    /// <returns>The same nonstructural bounds with exact zero, zero, zero and one border lanes.</returns>
    /// <remarks>
    ///     Only lanes 3, 7, 11 and 15 are omitted. Their numeric bounds were discarded by the affine
    ///     wrapper previously. Partial-range key search and visit charges remain unchanged; a chord query avoids eight
    ///     discarded scalar endpoint evaluations and four discarded native-error loads. Complete-range reuse avoids four
    ///     discarded envelope copies. No source proof is skipped.
    /// </remarks>
    internal static SceneAffineMatrixEnvelope EncloseAffine(BlendMatrixDestinationResult result, float first,
        float last,
        CancellationToken token, Action<int>? chargeWork = null)
    {
        return BlendMatrixDestinationCertificate.Affine(
            EncloseCore(result.Numeric, first, last, true, chargeWork, token), token);
    }

    /// <summary>Proves that an entire motion window executes one exact affine value through native stored-key loads.</summary>
    /// <param name="result">Immutable validated affine controls.</param>
    /// <param name="first">Inclusive playback start.</param>
    /// <param name="last">Inclusive playback end.</param>
    /// <param name="chargeWork">Persistent admission before actual query work.</param>
    /// <param name="token">Cancels searches, lane validation and publication.</param>
    /// <returns>The exact constant executed image, or null when native lookup can vary or interpolate.</returns>
    /// <remarks>
    ///     The existing fuzzy-key proof includes every possibly returned key, including STEP and dense controls.
    ///     A certain match alone is insufficient: all twelve nonstructural lane hulls must also be singletons. Subnormal
    ///     loads retain their possible flushing and therefore cannot qualify. Broad windows perform no key traversal;
    ///     narrow windows charge the existing search and key visits plus sixteen fixed lane-validation/publication units.
    /// </remarks>
    internal static SceneAffineMatrixEnvelope? TryEncloseConstantAffine(BlendMatrixDestinationResult result,
        float first, float last, Action<int> chargeWork, CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        if (!float.IsFinite(first) || !float.IsFinite(last) || first >= last || result.Times.Count < 2 ||
            first < result.Times[0] || last > result.Times[^1] ||
            (double)last - first > 2 * BlendNumericDestinationCertificate.CertainKeySearchSeconds)
        {
            return null;
        }

        var lanes = new SceneClockInterval[16];
        var domain = SceneClockInterval.FromBounds(first, last);
        var frameReach =
            SceneClockInterval.Exact(BlendNumericDestinationCertificate.FrameTimeError(result.PlaybackDurationSeconds));
        var (_, certain) = IncludeMatchingKeys(result.Numeric, domain, frameReach, lanes, true, chargeWork, token);
        if (!certain)
        {
            return null;
        }

        chargeWork(16);
        token.ThrowIfCancellationRequested();
        for (var lane = 0; lane < lanes.Length; lane++)
        {
            token.ThrowIfCancellationRequested();
            if ((lane & 3) != 3 && !lanes[lane].Low.Equals(lanes[lane].High))
            {
                return null;
            }
        }

        return BlendMatrixDestinationCertificate.Affine(lanes, token);
    }

    /// <summary>Shares time admission, searches and arithmetic while excluding only a validated affine border.</summary>
    /// <param name="result">Immutable numeric controls.</param>
    /// <param name="first">Inclusive playback start.</param>
    /// <param name="last">Inclusive playback end.</param>
    /// <param name="affine">Whether the typed caller proved the affine border.</param>
    /// <param name="chargeWork">Persistent admission before actual query work.</param>
    /// <param name="token">Cancels work and publication.</param>
    /// <returns>Numeric bounds; the affine caller restores its excluded border before returning to its caller.</returns>
    private static ReadOnlyCollection<SceneClockInterval> EncloseCore(BlendNumericDestinationResult result, float first,
        float last,
        bool affine, Action<int>? chargeWork, CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        if (!float.IsFinite(first) || first < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(first));
        }

        if (!float.IsFinite(last) || last < first || last > result.PlaybackDurationSeconds)
        {
            throw new ArgumentOutOfRangeException(nameof(last));
        }

        if (BitConverter.SingleToInt32Bits(first) == BitConverter.SingleToInt32Bits(last))
        {
            return EncloseInstant(result, first, affine, chargeWork, token);
        }

        var reach = SceneClockInterval.Exact(result.MaximumPlaybackTimeErrorSeconds);
        var lanes = new SceneClockInterval[result.Components];
        if ((double)last - first <= 2 * BlendNumericDestinationCertificate.CertainKeySearchSeconds)
        {
            var domain = SceneClockInterval.FromBounds(first, last);
            var frameReach =
                SceneClockInterval.Exact(
                    BlendNumericDestinationCertificate.FrameTimeError(result.PlaybackDurationSeconds));
            var (_, certain) = IncludeMatchingKeys(result, domain, frameReach, lanes, affine, chargeWork, token);
            if (certain)
            {
                token.ThrowIfCancellationRequested();
                return Array.AsReadOnly(lanes);
            }
        }

        if (BitConverter.SingleToInt32Bits(first) == 0 &&
            BitConverter.SingleToInt32Bits(last) == BitConverter.SingleToInt32Bits(result.PlaybackDurationSeconds))
        {
            // This candidate already encloses every stored key, LINEAR/STEP span, endpoint hold and native error.
            // Fuzzy lookup can select only those same stored keys. Reuse only the exact complete playback range;
            // refined candidates own a new envelope, while singleton and certain-key queries remain tighter above.
            for (var lane = 0; lane < lanes.Length; lane++)
            {
                if (affine && (lane & 3) == 3)
                {
                    continue;
                }

                Charge(chargeWork, token);
                lanes[lane] = result.RuntimeEnvelope[lane];
            }

            token.ThrowIfCancellationRequested();
            return Array.AsReadOnly(lanes);
        }

        IncludeChord(result, (SceneClockInterval.Exact(first) - reach).Low,
            (SceneClockInterval.Exact(last) + reach).High,
            lanes, false, affine, chargeWork, token);
        AddNativeErrors(result, lanes, affine, chargeWork, token);
        token.ThrowIfCancellationRequested();
        return Array.AsReadOnly(lanes);
    }

    /// <summary>
    ///     Encloses one stored instant with the native fuzzy key search instead of treating its full reach as time
    ///     displacement.
    /// </summary>
    /// <param name="result">Immutable completed destination preparation.</param>
    /// <param name="seconds">The stored instant.</param>
    /// <param name="token">Cancels bounded key work and publication.</param>
    /// <param name="chargeWork">Optional persistent admission before actual query operations.</param>
    /// <param name="affine">Whether the typed caller proved the structural lanes that will be restored on return.</param>
    /// <returns>
    ///     Only the stored values of keys the search may return when one key certainly matches; otherwise the exact
    ///     chord over frame-input rounding, every key that may still match, and each lane's arithmetic error.
    /// </returns>
    /// <remarks>
    ///     Blender 5.1.1 fcurve.cc checks the first and last keys, then keeps any key whose Float32 distance certainly
    ///     passes its 1e-4-frame comparison inside the binary-search range until that key or another passing key is returned
    ///     as its stored value; a probed key between the frame and a passing key is closer and passes too. CONSTANT
    ///     extrapolation also returns an endpoint key within the same reach. Without a certain match, interpolation runs at
    ///     the actual frame in its containing span. Both results lie inside the general enclosure of the same instant.
    /// </remarks>
    private static ReadOnlyCollection<SceneClockInterval> EncloseInstant(BlendNumericDestinationResult result,
        float seconds,
        bool affine, Action<int>? chargeWork, CancellationToken token)
    {
        var instant = SceneClockInterval.Exact(seconds);
        var frameReach =
            SceneClockInterval.Exact(BlendNumericDestinationCertificate.FrameTimeError(result.PlaybackDurationSeconds));
        var lanes = new SceneClockInterval[result.Components];
        var (seeded, certain) = IncludeMatchingKeys(result, instant, frameReach, lanes, affine, chargeWork, token);
        if (!certain)
        {
            IncludeChord(result, (instant - frameReach).Low, (instant + frameReach).High, lanes, seeded, affine,
                chargeWork, token);
            AddNativeErrors(result, lanes, affine, chargeWork, token);
        }

        token.ThrowIfCancellationRequested();
        return Array.AsReadOnly(lanes);
    }

    /// <summary>Hulls every possibly returned stored key and reports whether one key certainly matches the complete domain.</summary>
    /// <param name="result">Prepared immutable keys.</param>
    /// <param name="domain">One exact stored instant or inclusive output interval.</param>
    /// <param name="frameReach">How far the native evaluation frame can lie from a domain time, in seconds.</param>
    /// <param name="lanes">Receives the hull of matched stored keys; untouched when no key is within reach.</param>
    /// <param name="token">Cancels each visited key.</param>
    /// <param name="chargeWork">Optional persistent admission before actual query operations.</param>
    /// <param name="affine">Whether to omit the proved structural border from key hulls.</param>
    /// <returns>Whether any key was included, and whether one key certainly passes the comparison for every domain time.</returns>
    /// <remarks>
    ///     The outward distance uses both domain endpoints plus frame-input reach. A certain key keeps the search
    ///     on a stored-load path throughout the domain; all keys within the expanded total reach remain in the hull, including
    ///     dense overlapping keys and STEP controls. No nearest-key or endpoint-only output assumption is made.
    /// </remarks>
    private static (bool Seeded, bool Certain) IncludeMatchingKeys(BlendNumericDestinationResult result,
        SceneClockInterval domain,
        SceneClockInterval frameReach, SceneClockInterval[] lanes, bool affine, Action<int>? chargeWork,
        CancellationToken token)
    {
        var reach = SceneClockInterval.Exact(result.MaximumPlaybackTimeErrorSeconds);
        var low = (domain - reach).Low;
        var high = (domain + reach).High;
        var seeded = false;
        var certain = false;
        for (var key = LeftKey(result.Times, low, chargeWork, token); key < result.Times.Count; key++)
        {
            Charge(chargeWork, token);
            if (result.Times[key] > high)
            {
                break;
            }

            if (result.Times[key] < low)
            {
                continue;
            }

            var distance =
                SceneClockInterval.Exact((SceneClockInterval.Exact(result.Times[key]) - domain).Magnitude()) +
                frameReach;
            certain |= distance.High <= BlendNumericDestinationCertificate.CertainKeySearchSeconds;
            for (var lane = 0; lane < lanes.Length; lane++)
            {
                if (!affine || (lane & 3) != 3)
                {
                    lanes[lane] = Include(lanes[lane], seeded,
                        StoredLoad(result.Values[key * result.Components + lane]));
                }
            }

            seeded = true;
        }

        return (seeded, certain);
    }

    /// <summary>
    ///     Hulls the exact chord over an inclusive time range, every contained key and each contained STEP key's left
    ///     limit.
    /// </summary>
    /// <param name="result">Prepared immutable keys.</param>
    /// <param name="low">Inclusive range start.</param>
    /// <param name="high">Inclusive range end.</param>
    /// <param name="lanes">Lanes to seed or widen.</param>
    /// <param name="seeded">Whether every lane already holds a value to widen.</param>
    /// <param name="token">Cancels bounded key work.</param>
    /// <param name="chargeWork">Optional persistent admission before actual query operations.</param>
    /// <param name="affine">Whether to omit the proved structural border from endpoint and key arithmetic.</param>
    /// <remarks>
    ///     The exact chord is monotone per lane on each span. Its range endpoints and contained keys suffice; a STEP
    ///     also contributes its left limit, including when a fuzzy match can select it.
    /// </remarks>
    [SuppressMessage("Sonar", "S107",
        Justification =
            "Adds the validated affine lane policy to the existing shared chord, hull, cancellation and work context.")]
    private static void IncludeChord(BlendNumericDestinationResult result, double low, double high,
        SceneClockInterval[] lanes,
        bool seeded, bool affine, Action<int>? chargeWork, CancellationToken token)
    {
        var lowKey = LeftKey(result.Times, low, chargeWork, token);
        var highKey = LeftKey(result.Times, high, chargeWork, token);
        for (var lane = 0; lane < lanes.Length; lane++)
        {
            token.ThrowIfCancellationRequested();
            if (affine && (lane & 3) == 3)
            {
                continue;
            }

            lanes[lane] = Include(lanes[lane], seeded, Hull(Sample(result, lowKey, low, lane, chargeWork, token),
                Sample(result, highKey, high, lane, chargeWork, token)));
        }

        for (var key = lowKey; key < result.Times.Count; key++)
        {
            Charge(chargeWork, token);
            if (result.Times[key] > high)
            {
                break;
            }

            if (result.Times[key] < low)
            {
                continue;
            }

            for (var lane = 0; lane < lanes.Length; lane++)
            {
                if (affine && (lane & 3) == 3)
                {
                    continue;
                }

                lanes[lane] = Hull(lanes[lane],
                    SceneClockInterval.Exact(result.Values[key * result.Components + lane]));
                if (key > 0 && result.SegmentInterpolations[key - 1] == SceneInterpolation.Step)
                {
                    lanes[lane] = Hull(lanes[lane],
                        SceneClockInterval.Exact(result.Values[(key - 1) * result.Components + lane]));
                }
            }
        }
    }

    /// <summary>Adds each lane's separately retained native arithmetic error.</summary>
    /// <param name="result">Prepared immutable errors.</param>
    /// <param name="lanes">Completed ideal lanes.</param>
    /// <param name="token">Cancels each lane.</param>
    /// <param name="chargeWork">Optional persistent admission before each error lane.</param>
    /// <param name="affine">Whether to omit the proved structural lanes whose numeric errors do not apply.</param>
    private static void AddNativeErrors(BlendNumericDestinationResult result, SceneClockInterval[] lanes, bool affine,
        Action<int>? chargeWork,
        CancellationToken token)
    {
        for (var lane = 0; lane < lanes.Length; lane++)
        {
            if (affine && (lane & 3) == 3)
            {
                continue;
            }

            Charge(chargeWork, token);
            if (result.NativeErrors[lane] != 0)
            {
                lanes[lane] += SceneClockInterval.FromBounds(-result.NativeErrors[lane], result.NativeErrors[lane]);
            }
        }
    }

    /// <summary>A direct stored-key load, which may flush a subnormal key to zero.</summary>
    /// <param name="value">The stored key value.</param>
    /// <returns>The exact value, joined with zero for a subnormal key.</returns>
    private static SceneClockInterval StoredLoad(float value)
    {
        return Math.Abs((double)value) is > 0 and < BlendGrannySrtDestinationArithmetic.MinimumNormal
            ? Hull(SceneClockInterval.Exact(value), SceneClockInterval.Exact(0))
            : SceneClockInterval.Exact(value);
    }

    /// <summary>Seeds a lane or widens it, without assuming an empty interval exists.</summary>
    /// <param name="lane">The current lane.</param>
    /// <param name="seeded">Whether the lane already holds a value.</param>
    /// <param name="value">The value to include.</param>
    /// <returns>The seeded or widened lane.</returns>
    private static SceneClockInterval Include(SceneClockInterval lane, bool seeded, SceneClockInterval value)
    {
        return seeded ? Hull(lane, value) : value;
    }

    /// <summary>Finds the exact ideal span in logarithmic time, clamping constant extrapolation to endpoint keys.</summary>
    /// <param name="times">Strictly increasing prepared keys.</param>
    /// <param name="seconds">An expanded finite output instant.</param>
    /// <param name="token">Cancels each binary-search step.</param>
    /// <returns>The left key, or the held endpoint key.</returns>
    /// <param name="chargeWork">Optional persistent admission before each search step.</param>
    private static int LeftKey(IReadOnlyList<float> times, double seconds, Action<int>? chargeWork,
        CancellationToken token)
    {
        var low = 0;
        var high = times.Count;
        while (low < high)
        {
            Charge(chargeWork, token);
            var middle = low + (high - low) / 2;
            if (times[middle] <= seconds)
            {
                low = middle + 1;
            }
            else
            {
                high = middle;
            }
        }

        return Math.Max(0, low - 1);
    }

    /// <summary>Encloses the exact real endpoint chord at one expanded instant; this is not native float sampling.</summary>
    /// <param name="result">Prepared immutable keys.</param>
    /// <param name="key">The containing left or endpoint key.</param>
    /// <param name="seconds">Expanded output time.</param>
    /// <param name="lane">One independent component.</param>
    /// <param name="token">Cancels before endpoint arithmetic.</param>
    /// <param name="chargeWork">Optional endpoint-work admission.</param>
    /// <returns>An outward ideal component bound before the separately retained native arithmetic error.</returns>
    private static SceneClockInterval Sample(BlendNumericDestinationResult result, int key, double seconds, int lane,
        Action<int>? chargeWork, CancellationToken token)
    {
        Charge(chargeWork, token);
        var left = result.Values[key * result.Components + lane];
        if (seconds <= result.Times[0] || key == result.Times.Count - 1 || seconds == result.Times[key] ||
            result.SegmentInterpolations[key] == SceneInterpolation.Step)
        {
            return SceneClockInterval.Exact(left);
        }

        var right = result.Values[(key + 1) * result.Components + lane];
        if (left == right)
        {
            return SceneClockInterval.Exact(left);
        }

        var duration = SceneClockInterval.Exact(result.Times[key + 1]) - SceneClockInterval.Exact(result.Times[key]);
        var alpha = (SceneClockInterval.Exact(seconds) - SceneClockInterval.Exact(result.Times[key])) / duration;
        // Span membership is exact from binary search; intersection removes interval rounding past its known domain.
        alpha = SceneClockInterval.FromBounds(Math.Max(0, alpha.Low), Math.Min(1, alpha.High));
        return SceneClockInterval.Exact(left) +
               (SceneClockInterval.Exact(right) - SceneClockInterval.Exact(left)) * alpha;
    }

    /// <summary>Admits one bounded query operation and observes cancellation requested by the admission callback.</summary>
    private static void Charge(Action<int>? chargeWork, CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        chargeWork?.Invoke(1);
        token.ThrowIfCancellationRequested();
    }

    /// <summary>Combines already enclosed finite ranges without additional arithmetic or midpoint rounding.</summary>
    private static SceneClockInterval Hull(SceneClockInterval left, SceneClockInterval right)
    {
        return SceneClockInterval.FromBounds(Math.Min(left.Low, right.Low), Math.Max(left.High, right.High));
    }
}
#pragma warning restore S1244
