// SPDX-License-Identifier: 0BSD

using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Models.Export;

namespace Slfx77.Multitool.Media.Models;

/// <summary>Connects retained local certificates to actual helper hierarchy and rigid/skinned output-position bounds.</summary>
/// <remarks>
///     Rest and every clip are independent phases. Selected source node identities survive compact proof traversal;
///     disconnected nodes receive no rendered-position claim. Broad phases may be proved over synchronized retained
///     factor windows and smaller proof-only intervals; failed broad evidence is discarded. Only one attempt's
///     matrix evidence is retained at a time. Subdivision never adds animation keys or changes the playback clock.
///     Adjacent Float32 times are proved as two synchronized complete poses, not a hull of independently selected
///     endpoints.
///     Morph deformation and surface-derived directions remain explicit refusals. A clip with a Granny 1 track that
///     was lowered by measured deviation has no local certificate; it is not proved here and not refused: the rows
///     say which clips they cover, and the saved-pose row measures that clip in the written file.
/// </remarks>
internal sealed class ModelGltfHierarchyProof
{
    internal const int MaximumNodePhaseVisits = 1_048_576;
    internal const long MaximumVertexVisits = 32L * 1024 * 1024;
    private readonly ModelGltfHierarchyErrors _errors;
    private readonly bool[] _lit;
    private readonly bool[] _skinned;
    private readonly int[] _sourceIndices;

    /// <summary>Retains only completed per-source-node maxima across every required phase.</summary>
    private ModelGltfHierarchyProof(int[] sourceIndices, ModelGltfHierarchyErrors errors,
        ModelGltfHierarchyGeometry geometry, int phaseCount, int windowCount, int proofAttemptCount,
        int measuredClipCount)
    {
        _sourceIndices = sourceIndices;
        _errors = errors;
        _skinned = Enumerable.Range(0, sourceIndices.Length).Select(geometry.HasSkin).ToArray();
        _lit = Enumerable.Range(0, sourceIndices.Length).Select(geometry.IsLit).ToArray();
        PhaseCount = phaseCount;
        WindowCount = windowCount;
        ProofAttemptCount = proofAttemptCount;
        MeasuredClipCount = measuredClipCount;
    }

    /// <summary>True rest plus every original clip, including clips without a transform on a particular node.</summary>
    internal int PhaseCount { get; }

    /// <summary>The clips left to the saved-pose measurement because a track has no local certificate.</summary>
    internal int MeasuredClipCount { get; }

    /// <summary>Completed rest/clip windows whose maxima contribute to the published proof.</summary>
    internal int WindowCount { get; }

    /// <summary>All charged windows, including discarded attempts before retained-boundary and proof-only subdivision.</summary>
    internal int ProofAttemptCount { get; }

    /// <summary>Whether an original node participates in the selected reachable proof forest.</summary>
    internal bool Contains(int sourceNode)
    {
        return Array.BinarySearch(_sourceIndices, sourceNode) >= 0;
    }

