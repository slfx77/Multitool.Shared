// SPDX-License-Identifier: 0BSD

using I = Slfx77.Multitool.Core.Models.Export.SceneClockInterval;

namespace Slfx77.Multitool.Media.Blender;

internal sealed record BlendDirectRigClockRequest(int Id, float[] Frames, uint FirstBits, uint LastBits);
internal sealed record BlendDirectRigClockReceipt(int Id, uint FirstBits, uint LastBits, int Count, double MaxParameterError);

/// <summary>Shares one native time measurement across scalar F-curves with identical stored X controls.</summary>
/// <remarks>Each receipt covers every binary32 input in its inclusive range in the measured Blender runtime.
/// The residual is in normalized segment time. Original key ownership and value evaluation remain independent.</remarks>
internal sealed class BlendDirectRigClockBounds
{
    internal const int MaximumFrames = 1 << 23;
    internal const int MaximumClocks = 128;
    private readonly Dictionary<Clock, BlendDirectRigClockReceipt> _measured = [];

    /// <summary>Indexes rows already matched to their exact request by the native probe.</summary>
    internal BlendDirectRigClockBounds(IReadOnlyList<BlendDirectRigClockRequest> requests,
        IReadOnlyList<BlendDirectRigClockReceipt> receipts)
    {
        var byId = requests.ToDictionary(static request => request.Id);
        foreach (var receipt in receipts)
        {
            var frames = byId[receipt.Id].Frames;
            _measured.Add(new Clock(frames[0], frames[1], frames[2], frames[3]), receipt);
        }
    }

    /// <summary>Prepares an affordable complete batch for one window, or for all clips when no clip is specified.</summary>
    internal static async Task<BlendDirectRigClockBounds?> MeasureAsync(BlendDirectRigSet set,
        BlendWriterEnvironment environment, BlendExecutableLease executable, int? clip, float first, float last,
        CancellationToken token)
    {
        if (!TryPlan(set, clip, first, last, token, out var planned) || planned.Count == 0)
        {
            return null;
        }
        var requests = new BlendDirectRigClockRequest[planned.Count];
        var id = 0;
        foreach (var (clock, range) in planned)
        {
            requests[id] = new(id, [clock.A, clock.B, clock.C, clock.D], range.First, range.Last);
            id++;
        }
        var receipts = await BlendDirectRigClockProbe.MeasureAsync(requests, environment, executable, token)
            .ConfigureAwait(false);
        return new BlendDirectRigClockBounds(requests, receipts);
    }

    /// <summary>Uses the native probe's exact aggregate admission without starting a process or enumerating frames.</summary>
    internal static bool HasAffordableClocks(BlendDirectRigSet set, CancellationToken token) =>
        TryPlan(set, null, 0, 0, token, out _);

    private static bool TryPlan(BlendDirectRigSet set, int? clip, float first, float last,
        CancellationToken token, out Dictionary<Clock, (uint First, uint Last)> planned)
    {
        token.ThrowIfCancellationRequested();
        planned = [];
        long total = 0;
        foreach (var rig in set.Rigs)
        {
            foreach (var action in rig.Actions)
            {
                token.ThrowIfCancellationRequested();
                if (clip.HasValue && clip.Value != action.SourceClip)
                {
                    continue;
                }
                var start = clip.HasValue ? first : 0;
                var stop = clip.HasValue ? last : action.DurationSeconds;
                foreach (var channel in action.Channels)
                {
                    if (!channel.SegmentInterpolations.Contains("BEZIER", StringComparer.Ordinal))
                    {
                        continue;
                    }
                    var curve = new BlendDirectRigCurveEvaluator(channel, action.DurationSeconds, token);
                    if (!Collect(curve, start * BlendDirectRigCurveEvaluator.FramesPerSecond,
                        stop * BlendDirectRigCurveEvaluator.FramesPerSecond, planned, ref total, token))
                    {
                        // A caller can request a smaller time window. No partial batch is reported as coverage.
                        return false;
                    }
                }
            }
        }
        return true;
    }

