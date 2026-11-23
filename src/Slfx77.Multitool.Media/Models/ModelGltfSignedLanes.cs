// SPDX-License-Identifier: 0BSD

using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Models.Export;

namespace Slfx77.Multitool.Media.Models;

/// <summary>
///     The GLB writer's explicit lowering of signed skin lanes and the measurement of the skinned displacement it
///     causes, under the glTF rules (every slot kept, weights nonnegative and normalized).
/// </summary>
/// <remarks>
///     <para>
///         A signed lane is a negative weight on a joint that none of its vertex's positive lanes uses.
///         <see cref="SceneSkinInfluences" /> documents signed weights as valid source data (a console engine lane derived
///         as one
///         minus the stored weights is one), but a glTF WEIGHTS attribute holds none. The GLB keeps the lane's slot and
///         joint with
///         weight 0 and writes each positive lane w as <c>(float)(w / P)</c>, P being the binary64 sum of the vertex's
///         positive
///         lanes, so the written weights sum to one within Float32 rounding. A negative weight on a joint that also
///         carries a
///         positive lane stays unsupported (it would have to be clamped). The geometry row that measures every vertex's
///         original
///         sum reports the signed sum, signed lane included, as it reports any other sum.
///     </para>
///     <para>
///         The displacement r (p_z - p) of a dropped weight r is measured by Core's
///         <see cref="SceneSkinLaneDisplacement" />
///         through <see cref="ScenePoseEvaluator" /> joint matrices, with the written lanes applied as stored (a glTF skin
///         does not
///         divide): at the rest pose and, for every clip, at every channel key time and every 1/
///         <see cref="SamplesPerSecond" />
///         second over the clip's window (its authored duration, else Core's
///         <see cref="SceneClockConversion.PlaybackWindow" />).
///         glTF has no frame rate, so the measurement is a sampled bound, not certified between samples. The model's rest
///         extent,
///         against which the row's allowance is stated, frames only what the GLB draws in its default scene
///         (<see cref="DefaultSceneDraws" />). This is the GLB path's own schedule, framing and row; the Blender writer
///         measures
///         its own.
///     </para>
///     <para>
///         Positive lanes that repeat one joint on a vertex without a signed lane are a separate case: glTF forbids
///         them, and <see cref="TryMergeDuplicateJoints" /> merges them into the joint's first positive slot before
///         normalization. The reported rounding measures the written normalized contribution of each joint against
///         its binary64 value; source-sum normalization is accounted for separately.
///     </para>
/// </remarks>
internal static class ModelGltfSignedLanes
{
    /// <summary>The uniform samples per second measured over each clip's window, besides its key times.</summary>
    internal const int SamplesPerSecond = 64;

    /// <summary>The measurement's budget in lane evaluations.</summary>
    internal const long MaximumWork = 1L << 30;

    /// <summary>The most poses one measurement schedules; a longer schedule is reported as not measured.</summary>
    internal const int MaximumPoses = 1 << 20;

    /// <summary>Classifies one vertex's lanes for the GLB weight lowering.</summary>
    /// <param name="skin">The source lanes.</param>
    /// <param name="vertex">The vertex.</param>
    /// <param name="positiveJoints">Scratch storage, cleared here.</param>
    /// <returns>
    ///     Whether the lanes can be written (finite, nonnegative joints, no joint with two positive lanes, no negative
    ///     lane on a joint with a positive lane, and a positive sum to divide by); whether the vertex carries a signed lane;
    ///     the sequential binary64 sum of all lanes; the sum of the positive lanes; and the total dropped signed weight.
    /// </returns>
    internal static (bool Valid, bool Signed, double Sum, double PositiveSum, double Dropped) Classify(
        SceneSkinInfluences skin,
        int vertex, HashSet<int> positiveJoints)
    {
        positiveJoints.Clear();
        var stride = skin.InfluencesPerVertex;
        var offset = vertex * stride;
        var valid = true;
        var signed = false;
        double sum = 0, positiveSum = 0, dropped = 0;
        for (var slot = 0; slot < stride; slot++)
        {
            var weight = skin.Weights[offset + slot];
            var joint = skin.JointIndices[offset + slot];
            valid &= float.IsFinite(weight) && joint >= 0 && (weight <= 0 || positiveJoints.Add(joint));
            if (weight > 0)
            {
                positiveSum += weight;
            }
            else if (weight < 0)
            {
                signed = true;
                dropped -= weight;
            }

            sum += weight;
        }

        if (valid && signed)
        {
            for (var slot = 0; slot < stride; slot++)
            {
                if (skin.Weights[offset + slot] < 0 && positiveJoints.Contains(skin.JointIndices[offset + slot]))
                {
                    valid = false;
                }
            }
        }

        valid &= double.IsFinite(sum) && (signed ? positiveSum > 0 : sum > 0);
        return (valid, signed, sum, positiveSum, dropped);
    }

