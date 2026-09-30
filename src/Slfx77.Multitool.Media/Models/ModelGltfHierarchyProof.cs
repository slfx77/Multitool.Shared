// SPDX-License-Identifier: 0BSD

using System.Globalization;
using System.Numerics;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Models.Export;

namespace Slfx77.Multitool.Media.Models;

/// <summary>Connects retained local certificates to actual helper hierarchy and rigid output-position bounds.</summary>
/// <remarks>
/// Rest and every clip are independent phases. Selected source node identities survive compact proof traversal;
/// disconnected nodes receive no rendered-position claim. Only one phase's matrix evidence is retained at a time.
/// Skinning, morph deformation, lit normal/tangent transport and uncertified local animation remain explicit refusals.
/// </remarks>
internal sealed class ModelGltfHierarchyProof
{
    internal const int MaximumNodePhaseVisits = 1_048_576;
    internal const long MaximumVertexVisits = 32L * 1024 * 1024;
    private readonly int[] _sourceIndices;
    private readonly double[] _matrixErrors;
    private readonly double[] _positionErrors;

    /// <summary>Retains only completed per-source-node maxima across every required phase.</summary>
    private ModelGltfHierarchyProof(int[] sourceIndices, double[] matrixErrors, double[] positionErrors, int phaseCount)
    {
        _sourceIndices = sourceIndices;
        _matrixErrors = matrixErrors;
        _positionErrors = positionErrors;
        PhaseCount = phaseCount;
    }

    /// <summary>Whether an original node participates in the selected reachable proof forest.</summary>
    internal bool Contains(int sourceNode) => Array.BinarySearch(_sourceIndices, sourceNode) >= 0;

    /// <summary>True rest plus every original clip, including clips without a transform on a particular node.</summary>
    internal int PhaseCount { get; }

    /// <summary>Certifies selected rigid geometry without changing controls, helper topology or numerical limits.</summary>
    /// <param name="source">The structurally validated immutable source.</param>
    /// <param name="coordinates">The actual output-parent recipe.</param>
    /// <param name="layers">The retained roots and child edges.</param>
    /// <param name="draw">Selected mesh and primitive occurrences.</param>
    /// <param name="granny">Exact writer factors, original track identities and local-runtime evidence.</param>
    /// <param name="options">The unchanged output scale and position allowance.</param>
    /// <param name="token">Cancels graph scans, every phase and geometry traversal.</param>
    /// <returns>A complete bound for every selected node across all phases.</returns>
    /// <exception cref="NotSupportedException">A missing certificate, finite bound or work limit prevents publication.</exception>
    internal static ModelGltfHierarchyProof Analyze(ModelDocument source, ModelGltfCoordinateResult coordinates,
        ModelGltfLayerPlan layers, ModelGltfDrawPlan draw, ModelGltfGrannySrtPlan granny,
        ModelConvertOptions options, CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        if (!coordinates.IsSupported || !layers.IsSupported || !draw.IsSupported)
            throw new NotSupportedException("Hierarchy certification requires supported coordinate and draw selection.");
        if (source.Nodes.Count > SceneHierarchyArithmeticCertificate.MaximumNodes)
            throw new NotSupportedException("GLB hierarchy certification exceeds 65,536 source nodes.");
        var selected = Selected(source, layers, token);
        var indices = selected.Order().ToArray();
        var phaseCount = (long)source.Animations.Count + 1;
        if (phaseCount > MaximumNodePhaseVisits || phaseCount * indices.Length > MaximumNodePhaseVisits)
            throw new NotSupportedException("GLB hierarchy certification exceeds 1,048,576 node-phase visits.");
        var parents = Parents(source, layers, selected, token);
        var compact = new Dictionary<int, int>(indices.Length);
        for (var index = 0; index < indices.Length; index++) compact.Add(indices[index], index);
        var rest = new SceneHierarchyConversionNode[indices.Length];
        for (var index = 0; index < indices.Length; index++)
        {
            token.ThrowIfCancellationRequested();
            var original = indices[index];
            var node = source.Nodes[original];
            if (node.Billboard is not null || node.Presentation is not null)
                throw new NotSupportedException("Native hierarchy presentation extensions require separate transform evidence.");
            rest[index] = ModelGltfHierarchyLocals.Rest(node, granny.Recipes.GetValueOrDefault(original),
                parents[original] is { } parent ? compact[parent] : null, token);
        }
        var bounds = GeometryBounds(source, draw, indices, token);
        ValidateClips(source, selected, granny, token);
        var output = ModelGltfHierarchyLocals.Output(coordinates, token);
        var matrixErrors = new double[indices.Length];
        var positionErrors = new double[indices.Length];
        var tracksByClip = granny.Tracks.ToLookup(static track => track.AnimationIndex);
        Accumulate(bounds, rest, output, matrixErrors, positionErrors, token);
        for (var clip = 0; clip < source.Animations.Count; clip++)
        {
            token.ThrowIfCancellationRequested();
            var nodes = (SceneHierarchyConversionNode[])rest.Clone();
            foreach (var track in tracksByClip[clip])
            {
                token.ThrowIfCancellationRequested();
                if (!compact.TryGetValue(track.Source.NodeIndex, out var index)) continue;
                var local = track.Destination;
                nodes[index] = new SceneHierarchyConversionNode(rest[index].ParentIndex,
                    local.SourceRuntimeLocalEnvelope, local.CompleteAbsoluteLocalError,
                    [local.ChildRuntimeEnvelope, local.ParentRuntimeEnvelope], SceneWorldComposition.Granny1Pc53);
            }
            Accumulate(bounds, nodes, output, matrixErrors, positionErrors, token);
        }
        var limit = .0005 * options.Scale;
        for (var index = 0; index < positionErrors.Length; index++)
            if (!double.IsFinite(positionErrors[index]) || positionErrors[index] > limit)
                throw new NotSupportedException(string.Create(CultureInfo.InvariantCulture,
                    $"Node {indices[index]} exceeds the complete rigid output-position allowance: {positionErrors[index]:R} > {limit:R}."));
        return new ModelGltfHierarchyProof(indices, matrixErrors, positionErrors, (int)phaseCount);
    }

