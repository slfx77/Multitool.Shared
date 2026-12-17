// SPDX-License-Identifier: 0BSD

using Slfx77.Multitool.Core.Models;

namespace Slfx77.Multitool.Media.Blender;

/// <summary>
///     Computes, once per document, the influence lanes the Blender package writes for every skinned primitive:
///     the document's own lanes, except where Blender cannot store them and an explicit, measured lowering applies.
/// </summary>
/// <remarks>
///     <para>
///         A document lane set is admitted per vertex exactly as the animated admission has always admitted it: every
///         weight
///         finite and at most 1, no joint carrying two positive lanes, and the sequential binary64 sum s of all lanes
///         within
///         <see cref="BlendAnimationSkinAdmission.WeightSumTolerance" /> of one for the vertex's positive lane count
///         (2^-17 per
///         positive lane, unchanged). The one addition is a signed lane: a negative weight on a joint that none of the
///         vertex's
///         positive lanes uses (<see cref="SceneSkinInfluences" /> documents signed weights as valid source data, and a
///         console
///         engine lane derived as one minus the stored weights is one). Its weight counts in s like any other lane, so a
///         signed
///         lane is admitted only where the source's own lanes already sum to one within the unchanged tolerance; the guard
///         is
///         what keeps the lowering from renormalizing an arbitrary vertex. A negative weight on a joint that also carries
///         a
///         positive lane keeps the existing refusal (clamping would be required).
///     </para>
///     <para>
///         Blender stores no negative vertex-group weight (the importer would clamp its per-joint sum to zero) and divides
///         each deformation by the vertex's weight sum, so an admitted signed vertex is lowered explicitly: each signed
///         lane is
///         written as weight 0 on its own joint and each positive lane w as <c>(float)(w / P)</c>, P being the binary64
///         sum of the
///         positive lanes. The written lanes then sum to one within Float32 rounding, far inside the unchanged tolerance
///         the
///         importer applies again. The deformation changes by <c>r (p_z - p)</c> for a dropped weight r on joint z; the
///         writer
///         measures it (<see cref="BlendSkinLaneDisplacement" />) and reports it in a fidelity row.
///     </para>
///     <para>
///         Welded copies: the importer welds every vertex of one source point into one Blender vertex and requires their
///         lanes to agree exactly. Where a copy's lanes differ from the point's first copy (the lowest vertex index) and
///         both are
///         admitted, the copy takes the first copy's written lanes when the two lane sets' per-joint weight sums differ on
///         exactly
///         two joints, by opposite amounts of at most <see cref="MaximumWeldTransfer" />: one engine residual moved
///         between two
///         joints. That is the form a console engine lane takes on a seam, where two skin partitions store identical
///         weights
///         w0..w2 on identical joints but name different bones for the derived weight r (merged into a stored lane in one
///         partition or not). Any other difference, a larger transfer, a zero-weight lane on another joint or reordered
///         lanes
///         included, is left as it is and keeps the existing welding refusal. The copy's displacement is measured with the
///         signed
///         lanes.
///     </para>
///     <para>
///         The lowering is deterministic and pure. Completed native geometry retains its exact lane owner through
///         package mapping; the historical path computes the same lowering from the same document.
///     </para>
/// </remarks>
internal sealed class BlendSkinLaneLowering
{
    /// <summary>The refusal for lanes that would need clamping or a repeated positive joint.</summary>
    internal const string LaneRefusal =
        "Animated Blender weights cannot require clamping or repeated positive joint contributions.";

    /// <summary>The refusal for a vertex whose lanes do not sum to one within the Float32 tolerance.</summary>
    internal const string SumRefusal =
        "Animated Blender weights must sum exactly to one; source weights are never silently normalized.";

    /// <summary>
    ///     The largest weight a welded copy may carry on a different joint than its first copy: 3 x 2^-13
    ///     (0.0003662109375), the largest engine residual measured on a seam.
    /// </summary>
    /// <remarks>
    ///     A console engine lane r = 1 - ((w0 + w1) + w2) over three binary16 weights is their rounding residue, and
    ///     the Fallout: New Vegas X360 corpus bounds it: each of the 1,509 seam points whose two copies place r on different
    ///     bones carries |r| of at most 3 x 2^-13, and so does every one of the 250,334 negative residuals among its 2,306,057
    ///     packed skinned vertices (gate 1b one-off (c), 2026-09-27). The bound is that quantum, not a weight-storage step:
    ///     the Blender path writes Float32 weights, so a larger difference between two copies is not the engine form and keeps
    ///     the welding refusal, in every document. It never touches the unchanged 2^-17 weight-sum tolerance.
    /// </remarks>
    internal const double MaximumWeldTransfer = 3.0 / 8192;

    private readonly SortedDictionary<(int Mesh, int Primitive), BlendSkinPrimitiveLanes> _primitives;

