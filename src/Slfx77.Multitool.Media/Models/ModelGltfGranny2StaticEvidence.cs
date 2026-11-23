// SPDX-License-Identifier: 0BSD

using System.Collections.ObjectModel;
using System.Numerics;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Models.Export;

namespace Slfx77.Multitool.Media.Models;

/// <summary>Compares final geometry with original Granny 2 rest poses or synchronized animation windows.</summary>
/// <remarks>
///     Retains original identities and one work budget across complete and abandoned window attempts.
///     Window results describe only their inclusive stored-Float32 time domain; publication still requires every
///     retained clip, complete metadata and independent output admission. No GPU or lighting equivalence is inferred.
/// </remarks>
internal sealed class ModelGltfGranny2StaticEvidence
{
    private readonly ModelGltfHierarchyWorkBudget _budget;
    private readonly Dictionary<int, int> _compact;
    private readonly ScenePoseEvaluator _evaluator;
    private readonly int[] _indices;
    private readonly SceneHierarchyOutputTransform _output;
    private readonly int?[] _parents;
    private readonly ModelGlbPlan _plan;
    private readonly HashSet<int> _selected;
    private Dictionary<int, ModelGltfGrannySrtTrack>? _matrixTracks;
    private ModelGltfHierarchyTrsClip? _ordinary;
    private int? _ordinaryAnimation;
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
                        throw new NotSupportedException(
                            "Granny 2 geometry evidence requires its ordinary destination candidate.");
        if (plan.Document.Nodes.Count > SceneHierarchyArithmeticCertificate.MaximumNodes ||
            candidate.Nodes.Count != plan.Document.Nodes.Count)
        {
            throw new NotSupportedException(
                "Granny 2 geometry evidence requires at most 65,536 unchanged original node identities.");
        }

