// SPDX-License-Identifier: 0BSD

using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Models.Export;

#pragma warning disable S1244 // Exact stored times, constants and zero error select algebraic identities.

namespace Slfx77.Multitool.Media.Blender;

/// <summary>Encloses a common window of already prepared native matrix F-curves without evaluating a source.</summary>
internal static class BlendMatrixDestinationWindow
{
    /// <summary>Bounds ideal emitted chords over the native time reach, then includes each lane's arithmetic error.</summary>
    /// <param name="result">Immutable completed destination preparation.</param><param name="first">Inclusive playback start.</param>
    /// <param name="last">Inclusive playback end.</param><param name="token">Cancels bounded key work and publication.</param>
    /// <returns>A complete native envelope, including both sides of every reachable STEP boundary.</returns>
    internal static SceneAffineMatrixEnvelope Enclose(BlendMatrixDestinationResult result, float first, float last,
        CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        if (!float.IsFinite(first) || first < 0) throw new ArgumentOutOfRangeException(nameof(first));
        if (!float.IsFinite(last) || last < first || last > result.PlaybackDurationSeconds)
            throw new ArgumentOutOfRangeException(nameof(last));
        var reach = SceneClockInterval.Exact(result.MaximumPlaybackTimeErrorSeconds);
        var low = (SceneClockInterval.Exact(first) - reach).Low;
        var high = (SceneClockInterval.Exact(last) + reach).High;
        var lowKey = LeftKey(result.Times, low, token);
        var highKey = LeftKey(result.Times, high, token);
        var lanes = new SceneClockInterval[16];
        for (var lane = 0; lane < lanes.Length; lane++)
        {
            token.ThrowIfCancellationRequested();
            lanes[lane] = Hull(Sample(result, lowKey, low, lane), Sample(result, highKey, high, lane));
        }
        // The exact chord is monotone per lane on each span. Its window endpoints and contained keys
        // suffice; a STEP also contributes its left limit, including when a fuzzy match can select it.
        for (var key = lowKey; key < result.Times.Count && result.Times[key] <= high; key++)
        {
            token.ThrowIfCancellationRequested();
            if (result.Times[key] < low) continue;
            for (var lane = 0; lane < lanes.Length; lane++)
            {
                lanes[lane] = Hull(lanes[lane], SceneClockInterval.Exact(result.Values[key * 16 + lane]));
                if (key > 0 && result.SegmentInterpolations[key - 1] == SceneInterpolation.Step)
                    lanes[lane] = Hull(lanes[lane], SceneClockInterval.Exact(result.Values[(key - 1) * 16 + lane]));
            }
        }
        for (var lane = 0; lane < lanes.Length; lane++)
        {
            token.ThrowIfCancellationRequested();
            if ((lane & 3) == 3) lanes[lane] = SceneClockInterval.Exact(lane == 15 ? 1 : 0);
            else if (result.NativeErrors[lane] != 0)
                lanes[lane] += SceneClockInterval.FromBounds(-result.NativeErrors[lane], result.NativeErrors[lane]);
        }
        token.ThrowIfCancellationRequested();
        return new SceneAffineMatrixEnvelope(lanes);
    }

    /// <summary>Finds the exact ideal span in logarithmic time, clamping constant extrapolation to endpoint keys.</summary>
    /// <param name="times">Strictly increasing prepared keys.</param><param name="seconds">An expanded finite output instant.</param>
    /// <param name="token">Cancels each binary-search step.</param><returns>The left key, or the held endpoint key.</returns>
    private static int LeftKey(IReadOnlyList<float> times, double seconds, CancellationToken token)
    {
        var low = 0;
        var high = times.Count;
        while (low < high)
        {
            token.ThrowIfCancellationRequested();
            var middle = low + (high - low) / 2;
            if (times[middle] <= seconds) low = middle + 1;
            else high = middle;
        }
        return Math.Max(0, low - 1);
    }

    /// <summary>Encloses the exact real endpoint chord at one expanded instant; this is not native float sampling.</summary>
    /// <param name="result">Prepared immutable keys.</param><param name="key">The containing left or endpoint key.</param>
    /// <param name="seconds">Expanded output time.</param><param name="lane">One row-major component.</param>
    /// <returns>An outward ideal component bound before the separately retained native arithmetic error.</returns>
    private static SceneClockInterval Sample(BlendMatrixDestinationResult result, int key, double seconds, int lane)
    {
        var left = result.Values[key * 16 + lane];
        if (seconds <= result.Times[0] || key == result.Times.Count - 1 || seconds == result.Times[key] ||
            result.SegmentInterpolations[key] == SceneInterpolation.Step)
            return SceneClockInterval.Exact(left);
        var right = result.Values[(key + 1) * 16 + lane];
        if (left == right) return SceneClockInterval.Exact(left);
        var duration = SceneClockInterval.Exact(result.Times[key + 1]) - SceneClockInterval.Exact(result.Times[key]);
        var alpha = (SceneClockInterval.Exact(seconds) - SceneClockInterval.Exact(result.Times[key])) / duration;
        // Span membership is exact from binary search; intersection removes interval rounding past its known domain.
        alpha = SceneClockInterval.FromBounds(Math.Max(0, alpha.Low), Math.Min(1, alpha.High));
        return SceneClockInterval.Exact(left) + (SceneClockInterval.Exact(right) - SceneClockInterval.Exact(left)) * alpha;
    }

    /// <summary>Combines already enclosed finite ranges without additional arithmetic or midpoint rounding.</summary>
    private static SceneClockInterval Hull(SceneClockInterval left, SceneClockInterval right) =>
        SceneClockInterval.FromBounds(Math.Min(left.Low, right.Low), Math.Max(left.High, right.High));
}
#pragma warning restore S1244