    /// <summary>Certifies selected rigid and skinned geometry without changing controls, helper topology or numerical limits.</summary>
    /// <param name="source">The structurally validated immutable source.</param>
    /// <param name="coordinates">The actual output-parent recipe.</param>
    /// <param name="layers">The retained roots and child edges.</param>
    /// <param name="draw">Selected mesh and primitive occurrences.</param>
    /// <param name="granny">Exact writer factors, original track identities and local-runtime evidence.</param>
    /// <param name="options">The unchanged output scale and position allowance.</param>
    /// <param name="token">Cancels graph scans, every phase and geometry traversal.</param>
    /// <returns>A complete bound for every selected node across all phases.</returns>
    /// <exception cref="NotSupportedException">A missing certificate, finite bound or work limit prevents publication.</exception>
    /// <exception cref="OperationCanceledException">
    ///     The caller cancels; a started proof retains bounded progress in exception
    ///     data.
    /// </exception>
    internal static ModelGltfHierarchyProof Analyze(ModelDocument source, ModelGltfCoordinateResult coordinates,
        ModelGltfLayerPlan layers, ModelGltfDrawPlan draw, ModelGltfGrannySrtPlan granny,
        ModelConvertOptions options, CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        if (!coordinates.IsSupported || !layers.IsSupported || !draw.IsSupported)
        {
            throw new NotSupportedException(
                "Hierarchy certification requires supported coordinate and draw selection.");
        }

        if (source.Nodes.Count > SceneHierarchyArithmeticCertificate.MaximumNodes)
        {
            throw new NotSupportedException("GLB hierarchy certification exceeds 65,536 source nodes.");
        }

        var selected = Selected(source, layers, token);
        var indices = selected.Order().ToArray();
        var phaseCount = (long)source.Animations.Count + 1;
        if (phaseCount > MaximumNodePhaseVisits || phaseCount * indices.Length > MaximumNodePhaseVisits)
        {
            throw new NotSupportedException("GLB hierarchy certification exceeds 1,048,576 node-phase visits.");
        }

        var parents = Parents(source, layers, selected, token);
        var compact = new Dictionary<int, int>(indices.Length);
        for (var index = 0; index < indices.Length; index++)
        {
            compact.Add(indices[index], index);
        }

        var rest = new SceneHierarchyConversionNode[indices.Length];
        for (var index = 0; index < indices.Length; index++)
        {
            token.ThrowIfCancellationRequested();
            var original = indices[index];
            var node = source.Nodes[original];
            if (node.Billboard is not null || node.Presentation is not null)
            {
                throw new NotSupportedException(
                    "Native hierarchy presentation extensions require separate transform evidence.");
            }

            rest[index] = ModelGltfHierarchyLocals.Rest(node, granny.Recipes.GetValueOrDefault(original),
                parents[original] is { } parent ? compact[parent] : null, token);
        }

        var geometry = ModelGltfHierarchyGeometry.Prepare(source, draw, indices, compact, phaseCount, token);
        ValidateClips(source, selected, granny, token);
        var output = ModelGltfHierarchyLocals.Output(coordinates, token);
        var errors = new ModelGltfHierarchyErrors(indices.Length);
        var scratch = new ModelGltfHierarchyErrors(indices.Length);
        var work = geometry.CreateWorkBudget();
        var progress = new ModelGltfHierarchyProgress(work);
        try
        {
            var tracksByClip = granny.Tracks.ToLookup(static track => track.AnimationIndex);
            progress.Begin(-1, null, 0);
            work.Charge();
            progress.SetStage("geometry");
            errors.AccumulateChecked(geometry, rest, output,
                index => errors.RequireNodeWithinLimit(index, indices[index], options, token), token);
            errors.RequireWithinLimit(indices, options, token);
            var windows = 1;
            var measured = 0;
            progress.Accepted();
            for (var clip = 0; clip < source.Animations.Count; clip++)
            {
                token.ThrowIfCancellationRequested();
                progress.Begin(clip, null, 0);
                progress.SetStage("preparation");
                var tracks = tracksByClip[clip].Where(track => compact.ContainsKey(track.Source.NodeIndex)).ToArray();
                if (tracks.Any(static track => !track.HasSourceEvidence))
                {
                    // A sampled Granny 1 track has keys but no local bound, so no world bound can be built for this
                    // clip. It is left to the saved-pose measurement instead of refusing the file.
                    measured++;
                    continue;
                }

                var ordinary =
                    ModelGltfHierarchyTrsClip.Prepare(source, source.Animations[clip], selected, granny, token);
                work.Charge();
                scratch.Clear();
                try
                {
                    progress.SetStage("locals");
                    var nodes = Nodes(rest, tracks, compact, ordinary, null, token);
                    progress.SetStage("geometry");
                    scratch.AccumulateChecked(geometry, nodes, output,
                        index => scratch.RequireNodeWithinLimit(index, indices[index], options, token, clip), token);
                    scratch.RequireWithinLimit(indices, options, token, clip);
                }
                catch (NotSupportedException failure) when (tracks.Length > 0 || ordinary.HasTracks)
                {
                    // An interval hull can contain singular maps even though every source pose is invertible.
                    // Start at emitted boundaries, then narrow only the proof domains. Original keys, source
                    // controls, clock/selector errors and allowances remain intact. Depth-first traversal retains
                    // at most one sibling per Float32 bisection level, not a complete tree of phase evidence.
                    progress.Refined(failure);
                    progress.SetStage("partition");
                    var pending = new Stack<(float First, float Last)>();
                    foreach (var window in ModelGltfHierarchyWindows.Partition(tracks, ordinary, token))
                    {
                        pending.Push(window);
                        while (pending.TryPop(out var current))
                        {
                            progress.Begin(clip, current, pending.Count);
                            token.ThrowIfCancellationRequested();
                            // Admission is outside the retry catch: an exhausted budget is a terminal refusal.
                            work.Charge();
                            scratch.Clear();
                            try
                            {
                                progress.SetStage("locals");
                                var nodes = Nodes(rest, tracks, compact, ordinary, current, token);
                                progress.SetStage("geometry");
                                scratch.AccumulateChecked(geometry, nodes, output,
                                    index => scratch.RequireNodeWithinLimit(index, indices[index], options, token, clip,
                                        current), token);
                                scratch.RequireWithinLimit(indices, options, token, clip, current);
                            }
                            catch (NotSupportedException refusal) when (ModelGltfHierarchyWindows.TryRefine(current,
                                                                            out var left, out var right))
                            {
                                progress.Refined(refusal);
                                progress.SetStage("partition");
                                pending.Push(right);
                                pending.Push(left);
                                continue;
                            }

                            progress.SetStage("merge");
                            errors.Merge(scratch, token);
                            windows++;
                            progress.Accepted();
                        }
                    }

                    continue;
                }

                progress.SetStage("merge");
                errors.Merge(scratch, token);
                windows++;
                progress.Accepted();
            }

            return new ModelGltfHierarchyProof(indices, errors, geometry, (int)phaseCount, windows, work.Attempts,
                measured);
        }
        catch (OperationCanceledException failure)
        {
            progress.Attach(failure);
            throw;
        }
    }

