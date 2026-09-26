// SPDX-License-Identifier: 0BSD
using Slfx77.Multitool.Core.Models;
using Interval = Slfx77.Multitool.Media.Models.ModelGltfQuaternionInterval;

namespace Slfx77.Multitool.Media.Models;

/// <summary>Packs independently lowered scalar curves using union knots and bounded polynomial subdivision.</summary>
/// <remarks>One glTF weights sampler has one interpolation policy. Varying STEP and continuous drivers cannot
/// share that policy without changing a discontinuity, so that combination is explicitly refused. Continuous
/// LINEAR/cubic curves use exact one-sided source derivatives at union knots. The convex hull of interval
/// Bezier-control differences bounds every segment continuously, including Float32 output rounding.</remarks>
internal static class ModelGltfMorphPacking
{
    /// <summary>Certifies or emits one exact node's complete weight sampler without changing any source arrays.</summary>
    /// <param name="targets">Original independent targets in stable order.</param>
    /// <param name="scalars">Corresponding standard, clock-free width-one channels.</param>
    /// <param name="width">Complete target count of the node's mesh.</param>
    /// <param name="defaults">Node override, mesh rest weights, or null for zero.</param>
    /// <param name="emit">Whether to allocate a complete immutable output track after admission.</param>
    /// <param name="token">Cancels key collection, certification and emission.</param>
    /// <param name="keyCount">Complete union-knot count, charged to the document budget.</param>
    /// <param name="workingBytes">Conservative numeric bytes including immutable output copies.</param>
    /// <param name="maximumError">Continuous absolute component error introduced by packing alone.</param>
    /// <returns>The packed channel when emitting, otherwise null.</returns>
    /// <exception cref="NotSupportedException">Policy, extent or numeric precision cannot be preserved.</exception>
    internal static SceneMorphTrack? Build(IReadOnlyList<SceneMorphTargetTrack> targets,
        IReadOnlyList<SceneMorphTrack> scalars, int width, IReadOnlyList<float>? defaults, bool emit,
        CancellationToken token, out int keyCount, out long workingBytes, out double maximumError)
    {
        token.ThrowIfCancellationRequested();
        var interpolation = Policy(scalars, token);
        var cubic = interpolation == SceneInterpolation.CubicSpline;
        var knots = new SortedSet<float>();
        long scalarBytes = 0;
        foreach (var track in scalars)
        {
            token.ThrowIfCancellationRequested();
            scalarBytes = checked(scalarBytes + 8L * (track.Times.Count + (long)track.Weights.Count));
            foreach (var time in track.Times)
            {
                token.ThrowIfCancellationRequested();
                if (time < 0) throw new NotSupportedException("Negative scalar keys require clock lowering before morph packing.");
                knots.Add(time);
                if (knots.Count > ModelGltfSplineBudget.MaximumKeys)
                    throw new NotSupportedException("Morph union knots exceed the derived output-key limit.");
            }
        }
        keyCount = knots.Count;
        var extent = checked((long)keyCount * width * (cubic ? 3 : 1));
        // Two immutable output copies, scalar inputs and conservative union-tree/array storage coexist during emission.
        workingBytes = checked(scalarBytes + extent * 8 + (long)keyCount * 80);
        if (extent > Array.MaxLength || workingBytes > ModelGltfMorphTargetChannels.MaximumWorkingBytes)
            throw new NotSupportedException("Packed scalar morph channels exceed the 128 MiB numeric working budget.");
        var times = knots.ToArray();
        var values = emit ? new float[(int)extent] : null;
        if (values is not null && defaults is not null)
        {
            for (var key = 0; key < keyCount; key++)
            {
                token.ThrowIfCancellationRequested();
                for (var component = 0; component < width; component++)
                {
                    if ((component & 1023) == 0) token.ThrowIfCancellationRequested();
                    values[(key * (cubic ? 3 : 1) + (cubic ? 1 : 0)) * width + component] = defaults[component];
                }
            }
        }
        maximumError = 0;
        for (var trackIndex = 0; trackIndex < scalars.Count; trackIndex++)
        {
            var source = scalars[trackIndex];
            var component = targets[trackIndex].TargetIndex;
            for (var key = 0; key < times.Length; key++)
            {
                token.ThrowIfCancellationRequested();
                var value = Sample(source, times[key], false, false);
                var rounded = Rounded(value);
                maximumError = Math.Max(maximumError, Difference(value, rounded));
                if (values is not null)
                {
                    var offset = (key * (cubic ? 3 : 1) + (cubic ? 1 : 0)) * width + component;
                    values[offset] = rounded;
                    if (cubic)
                    {
                        values[offset - width] = Rounded(Sample(source, times[key], true, true));
                        values[offset + width] = Rounded(Sample(source, times[key], true, false));
                    }
                }
                if (key + 1 < times.Length && interpolation != SceneInterpolation.Step)
                    maximumError = Math.Max(maximumError, SegmentError(source, times[key], times[key + 1], cubic));
                if (!double.IsFinite(maximumError) || maximumError > ModelGltfMorphTargetChannels.StageAllowance)
                    throw new NotSupportedException("Scalar morph union-knot packing exceeds its reserved 0.0000005 component error.");
            }
        }
        token.ThrowIfCancellationRequested();
        return values is null ? null : new(targets[0].NodeIndex, width, times, values, interpolation);
    }

