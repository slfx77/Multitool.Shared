// SPDX-License-Identifier: 0BSD

using System.Collections.ObjectModel;
using System.Numerics;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Models.Export;

namespace Slfx77.Multitool.Media.Models;

/// <summary>Compares final geometry with original Granny 2 rest poses or synchronized animation windows.</summary>
/// <remarks>Retains original identities and one work budget across complete and abandoned window attempts.
/// Window results describe only their inclusive stored-Float32 time domain; publication still requires every
/// retained clip, complete metadata and independent output admission. No GPU or lighting equivalence is inferred.</remarks>
internal sealed class ModelGltfGranny2StaticEvidence
{
    private readonly ModelGlbPlan _plan;
    private readonly HashSet<int> _selected;
    private readonly int?[] _parents;
    private readonly int[] _indices;
    private readonly Dictionary<int, int> _compact;
    private readonly ModelGltfHierarchyWorkBudget _budget;
    private readonly SceneHierarchyOutputTransform _output;
    private readonly ScenePoseEvaluator _evaluator;
    private int? _ordinaryAnimation;
    private ModelGltfHierarchyTrsClip? _ordinary;
    private Dictionary<int, ModelGltfGrannySrtTrack>? _matrixTracks;
    private ModelGltfWrittenHierarchyBounds? _writtenHierarchy;

    /// <summary>Checks immutable source/candidate correspondence and retains one bounded reusable measurement context.</summary>
    /// <param name="plan">Original source, selected geometry and same-index ordinary candidate.</param>
    /// <param name="derived">Initial final geometry used to admit visit costs before window allocation.</param>
    /// <param name="token">Cancels topology, geometry and evaluator preparation.</param>
    /// <exception cref="NotSupportedException">Correspondence, geometry semantics or existing budgets are unsupported.</exception>
    internal ModelGltfGranny2StaticEvidence(ModelGlbPlan plan, ModelDocument derived, CancellationToken token)
    {
        ArgumentNullException.ThrowIfNull(plan);
        ArgumentNullException.ThrowIfNull(derived);
        token.ThrowIfCancellationRequested();
        _plan = plan;
        var candidate = plan.Granny2StaticDestination ??
            throw new NotSupportedException("Granny 2 geometry evidence requires its ordinary destination candidate.");
        if (plan.Document.Nodes.Count > SceneHierarchyArithmeticCertificate.MaximumNodes ||
            candidate.Nodes.Count != plan.Document.Nodes.Count)
            throw new NotSupportedException("Granny 2 geometry evidence requires at most 65,536 unchanged original node identities.");
        _selected = Selected(plan, token);
        _parents = Parents(plan, candidate, _selected, token);
        Preflight(plan, derived, _selected, token, out _budget);
        Progress = new ModelGltfHierarchyProgress(_budget);
        _budget.ChargeSourceWork(plan.Granny2PreparationWork);
        try
        {
            Progress.SetStage("source");
            _indices = _selected.Order().ToArray();
            _compact = new Dictionary<int, int>(_indices.Length);
            for (var index = 0; index < _indices.Length; index++) _compact.Add(_indices[index], index);
            _output = ModelGltfHierarchyLocals.Output(plan.Coordinates, token);
            _evaluator = ScenePoseEvaluator.CreateSourceSpace(plan.Document, token);
        }
        catch (OperationCanceledException failure)
        {
            Progress.Attach(failure);
            throw;
        }
    }

    /// <summary>Number of charged window/rest attempts, including attempts that subsequently failed.</summary>
    internal int Attempts => _budget.Attempts;

    /// <summary>Constant-space cancellation context shared by rest, all clips and abandoned attempts.</summary>
    internal ModelGltfHierarchyProgress Progress { get; }

    /// <summary>Optional exact destination owner for generated normal-only morphs; source morph admission is unchanged.</summary>
    internal ModelGltfGranny2NormalCorrection? NormalCorrection { get; set; }

    /// <summary>Charges actual native resampling and factor work against this export's persistent source allowance.</summary>
    /// <param name="count">Nonnegative work about to execute, including abandoned preparation.</param>
    internal void ChargeRefinementWork(int count) => _budget.ChargeSourceWork(count);