    /// <summary>Reports separate matrix and rigid-position scopes under the explicitly named runtime arithmetic.</summary>
    /// <param name="options">The scale used for the existing position limit.</param>
    /// <param name="token">Cancels row generation.</param>
    /// <returns>Original node identities and independently bounded feature rows.</returns>
    internal IEnumerable<ModelFidelityRow> Rows(ModelConvertOptions options, CancellationToken token)
    {
        // A partly proved hierarchy keeps the feature identities and changes the reason code, so no reader takes a
        // rest-and-certified-clips bound for one that covers every clip.
        var partly = MeasuredClipCount != 0;
        var suffix = partly ? "-partly-bounded" : "-bounded";
        var clips = PhaseCount - 1;
        var proved = clips - MeasuredClipCount;
        var scope = partly
            ? $"Rest and {proved} of {clips} clips are covered here; the other {MeasuredClipCount} clip(s) have Granny 1 tracks lowered by measured deviation, which carry no local bound, so their positions are measured in the saved file and stated in the saved-pose row. "
            : string.Empty;
        for (var index = 0; index < _sourceIndices.Length; index++)
        {
            token.ThrowIfCancellationRequested();
            var target = new SceneElementRef(SceneElementKind.Node, _sourceIndices[index]);
            yield return new ModelFidelityRow(target, "transform/world-composition", ModelFidelityOutcome.Approximated,
                "node.world-composition" + suffix,
                scope + (partly ? $"Rest and the {proved} covered clips use" : $"Rest and all {clips} clips use") +
                $" {ModelGltfTrsDestinationCertificate.RuntimeProfile}, covering {WindowCount} completed windows in {ProofAttemptCount} bounded attempts. Complete source/local errors, actual helper multiplication, parent propagation and the output root are included. Matrix-only nodes without transform channels retain their stored matrices. Skin positions have a separate row; this matrix bound does not claim arbitrary-viewer, normal or pixel equivalence.",
                new ModelFidelityBounds("complete output-space world matrix component error", "component units",
                    _errors.Matrices[index], _errors.Matrices[index]));
            yield return new ModelFidelityRow(target, "transform/rigid-world-positions",
                ModelFidelityOutcome.Approximated,
                "node.rigid-world-positions" + suffix,
                scope + "Selected rigid vertices and node origins include complete hierarchy error and source/destination binary32 point arithmetic, with arbitrary association, fused subsets and optional FTZ/DAZ. Source points are transformed in document space before ideal output conversion. " +
                (partly ? "The covered phases are bounded" : "All phases are covered") +
                "; skinning, morphs, normals and arbitrary engine vertex kernels are excluded from this position row.",
                new ModelFidelityBounds("complete rigid output-position displacement", "output-coordinate units",
                    .0005 * options.Scale, _errors.Rigid[index]));
            if (_skinned[index])
            {
                yield return new ModelFidelityRow(target, "transform/skinned-world-positions",
                    ModelFidelityOutcome.Approximated,
                    "node.skinned-world-positions" + suffix,
                    scope + (partly ? "All selected skinned vertices, the covered phases" : "All selected skinned vertices, original clips") +
                    " and influence slots include inverse-bind palette rounding, complete joint hierarchy errors and the actual written weight changes. Source uses ordered binary64 point/weight accumulation then Float32 storage before ideal output conversion. Destination binary32 arithmetic covers weighted-point and weighted-matrix grouping, arbitrary association, fused subsets and FTZ/DAZ. No extra mesh-world transform is applied. Morphs, direction transport and arbitrary engine kernels remain outside this position bound.",
                    new ModelFidelityBounds("complete skinned output-position displacement", "output-coordinate units",
                        .0005 * options.Scale, _errors.Skin[index]));
            }

            if (_lit[index])
            {
                yield return new ModelFidelityRow(target, "transform/world-directions",
                    ModelFidelityOutcome.Approximated,
                    "node.world-directions" + suffix,
                    scope + "Every authored lit normal and available tangent/bitangent includes complete map errors, actual rounded output direction storage and " +
                    (partly ? "every covered phase" : "every original phase") +
                    ". Skin maps blend all lanes before inverse transpose. Source scaled binary64 cofactors and direction evaluation store Float32 before ideal output conversion. The named destination uses binary32 scaled cofactors, exact determinant sign and safe normalization with round-to-nearest gradual underflow. Arbitrary shader inverse/rsqrt approximations, normal-map sampling and pixel equivalence are not qualified.",
                    new ModelFidelityBounds("complete normal/tangent/bitangent direction error", "degrees",
                        ModelGltfHierarchyDirections.MaximumDegrees, _errors.Directions[index]));
            }
        }
    }