    /// <summary>Reports separate matrix and rigid-position scopes under the explicitly named runtime arithmetic.</summary>
    /// <param name="options">The scale used for the existing position limit.</param>
    /// <param name="token">Cancels row generation.</param>
    /// <returns>Original node identities and independently bounded feature rows.</returns>
    internal IEnumerable<ModelFidelityRow> Rows(ModelConvertOptions options, CancellationToken token)
    {
        for (var index = 0; index < _sourceIndices.Length; index++)
        {
            token.ThrowIfCancellationRequested();
            var target = new SceneElementRef(SceneElementKind.Node, _sourceIndices[index]);
            yield return new ModelFidelityRow(target, "transform/world-composition", ModelFidelityOutcome.Approximated,
                "node.world-composition-bounded",
                $"Rest and all {PhaseCount - 1} clips use {ModelGltfTrsDestinationCertificate.RuntimeProfile}. Complete source/local errors, actual helper multiplication, parent propagation and the output root are included. Matrix-only nodes without transform channels retain their stored matrices. This is not arbitrary-viewer, blending, skinning, normal or pixel equivalence.",
                new ModelFidelityBounds("complete output-space world matrix component error", "component units",
                    _matrixErrors[index], _matrixErrors[index]));
            yield return new ModelFidelityRow(target, "transform/rigid-world-positions", ModelFidelityOutcome.Approximated,
                "node.rigid-world-positions-bounded",
                "Selected unlit rigid vertices and node origins include complete hierarchy error and source/destination binary32 point arithmetic, with arbitrary association, fused subsets and optional FTZ/DAZ. Source points are transformed in document space before ideal output conversion. All phases are covered; skinning, morphs, normals and arbitrary engine vertex kernels are excluded.",
                new ModelFidelityBounds("complete rigid output-position displacement", "output-coordinate units",
                    .0005 * options.Scale, _positionErrors[index]));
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
                if (result.Add(root)) pending.Push(root);
            }
        while (pending.TryPop(out var node))
        {
            token.ThrowIfCancellationRequested();
            if ((uint)node >= source.Nodes.Count) throw new InvalidDataException("A retained scene node is out of range.");
            foreach (var child in layers.Nodes[node].Children)
                if (result.Add(child)) pending.Push(child);
        }
        return result;
    }

    /// <summary>Requires retained nodes to keep their original parent, including ancestors preserved solely for transforms.</summary>
    private static int?[] Parents(ModelDocument source, ModelGltfLayerPlan layers, IReadOnlySet<int> selected,
        CancellationToken token)
    {
        var original = new int?[source.Nodes.Count];
        var retained = new int?[source.Nodes.Count];
        for (var index = 0; index < source.Nodes.Count; index++)
        {
            token.ThrowIfCancellationRequested();
            foreach (var child in source.Nodes[index].Children) original[child] = index;
            if (selected.Contains(index))
                foreach (var child in layers.Nodes[index].Children) retained[child] = index;
        }
        foreach (var index in selected)
            if (original[index] != retained[index])
                throw new NotSupportedException("Selected hierarchy reparenting requires a separate source/destination topology certificate.");
        return retained;
    }