    /// <summary>The written weight of one lane of a signed vertex: 0 for a signed lane, w / P for a positive one.</summary>
    /// <param name="weight">The source weight.</param>
    /// <param name="positiveSum">The binary64 sum of the vertex's positive lanes.</param>
    /// <returns>The written Float32 weight.</returns>
    internal static float Lowered(float weight, double positiveSum)
    {
        return weight < 0 ? 0f : weight > 0 ? (float)(weight / positiveSum) : weight;
    }

    /// <summary>Returns the exact stored lane used by both geometry lowering and complete hierarchy certification.</summary>
    /// <param name="weight">The original finite weight, retaining its slot.</param>
    /// <param name="signed">Whether this vertex contains a permitted signed lane.</param>
    /// <param name="sum">The original ordered binary64 sum.</param>
    /// <param name="positiveSum">The ordered sum of positive lanes.</param>
    /// <returns>The writer's Float32 value; unchanged unit sums retain their exact original value.</returns>
    internal static float WrittenWeight(float weight, bool signed, double sum, double positiveSum)
    {
        if (signed)
        {
            return Lowered(weight, positiveSum);
        }

        return sum.Equals(1d) ? weight : (float)(weight / sum);
    }

    /// <summary>
    ///     Merges a vertex's positive lanes that repeat one joint into that joint's first positive slot, the only form a
    ///     glTF skin can store (a joint holds at most one nonzero weight per vertex).
    /// </summary>
    /// <param name="skin">The source lanes.</param>
    /// <param name="vertex">The vertex.</param>
    /// <param name="merged">
    ///     Receives one binary64 weight per slot: each repeated joint's ordered binary64 sum in its first positive slot,
    ///     zero in that joint's later positive slots, and every other lane's own weight.
    /// </param>
    /// <param name="roundingError">
    ///     The largest distance between a binary64 normalized joint contribution and its written Float32 value.
    ///     Zero means those computed contributions are representable; it does not certify source-sum normalization
    ///     or posed skinning arithmetic.
    /// </param>
    /// <returns>
    ///     True only when every lane is finite with a nonnegative joint and weight, the ordered sum is positive and finite,
    ///     every normalized merged contribution has a finite Float32 value, and at least one joint carries two or more
    ///     positive lanes. A merged sum need not fit Float32 before normalization, because that value is never written.
    ///     A vertex with a negative (signed) lane keeps the signed-lane policy and is never merged.
    /// </returns>
    /// <remarks>
    ///     Classify still reports such a vertex as invalid, so the hierarchy certification and the Granny 2 static
    ///     lowering, which do not apply this merge, keep refusing it; only the geometry lowering calls this method.
    /// </remarks>
    /// <exception cref="ArgumentNullException">The skin or merge buffer is null.</exception>
    /// <exception cref="ArgumentException">The merge buffer is shorter than one vertex's lanes.</exception>
    internal static bool TryMergeDuplicateJoints(SceneSkinInfluences skin, int vertex, double[] merged,
        out double roundingError)
    {
        ArgumentNullException.ThrowIfNull(skin);
        ArgumentNullException.ThrowIfNull(merged);
        var stride = skin.InfluencesPerVertex;
        if (merged.Length < stride)
        {
            throw new ArgumentException("The merge buffer is shorter than one vertex's lanes.", nameof(merged));
        }

        roundingError = 0;
        var offset = vertex * stride;
        double sum = 0;
        for (var slot = 0; slot < stride; slot++)
        {
            var weight = skin.Weights[offset + slot];
            if (!float.IsFinite(weight) || weight < 0 || skin.JointIndices[offset + slot] < 0)
            {
                return false;
            }

            merged[slot] = weight;
            sum += weight;
        }

        if (!double.IsFinite(sum) || sum <= 0)
        {
            return false;
        }

        var duplicated = false;
        for (var slot = 0; slot < stride; slot++)
        {
            if (merged[slot] <= 0)
            {
                continue;
            }

            var joint = skin.JointIndices[offset + slot];
            for (var later = slot + 1; later < stride; later++)
            {
                if (skin.JointIndices[offset + later] != joint || merged[later] <= 0)
                {
                    continue;
                }

                merged[slot] += merged[later];
                merged[later] = 0;
                duplicated = true;
            }
        }

        if (!duplicated)
        {
            return false;
        }

        for (var slot = 0; slot < stride; slot++)
        {
            var normalized = sum.Equals(1d) ? merged[slot] : merged[slot] / sum;
            var rounded = MergedWeight(merged[slot], sum);
            if (!float.IsFinite(rounded))
            {
                return false;
            }

            roundingError = Math.Max(roundingError, Math.Abs(rounded - normalized));
        }

        return true;
    }