    private static bool Collect(BlendDirectRigCurveEvaluator curve, float start, float stop,
        Dictionary<Clock, (uint First, uint Last)> planned, ref long total, CancellationToken token)
    {
        var begin = Math.Max(0, curve.Select(start, out _) - 1);
        var end = Math.Min(curve.Select(stop, out _), curve.Modes.Length);
        for (var i = begin; i < end; i++)
        {
            token.ThrowIfCancellationRequested();
            if (curve.Modes[i] != "BEZIER")
            {
                continue;
            }
            var clock = Clock.From(curve, i);
            var low = Math.Max(clock.A, start);
            var high = Math.Min(clock.D, stop);
            if (!clock.Eligible || !clock.TryInterior(low, high, out var left, out var right) ||
                BlendDirectRigAffineTime.TryEnclose(clock.A, clock.B, clock.C, clock.D, low, high, out _))
            {
                continue;
            }
            if (planned.TryGetValue(clock, out var prior))
            {
                total -= (long)prior.Last - prior.First + 1;
                left = Math.Min(left, prior.First);
                right = Math.Max(right, prior.Last);
            }
            planned[clock] = (left, right);
            total += (long)right - left + 1;
            if (total > MaximumFrames || planned.Count > MaximumClocks)
            {
                return false;
            }
        }
        return true;
    }

    /// <summary>Uses a receipt only when it contains every frame in this window that could reach the cubic solver.</summary>
    internal bool TryEnclose(BlendDirectRigCurveEvaluator curve, int segment, float low, float high, out I parameter)
        => TryEnclose(curve, segment, low, high, out parameter, out _);

    internal bool TryEnclose(BlendDirectRigCurveEvaluator curve, int segment, float low, float high, out I parameter,
        out double maximumAffineError)
    {
        parameter = default;
        maximumAffineError = 0;
        var clock = Clock.From(curve, segment);
        if (!clock.Eligible || !_measured.TryGetValue(clock, out var receipt) ||
            !clock.TryInterior(low, high, out var left, out var right) ||
            left < receipt.FirstBits || right > receipt.LastBits)
        {
            return false;
        }
        var frames = I.FromBounds(BitConverter.UInt32BitsToSingle(left), BitConverter.UInt32BitsToSingle(right));
        var affine = (frames - I.Exact(clock.A)) / (I.Exact(clock.D) - I.Exact(clock.A));
        var enclosed = affine + I.FromBounds(-receipt.MaxParameterError, receipt.MaxParameterError);
        parameter = I.FromBounds(Math.Max(-1e-10f, enclosed.Low), Math.Min(1.000001f, enclosed.High));
        maximumAffineError = receipt.MaxParameterError;
        return true;
    }

    private readonly record struct Clock(float A, float B, float C, float D)
    {
        // Excluding negative zero keeps numeric equality identical to stored-bit equality.
        internal bool Eligible => !float.IsNegative(A) && A < B && B < C && C < D;

        internal static Clock From(BlendDirectRigCurveEvaluator curve, int index) =>
            new(curve.Frames[index], curve.RightFrames[index], curve.LeftFrames[index + 1], curve.Frames[index + 1]);

        internal bool TryInterior(float low, float high, out uint first, out uint last)
        {
            first = last = 0;
            // Binary search uses rounded binary32 subtraction, as the original key lookup does. If
            // either adjacent key matches, lookup returns a key before findzero. Which key wins a
            // fuzzy overlap still belongs to the original whole-curve selector.
            const float tolerance = 1e-4f;
            if (low > high || high - A <= tolerance || D - low <= tolerance)
            {
                return false;
            }
            var lower = low == 0 ? 0u : BitConverter.SingleToUInt32Bits(low);
            var upper = BitConverter.SingleToUInt32Bits(high);
            var lo = lower;
            var hi = upper;
            while (lo < hi)
            {
                var mid = lo + (hi - lo) / 2;
                if (BitConverter.UInt32BitsToSingle(mid) - A > tolerance)
                {
                    hi = mid;
                }
                else
                {
                    lo = mid + 1;
                }
            }
            first = lo;
            hi = upper;
            while (lo < hi)
            {
                var mid = lo + (hi - lo + 1) / 2;
                if (D - BitConverter.UInt32BitsToSingle(mid) > tolerance)
                {
                    lo = mid;
                }
                else
                {
                    hi = mid - 1;
                }
            }
            last = lo;
            return D - BitConverter.UInt32BitsToSingle(first) > tolerance;
        }
    }
}