    /// <summary>Collects precisely the nodes reachable through retained scene roots and child edges.</summary>
    private static HashSet<int> Selected(ModelDocument source, ModelGltfLayerPlan layers, CancellationToken token)
    {
        var result = new HashSet<int>();
        var pending = new Stack<int>();
        foreach (var scene in layers.Scenes)
        foreach (var root in scene.RootNodeIndices)
        {
            token.ThrowIfCancellationRequested();
            if (result.Add(root))
            {
                pending.Push(root);
            }
        }

        while (pending.TryPop(out var node))
        {
            token.ThrowIfCancellationRequested();
            if ((uint)node >= source.Nodes.Count)
            {
                throw new InvalidDataException("A retained scene node is out of range.");
            }

            foreach (var child in layers.Nodes[node].Children.Where(result.Add))
            {
                pending.Push(child);
            }
        }

        return result;
    }

    /// <summary>Requires retained nodes to keep their original parent, including ancestors preserved solely for transforms.</summary>
    private static int?[] Parents(ModelDocument source, ModelGltfLayerPlan layers, HashSet<int> selected,
        CancellationToken token)
    {
        var original = new int?[source.Nodes.Count];
        var retained = new int?[source.Nodes.Count];
        for (var index = 0; index < source.Nodes.Count; index++)
        {
            token.ThrowIfCancellationRequested();
            foreach (var child in source.Nodes[index].Children)
            {
                original[child] = index;
            }

            if (selected.Contains(index))
            {
                foreach (var child in layers.Nodes[index].Children)
                {
                    retained[child] = index;
                }
            }
        }

        foreach (var index in selected)
        {
            if (original[index] != retained[index])
            {
                throw new NotSupportedException(
                    "Selected hierarchy reparenting requires a separate source/destination topology certificate.");
            }
        }

        return retained;
    }