    /// <summary>The written weight of one lane of a merged vertex, normalized like any unsigned vertex.</summary>
    /// <param name="merged">The lane's merged binary64 weight (<see cref="TryMergeDuplicateJoints" />).</param>
    /// <param name="sum">The vertex's original ordered binary64 sum, which merging does not change.</param>
    /// <returns>The merged weight rounded to Float32 for a unit sum, else its quotient by the sum rounded to Float32.</returns>
    internal static float MergedWeight(double merged, double sum)
    {
#pragma warning disable S1244 // Division is omitted only for exact one; a nearby sum requires the original Float32 quotient.
        return sum.Equals(1d) ? (float)merged : (float)(merged / sum);
#pragma warning restore S1244
    }

    /// <summary>Measures the displacement of every drawn primitive that carries a writable signed vertex.</summary>
    /// <param name="source">The structurally validated source.</param>
    /// <param name="draw">The drawn meshes and kept primitives.</param>
    /// <param name="token">Cancels scheduling and measurement.</param>
    /// <returns>The evidence keyed by original mesh and primitive index; primitives without a signed vertex are absent.</returns>
    internal static IReadOnlyDictionary<(int Mesh, int Primitive), SceneSkinLaneEvidence> Measure(ModelDocument source,
        ModelGltfDrawPlan draw, CancellationToken token)
    {
        ArgumentNullException.ThrowIfNull(source);
        ArgumentNullException.ThrowIfNull(draw);
        var keys = new List<(int Mesh, int Primitive)>();
        var replacements = new List<SceneSkinLaneReplacement>();
        var scratch = new HashSet<int>();
        foreach (var meshIndex in draw.UsedMeshIndices)
        {
            foreach (var primitiveIndex in draw.KeptPrimitiveIndices[meshIndex])
            {
                token.ThrowIfCancellationRequested();
                var primitive = source.Meshes[meshIndex].Primitives[primitiveIndex];
                if (primitive.SkinInfluences is not { } skin || skin.InfluencesPerVertex <= 0 ||
                    (long)skin.InfluencesPerVertex * primitive.Vertices.Count != skin.Weights.Count)
                {
                    continue;
                }

                float[]? lowered = null;
                var vertices = new List<int>();
                for (var vertex = 0; vertex < primitive.Vertices.Count; vertex++)
                {
                    var (valid, signed, _, positiveSum, _) = Classify(skin, vertex, scratch);
                    if (!valid || !signed)
                    {
                        continue;
                    }

                    lowered ??= skin.Weights.ToArray();
                    for (var slot = 0; slot < skin.InfluencesPerVertex; slot++)
                    {
                        var offset = vertex * skin.InfluencesPerVertex + slot;
                        lowered[offset] = Lowered(skin.Weights[offset], positiveSum);
                    }

                    vertices.Add(vertex);
                }

                if (lowered is null)
                {
                    continue;
                }

                keys.Add((meshIndex, primitiveIndex));
                replacements.Add(new SceneSkinLaneReplacement(meshIndex, primitiveIndex,
                    new SceneSkinInfluences(skin.InfluencesPerVertex, skin.JointIndices, lowered), vertices, false));
            }
        }

        var result = new Dictionary<(int Mesh, int Primitive), SceneSkinLaneEvidence>();
        if (replacements.Count == 0)
        {
            return result;
        }

        var poses = Poses(source, token);
        var drawn = DefaultSceneDraws(source, draw, token);
        var evidence = poses is null
            ? Enumerable.Repeat(new SceneSkinLaneEvidence(null, null, null, 0, FormattableString.Invariant(
                $"the clips need more than {MaximumPoses} measured poses")), keys.Count).ToArray()
            : SceneSkinLaneDisplacement.Measure(source, replacements, poses, MaximumWork,
                (node, primitive) => drawn.Contains((node, primitive)), token);
        for (var index = 0; index < keys.Count; index++)
        {
            result.Add(keys[index], evidence[index]);
        }

        return result;
    }