    /// <summary>Selects a policy capable of retaining every varying source component without smoothing STEP jumps.</summary>
    private static SceneInterpolation Policy(IReadOnlyList<SceneMorphTrack> tracks, CancellationToken token)
    {
        bool step = false, continuous = false, cubic = false;
        foreach (var track in tracks)
        {
            token.ThrowIfCancellationRequested();
            if (Held(track, token)) continue;
            step |= track.Interpolation == SceneInterpolation.Step;
            continuous |= track.Interpolation != SceneInterpolation.Step;
            cubic |= track.Interpolation == SceneInterpolation.CubicSpline;
        }
        if (step && continuous)
            throw new NotSupportedException("Varying STEP and continuous morph targets on one node cannot share one lossless glTF weights sampler.");
        return !continuous ? SceneInterpolation.Step : cubic ? SceneInterpolation.CubicSpline : SceneInterpolation.Linear;
    }

    /// <summary>Detects held values so a constant component does not impose STEP on other drivers.</summary>
    private static bool Held(SceneMorphTrack track, CancellationToken token)
    {
        if (track.Times.Count == 1) return true;
        var cubic = track.Interpolation == SceneInterpolation.CubicSpline;
        var value = track.Weights[cubic ? 1 : 0];
        for (var key = 0; key < track.Times.Count; key++)
        {
            token.ThrowIfCancellationRequested();
            if (!track.Weights[key * (cubic ? 3 : 1) + (cubic ? 1 : 0)].Equals(value)) return false;
            if (cubic && ((key > 0 && track.Weights[key * 3] != 0) ||
                (key + 1 < track.Times.Count && track.Weights[key * 3 + 2] != 0))) return false;
        }
        return true;
    }

    /// <summary>Certifies subdivision and Float32 storage by the convex hull of cubic Bezier differences.</summary>
    private static double SegmentError(SceneMorphTrack source, float first, float second, bool cubic)
    {
        var start = Sample(source, first, false, false);
        var end = Sample(source, second, false, true);
        var error = Math.Max(Difference(start, Rounded(start)), Difference(end, Rounded(end)));
        if (!cubic) return error; // LINEAR subdivision has no interior controls beyond its two endpoints.
        var exit = Sample(source, first, true, false);
        var input = Sample(source, second, true, true);
        var third = (Interval.Exact(second) - Interval.Exact(first)) / Interval.Exact(3);
        var originalFirst = start + third * exit;
        var originalSecond = end - third * input;
        var emittedFirst = Interval.Exact(Rounded(start)) + third * Interval.Exact(Rounded(exit));
        var emittedSecond = Interval.Exact(Rounded(end)) - third * Interval.Exact(Rounded(input));
        error = Math.Max(error, (originalFirst - emittedFirst).Magnitude());
        return Math.Max(error, (originalSecond - emittedSecond).Magnitude());
    }

