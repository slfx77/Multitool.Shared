// SPDX-License-Identifier: 0BSD

using System.Numerics;

namespace Slfx77.Multitool.Media.Models;

/// <summary>
///     Adds key times to the generated normal-correction weight channels of one clip where their LINEAR interpolation
///     leaves the corrected normal farther from its source direction than half the saved-pose normal limit.
/// </summary>
/// <remarks>
///     <para>
///         The correction weights at time t are C(t) - I with C = S O transpose(D): S the source forward map of the
///         vertex's joint, O the ideal output normal map and D the written destination joint matrix
///         (<see cref="ModelGltfNormalCorrectionBasis.Weights" />). A reader adds the morph displacements, which apply
///         I + W to the written normal, and carries the result by the inverse transpose of D. With the exact weights
///         that gives n S O, the source direction in output coordinates. Between two keys a reader interpolates W
///         linearly while S and D move along their own curves, so C(t) is not linear and the corrected normal leaves
///         the source inside the span; the miss grows with the square of the span.
///     </para>
///     <para>
///         Deviation at a probe time t, for one corrected node: M = inverse(S O) (I + W_linear(t)) inverse(D)^T, so the
///         reader's direction is the source direction times M, and the angle to the source is at most asin(min(1,
///         |M - I|_F)) for every normal of the mesh. It is computed in binary64 from the stored Float32 palettes. A
///         singular S O or D gives an infinite deviation.
///     </para>
///     <para>
///         The loop is the one of <see cref="ModelGltfGranny2SampledRefinement" /> for positions: at most
///         <see cref="MaximumPasses" /> passes; each probes every interval between adjacent keys that holds a Float32
///         time at 1/4, 1/2 and 3/4, for every corrected node; an interval whose largest deviation e exceeds the
///         allowance a, half of <see cref="ModelGlbSavedNormalFidelity.LimitDegrees" />, is cut into n = min(64, max(2,
///         ceil(sqrt(e / (0.8 a))))) equal pieces; the new times are shared by every corrected node of the clip, so the
///         clip keeps one time set; and the clip holds at most <see cref="MaximumInstants" /> keys. When the new times
///         do not fit, the intervals with the largest deviation are taken first and the pass is the last. The
///         saved-pose normal row then measures the written file; this loop makes no claim of its own.
///     </para>
/// </remarks>
internal sealed class ModelGltfGranny2NormalRefinement
{
    /// <summary>The largest number of refinement passes per clip.</summary>
    internal const int MaximumPasses = 8;

    /// <summary>The largest number of pieces one interval is cut into in one pass.</summary>
    internal const int MaximumPieces = 64;

    /// <summary>The largest number of key instants of one clip's correction channels after refinement.</summary>
    internal const int MaximumInstants = 8_000;

    /// <summary>
    ///     The allowance per probe, in radians: half the saved-pose normal limit, for what falls between probes.
    /// </summary>
    internal const double AllowanceRadians = ModelGlbSavedNormalFidelity.LimitDegrees / 2 * Math.PI / 180;

    private const double TargetFraction = .8;
    private static readonly double[] Fractions = [.25, .5, .75];

    private readonly Action<long> _chargeBytes;
    private readonly Action<int> _chargeWork;
    private readonly ModelGltfDirectionMap _output;

    /// <summary>Retains the ideal output normal map and the caller's work and storage accounting.</summary>
    /// <param name="outputNormal">The ideal output normal map O, the inverse transpose of the coordinate root.</param>
    /// <param name="chargeWork">Charges one item per node and probe to the conversion's work budget.</param>
    /// <param name="chargeBytes">Charges each merged key and weight array before it is allocated.</param>
    internal ModelGltfGranny2NormalRefinement(Matrix4x4 outputNormal, Action<int> chargeWork, Action<long> chargeBytes)
    {
        ArgumentNullException.ThrowIfNull(chargeWork);
        ArgumentNullException.ThrowIfNull(chargeBytes);
        _output = ModelGltfDirectionMap.Upper(outputNormal);
        _chargeWork = chargeWork;
        _chargeBytes = chargeBytes;
    }

    /// <summary>The number of passes that added times.</summary>
    internal int Passes { get; private set; }

    /// <summary>The largest probed deviation of the last pass, in radians.</summary>
    internal double LargestDeviation { get; private set; }

    /// <summary>
    ///     Whether the instant or pass bound stopped the refinement with intervals still beyond the allowance.
    /// </summary>
    internal bool Exhausted { get; private set; }