    /// <summary>The placements the GLB draws in its default scene, which frame the model's rest extent.</summary>
    /// <param name="source">The structurally validated source.</param>
    /// <param name="draw">The draw selection, bound to its layer plan.</param>
    /// <param name="token">Cancels the traversal.</param>
    /// <returns>
    ///     Every (node, primitive) pair such that the node is reached from the default scene's retained roots through
    ///     the layer plan's retained children, the draw selection binds it a mesh (so it is reachable, keeps its mesh under
    ///     the
    ///     layer selection and has an ordinary role), and the primitive is one the selection keeps in that mesh (a
    ///     render-purpose one).
    /// </returns>
    /// <remarks>
    ///     The written default scene is the layer plan's scene at the source's default index: the plan lists every
    ///     source scene's default selection first, in source order, and the applied document keeps the default index. A node
    ///     that only another source scene, or an All-mode layer alternative, reaches is drawn in a glTF scene a viewer does
    ///     not
    ///     open with the default one, so it does not frame the model.
    /// </remarks>
    internal static HashSet<(int Node, int Primitive)> DefaultSceneDraws(ModelDocument source, ModelGltfDrawPlan draw,
        CancellationToken token)
    {
        ArgumentNullException.ThrowIfNull(source);
        ArgumentNullException.ThrowIfNull(draw);
        var drawn = new HashSet<(int Node, int Primitive)>();
        var layers = draw.Layers;
        if ((uint)source.DefaultSceneIndex >= (uint)layers.Scenes.Count)
        {
            return drawn;
        }

        var reached = new bool[source.Nodes.Count];
        var queue = new Queue<int>();
        foreach (var root in layers.Scenes[source.DefaultSceneIndex].RootNodeIndices)
        {
            if ((uint)root >= (uint)reached.Length || reached[root])
            {
                continue;
            }

            reached[root] = true;
            queue.Enqueue(root);
        }

        while (queue.TryDequeue(out var node))
        {
            token.ThrowIfCancellationRequested();
            if (draw.NodeMeshIndices[node] is not null && source.Nodes[node].MeshIndex is { } mesh)
            {
                foreach (var primitive in draw.KeptPrimitiveIndices[mesh])
                {
                    drawn.Add((node, primitive));
                }
            }

            foreach (var child in layers.Nodes[node].Children)
            {
                if ((uint)child >= (uint)reached.Length || reached[child])
                {
                    continue;
                }

                reached[child] = true;
                queue.Enqueue(child);
            }
        }

        return drawn;
    }

    /// <summary>The rest pose, then every clip's key times and 1/<see cref="SamplesPerSecond" /> s grid over its window.</summary>
    /// <param name="source">The source document.</param>
    /// <param name="token">Cancels the clip traversal.</param>
    /// <returns>The poses in order, or null when they would exceed <see cref="MaximumPoses" />.</returns>
    internal static IReadOnlyList<SceneSkinPoseSample>? Poses(ModelDocument source, CancellationToken token)
    {
        var poses = new List<SceneSkinPoseSample> { new(null, 0) };
        for (var clipIndex = 0; clipIndex < source.Animations.Count; clipIndex++)
        {
            token.ThrowIfCancellationRequested();
            var clip = source.Animations[clipIndex];
            var window = clip.DurationSeconds ?? SceneClockConversion.PlaybackWindow(clip, token).Seconds;
            if (!double.IsFinite(window) || window < 0 || window > float.MaxValue)
            {
                continue;
            }

            var duration = (float)window;
            var samples = (long)Math.Floor(duration * (double)SamplesPerSecond);
            if (poses.Count + samples + 1 > MaximumPoses)
            {
                return null;
            }

            var times = new SortedSet<float> { duration };
            for (var sample = 0; sample <= samples; sample++)
            {
                times.Add((float)sample / SamplesPerSecond);
            }

            foreach (var track in clip.TransformTracks)
            {
                AddKeys(times, track.Times, duration);
            }

            foreach (var track in clip.MatrixTracks)
            {
                AddKeys(times, track.Times, duration);
            }

            foreach (var track in clip.MorphTracks)
            {
                AddKeys(times, track.Times, duration);
            }

            foreach (var track in clip.MorphTargetTracks)
            {
                AddKeys(times, track.Weight.Times, duration);
            }

            foreach (var track in clip.EulerRotationTracks)
            {
                AddKeys(times, track.X.Times, duration);
                AddKeys(times, track.Y.Times, duration);
                AddKeys(times, track.Z.Times, duration);
            }

            if (poses.Count + times.Count > MaximumPoses)
            {
                return null;
            }

            foreach (var time in times)
            {
                poses.Add(new SceneSkinPoseSample(clipIndex, time));
            }
        }

        return poses;
    }

    /// <summary>Adds the key times inside the clip's window.</summary>
    private static void AddKeys(SortedSet<float> times, IReadOnlyList<float> keys, float duration)
    {
        foreach (var time in keys)
        {
            if (float.IsFinite(time) && time >= 0 && time <= duration)
            {
                times.Add(time);
            }
        }
    }
}