    /// <summary>Rounds one enclosed value once, refusing overflow rather than emitting an invalid key.</summary>
    private static float Rounded(Interval value)
    {
        var result = (float)value.Center();
        if (!float.IsFinite(result)) throw new NotSupportedException("A packed morph value or derivative exceeds Float32 representation.");
        return result;
    }

    /// <summary>Bounds the distance between an exact emitted Float32 number and an interval-enclosed source.</summary>
    private static double Difference(Interval value, float rounded) =>
        value.Low.Equals(rounded) && value.High.Equals(rounded) ? 0 : (value - Interval.Exact(rounded)).Magnitude();

    /// <summary>Encloses a lowered scalar's value or one-sided derivative, retaining endpoint holds.</summary>
    /// <param name="track">A standard width-one morph curve.</param>
    /// <param name="time">An exact Float32 union knot.</param>
    /// <param name="derivative">Whether to return derivative per output second.</param>
    /// <param name="fromBelow">Selects the incoming side at an authored knot.</param>
    /// <returns>An outward-rounded enclosure of the real polynomial value.</returns>
    private static Interval Sample(SceneMorphTrack track, float time, bool derivative, bool fromBelow)
    {
        var times = track.Times;
        int low = 0, high = times.Count;
        while (low < high)
        {
            var mid = low + (high - low) / 2;
            if (times[mid] > time) high = mid;
            else low = mid + 1;
        }
        var upper = low;
        var cubic = track.Interpolation == SceneInterpolation.CubicSpline;
        var stride = cubic ? 3 : 1;
        var part = cubic ? 1 : 0;
        if (!derivative)
        {
            var exact = upper > 0 && times[upper - 1].Equals(time);
            if (track.Interpolation == SceneInterpolation.Step || upper == 0 || upper == times.Count || exact)
            {
                var key = Math.Max(0, upper - 1);
                if (fromBelow && exact && track.Interpolation == SceneInterpolation.Step) key = Math.Max(0, key - 1);
                return Interval.Exact(track.Weights[key * stride + part]);
            }
        }
        else
        {
            if (track.Interpolation == SceneInterpolation.Step || times.Count == 1) return Interval.Exact(0);
            if (fromBelow && upper > 0 && times[upper - 1].Equals(time)) upper--;
            if (upper == 0 || upper == times.Count) return Interval.Exact(0);
        }
        var first = upper - 1;
        var duration = Interval.Exact(times[upper]) - Interval.Exact(times[first]);
        var u = (Interval.Exact(time) - Interval.Exact(times[first])) / duration;
        var a = Interval.Exact(track.Weights[first * stride + part]);
        var b = Interval.Exact(track.Weights[upper * stride + part]);
        if (!cubic) return derivative ? (b - a) / duration : (Interval.Exact(1) - u) * a + u * b;
        var outgoing = Interval.Exact(track.Weights[first * 3 + 2]);
        var incoming = Interval.Exact(track.Weights[upper * 3]);
        var squared = u.Square();
        if (derivative)
            return ((Interval.Exact(6) * squared - Interval.Exact(6) * u) * a +
                (Interval.Exact(3) * squared - Interval.Exact(4) * u + Interval.Exact(1)) * duration * outgoing +
                (Interval.Exact(-6) * squared + Interval.Exact(6) * u) * b +
                (Interval.Exact(3) * squared - Interval.Exact(2) * u) * duration * incoming) / duration;
        var cubed = squared * u;
        return (Interval.Exact(2) * cubed - Interval.Exact(3) * squared + Interval.Exact(1)) * a +
            (cubed - Interval.Exact(2) * squared + u) * duration * outgoing +
            (Interval.Exact(-2) * cubed + Interval.Exact(3) * squared) * b +
            (cubed - squared) * duration * incoming;
    }
}