    /// <summary>Refines one clip's correction keys and returns the merged keys and weights.</summary>
    /// <param name="keys">The strictly increasing initial key times.</param>
    /// <param name="values">Nine weights per key for every corrected node, sampled at those keys.</param>
    /// <param name="sample">Samples the nine weights of every corrected node at strictly increasing new times.</param>
    /// <param name="palettes">
    ///     Evaluates the source forward joint matrix and the written destination joint matrix of every corrected node
    ///     at one time.
    /// </param>
    /// <param name="token">Cancels probing and merging.</param>
    /// <returns>The keys and weights after refinement; the inputs when no interval needs a new time.</returns>
    internal (float[] Keys, Dictionary<int, float[]> Values) Refine(float[] keys, Dictionary<int, float[]> values,
        Func<IReadOnlyList<float>, Dictionary<int, float[]>> sample,
        Func<float, IReadOnlyDictionary<int, (Matrix4x4 Source, Matrix4x4 Destination)>> palettes,
        CancellationToken token)
    {
        ArgumentNullException.ThrowIfNull(keys);
        ArgumentNullException.ThrowIfNull(values);
        ArgumentNullException.ThrowIfNull(sample);
        ArgumentNullException.ThrowIfNull(palettes);
        for (var pass = 0; pass < MaximumPasses; pass++)
        {
            var pending = Pending(keys, values, palettes, token);
            if (pending.Count == 0)
            {
                return (keys, values);
            }

            var added = Times(keys, pending, token);
            if (added.Count == 0)
            {
                Exhausted = true;
                return (keys, values);
            }

            var sampled = sample(added);
            (keys, values) = Merge(keys, values, added, sampled, token);
            Passes++;
            if (Exhausted)
            {
                return (keys, values);
            }
        }

        Exhausted = Pending(keys, values, palettes, token).Count != 0;
        return (keys, values);
    }

    /// <summary>Probes every interval and returns those beyond the allowance with their largest deviation.</summary>
    /// <param name="keys">The current keys.</param>
    /// <param name="values">The current weights.</param>
    /// <param name="palettes">The joint matrices at a probe time.</param>
    /// <param name="token">Cancels probing.</param>
    /// <returns>Interval indices and deviations, largest deviation first.</returns>
    private List<(int Interval, double Deviation)> Pending(float[] keys, Dictionary<int, float[]> values,
        Func<float, IReadOnlyDictionary<int, (Matrix4x4 Source, Matrix4x4 Destination)>> palettes,
        CancellationToken token)
    {
        var pending = new List<(int Interval, double Deviation)>();
        LargestDeviation = 0;
        for (var interval = 0; interval + 1 < keys.Length; interval++)
        {
            token.ThrowIfCancellationRequested();
            var first = keys[interval];
            var last = keys[interval + 1];
            if (MathF.BitIncrement(first) >= last)
            {
                continue;
            }

            var deviation = 0d;
            foreach (var fraction in Fractions)
            {
                var seconds = (float)(first + ((double)last - first) * fraction);
                if (seconds <= first || seconds >= last)
                {
                    continue;
                }

                var matrices = palettes(seconds);
                _chargeWork(Math.Max(1, matrices.Count));
                deviation = Math.Max(deviation, Deviation(keys, values, interval, seconds, matrices));
            }

            LargestDeviation = Math.Max(LargestDeviation, deviation);
            if (deviation > AllowanceRadians)
            {
                pending.Add((interval, deviation));
            }
        }

        pending.Sort(static (left, right) => right.Deviation.CompareTo(left.Deviation));
        return pending;
    }