    /// <summary>Requires a complete local certificate for every selected animated transform in every original clip.</summary>
    private static void ValidateClips(ModelDocument source, HashSet<int> selected, ModelGltfGrannySrtPlan granny,
        CancellationToken token)
    {
        var completed = granny.Tracks.Select(static track => (track.AnimationIndex, track.TrackIndex)).ToHashSet();
        for (var index = 0; index < source.Animations.Count; index++)
        {
            token.ThrowIfCancellationRequested();
            var clip = source.Animations[index];
            if (clip.EulerRotationTracks.Any(track => selected.Contains(track.NodeIndex)) ||
                clip.TransformBases.Any(basis => selected.Contains(basis.NodeIndex)) ||
                clip.MorphTracks.Any(track => selected.Contains(track.NodeIndex)) ||
                clip.MorphTargetTracks.Any(track => selected.Contains(track.NodeIndex)))
            {
                throw new NotSupportedException(
                    "Native GLB hierarchy requires local certificates for Euler, basis and morph animation before those clips can be published.");
            }

            for (var track = 0; track < clip.MatrixTracks.Count; track++)
            {
                if (!selected.Contains(clip.MatrixTracks[track].NodeIndex))
                {
                    continue;
                }

                if (!completed.Contains((index, track)))
                {
                    throw new NotSupportedException(
                        "A selected matrix channel has no complete retained GLB local certificate.");
                }
            }
        }
    }

    /// <summary>Restores every node before substituting active tracks with whole-domain or retained-window evidence.</summary>
    private static SceneHierarchyConversionNode[] Nodes(SceneHierarchyConversionNode[] rest,
        IReadOnlyList<ModelGltfGrannySrtTrack> tracks, Dictionary<int, int> compact,
        ModelGltfHierarchyTrsClip ordinary, (float First, float Last)? window, CancellationToken token)
    {
        var nodes = (SceneHierarchyConversionNode[])rest.Clone();
        foreach (var track in tracks)
        {
            token.ThrowIfCancellationRequested();
            var index = compact[track.Source.NodeIndex];
            var local = window is { } range
                ? ModelGltfTrsDestinationCertificate.AnalyzeWindow(track.Factors, range.First, range.Last, token)
                : track.Destination;
            nodes[index] = new SceneHierarchyConversionNode(rest[index].ParentIndex,
                local.SourceRuntimeLocalEnvelope, local.CompleteAbsoluteLocalError,
                [local.ChildRuntimeEnvelope, local.ParentRuntimeEnvelope], track.Source.GrannySrt is not null
                    ? SceneWorldComposition.Granny1Pc53
                    : rest[index].SourceWorldComposition);
        }

        ordinary.Apply(nodes, compact, window, token);
        return nodes;
    }
}