    /// <summary>Retains the lowered primitives of one document.</summary>
    /// <param name="source">The exact original document owning every primitive.</param>
    /// <param name="primitives">Every primitive that carries influences, keyed by original mesh and primitive index.</param>
    private BlendSkinLaneLowering(ModelDocument source,
        SortedDictionary<(int Mesh, int Primitive), BlendSkinPrimitiveLanes> primitives)
    {
        Source = source;
        _primitives = primitives;
    }

    /// <summary>The exact immutable source whose primitive indices and influence buffers this lowering retains.</summary>
    internal ModelDocument Source { get; }

    /// <summary>The primitives whose written lanes differ from the document's, in mesh then primitive order.</summary>
    internal IEnumerable<KeyValuePair<(int Mesh, int Primitive), BlendSkinPrimitiveLanes>> Lowered =>
        _primitives.Where(static entry => entry.Value.IsLowered);

    /// <summary>Refuses a same-shaped document whose original primitive and lane identities differ.</summary>
    /// <param name="source">The document about to consume these prepared lanes.</param>
    /// <exception cref="ArgumentException">The caller supplies a different source document.</exception>
    internal void RequireSource(ModelDocument source)
    {
        if (!ReferenceEquals(Source, source))
        {
            throw new ArgumentException("Prepared skin lanes require their exact original source document.",
                nameof(source));
        }
    }

    /// <summary>Lowers every primitive that carries influences.</summary>
    /// <param name="document">The structurally validated document.</param>
    /// <param name="token">Cancels the mesh, vertex and lane traversal.</param>
    /// <returns>The document's lowering.</returns>
    internal static BlendSkinLaneLowering Create(ModelDocument document, CancellationToken token)
    {
        ArgumentNullException.ThrowIfNull(document);
        var primitives = new SortedDictionary<(int Mesh, int Primitive), BlendSkinPrimitiveLanes>();
        for (var meshIndex = 0; meshIndex < document.Meshes.Count; meshIndex++)
        {
            var mesh = document.Meshes[meshIndex];
            for (var primitiveIndex = 0; primitiveIndex < mesh.Primitives.Count; primitiveIndex++)
            {
                token.ThrowIfCancellationRequested();
                var primitive = mesh.Primitives[primitiveIndex];
                if (primitive.SkinInfluences is not { } influences)
                {
                    continue;
                }

                primitives.Add((meshIndex, primitiveIndex), Lower(primitive, influences, token));
            }
        }

        return new BlendSkinLaneLowering(document, primitives);
    }

    /// <summary>The lowering of one primitive, or null when it carries no influences.</summary>
    /// <param name="meshIndex">The original mesh index.</param>
    /// <param name="primitiveIndex">The primitive index within the mesh.</param>
    /// <returns>The primitive's lanes, or null.</returns>
    internal BlendSkinPrimitiveLanes? Primitive(int meshIndex, int primitiveIndex)
    {
        return _primitives.GetValueOrDefault((meshIndex, primitiveIndex));
    }

    /// <summary>The lanes the package writes for one primitive, or null when it carries no influences.</summary>
    /// <param name="meshIndex">The original mesh index.</param>
    /// <param name="primitiveIndex">The primitive index within the mesh.</param>
    /// <returns>The written lanes.</returns>
    internal SceneSkinInfluences? Emitted(int meshIndex, int primitiveIndex)
    {
        return Primitive(meshIndex, primitiveIndex)?.Emitted;
    }

