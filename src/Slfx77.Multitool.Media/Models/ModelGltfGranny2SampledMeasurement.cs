// SPDX-License-Identifier: 0BSD

using System.Numerics;
using Slfx77.Multitool.Core.Models.Export;

namespace Slfx77.Multitool.Media.Models;

/// <summary>
///     One sampled measurement of the LINEAR factor keys of a clip's Granny 2 tracks that have no exact TRS form,
///     against their native matrices.
/// </summary>
/// <remarks>
///     <para>
///         Every interval between adjacent native sample times of the tracks that is wider than one Float32 step is
///         probed at a quarter, a half and three quarters of its length, for every track. The deviation of a track at
///         a probe is the Frobenius norm of the difference between the written and the native 3x3 local matrix times
///         the rest reach of its node, plus the length of the translation difference, in source units.
///     </para>
///     <para>
///         The written matrix is built as a glTF player builds it from the stored factor keys: helper translation and
///         scale linear, helper and child rotation along the shortest arc, in binary64, then child times helper. The
///         native matrix is the track's own sampler at the clip's mapped time, as its native samples were taken. A
///         probe that is not finite on either side counts as infinitely far.
///     </para>
/// </remarks>
internal sealed class ModelGltfGranny2SampledMeasurement
{
    private static readonly double[] Probes = [.25, .5, .75];

    /// <summary>Retains a completed measurement.</summary>
    private ModelGltfGranny2SampledMeasurement(List<(float Start, float Stop, double Error)> pending, double worst,
        int track, float seconds)
    {
        Pending = pending.AsReadOnly();
        Worst = worst;
        Track = track;
        Seconds = seconds;
    }

    /// <summary>The intervals whose largest deviation exceeds the allowance, ascending, with that deviation.</summary>
    internal IReadOnlyList<(float Start, float Stop, double Error)> Pending { get; }

    /// <summary>The largest deviation at any probe, zero when no interval was probed.</summary>
    internal double Worst { get; }

    /// <summary>The position, among the measured tracks, of the track with the largest deviation.</summary>
    internal int Track { get; }

    /// <summary>The probe time of the largest deviation.</summary>
    internal float Seconds { get; }

    /// <summary>Whether every probe was within the allowance.</summary>
    internal bool IsWithin => Pending.Count == 0;

    /// <summary>Probes every interval of the tracks' native sample times.</summary>
    /// <param name="factors">The current factor keys of each track.</param>
    /// <param name="samples">The native samples of each track, all of one clip.</param>
    /// <param name="reach">The rest reach of each track's node, in source units.</param>
    /// <param name="allowance">The largest accepted deviation, in source units.</param>
    /// <param name="chargeWork">Optional persistent work accounting, one unit per track and probe.</param>
    /// <param name="token">Cancels the probes.</param>
    /// <returns>The measurement.</returns>
    internal static ModelGltfGranny2SampledMeasurement Take(IReadOnlyList<ModelGltfAnimatedAffineResult> factors,
        IReadOnlyList<SceneGranny2AnimationSamples> samples, IReadOnlyList<double> reach, double allowance,
        Action<int>? chargeWork, CancellationToken token)
    {
        ArgumentNullException.ThrowIfNull(factors);
        ArgumentNullException.ThrowIfNull(samples);
        ArgumentNullException.ThrowIfNull(reach);
        var union = new SortedSet<float>();
        foreach (var owner in samples)
        {
            token.ThrowIfCancellationRequested();
            union.UnionWith(owner.Times);
        }

        var times = union.ToArray();
        var pending = new List<(float Start, float Stop, double Error)>();
        double worst = 0;
        var worstTrack = 0;
        var worstSeconds = 0f;
        for (var key = 1; key < times.Length; key++)
        {
            var start = times[key - 1];
            var stop = times[key];
            if (!(MathF.BitIncrement(start) < stop))
            {
                continue;
            }

            double largest = 0;
            foreach (var amount in Probes)
            {
                var seconds = (float)(start + ((double)stop - start) * amount);
                if (!(seconds > start && seconds < stop))
                {
                    continue;
                }

                for (var track = 0; track < factors.Count; track++)
                {
                    token.ThrowIfCancellationRequested();
                    chargeWork?.Invoke(1);
                    var error = Deviation(factors[track], samples[track], seconds, reach[track], token);
                    largest = Math.Max(largest, error);
                    if (error > worst)
                    {
                        worst = error;
                        worstTrack = track;
                        worstSeconds = seconds;
                    }
                }
            }

            if (largest > allowance)
            {
                pending.Add((start, stop, largest));
            }
        }

        return new ModelGltfGranny2SampledMeasurement(pending, worst, worstTrack, worstSeconds);
    }