    /// <summary>Scans selected rigid vertices once and includes their origins in bounded per-node boxes.</summary>
    /// <remarks>Subsequent phases certify the complete box, avoiding per-vertex matrix allocations.</remarks>
    private static (Vector3 Minimum, Vector3 Maximum)[] GeometryBounds(ModelDocument source, ModelGltfDrawPlan draw,
        int[] indices, CancellationToken token)
    {
        var result = new (Vector3 Minimum, Vector3 Maximum)[indices.Length];
        long visits = 0;
        for (var index = 0; index < indices.Length; index++)
        {
            token.ThrowIfCancellationRequested();
            var original = indices[index];
            if (draw.NodeMeshIndices[original] is null || source.Nodes[original].MeshIndex is not { } mesh) continue;
            if (source.Nodes[original].SkinIndex is not null)
                throw new NotSupportedException("Native GLB hierarchy skinning still requires complete palette and weighted-vertex evidence.");
            foreach (var primitiveIndex in draw.KeptPrimitiveIndices[mesh])
            {
                var primitive = source.Meshes[mesh].Primitives[primitiveIndex];
                if (primitive.SkinInfluences is not null || primitive.MorphTargets.Count != 0)
                    throw new NotSupportedException("Native GLB hierarchy deformation requires separate skin and morph position bounds.");
                if (primitive.MaterialIndex is not { } material || !source.Materials[material].Unlit)
                    throw new NotSupportedException("Lit native GLB hierarchy requires complete normal and tangent transport bounds.");
                foreach (var vertex in primitive.Vertices)
                {
                    token.ThrowIfCancellationRequested();
                    if (++visits > MaximumVertexVisits)
                        throw new NotSupportedException("GLB hierarchy geometry scanning exceeds 33,554,432 vertex visits.");
                    result[index].Minimum = Vector3.Min(result[index].Minimum, vertex.Position);
                    result[index].Maximum = Vector3.Max(result[index].Maximum, vertex.Position);
                }
            }
        }
        return result;
    }

    /// <summary>Requires a complete local certificate for every selected animated transform in every original clip.</summary>
    private static void ValidateClips(ModelDocument source, IReadOnlySet<int> selected, ModelGltfGrannySrtPlan granny,
        CancellationToken token)
    {
        var completed = granny.Tracks.Select(static track => (track.AnimationIndex, track.TrackIndex)).ToHashSet();
        for (var index = 0; index < source.Animations.Count; index++)
        {
            token.ThrowIfCancellationRequested();
            var clip = source.Animations[index];
            if (clip.TransformTracks.Any(track => selected.Contains(track.NodeIndex) && track.State != SceneAnimationChannelState.NotDriven) ||
                clip.EulerRotationTracks.Any(track => selected.Contains(track.NodeIndex)) ||
                clip.TransformBases.Any(basis => selected.Contains(basis.NodeIndex)) ||
                clip.MorphTracks.Any(track => selected.Contains(track.NodeIndex)) ||
                clip.MorphTargetTracks.Any(track => selected.Contains(track.NodeIndex)))
                throw new NotSupportedException("Native GLB hierarchy requires local certificates for component, Euler, basis and morph animation before those clips can be published.");
            for (var track = 0; track < clip.MatrixTracks.Count; track++)
            {
                if (!selected.Contains(clip.MatrixTracks[track].NodeIndex)) continue;
                if (clip.MatrixTracks[track].GrannySrt is null || !completed.Contains((index, track)))
                    throw new NotSupportedException("A selected matrix channel has no complete retained GLB local certificate.");
            }
        }
    }

    /// <summary>Propagates one phase and encloses every position in each selected rigid box.</summary>
    private static void Accumulate((Vector3 Minimum, Vector3 Maximum)[] bounds,
        SceneHierarchyConversionNode[] nodes, SceneHierarchyOutputTransform output, double[] matrixErrors,
        double[] positionErrors, CancellationToken token)
    {
        var proof = SceneHierarchyArithmeticCertificate.Enclose(nodes, output, token);
        for (var index = 0; index < nodes.Length; index++)
        {
            token.ThrowIfCancellationRequested();
            matrixErrors[index] = Math.Max(matrixErrors[index], proof[index].MaximumAbsoluteComponentError);
            positionErrors[index] = Math.Max(positionErrors[index],
                SceneHierarchyPositionCertificate.EncloseBox(proof[index], bounds[index].Minimum,
                    bounds[index].Maximum, output, token).MaximumEuclideanDisplacement);
        }
    }
}