    /// <summary>Lowers one primitive's lanes (see the type remarks).</summary>
    /// <param name="primitive">The primitive supplying the vertex and point domains.</param>
    /// <param name="influences">Its lanes.</param>
    /// <param name="token">Cancels the vertex and lane traversal.</param>
    /// <returns>The written lanes and what changed; the source lanes unchanged when the domains do not match.</returns>
    internal static BlendSkinPrimitiveLanes Lower(ScenePrimitive primitive, SceneSkinInfluences influences,
        CancellationToken token)
    {
        ArgumentNullException.ThrowIfNull(primitive);
        ArgumentNullException.ThrowIfNull(influences);
        var stride = influences.InfluencesPerVertex;
        var count = primitive.Vertices.Count;
        var weights = influences.Weights;
        var joints = influences.JointIndices;
        if (stride <= 0 || (long)stride * count != weights.Count || joints.Count != weights.Count)
        {
            return new BlendSkinPrimitiveLanes(influences, influences, [], [], 0, 0, 0, null);
        }

        float[]? emitted = null;
        int[]? emittedJoints = null;
        var admitted = new bool[count];
        var signed = new List<int>();
        var welded = new List<int>();
        var positive = new HashSet<int>();
        double maximumDropped = 0, maximumTransfer = 0;
        string? refusal = null;
        for (var vertex = 0; vertex < count; vertex++)
        {
            token.ThrowIfCancellationRequested();
            positive.Clear();
            var offset = vertex * stride;
            var invalid = false;
            var negative = false;
            double sum = 0, positiveSum = 0, dropped = 0;
            var positiveCount = 0;
            for (var lane = 0; lane < stride; lane++)
            {
                if ((lane & 1023) == 0)
                {
                    token.ThrowIfCancellationRequested();
                }

                var weight = weights[offset + lane];
                if (!float.IsFinite(weight) || weight > 1)
                {
                    invalid = true;
                }
                else if (weight > 0)
                {
                    if (!positive.Add(joints[offset + lane]))
                    {
                        invalid = true;
                    }

                    positiveCount++;
                    positiveSum += weight;
                }
                else if (weight < 0)
                {
                    negative = true;
                    dropped -= weight;
                }

                sum += weight;
            }

            if (!invalid && negative)
            {
                for (var lane = 0; lane < stride; lane++)
                {
                    if (weights[offset + lane] < 0 && positive.Contains(joints[offset + lane]))
                    {
                        invalid = true;
                    }
                }
            }

            if (invalid)
            {
                refusal ??= LaneRefusal;
                continue;
            }

            // The negated comparison also refuses a nonfinite sum.
            if (!(Math.Abs(sum - 1) <= BlendAnimationSkinAdmission.WeightSumTolerance(positiveCount)))
            {
                refusal ??= SumRefusal;
                continue;
            }

            admitted[vertex] = true;
            if (!negative)
            {
                continue;
            }

            emitted ??= weights.ToArray();
            for (var lane = 0; lane < stride; lane++)
            {
                var weight = weights[offset + lane];
                emitted[offset + lane] = weight < 0 ? 0f : weight > 0 ? (float)(weight / positiveSum) : weight;
            }

            signed.Add(vertex);
            maximumDropped = Math.Max(maximumDropped, dropped);
        }

        if (primitive.PointIndices is { } points && points.Values.Count == count)
        {
            var first = new Dictionary<int, int>();
            var sourceSums = new Dictionary<int, double>();
            var copySums = new Dictionary<int, double>();
            for (var vertex = 0; vertex < count; vertex++)
            {
                token.ThrowIfCancellationRequested();
                var point = points.Values[vertex];
                if (!first.TryGetValue(point, out var representative))
                {
                    first.Add(point, vertex);
                    continue;
                }

                if (SameLanes(emitted ?? weights, emittedJoints ?? joints, stride, vertex, representative) ||
                    !admitted[vertex] || !admitted[representative] ||
                    Transfer(influences, stride, vertex, representative, sourceSums, copySums) is not { } transfer ||
                    !(transfer <= MaximumWeldTransfer))
                {
                    continue;
                }

                emitted ??= weights.ToArray();
                emittedJoints ??= joints.ToArray();
                for (var lane = 0; lane < stride; lane++)
                {
                    emitted[vertex * stride + lane] = emitted[representative * stride + lane];
                    emittedJoints[vertex * stride + lane] = emittedJoints[representative * stride + lane];
                }

                welded.Add(vertex);
                maximumTransfer = Math.Max(maximumTransfer, transfer);
            }
        }

        var lanes = emitted is null && emittedJoints is null
            ? influences
            : new SceneSkinInfluences(stride, emittedJoints ?? joints, emitted ?? weights);
        double maximumMoved = 0;
        if (!ReferenceEquals(lanes, influences))
        {
            var sourceSums = new Dictionary<int, double>();
            var writtenSums = new Dictionary<int, double>();
            foreach (var vertex in signed.Concat(welded))
            {
                token.ThrowIfCancellationRequested();
                maximumMoved = Math.Max(maximumMoved,
                    MovedWeight(influences, lanes, stride, vertex, sourceSums, writtenSums));
            }
        }

        return new BlendSkinPrimitiveLanes(influences, lanes, signed.AsReadOnly(), welded.AsReadOnly(), maximumDropped,
            maximumTransfer, maximumMoved, refusal);
    }