    /// <summary>Preserves the existing zero-animation publication path and static fidelity identifiers.</summary>
    /// <param name="plan">Unchanged native source and same-index ordinary candidate.</param>
    /// <param name="derived">Actual prepared geometry addressed through the original draw maps.</param>
    /// <param name="token">Cancels every phase before complete rows are published.</param>
    /// <returns>Complete static position, normal-angle and raw-normal amplitude rows.</returns>
    /// <exception cref="NotSupportedException">An animation, correspondence or fixed allowance is unsupported.</exception>
    internal static IReadOnlyList<ModelFidelityRow> Measure(ModelGlbPlan plan, ModelDocument derived, CancellationToken token)
    {
        ArgumentNullException.ThrowIfNull(plan);
        ArgumentNullException.ThrowIfNull(derived);
        token.ThrowIfCancellationRequested();
        if (plan.Document.Animations.Count != 0 || plan.Granny2StaticDestination?.Animations.Count != 0 ||
            derived.Animations.Count != 0)
            throw new NotSupportedException("Static Granny 2 evidence cannot certify an animated document.");
        var context = new ModelGltfGranny2StaticEvidence(plan, derived, token);
        return context.MeasureRest(derived, token);
    }

    /// <summary>Certifies the original rest geometry separately from all animated playback using the same persistent budget.</summary>
    /// <param name="derived">The final destination geometry and rest helper topology.</param>
    /// <param name="token">Cancels preparation and every geometry visit.</param>
    /// <returns>The unchanged static fidelity rows, including explicit raw normal-amplitude loss.</returns>
    internal IReadOnlyList<ModelFidelityRow> MeasureRest(ModelDocument derived, CancellationToken token)
    {
        Progress.Begin(-1, null, 0);
        try
        {
            var rows = MeasureRestCore(derived, token);
            Progress.Accepted();
            return rows;
        }
        catch (OperationCanceledException failure)
        {
            Progress.Attach(failure);
            throw;
        }
    }

    /// <summary>Runs the unchanged rest proof inside its cancellation-context boundary.</summary>
    private ReadOnlyCollection<ModelFidelityRow> MeasureRestCore(ModelDocument derived, CancellationToken token)
    {
        _budget.Charge();
        Progress.SetStage("source");
        ScenePoseWorkspace pose;
        try
        {
            pose = _evaluator.CreateWorkspace(_plan.Document.DefaultSceneIndex,
                ScenePoseEvaluator.DefaultMaxBufferBytes, token);
        }
        catch (InvalidOperationException failure)
        {
            throw new NotSupportedException("Static Granny 2 source pose preparation exceeds the existing 512 MiB numeric workspace budget.", failure);
        }
        _evaluator.EvaluateRest(pose, token);
        return MeasureGeometry(derived, pose, null, null, false, token).Rows();
    }

    /// <summary>Measures actual written geometry against every defined original source value in one common time window.</summary>
    /// <param name="derived">Current final candidate including actual helper channels and coordinate root.</param>
    /// <param name="animationMap">Original-to-prepared clip correspondence belonging to this candidate.</param>
    /// <param name="sourceAnimation">Original clip index, independent of names or final pointer-channel order.</param>
    /// <param name="first">Finite nonnegative inclusive stored-Float32 output start.</param>
    /// <param name="last">Finite inclusive output end, at least the start.</param>
    /// <param name="token">Cancels validation, original curves, written factors and every geometry visit.</param>
    /// <returns>Completed window maxima without accepting a whole clip or applying publication thresholds.</returns>
    /// <exception cref="NotSupportedException">Source arithmetic, geometry correspondence or bounded work cannot be proved.</exception>
    /// <remarks>Each attempt is charged before proportional evidence allocation, including failed attempts.
    /// Broad independent ranges may require narrower windows; a persistent conversion error instead requires
    /// new native samples. A caller must not combine failed-attempt maxima into accepted clip evidence.</remarks>
    internal ModelGltfGranny2GeometryWindow MeasureWindow(ModelDocument derived, ModelGltfAnimationMap animationMap,
        int sourceAnimation, float first, float last, CancellationToken token) =>
        MeasureWindow(derived, animationMap, sourceAnimation, first, last, 0, token);

