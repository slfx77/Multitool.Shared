// SPDX-License-Identifier: 0BSD

using System.Collections.ObjectModel;
using System.Numerics;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Models.Export;

namespace Slfx77.Multitool.Media.Models;

/// <summary>Compares final geometry with the original Granny 2 rest pose.</summary>
/// <remarks>
///     Retains original identities and one work budget for the rest comparison. Animated clips are not compared here;
///     the GLB writer samples the saved file instead. Publication still requires complete metadata and independent
///     output admission. No GPU or lighting equivalence is inferred.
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

    /// <summary>Constant-space cancellation context shared by the rest comparison and normal correction.</summary>
    internal ModelGltfHierarchyProgress Progress { get; }

    /// <summary>Optional exact destination owner for generated normal-only morphs; source morph admission is unchanged.</summary>
    internal ModelGltfGranny2NormalCorrection? NormalCorrection { get; set; }

    /// <summary>Charges normal-correction work against this export's persistent source allowance.</summary>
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

    /// <summary>Certifies the original rest geometry under the persistent budget.</summary>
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
        return MeasureGeometry(derived, pose, token).Rows();
    }

    /// <summary>Uses the selected hierarchy, palette identities and geometry visitor for the rest evidence.</summary>
    /// <param name="derived">The actual emitted document and its admitted helper hierarchy.</param>
    /// <param name="pose">The original rest publication.</param>
    /// <param name="token">Cancels hierarchy preparation and each geometry visit.</param>
    /// <returns>The rest maxima, complete after every retained vertex was visited.</returns>
    private ModelGltfGranny2StaticMeasurement MeasureGeometry(ModelDocument derived, ScenePoseWorkspace pose,
        CancellationToken token)
    {
        Progress.SetStage("destination");
        Progress.LocateNode(null);
        if (_writtenHierarchy?.Matches(derived, null, _output) != true)
        {
            // Release the previous candidate's grouping before admitting its replacement.
            _writtenHierarchy = null;
            _writtenHierarchy = ModelGltfWrittenHierarchyBounds.Prepare(derived, _indices, null, _output, token);
        }

        var nodes = _writtenHierarchy.Enclose(0, 0, token);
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

            worlds[index] = SceneAffineMatrixEnvelope.FromMatrix(pose.WorldMatrices.Span[original]);
        }

        var drawn = _indices.Where(node => _plan.Draw.NodeMeshIndices[node] is not null).ToArray();
        var allSkinned = drawn.All(node => _plan.Document.Nodes[node].SkinIndex is not null);
        var completed = EncloseHierarchy(worlds, nodes, _output, 0, 0, allSkinned, token);
        var hierarchy = new Dictionary<int, SceneHierarchyNodeError>(_indices.Length);
        for (var index = 0; index < _indices.Length; index++)
        {
            hierarchy.Add(_indices[index], completed[index]);
        }

        var measurement = new ModelGltfGranny2StaticMeasurement(_plan, derived, pose, hierarchy, _output, Progress);
        measurement.NormalCorrection = NormalCorrection;
        Progress.SetStage("geometry");
        foreach (var (skinIndex, group) in GroupNodes(drawn, _plan.Document, token))
        {
            if (skinIndex is not { } sourceSkin)
            {
                foreach (var node in group)
                {
                    measurement.VisitNode(node, null, [], null, null, token);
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
            var stored = pose.GetSkinMatrices(sourceSkin).ToArray();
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

        token.ThrowIfCancellationRequested();
        return measurement;
    }

    /// <summary>Keeps each skin palette together: unskinned placements first, then each skin in drawn order.</summary>
    /// <param name="drawn">The drawn original placements in retained order.</param>
    /// <param name="source">The original document whose skin bindings group the placements.</param>
    /// <param name="token">Cancels the grouping.</param>
    /// <returns>The unskinned group, when present, followed by one group per skin.</returns>
    private static IEnumerable<(int? Skin, IEnumerable<int> Nodes)> GroupNodes(int[] drawn, ModelDocument source,
        CancellationToken token)
    {
        var groups = drawn.ToLookup(node =>
        {
            token.ThrowIfCancellationRequested();
            return source.Nodes[node].SkinIndex;
        });
        if (groups.Contains(null))
        {
            yield return (null, groups[null]);
        }

        foreach (var group in groups)
        {
            if (group.Key.HasValue)
            {
                yield return (group.Key, group);
            }
        }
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
    ///     A broad skinned range uses no point recurrences. Rest and singleton phases use
    ///     ModelGltfGranny2RestPosition; rigid phases retain their point proof.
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