        _selected = ModelGltfGranny2GeometrySelection.Selected(plan, token);
        _parents = ModelGltfGranny2GeometrySelection.Parents(plan, candidate, _selected, token);
        ModelGltfGranny2GeometrySelection.Preflight(plan, derived, _selected, token, out _budget);
        Progress = new ModelGltfHierarchyProgress(_budget);
        _budget.ChargeSourceWork(plan.Granny2PreparationWork);
        try
        {
            Progress.SetStage("source");
            _indices = _selected.Order().ToArray();
            _compact = new Dictionary<int, int>(_indices.Length);
            for (var index = 0; index < _indices.Length; index++)
            {
                _compact.Add(_indices[index], index);
            }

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
    internal void ChargeRefinementWork(int count)
    {
        _budget.ChargeSourceWork(count);
    }

    /// <summary>Preserves the existing zero-animation publication path and static fidelity identifiers.</summary>
    /// <param name="plan">Unchanged native source and same-index ordinary candidate.</param>
    /// <param name="derived">Actual prepared geometry addressed through the original draw maps.</param>
    /// <param name="token">Cancels every phase before complete rows are published.</param>
    /// <returns>Complete static position, normal-angle and raw-normal amplitude rows.</returns>
    /// <exception cref="NotSupportedException">An animation, correspondence or fixed allowance is unsupported.</exception>
    internal static IReadOnlyList<ModelFidelityRow> Measure(ModelGlbPlan plan, ModelDocument derived,
        CancellationToken token)
    {
        ArgumentNullException.ThrowIfNull(plan);
        ArgumentNullException.ThrowIfNull(derived);
        token.ThrowIfCancellationRequested();
        if (plan.Document.Animations.Count != 0 || plan.Granny2StaticDestination?.Animations.Count != 0 ||
            derived.Animations.Count != 0)
        {
            throw new NotSupportedException("Static Granny 2 evidence cannot certify an animated document.");
        }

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
            throw new NotSupportedException(
                "Static Granny 2 source pose preparation exceeds the existing 512 MiB numeric workspace budget.",
                failure);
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
    /// <remarks>
    ///     Each attempt is charged before proportional evidence allocation, including failed attempts.
    ///     Broad independent ranges may require narrower windows; a persistent conversion error instead requires
    ///     new native samples. A caller must not combine failed-attempt maxima into accepted clip evidence.
    /// </remarks>
    internal ModelGltfGranny2GeometryWindow MeasureWindow(ModelDocument derived, ModelGltfAnimationMap animationMap,
        int sourceAnimation, float first, float last, CancellationToken token)
    {
        return MeasureWindow(derived, animationMap, sourceAnimation, first, last, 0, token);
    }

    /// <summary>Retains the coordinator's pending sibling count without changing the synchronized window proof.</summary>
    /// <param name="derived">Current actual written destination.</param>
    /// <param name="animationMap">Original clip correspondence.</param>
    /// <param name="sourceAnimation">Original animation index.</param>
    /// <param name="first">Inclusive output start.</param>
    /// <param name="last">Inclusive output end.</param>
    /// <param name="pendingSiblings">Already retained traversal siblings.</param>
    /// <param name="token">Original cancellation owner, preserved in any attached exception.</param>
    /// <returns>Only the same complete window maxima as the ordinary entry point.</returns>
    internal ModelGltfGranny2GeometryWindow MeasureWindow(ModelDocument derived, ModelGltfAnimationMap animationMap,
        int sourceAnimation, float first, float last, int pendingSiblings, CancellationToken token)
    {
        return MeasureWindowAttempt(derived, animationMap, sourceAnimation, (first, last), pendingSiblings, false,
            token)!;
    }

    /// <summary>Produces complete admissible evidence or declines a finite over-limit attempt without partial evidence.</summary>
    /// <param name="derived">Current actual written destination.</param>
    /// <param name="animationMap">Original clip correspondence.</param>
    /// <param name="sourceAnimation">Original animation index.</param>
    /// <param name="first">Inclusive output start.</param>
    /// <param name="last">Inclusive output end.</param>
    /// <param name="pendingSiblings">Already retained traversal siblings.</param>
    /// <param name="token">Cancels preparation, all reached checks and any early decline.</param>
    /// <param name="discovery">Optional traversal hint belonging to this clip candidate's singleton probes.</param>
    /// <returns>Complete window maxima, or null after a complete finite vertex exceeds the fixed writer allowance.</returns>
    /// <remarks>
    ///     Both broad and singleton attempts may decline early. A singleton decline requests refinement;
    ///     it never establishes accepted evidence. Every accepted window still visits every retained vertex and slot.
    ///     Reached exceptions propagate unchanged, but errors in skipped rejected work can occur in a different order
    ///     or only on later attempts. Full-attempt work charges are retained even when geometry traversal stops early.
    /// </remarks>
    internal ModelGltfGranny2GeometryWindow? MeasureWindowForAdmission(ModelDocument derived,
        ModelGltfAnimationMap animationMap,
        int sourceAnimation, float first, float last, int pendingSiblings, CancellationToken token,
        ModelGltfGranny2DiscoveryProbe? discovery = null)
    {
        return MeasureWindowAttempt(derived, animationMap, sourceAnimation, (first, last), pendingSiblings, true,
            token, discovery);
    }

    /// <summary>Shares original cancellation ownership between complete measurement and admission-only attempts.</summary>
    private ModelGltfGranny2GeometryWindow? MeasureWindowAttempt(ModelDocument derived,
        ModelGltfAnimationMap animationMap,
        int sourceAnimation, (float First, float Last) window, int pendingSiblings, bool stopAfterExceededAllowance,
        CancellationToken token, ModelGltfGranny2DiscoveryProbe? discovery = null)
    {
        Progress.Begin(sourceAnimation, window, pendingSiblings);
        try
        {
            return MeasureWindowCore(derived, animationMap, sourceAnimation, window.First, window.Last,
                stopAfterExceededAllowance, token, discovery);
        }
        catch (OperationCanceledException failure)
        {
            Progress.Attach(failure);
            throw;
        }
    }

    /// <summary>Runs original source/destination preparation and constructs evidence only for fully visited geometry.</summary>
    private ModelGltfGranny2GeometryWindow? MeasureWindowCore(ModelDocument derived, ModelGltfAnimationMap animationMap,
        int sourceAnimation, float first, float last, bool stopAfterExceededAllowance, CancellationToken token,
        ModelGltfGranny2DiscoveryProbe? discovery)
    {
        ArgumentNullException.ThrowIfNull(derived);
        ArgumentNullException.ThrowIfNull(animationMap);
        token.ThrowIfCancellationRequested();
        animationMap.RequireCounts(_plan.Document.Animations.Count, derived.Animations.Count);
        var prepared = animationMap.PreparedIndex(sourceAnimation) ??
                       throw new NotSupportedException("Original animated geometry has no prepared clip identity.");
        _budget.Charge();
        ModelGltfGranny2GeometrySelection.Preflight(_plan, derived, _selected, token, out _);
        Progress.SetStage("source");
        var clip = _plan.Document.Animations[sourceAnimation];
        if (clip.EulerRotationTracks.Count != 0 || clip.TransformBases.Count != 0 ||
            clip.MorphTracks.Count != 0 || clip.MorphTargetTracks.Count != 0)
        {
            throw new NotSupportedException(
                "Granny 2 geometry windows require separate Euler, basis and morph evaluation evidence.");
        }

        if (_ordinaryAnimation != sourceAnimation)
        {
            PrepareOrdinary(sourceAnimation, clip, token);
        }

        if (_budget.RemainingSourceWork == 0)
        {
            throw new NotSupportedException("Granny 2 geometry windows exhausted the aggregate source-work allowance.");
        }

        var ranges = SceneSourcePoseBounds.Enclose(_evaluator, sourceAnimation, first, last,
            (node, start, stop) => OrdinaryLocal(node, start, stop, token),
            _budget.RemainingSourceWork, _budget.ChargeSourceWork, token);
        var measurement = MeasureGeometry(derived, null, ranges, prepared, stopAfterExceededAllowance, token,
            discovery: BitConverter.SingleToInt32Bits(first) == BitConverter.SingleToInt32Bits(last) ? discovery : null);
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
        if (measurement.Declined)
        {
            return null;
        }

        return new ModelGltfGranny2GeometryWindow(sourceAnimation, prepared, first, last,
            measurement.MaximumPositionError, measurement.MaximumNormalErrorDegrees,
            measurement.MaximumRawNormalLengthChange);
    }

    /// <summary>Indexes qualified legacy matrix tracks once per clip and preserves the existing ordinary TRS admission.</summary>
    private void PrepareOrdinary(int animation, SceneAnimation clip, CancellationToken token)
    {
        if (_plan.GrannySrt.Tracks.Count > ModelGltfHierarchyProof.MaximumNodePhaseVisits)
        {
            throw new NotSupportedException("Granny 2 geometry windows exceed the retained matrix-track visit budget.");
        }

        var allNodes = Enumerable.Range(0, _plan.Document.Nodes.Count).ToHashSet();
        var ordinary = ModelGltfHierarchyTrsClip.Prepare(_plan.Document, clip, allNodes, _plan.GrannySrt, token);
        var matrices = new Dictionary<int, ModelGltfGrannySrtTrack>();
        foreach (var track in _plan.GrannySrt.Tracks)
        {
            token.ThrowIfCancellationRequested();
            if (track.AnimationIndex != animation)
            {
                continue;
            }

            if ((uint)track.TrackIndex >= (uint)clip.MatrixTracks.Count ||
                !ReferenceEquals(track.Source, clip.MatrixTracks[track.TrackIndex]) ||
                !matrices.TryAdd(track.Source.NodeIndex, track))
            {
                throw new NotSupportedException(
                    "An ordinary matrix source does not match its retained qualified track.");
            }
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
            {
                throw new NotSupportedException("A candidate has no qualified ordinary source local certificate.");
            }

            return ModelGltfTrsDestinationCertificate.AnalyzeWindow(track.Factors, first, last, token)
                .SourceRuntimeLocalEnvelope;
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
    /// <param name="discovery">Placement and vertex order hint for singleton discovery measurements.</param>
    /// <returns>One attempt's maxima, complete only when every retained vertex was visited.</returns>
    private ModelGltfGranny2StaticMeasurement MeasureGeometry(ModelDocument derived, ScenePoseWorkspace? pose,
        SceneSourcePoseEnclosure? ranges, int? preparedAnimation, bool stopAfterExceededAllowance,
        CancellationToken token,
        bool includeMotion = false, ModelGltfGranny2DiscoveryProbe? discovery = null)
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
            _writtenHierarchy =
                ModelGltfWrittenHierarchyBounds.Prepare(derived, _indices, preparedAnimation, _output, token);
        }

        var nodes = _writtenHierarchy.Enclose(first, last, token, includeMotion && ranges is not null && first < last);
        var worlds = new SceneAffineMatrixEnvelope[_indices.Length];
        for (var index = 0; index < _indices.Length; index++)
        {
            token.ThrowIfCancellationRequested();
            var original = _indices[index];
            int? expectedParent = _parents[original] is { } parent ? _compact[parent] : null;
            if (nodes[index].ParentIndex != expectedParent)
            {
                throw new NotSupportedException(
                    "The written helper hierarchy changed an original selected parent identity.");
            }

            worlds[index] = ranges is null
                ? SceneAffineMatrixEnvelope.FromMatrix(pose!.WorldMatrices.Span[original])
                : ranges.WorldMatrices[original];
        }

        var drawn = _indices.Where(node => _plan.Draw.NodeMeshIndices[node] is not null).ToArray();
        var allSkinned = drawn.All(node => _plan.Document.Nodes[node].SkinIndex is not null);
        var completed = EncloseHierarchy(worlds, nodes, _output, first, last, allSkinned, token, includeMotion);
        var motion = ranges is null || !includeMotion
            ? null
            : SceneGranny2MotionComparison.TryCreate(ranges, _indices, nodes,
                _output, _budget.RemainingSourceWork, _budget.ChargeSourceWork, token);
        var hierarchy = new Dictionary<int, SceneHierarchyNodeError>(_indices.Length);
        for (var index = 0; index < _indices.Length; index++)
        {
            hierarchy.Add(_indices[index], completed[index]);
        }

        var measurement = ranges is null
            ? new ModelGltfGranny2StaticMeasurement(_plan, derived, pose!, hierarchy, _output, Progress)
            : new ModelGltfGranny2StaticMeasurement(_plan, derived, ranges, hierarchy, _output, Progress,
                stopAfterExceededAllowance);
        measurement.NormalCorrection = NormalCorrection;
        measurement.Discovery = discovery;
        measurement.PreparedAnimation = preparedAnimation;
        measurement.AllowDeferredNormalRetry = ranges is not null && first < last && !includeMotion;
        measurement.RefineRejectedPositions = includeMotion;
        Progress.SetStage("geometry");
        foreach (var (skinIndex, group) in ModelGltfGranny2DiscoveryProbe.GroupNodes(drawn, _plan.Document, discovery, token))
        {
            if (skinIndex is not { } sourceSkin)
            {
                foreach (var node in group)
                {
                    if (ranges is null)
                    {
                        measurement.VisitNode(node, null, [], null, null, token);
                    }
                    else
                    {
                        measurement.VisitNodeRange(node, null, [], null, null, token);
                    }

                    if (measurement.Declined)
                    {
                        return measurement;
                    }
                }

                continue;
            }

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
                {
                    throw new NotSupportedException("A drawn Granny 2 skin joint is outside the retained hierarchy.");
                }

                joints[joint] = hierarchy[node];
            }

            var binds = skin.BindMode == SceneSkinBindMode.JointLocalIdentity && skin.InverseBindMatrices.Count == 0
                ? Enumerable.Repeat(Matrix4x4.Identity, joints.Length).ToArray()
                : skin.InverseBindMatrices;
            if (ranges is null)
            {
                var stored = pose!.GetSkinMatrices(sourceSkin).ToArray();
                var restPosition = new ModelGltfGranny2RestPosition(joints, binds, stored, _output,
                    _budget.ChargeSourceWork, token);
                var palette = restPosition.Palette;
                var cache = new ModelGltfSkinInfluenceCache(palette);
                Progress.SetStage("geometry");
                foreach (var node in group)
                {
                    measurement.VisitNode(node, palette, stored, cache, restPosition, token);
                }
            }
            else
            {
                var original = ranges.SkinMatrices[sourceSkin];
                var positionRefinement = includeMotion ||
                                         BitConverter.SingleToInt32Bits(first) == BitConverter.SingleToInt32Bits(last)
                    ? new ModelGltfGranny2RestPosition(joints, binds, ranges, sourceSkin, _output,
                            _budget.ChargeSourceWork, token)
                        { GetRemainingSourceWork = () => _budget.RemainingSourceWork }
                    : null;
                var palette = positionRefinement?.Palette ??
                              SceneSkinPositionCertificate.PrepareSourcePalettes(joints, binds, original, _output,
                                  token);
                // Retire the previous skin's optional palette before allocating the next one.
                measurement.PositionMotion = null;
                measurement.PositionMotion =
                    motion?.TryPrepareSkin(sourceSkin, skin.JointNodeIndices, binds, palette, token);
                var cache = new ModelGltfSkinInfluenceCache(palette);
                Progress.SetStage("geometry");
                foreach (var node in group)
                {
                    measurement.VisitNodeRange(node, palette, original, cache, positionRefinement, token);
                    if (measurement.Declined)
                    {
                        return measurement;
                    }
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
    /// <remarks>
    ///     The initial broad skinned pass uses PrepareSourcePalettes without point recurrences.
    ///     Rest, singleton and interval retry phases use ModelGltfGranny2RestPosition; rigid phases retain their point proof.
    ///     Omission removes preparation work only, without reducing any error bound or changing source arithmetic.
    /// </remarks>
    /// <exception cref="ArgumentOutOfRangeException">The output window is nonfinite, negative or reversed.</exception>
    internal static IReadOnlyList<SceneHierarchyNodeError> EncloseHierarchy(
        IReadOnlyList<SceneAffineMatrixEnvelope> worlds, IReadOnlyList<SceneHierarchyDestinationNode> nodes,
        SceneHierarchyOutputTransform? output, float first, float last, bool allSkinned, CancellationToken token,
        bool includeRangeComparison = false)
    {
        token.ThrowIfCancellationRequested();
        if (!float.IsFinite(first) || first < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(first));
        }

        if (!float.IsFinite(last) || last < first)
        {
            throw new ArgumentOutOfRangeException(nameof(last));
        }

        var includePointComparison = includeRangeComparison || !allSkinned ||
                                     BitConverter.SingleToInt32Bits(first) == BitConverter.SingleToInt32Bits(last);
        return SceneHierarchyArithmeticCertificate.EncloseSourceWorlds(worlds, nodes, includePointComparison, output,
            token);
    }
}