    /// <summary>Retains the coordinator's pending sibling count without changing the synchronized window proof.</summary>
    /// <param name="derived">Current actual written destination.</param><param name="animationMap">Original clip correspondence.</param>
    /// <param name="sourceAnimation">Original animation index.</param><param name="first">Inclusive output start.</param>
    /// <param name="last">Inclusive output end.</param><param name="pendingSiblings">Already retained traversal siblings.</param>
    /// <param name="token">Original cancellation owner, preserved in any attached exception.</param>
    /// <returns>Only the same complete window maxima as the ordinary entry point.</returns>
    internal ModelGltfGranny2GeometryWindow MeasureWindow(ModelDocument derived, ModelGltfAnimationMap animationMap,
        int sourceAnimation, float first, float last, int pendingSiblings, CancellationToken token) =>
        MeasureWindowAttempt(derived, animationMap, sourceAnimation, (first, last), pendingSiblings, false, token)!;

    /// <summary>Produces complete admissible evidence or declines a finite over-limit attempt without partial evidence.</summary>
    /// <param name="derived">Current actual written destination.</param><param name="animationMap">Original clip correspondence.</param>
    /// <param name="sourceAnimation">Original animation index.</param><param name="first">Inclusive output start.</param>
    /// <param name="last">Inclusive output end.</param><param name="pendingSiblings">Already retained traversal siblings.</param>
    /// <param name="token">Cancels preparation, all reached checks and any early decline.</param>
    /// <returns>Complete window maxima, or null after a complete finite vertex exceeds the fixed writer allowance.</returns>
    /// <remarks>Both broad and singleton attempts may decline early. A singleton decline requests refinement;
    /// it never establishes accepted evidence. Every accepted window still visits every retained vertex and slot.
    /// Reached exceptions propagate unchanged, but errors in skipped rejected work can occur in a different order
    /// or only on later attempts. Full-attempt work charges are retained even when geometry traversal stops early.</remarks>
    internal ModelGltfGranny2GeometryWindow? MeasureWindowForAdmission(ModelDocument derived, ModelGltfAnimationMap animationMap,
        int sourceAnimation, float first, float last, int pendingSiblings, CancellationToken token) =>
        MeasureWindowAttempt(derived, animationMap, sourceAnimation, (first, last), pendingSiblings, true, token);

    /// <summary>Shares original cancellation ownership between complete measurement and admission-only attempts.</summary>
    private ModelGltfGranny2GeometryWindow? MeasureWindowAttempt(ModelDocument derived, ModelGltfAnimationMap animationMap,
        int sourceAnimation, (float First, float Last) window, int pendingSiblings, bool stopAfterExceededAllowance,
        CancellationToken token)
    {
        Progress.Begin(sourceAnimation, window, pendingSiblings);
        try { return MeasureWindowCore(derived, animationMap, sourceAnimation, window.First, window.Last, stopAfterExceededAllowance, token); }
        catch (OperationCanceledException failure)
        {
            Progress.Attach(failure);
            throw;
        }
    }