    /// <summary>
    ///     The skin weight one changed vertex's written lanes move between joints
    ///     (<see cref="BlendSkinPrimitiveLanes.MaximumMovedWeight" />).
    /// </summary>
    /// <param name="source">The document's lanes.</param>
    /// <param name="written">The lanes the package writes.</param>
    /// <param name="stride">The lanes per vertex of both.</param>
    /// <param name="vertex">The changed vertex.</param>
    /// <param name="sourceSums">Scratch storage for the source per-joint sums.</param>
    /// <param name="writtenSums">Scratch storage for the written per-joint sums.</param>
    /// <returns>The larger of the summed positive and the summed negative per-joint weight changes.</returns>
    /// <remarks>
    ///     Per joint, d = (written sum / written total) - source sum: the written lanes divided by their sequential
    ///     binary64 total, as Blender divides, and the source lanes applied as stored, signed lanes included. A changed vertex
    ///     is admitted, or copies an admitted first copy, so its written total is within the admitted tolerance of one.
    /// </remarks>
    private static double MovedWeight(SceneSkinInfluences source, SceneSkinInfluences written, int stride, int vertex,
        Dictionary<int, double> sourceSums, Dictionary<int, double> writtenSums)
    {
        Sums(source, stride, vertex, sourceSums);
        Sums(written, stride, vertex, writtenSums);
        double total = 0;
        for (var lane = 0; lane < stride; lane++)
        {
            total += written.Weights[vertex * stride + lane];
        }

        double gained = 0, lost = 0;
        foreach (var (joint, weight) in writtenSums)
        {
            Add(weight / total - sourceSums.GetValueOrDefault(joint), ref gained, ref lost);
        }

        foreach (var (joint, weight) in sourceSums)
        {
            if (!writtenSums.ContainsKey(joint))
            {
                Add(-weight, ref gained, ref lost);
            }
        }

        return Math.Max(gained, lost);

        // <summary>Accumulates one joint's signed weight change into the gained or lost total.</summary>
        // <param name="difference">The normalized written joint weight minus its source weight.</param>
        // <param name="gained">The running sum of positive changes.</param>
        // <param name="lost">The running magnitude of nonpositive changes.</param>
        static void Add(double difference, ref double gained, ref double lost)
        {
            if (difference > 0)
            {
                gained += difference;
            }
            else
            {
                lost -= difference;
            }
        }
    }

    /// <summary>Whether two vertices' written lanes agree lane for lane, as the welding validation compares them.</summary>
    private static bool SameLanes(IReadOnlyList<float> weights, IReadOnlyList<int> joints, int stride, int vertex,
        int other)
    {
        for (var lane = 0; lane < stride; lane++)
        {
            if (joints[vertex * stride + lane] != joints[other * stride + lane] ||
                weights[vertex * stride + lane] != weights[other * stride + lane])
            {
                return false;
            }
        }

        return true;
    }

    /// <summary>The weight moved between two joints when two vertices' source lanes differ by exactly that, else null.</summary>
    /// <remarks>
    ///     Each vertex's per-joint sums are sequential binary64 sums of its source lanes, signed lanes included. The
    ///     difference must be nonzero on exactly two joints with opposite signs; the transfer is the larger magnitude (the two
    ///     differ only by the vertices' sum deviations, each already inside the admitted tolerance).
    /// </remarks>
    private static double? Transfer(SceneSkinInfluences influences, int stride, int vertex, int representative,
        Dictionary<int, double> sourceSums, Dictionary<int, double> copySums)
    {
        Sums(influences, stride, representative, sourceSums);
        Sums(influences, stride, vertex, copySums);
        double gained = 0, lost = 0;
        var changed = 0;
        foreach (var (joint, weight) in copySums)
        {
            if (!Record(weight - sourceSums.GetValueOrDefault(joint), ref changed, ref gained, ref lost))
            {
                return null;
            }
        }

        foreach (var (joint, weight) in sourceSums)
        {
            if (!copySums.ContainsKey(joint) && !Record(-weight, ref changed, ref gained, ref lost))
            {
                return null;
            }
        }

        return changed == 2 && gained > 0 && lost > 0 ? Math.Max(gained, lost) : null;

        // <summary>Records a nonzero joint difference while rejecting a third changed joint in a candidate two-joint transfer.</summary>
        // <param name="difference">The candidate vertex's joint weight minus the representative's weight.</param>
        // <param name="changed">The nonzero-difference count, incremented even for the rejected third change.</param>
        // <param name="gained">The latest accepted positive difference, retained unchanged for other signs.</param>
        // <param name="lost">The magnitude of the latest accepted negative difference, retained unchanged for other signs.</param>
        // <returns>True for zero differences or the first two nonzero changes; false for a nonzero change that raises the count above two.</returns>
        static bool Record(double difference, ref int changed, ref double gained, ref double lost)
        {
            if (difference == 0)
            {
                return true;
            }

            if (++changed > 2)
            {
                return false;
            }

            if (difference > 0)
            {
                gained = difference;
            }
            else
            {
                lost = -difference;
            }

            return true;
        }
    }

    /// <summary>Fills one vertex's per-joint sequential binary64 lane sums.</summary>
    private static void Sums(SceneSkinInfluences influences, int stride, int vertex, Dictionary<int, double> sums)
    {
        sums.Clear();
        for (var lane = 0; lane < stride; lane++)
        {
            var joint = influences.JointIndices[vertex * stride + lane];
            sums[joint] = sums.GetValueOrDefault(joint) + influences.Weights[vertex * stride + lane];
        }
    }
}