    /// <summary>The largest deviation over the corrected nodes at one probe time inside one interval.</summary>
    /// <param name="keys">The current keys.</param>
    /// <param name="values">The current weights.</param>
    /// <param name="interval">The interval holding the probe.</param>
    /// <param name="seconds">The probe time.</param>
    /// <param name="matrices">The source forward and destination joint matrices of every corrected node.</param>
    /// <returns>The deviation in radians; infinity when a map is singular or not finite.</returns>
    private double Deviation(float[] keys, Dictionary<int, float[]> values, int interval, float seconds,
        IReadOnlyDictionary<int, (Matrix4x4 Source, Matrix4x4 Destination)> matrices)
    {
        var fraction = ((double)seconds - keys[interval]) / ((double)keys[interval + 1] - keys[interval]);
        Span<double> weights = stackalloc double[ModelGltfNormalCorrectionBasis.TargetCount];
        var worst = 0d;
        foreach (var (node, (source, destination)) in matrices)
        {
            var lanes = values[node];
            for (var lane = 0; lane < weights.Length; lane++)
            {
                double before = lanes[interval * weights.Length + lane];
                double after = lanes[(interval + 1) * weights.Length + lane];
                weights[lane] = before + (after - before) * fraction;
            }

            var ideal = ModelGltfDirectionMap.Upper(source).Then(_output);
            if (!ideal.TryInvert(out var inverse) ||
                !ModelGltfDirectionMap.Upper(destination).TryInverseTranspose(out var transport))
            {
                return double.PositiveInfinity;
            }

            var reader = inverse.Then(ModelGltfDirectionMap.Correction(weights)).Then(transport);
            var distance = reader.DistanceFromIdentity();
            if (!double.IsFinite(distance))
            {
                return double.PositiveInfinity;
            }

            worst = Math.Max(worst, Math.Asin(Math.Min(1, distance)));
        }

        return worst;
    }

    /// <summary>Chooses the new times of one pass within the instant bound.</summary>
    /// <param name="keys">The current keys.</param>
    /// <param name="pending">Intervals beyond the allowance, largest deviation first.</param>
    /// <param name="token">Cancels the selection.</param>
    /// <returns>Strictly increasing new times, each strictly inside its interval.</returns>
    private List<float> Times(float[] keys, List<(int Interval, double Deviation)> pending, CancellationToken token)
    {
        var room = MaximumInstants - keys.Length;
        var added = new List<float>();
        foreach (var (interval, deviation) in pending)
        {
            token.ThrowIfCancellationRequested();
            if (room <= 0)
            {
                Exhausted = true;
                break;
            }

            var pieces = double.IsFinite(deviation)
                ? (int)Math.Min(MaximumPieces, Math.Max(2, Math.Ceiling(Math.Sqrt(deviation /
                    (TargetFraction * AllowanceRadians)))))
                : MaximumPieces;
            if (pieces - 1 > room)
            {
                pieces = room + 1;
                Exhausted = true;
            }

            var first = keys[interval];
            var last = keys[interval + 1];
            var previous = first;
            for (var piece = 1; piece < pieces; piece++)
            {
                var seconds = (float)(first + ((double)last - first) * piece / pieces);
                if (seconds > previous && seconds < last)
                {
                    added.Add(seconds);
                    previous = seconds;
                    room--;
                }
            }
        }

        added.Sort();
        return added;
    }

    /// <summary>Merges new keys and their weights into the current ones, in time order.</summary>
    /// <param name="keys">The current keys.</param>
    /// <param name="values">The current weights.</param>
    /// <param name="added">The new strictly increasing times, none equal to a current key.</param>
    /// <param name="sampled">Nine weights per new time for every corrected node.</param>
    /// <param name="token">Cancels merging.</param>
    /// <returns>The merged keys and weights.</returns>
    private (float[] Keys, Dictionary<int, float[]> Values) Merge(float[] keys, Dictionary<int, float[]> values,
        IReadOnlyList<float> added, Dictionary<int, float[]> sampled, CancellationToken token)
    {
        var count = keys.Length + added.Count;
        const int lanes = ModelGltfNormalCorrectionBasis.TargetCount;
        _chargeBytes(checked(sizeof(float) * (count + (long)values.Count * count * lanes)));
        var merged = new float[count];
        var order = new (bool Added, int Index)[count];
        for (int index = 0, current = 0, incoming = 0; index < count; index++)
        {
            token.ThrowIfCancellationRequested();
            var takeAdded = current == keys.Length || (incoming < added.Count && added[incoming] < keys[current]);
            order[index] = takeAdded ? (true, incoming++) : (false, current++);
            merged[index] = order[index].Added ? added[order[index].Index] : keys[order[index].Index];
        }

        var result = new Dictionary<int, float[]>(values.Count);
        foreach (var (node, before) in values)
        {
            token.ThrowIfCancellationRequested();
            var after = new float[count * lanes];
            var fresh = sampled[node];
            for (var index = 0; index < count; index++)
            {
                var (isAdded, from) = order[index];
                Array.Copy(isAdded ? fresh : before, from * lanes, after, index * lanes, lanes);
            }

            result.Add(node, after);
        }

        return (merged, result);
    }
}