    /// <summary>Runs original source/destination preparation and constructs evidence only for fully visited geometry.</summary>
    private ModelGltfGranny2GeometryWindow? MeasureWindowCore(ModelDocument derived, ModelGltfAnimationMap animationMap,
        int sourceAnimation, float first, float last, bool stopAfterExceededAllowance, CancellationToken token)
    {
        ArgumentNullException.ThrowIfNull(derived);
        ArgumentNullException.ThrowIfNull(animationMap);
        token.ThrowIfCancellationRequested();
        animationMap.RequireCounts(_plan.Document.Animations.Count, derived.Animations.Count);
        var prepared = animationMap.PreparedIndex(sourceAnimation) ??
            throw new NotSupportedException("Original animated geometry has no prepared clip identity.");
        _budget.Charge();
        Preflight(_plan, derived, _selected, token, out _);
        Progress.SetStage("source");
        var clip = _plan.Document.Animations[sourceAnimation];
        if (clip.EulerRotationTracks.Count != 0 || clip.TransformBases.Count != 0 ||
            clip.MorphTracks.Count != 0 || clip.MorphTargetTracks.Count != 0)
            throw new NotSupportedException("Granny 2 geometry windows require separate Euler, basis and morph evaluation evidence.");
        if (_ordinaryAnimation != sourceAnimation) PrepareOrdinary(sourceAnimation, clip, token);
        if (_budget.RemainingSourceWork == 0)
            throw new NotSupportedException("Granny 2 geometry windows exhausted the aggregate source-work allowance.");
        var ranges = SceneSourcePoseBounds.Enclose(_evaluator, sourceAnimation, first, last,
            (node, start, stop) => OrdinaryLocal(node, start, stop, token),
            _budget.RemainingSourceWork, _budget.ChargeSourceWork, token);
        var measurement = MeasureGeometry(derived, null, ranges, prepared, stopAfterExceededAllowance, token);
        if (first < last && measurement.NeedsPositionMotion &&
            measurement.MaximumNormalErrorDegrees <= .1)
        {
            // A normal-only rejection does not require the optional position comparison. Avoid
            // preparing three-phase source and written graphs until the unchanged vertex needs position
            // tightening. A first-pass normal box refusal can also reach this one retry after original
            // finite native position/direction admission. The charged second pass tightens only positions
            // still rejected after its existing comparisons, using each current vertex's own native slots.
            // A second normal refusal propagates instead of being deferred again.
            _budget.Charge();
            Progress.BeginGeometryPass();
            Progress.SetStage("source");
            measurement = MeasureGeometry(derived, null, ranges, prepared, stopAfterExceededAllowance, token, true);
        }
        token.ThrowIfCancellationRequested();
        measurement.DeferredNormalFailure?.Throw();
        if (measurement.Declined) return null;
        return new ModelGltfGranny2GeometryWindow(sourceAnimation, prepared, first, last,
            measurement.MaximumPositionError, measurement.MaximumNormalErrorDegrees, measurement.MaximumRawNormalLengthChange);
    }

    /// <summary>Indexes qualified legacy matrix tracks once per clip and preserves the existing ordinary TRS admission.</summary>
    private void PrepareOrdinary(int animation, SceneAnimation clip, CancellationToken token)
    {
        if (_plan.GrannySrt.Tracks.Count > ModelGltfHierarchyProof.MaximumNodePhaseVisits)
            throw new NotSupportedException("Granny 2 geometry windows exceed the retained matrix-track visit budget.");
        var allNodes = Enumerable.Range(0, _plan.Document.Nodes.Count).ToHashSet();
        var ordinary = ModelGltfHierarchyTrsClip.Prepare(_plan.Document, clip, allNodes, _plan.GrannySrt, token);
        var matrices = new Dictionary<int, ModelGltfGrannySrtTrack>();
        foreach (var track in _plan.GrannySrt.Tracks)
        {
            token.ThrowIfCancellationRequested();
            if (track.AnimationIndex != animation) continue;
            if ((uint)track.TrackIndex >= (uint)clip.MatrixTracks.Count ||
                !ReferenceEquals(track.Source, clip.MatrixTracks[track.TrackIndex]) ||
                !matrices.TryAdd(track.Source.NodeIndex, track))
                throw new NotSupportedException("An ordinary matrix source does not match its retained qualified track.");
        }
        _ordinary = ordinary;
        _matrixTracks = matrices;
        _ordinaryAnimation = animation;
    }

    /// <summary>Reuses admitted ordinary TRS or qualified legacy matrix sampling without inventing native local evidence.</summary>
    private SceneAffineMatrixEnvelope OrdinaryLocal(int node, float first, float last, CancellationToken token)
    {
        if (_matrixTracks!.TryGetValue(node, out var track))
        {
            if (!track.HasSourceEvidence)
                throw new NotSupportedException("A candidate has no qualified ordinary source local certificate.");
            return ModelGltfTrsDestinationCertificate.AnalyzeWindow(track.Factors, first, last, token).SourceRuntimeLocalEnvelope;
        }
        return _ordinary!.EncloseSourceLocal(node, first, last, token);
    }