    /// <summary>The deviation of one track at one time; infinity when either side is not finite.</summary>
    /// <param name="factors">The track's factor keys.</param>
    /// <param name="samples">The track's native samples, which own its clip and source curves.</param>
    /// <param name="seconds">The clip time.</param>
    /// <param name="reach">The rest reach of the track's node, in source units.</param>
    /// <param name="token">Cancels native sampling.</param>
    /// <returns>The deviation in source units.</returns>
    internal static double Deviation(ModelGltfAnimatedAffineResult factors, SceneGranny2AnimationSamples samples,
        float seconds, double reach, CancellationToken token)
    {
        ArgumentNullException.ThrowIfNull(factors);
        ArgumentNullException.ThrowIfNull(samples);
        Matrix4x4 native;
        try
        {
            var mapped = SceneClockSampling.Map(samples.Clip.Clock, samples.Track.Clock, seconds);
            native = samples.Track.Granny2Srt!.SampleFrame(mapped, token).ComposeWorld(Matrix4x4.Identity, token);
        }
        catch (ArithmeticException)
        {
            return double.PositiveInfinity;
        }

        Span<double> linear = stackalloc double[9];
        Span<double> translation = stackalloc double[3];
        if (!Written(factors, seconds, linear, translation))
        {
            return double.PositiveInfinity;
        }

        double squared = 0, moved = 0;
        for (var row = 0; row < 3; row++)
        {
            for (var column = 0; column < 3; column++)
            {
                var difference = linear[row * 3 + column] - native[row, column];
                squared += difference * difference;
            }

            var shift = translation[row] - native[3, row];
            moved += shift * shift;
        }

        var error = Math.Sqrt(squared) * reach + Math.Sqrt(moved);
        return double.IsFinite(error) ? error : double.PositiveInfinity;
    }

    /// <summary>Evaluates LINEAR factor keys as a glTF player does, child times helper, in binary64.</summary>
    /// <param name="factors">The stored factor keys.</param>
    /// <param name="seconds">The clip time; times outside the keys hold the first or last key.</param>
    /// <param name="linear">Receives the 3x3 part, row-major in row-vector order.</param>
    /// <param name="translation">Receives the translation row.</param>
    /// <returns>Whether both rotations have a direction.</returns>
    private static bool Written(ModelGltfAnimatedAffineResult factors, double seconds, Span<double> linear,
        Span<double> translation)
    {
        var times = factors.Times;
        var lower = 0;
        var upper = times.Count;
        while (lower < upper)
        {
            var middle = lower + (upper - lower) / 2;
            if (times[middle] <= seconds)
            {
                lower = middle + 1;
            }
            else
            {
                upper = middle;
            }
        }

        var first = Math.Max(0, lower - 1);
        var last = Math.Min(times.Count - 1, lower);
        var amount = first == last ? 0 : (seconds - times[first]) / ((double)times[last] - times[first]);
        Span<double> start = stackalloc double[4];
        Span<double> end = stackalloc double[4];
        Span<double> child = stackalloc double[4];
        Span<double> helper = stackalloc double[4];
        Load(factors.Children[first].Rotation, start);
        Load(factors.Children[last].Rotation, end);
        if (!ModelGltfGranny2SpanMath.Slerp(start, end, amount, child))
        {
            return false;
        }

        var from = factors.Parents[first];
        var to = factors.Parents[last];
        Load(from.Rotation, start);
        Load(to.Rotation, end);
        if (!ModelGltfGranny2SpanMath.Slerp(start, end, amount, helper))
        {
            return false;
        }

        Span<double> childMatrix = stackalloc double[9];
        Span<double> helperMatrix = stackalloc double[9];
        Rotation(child, childMatrix);
        Rotation(helper, helperMatrix);
        ReadOnlySpan<double> scale =
        [
            Lerp(from.Scale.X, to.Scale.X, amount), Lerp(from.Scale.Y, to.Scale.Y, amount),
            Lerp(from.Scale.Z, to.Scale.Z, amount)
        ];
        for (var row = 0; row < 3; row++)
        {
            for (var column = 0; column < 3; column++)
            {
                double sum = 0;
                for (var inner = 0; inner < 3; inner++)
                {
                    sum += childMatrix[row * 3 + inner] * scale[inner] * helperMatrix[inner * 3 + column];
                }

                linear[row * 3 + column] = sum;
            }
        }

        translation[0] = Lerp(from.Translation.X, to.Translation.X, amount);
        translation[1] = Lerp(from.Translation.Y, to.Translation.Y, amount);
        translation[2] = Lerp(from.Translation.Z, to.Translation.Z, amount);
        return true;
    }

    /// <summary>The rotation matrix of a unit XYZW quaternion in row-vector order, as Matrix4x4 builds it.</summary>
    private static void Rotation(ReadOnlySpan<double> q, Span<double> matrix)
    {
        double x = q[0], y = q[1], z = q[2], w = q[3];
        matrix[0] = 1 - 2 * (y * y + z * z);
        matrix[1] = 2 * (x * y + z * w);
        matrix[2] = 2 * (x * z - y * w);
        matrix[3] = 2 * (x * y - z * w);
        matrix[4] = 1 - 2 * (x * x + z * z);
        matrix[5] = 2 * (y * z + x * w);
        matrix[6] = 2 * (x * z + y * w);
        matrix[7] = 2 * (y * z - x * w);
        matrix[8] = 1 - 2 * (x * x + y * y);
    }

    /// <summary>Copies a stored rotation, XYZW.</summary>
    private static void Load(Quaternion value, Span<double> destination)
    {
        destination[0] = value.X;
        destination[1] = value.Y;
        destination[2] = value.Z;
        destination[3] = value.W;
    }

    /// <summary>Linear interpolation in binary64.</summary>
    private static double Lerp(float first, float second, double amount)
    {
        return (1 - amount) * first + amount * second;
    }
}