    /// <summary>Uses the same selected hierarchy, palette identities and geometry visitor for rest and range evidence.</summary>
    /// <param name="derived">The actual emitted document and its admitted helper hierarchy.</param>
    /// <param name="pose">Original rest publication, or null for a source range.</param>
    /// <param name="ranges">Completed original animated domain, or null for rest.</param>
    /// <param name="preparedAnimation">Actual written clip ordinal, or null for rest.</param>
    /// <param name="stopAfterExceededAllowance">Stops only rejected attempts after a complete finite vertex.</param>
    /// <param name="token">Cancels hierarchy preparation and each geometry visit.</param>
    /// <param name="includeMotion">Adds optional same-time refinement after original position evidence exceeds its allowance.</param>
    /// <returns>One attempt's maxima, complete only when every retained vertex was visited.</returns>
    private ModelGltfGranny2StaticMeasurement MeasureGeometry(ModelDocument derived, ScenePoseWorkspace? pose,
        SceneSourcePoseEnclosure? ranges, int? preparedAnimation, bool stopAfterExceededAllowance, CancellationToken token,
        bool includeMotion = false)
    {
        var first = ranges?.StartSeconds ?? 0;
        var last = ranges?.StopSeconds ?? 0;
        Progress.SetStage("destination");
        Progress.LocateNode(null);
        if (_writtenHierarchy?.Matches(derived, preparedAnimation, _output) != true)
        {
            // Release the previous candidate's grouping before admitting its replacement. No
            // animated window arrays or stale refined channels survive in the prepared owner.
            _writtenHierarchy = null;
            _writtenHierarchy = ModelGltfWrittenHierarchyBounds.Prepare(derived, _indices, preparedAnimation, _output, token);
        }
        var nodes = _writtenHierarchy.Enclose(first, last, token, includeMotion && ranges is not null && first < last);
        var worlds = new SceneAffineMatrixEnvelope[_indices.Length];
        for (var index = 0; index < _indices.Length; index++)
        {
            token.ThrowIfCancellationRequested();
            var original = _indices[index];
            int? expectedParent = _parents[original] is { } parent ? _compact[parent] : null;
            if (nodes[index].ParentIndex != expectedParent)
                throw new NotSupportedException("The written helper hierarchy changed an original selected parent identity.");
            worlds[index] = ranges is null
                ? SceneAffineMatrixEnvelope.FromMatrix(pose!.WorldMatrices.Span[original]) : ranges.WorldMatrices[original];
        }
        var drawn = _indices.Where(node => _plan.Draw.NodeMeshIndices[node] is not null).ToArray();
        var allSkinned = drawn.All(node => _plan.Document.Nodes[node].SkinIndex is not null);
        var completed = EncloseHierarchy(worlds, nodes, _output, first, last, allSkinned, token, includeMotion);
        var motion = ranges is null || !includeMotion ? null : SceneGranny2MotionComparison.TryCreate(ranges, _indices, nodes,
            _output, _budget.RemainingSourceWork, _budget.ChargeSourceWork, token);
        var hierarchy = new Dictionary<int, SceneHierarchyNodeError>(_indices.Length);
        for (var index = 0; index < _indices.Length; index++) hierarchy.Add(_indices[index], completed[index]);
        var measurement = ranges is null
            ? new ModelGltfGranny2StaticMeasurement(_plan, derived, pose!, hierarchy, _output, Progress)
            : new ModelGltfGranny2StaticMeasurement(_plan, derived, ranges, hierarchy, _output, Progress, stopAfterExceededAllowance);
        measurement.NormalCorrection = NormalCorrection;
        measurement.PreparedAnimation = preparedAnimation;
        measurement.AllowDeferredNormalRetry = ranges is not null && first < last && !includeMotion;
        measurement.RefineRejectedPositions = includeMotion;
        Progress.SetStage("geometry");
        foreach (var node in drawn)
        {
            Progress.LocateNode(node);
            token.ThrowIfCancellationRequested();
            if (_plan.Document.Nodes[node].SkinIndex is not null) continue;
            if (ranges is null) measurement.VisitNode(node, null, [], null, null, token);
            else measurement.VisitNodeRange(node, null, [], null, null, token);
            if (measurement.Declined) return measurement;
        }
        foreach (var group in drawn.Where(node => _plan.Document.Nodes[node].SkinIndex is not null)
                     .GroupBy(node => _plan.Document.Nodes[node].SkinIndex!.Value))
        {
            Progress.SetStage("palette");
            Progress.LocateNode(group.First());
            token.ThrowIfCancellationRequested();
            var skin = derived.Skins[derived.Nodes[group.First()].SkinIndex!.Value];
            var joints = new SceneHierarchyNodeError[skin.JointNodeIndices.Count];
            for (var joint = 0; joint < joints.Length; joint++)
            {
                token.ThrowIfCancellationRequested();
                var node = skin.JointNodeIndices[joint];
                if (!_selected.Contains(node))
                    throw new NotSupportedException("A drawn Granny 2 skin joint is outside the retained hierarchy.");
                joints[joint] = hierarchy[node];
            }
            IReadOnlyList<Matrix4x4> binds = skin.BindMode == SceneSkinBindMode.JointLocalIdentity && skin.InverseBindMatrices.Count == 0
                ? Enumerable.Repeat(Matrix4x4.Identity, joints.Length).ToArray() : skin.InverseBindMatrices;
            if (ranges is null)
            {
                var stored = pose!.GetSkinMatrices(group.Key).ToArray();
                var restPosition = new ModelGltfGranny2RestPosition(joints, binds, stored, _output,
                    _budget.ChargeSourceWork, token);
                var palette = restPosition.Palette;
                var cache = new ModelGltfSkinInfluenceCache(palette);
                Progress.SetStage("geometry");
                foreach (var node in group) measurement.VisitNode(node, palette, stored, cache, restPosition, token);
            }
            else
            {
                var original = ranges.SkinMatrices[group.Key];
                var positionRefinement = includeMotion || BitConverter.SingleToInt32Bits(first) == BitConverter.SingleToInt32Bits(last)
                    ? new ModelGltfGranny2RestPosition(joints, binds, ranges, group.Key, _output, _budget.ChargeSourceWork, token)
                    { GetRemainingSourceWork = () => _budget.RemainingSourceWork }
                    : null;
                var palette = positionRefinement?.Palette ??
                    SceneSkinPositionCertificate.PrepareSourcePalettes(joints, binds, original, _output, token);
                // Retire the previous skin's optional palette before allocating the next one.
                measurement.PositionMotion = null;
                measurement.PositionMotion = motion?.TryPrepareSkin(group.Key, skin.JointNodeIndices, binds, palette, token);
                var cache = new ModelGltfSkinInfluenceCache(palette);
                Progress.SetStage("geometry");
                foreach (var node in group)
                {
                    measurement.VisitNodeRange(node, palette, original, cache, positionRefinement, token);
                    if (measurement.Declined) return measurement;
                }
            }
        }
        token.ThrowIfCancellationRequested();
        return measurement;
    }

    /// <summary>Prepares point contraction only for phases whose geometry visitor can consume it.</summary>
    /// <param name="worlds">Complete authoritative source world ranges in compact original order.</param>
    /// <param name="nodes">Matching actual destination parents and factors.</param>
    /// <param name="output">The retained source/output comparison context.</param>
    /// <param name="first">Inclusive stored output-time start; rest uses zero.</param>
    /// <param name="last">Inclusive output-time end; rest uses zero.</param>
    /// <param name="allSkinned">Whether every drawn placement uses the skin visitor.</param>
    /// <param name="token">Cancels the unchanged complete matrix proof.</param>
    /// <param name="includeRangeComparison">Whether a charged interval retry consumes destination-only point evidence.</param>
    /// <returns>Identical matrix evidence, retaining optional contraction for rest, singleton, retry and rigid phases.</returns>
    /// <remarks>The initial broad skinned pass uses PrepareSourcePalettes without point recurrences.
    /// Rest, singleton and interval retry phases use ModelGltfGranny2RestPosition; rigid phases retain their point proof.
    /// Omission removes preparation work only, without reducing any error bound or changing source arithmetic.</remarks>
    /// <exception cref="ArgumentOutOfRangeException">The output window is nonfinite, negative or reversed.</exception>
    internal static IReadOnlyList<SceneHierarchyNodeError> EncloseHierarchy(
        IReadOnlyList<SceneAffineMatrixEnvelope> worlds, IReadOnlyList<SceneHierarchyDestinationNode> nodes,
        SceneHierarchyOutputTransform? output, float first, float last, bool allSkinned, CancellationToken token,
        bool includeRangeComparison = false)
    {
        token.ThrowIfCancellationRequested();
        if (!float.IsFinite(first) || first < 0) throw new ArgumentOutOfRangeException(nameof(first));
        if (!float.IsFinite(last) || last < first) throw new ArgumentOutOfRangeException(nameof(last));
        var includePointComparison = includeRangeComparison || !allSkinned ||
            BitConverter.SingleToInt32Bits(first) == BitConverter.SingleToInt32Bits(last);
        return SceneHierarchyArithmeticCertificate.EncloseSourceWorlds(worlds, nodes, includePointComparison, output, token);
    }

    /// <summary>Collects the exact layer-selected forest while retaining source node identities.</summary>
    private static HashSet<int> Selected(ModelGlbPlan plan, CancellationToken token)
    {
        if (plan.Layers.Nodes.Count != plan.Document.Nodes.Count)
            throw new NotSupportedException("Static Granny 2 layer decisions do not match the source node domain.");
        var result = new HashSet<int>();
        var pending = new Stack<int>();
        foreach (var scene in plan.Layers.Scenes)
            foreach (var root in scene.RootNodeIndices)
            {
                token.ThrowIfCancellationRequested();
                if (result.Add(root)) pending.Push(root);
            }
        while (pending.TryPop(out var node))
        {
            token.ThrowIfCancellationRequested();
            if ((uint)node >= (uint)plan.Document.Nodes.Count)
                throw new NotSupportedException("A retained static Granny 2 node is outside the source domain.");
            foreach (var child in plan.Layers.Nodes[node].Children.Where(result.Add)) pending.Push(child);
        }
        return result;
    }

    /// <summary>Checks that source, candidate and retained selected edges describe the same original parent relationships.</summary>
    private static int?[] Parents(ModelGlbPlan plan, ModelDocument candidate, HashSet<int> selected, CancellationToken token)
    {
        var parents = new int?[plan.Document.Nodes.Count];
        var retained = new int?[parents.Length];
        for (var node = 0; node < parents.Length; node++)
        {
            token.ThrowIfCancellationRequested();
            var source = plan.Document.Nodes[node];
            var destination = candidate.Nodes[node];
            if (!source.Children.SequenceEqual(destination.Children) || source.SkinIndex != destination.SkinIndex)
                throw new NotSupportedException("Static Granny 2 candidate changed original hierarchy or skin identities.");
            foreach (var child in source.Children) parents[child] = node;
            if (!selected.Contains(node)) continue;
            if (source.Billboard is not null || source.Presentation is not null)
                throw new NotSupportedException("Static Granny 2 presentation requires separate camera-dependent evidence.");
            foreach (var child in plan.Layers.Nodes[node].Children) retained[child] = node;
        }
        foreach (var node in selected)
            if (parents[node] != retained[node])
                throw new NotSupportedException("Static Granny 2 selected hierarchy reparenting has no certificate.");
        return parents;
    }

    /// <summary>Checks draw correspondence and existing complete-work ceilings before pose and palette allocation.</summary>
    private static void Preflight(ModelGlbPlan plan, ModelDocument derived, HashSet<int> selected, CancellationToken token,
        out ModelGltfHierarchyWorkBudget budget)
    {
        var source = plan.Document;
        var candidate = plan.Granny2StaticDestination!;
        if (plan.Draw.NodeMeshIndices.Count != source.Nodes.Count || derived.Nodes.Count < source.Nodes.Count ||
            candidate.Skins.Count != source.Skins.Count)
            throw new NotSupportedException("Static Granny 2 output domains do not retain original node and skin identities.");
        var drawn = selected.Where(node => plan.Draw.NodeMeshIndices[node] is not null).Order().ToArray();
        var skins = new HashSet<int>();
        var writtenSkins = new Dictionary<int, int>();
        long vertices = 0, influences = 0, joints = 0;
        foreach (var node in drawn)
        {
            token.ThrowIfCancellationRequested();
            var original = source.Nodes[node];
            if (original.MeshIndex is not { } mesh || plan.Draw.MeshMap[mesh] != plan.Draw.NodeMeshIndices[node] ||
                derived.Nodes[node].MeshIndex is not { } preparedMesh ||
                original.SkinIndex.HasValue != derived.Nodes[node].SkinIndex.HasValue)
                throw new NotSupportedException("Static Granny 2 drawn placement no longer matches the prepared geometry.");
            // Reflected-face preparation may append an index-reversed mesh variant for this exact placement.
            var prepared = derived.Meshes[preparedMesh];
            if (prepared.Primitives.Count != plan.Draw.KeptPrimitiveIndices[mesh].Count)
                throw new NotSupportedException("Static Granny 2 primitive ordinals changed during geometry preparation.");
            foreach (var index in plan.Draw.KeptPrimitiveIndices[mesh])
            {
                token.ThrowIfCancellationRequested();
                var primitive = source.Meshes[mesh].Primitives[index];
                if (primitive.MorphTargets.Count != 0 || primitive.Tangents is not null || primitive.NormalMode != SceneNormalMode.Vertex)
                    throw new NotSupportedException("Static Granny 2 evidence requires authored vertex normals without morphs or tangents.");
                vertices += primitive.Vertices.Count;
                if (vertices > ModelGltfHierarchyProof.MaximumVertexVisits)
                    throw new NotSupportedException("Static Granny 2 geometry scanning exceeds 33,554,432 vertex visits.");
                if (original.SkinIndex is not null)
                {
                    var skin = primitive.SkinInfluences ?? throw new NotSupportedException("A drawn skin has no original influence stream.");
                    if (skin.InfluencesPerVertex > SceneSkinPositionCertificate.MaximumInfluences)
                        throw new NotSupportedException("Static Granny 2 skin evidence exceeds 65,536 influences per vertex.");
                    influences += skin.Weights.Count;
                }
                else if (primitive.SkinInfluences is not null)
                    throw new NotSupportedException("A drawn influence stream has no source skin binding.");
            }
            if (original.SkinIndex is not { } skinIndex) continue;
            var writtenSkinIndex = derived.Nodes[node].SkinIndex!.Value;
            if (writtenSkins.TryGetValue(skinIndex, out var previous) && previous != writtenSkinIndex)
                throw new NotSupportedException("One original static Granny 2 skin maps to differing prepared palettes.");
            writtenSkins[skinIndex] = writtenSkinIndex;
            if (!skins.Add(skinIndex)) continue;
            var sourceSkin = source.Skins[skinIndex];
            var targetSkin = candidate.Skins[skinIndex];
            if (!sourceSkin.JointNodeIndices.SequenceEqual(targetSkin.JointNodeIndices))
                throw new NotSupportedException("Static Granny 2 candidate changed its original joint palette order.");
            RequireWrittenSkin(sourceSkin, derived.Skins[writtenSkinIndex], token);
            joints += sourceSkin.JointNodeIndices.Count;
        }
        budget = new ModelGltfHierarchyWorkBudget(source.Nodes.Count, joints, influences, vertices);
        budget.RequireNext();
    }

    /// <summary>Checks compacted destination skin identity while admitting explicit identity binds for joint-local sources.</summary>
    private static void RequireWrittenSkin(SceneSkin source, SceneSkin written, CancellationToken token)
    {
        if (!source.JointNodeIndices.SequenceEqual(written.JointNodeIndices) ||
            written.InverseBindMatrices.Count != source.JointNodeIndices.Count)
            throw new NotSupportedException("Static Granny 2 output changed the joint palette or inverse-bind cardinality.");
        for (var joint = 0; joint < source.JointNodeIndices.Count; joint++)
        {
            token.ThrowIfCancellationRequested();
            var expected = source.BindMode == SceneSkinBindMode.JointLocalIdentity && source.InverseBindMatrices.Count == 0
                ? Matrix4x4.Identity : source.InverseBindMatrices[joint];
            if (expected != written.InverseBindMatrices[joint])
                throw new NotSupportedException("Static Granny 2 output changed an authored inverse bind.");
        }
    }

}
