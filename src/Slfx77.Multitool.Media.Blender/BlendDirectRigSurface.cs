// SPDX-License-Identifier: 0BSD

using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Models.Export;
using B = Slfx77.Multitool.Core.Models.Export.SceneClockInterval;

namespace Slfx77.Multitool.Media.Blender;

/// <summary>Compares the original placed vertices against the editable armatures over one shared time window.</summary>
internal sealed class BlendDirectRigSurface
{
    private readonly ScenePoseEvaluator _source;
    private readonly Rig[] _rigs;
    private readonly double _positionLimit;
    private readonly Action<int> _charge;
    private BlendDirectRigWorldBounds? _worlds;

    internal BlendDirectRigSurface(BlendDirectRigSet set, Action<int> charge, BlendExecutableLease? executable,
        CancellationToken token)
        : this(set, charge, executable, null, token) { }

    private BlendDirectRigSurface(BlendDirectRigSet set, Action<int> charge, BlendExecutableLease? executable,
        BlendDirectRigClockBounds? clocks, CancellationToken token)
    {
        ArgumentNullException.ThrowIfNull(set);
        ArgumentNullException.ThrowIfNull(charge);
        token.ThrowIfCancellationRequested();
        _charge = charge;
        _positionLimit = set.OptionScale * BlendFidelityBounds.PositionMaximumMeters;
        var admission = BlendNativeSceneGeometryAdmission.Measure(set.Source, charge, token);
        VertexCount = admission.VertexCount;
        if (VertexCount == 0 || !double.IsFinite(_positionLimit))
        {
            throw new NotSupportedException("Direct armature surface comparison requires placed vertices and a finite position limit.");
        }
        _source = ScenePoseEvaluator.CreateSourceSpace(set.Source, token);
        var skinLanes = BlendSkinLaneLowering.Create(set.Source, token);
        _rigs = new Rig[set.Rigs.Count];
        for (var skin = 0; skin < _rigs.Length; skin++)
        {
            token.ThrowIfCancellationRequested();
            var binding = new BlendDirectRigDestinationBinding(set, skin,
                executable?.Profile ?? BlendInverseProfile.Admitted, charge, token);
            _rigs[skin] = new Rig(binding, new BlendDirectRigEvaluator(binding.Candidate, clocks, token),
                BlendSkinNormalComparison.DirectionMap(binding.MeshWorld));
        }

        for (var nodeIndex = 0; nodeIndex < set.Source.Nodes.Count; nodeIndex++)
        {
            token.ThrowIfCancellationRequested();
            var node = set.Source.Nodes[nodeIndex];
            if (node.MeshIndex is not { } mesh)
            {
                continue;
            }
            if (node.SkinIndex is not { } skin)
            {
                throw new NotSupportedException("Direct armature surface comparison requires a skin on each mesh placement.");
            }
            var primitives = set.Source.Meshes[mesh].Primitives;
            var rig = _rigs[skin];
            for (var index = 0; index < primitives.Count; index++)
            {
                var primitive = primitives[index];
                var lanes = skinLanes.Primitive(mesh, index)!;
                var weights = BlendNativeSkinWeights.Prepare(lanes.Source, lanes.Emitted, primitive.Vertices.Count,
                    rig.Evaluator.JointCount, token, charge);
                rig.Placements.Add(new Placement(nodeIndex, index, primitive, weights));
            }
        }
    }

    internal int VertexCount { get; }

    /// <summary>Runs the complete original scene through the scheduler with one shared work budget per slice.</summary>
    internal static Task<IReadOnlyList<BlendNativeSceneGeometryPhase>> AnalyzeAsync(BlendDirectRigSet set,
        CancellationToken token)
        => AnalyzeAsync(set, null, token);

    /// <summary>A caller pinning the measured Blender executable through import can use its known inverse operations.</summary>
    internal static Task<IReadOnlyList<BlendNativeSceneGeometryPhase>> AnalyzeAsync(BlendDirectRigSet set,
        BlendExecutableLease? executable, CancellationToken token)
        => AnalyzeAsync(set, executable, null, token);

    /// <summary>Optionally observes every native node on the same complete accepted surface windows.</summary>
    internal static Task<IReadOnlyList<BlendNativeSceneGeometryPhase>> AnalyzeAsync(BlendDirectRigSet set,
        BlendExecutableLease? executable, BlendDirectRigWorldBounds? worlds, CancellationToken token)
        => AnalyzeAsync(set, executable, worlds, null, token);

    /// <summary>Retains a caller's cumulative query charge across alternative candidates under one writer deadline.</summary>
    internal static Task<IReadOnlyList<BlendNativeSceneGeometryPhase>> AnalyzeAsync(BlendDirectRigSet set,
        BlendExecutableLease? executable, BlendDirectRigWorldBounds? worlds, Action<int>? chargeQueries,
        CancellationToken token)
    {
        ArgumentNullException.ThrowIfNull(set);
        return BlendNativePreparationBatches.RunAsync(batches =>
        {
            var surface = Prepare(set, batches, executable, null, 0, 0);
            surface._worlds = worlds;
            surface.PrepareVertexCoverage(batches.Token);
            return BlendDirectRigCoverage.Analyze(set.Source, surface.TryMeasure,
                BlendDirectRigCoverage.MaximumQueries, count =>
                {
                    chargeQueries?.Invoke(count);
                    batches.Charge(count);
                }, batches.Token);
        }, token);
    }

    private void PrepareVertexCoverage(CancellationToken token)
    {
        var remaining = BlendDirectRigVertexCoverage.MaximumEntriesPerTraversal;
        foreach (var rig in _rigs)
        {
            foreach (var placement in rig.Placements)
            {
                token.ThrowIfCancellationRequested();
                if (remaining == 0)
                {
                    return;
                }
                var capacity = Math.Min(remaining, placement.Primitive.Vertices.Count);
                if (capacity != 0)
                {
                    placement.Coverage = new BlendDirectRigVertexCoverage(capacity);
                    remaining -= capacity;
                }
            }
        }
    }

    /// <summary>Checks a bounded window of one clip without spending the rest of the export budget on other poses.</summary>
    internal static Task<BlendNativeSceneGeometryPhase?> MeasureWindowAsync(BlendDirectRigSet set,
        BlendExecutableLease executable, int clip, float first, float last, CancellationToken token)
    {
        ArgumentNullException.ThrowIfNull(set);
        ArgumentNullException.ThrowIfNull(executable);
        if ((uint)clip >= (uint)set.Source.Animations.Count)
        {
            throw new ArgumentOutOfRangeException(nameof(clip));
        }
        var duration = BlendAnimationAdmission.Duration(set.Source.Animations[clip], token);
        if (!float.IsFinite(first) || !float.IsFinite(last) || first < 0 || last < first || last > duration)
        {
            throw new ArgumentOutOfRangeException(nameof(first), "The window must lie inside the original clip.");
        }
        return BlendNativePreparationBatches.RunAsync(batches =>
            Prepare(set, batches, executable, clip, first, last).TryMeasure(clip, first, last, batches.Token), token);
    }

    private static BlendDirectRigSurface Prepare(BlendDirectRigSet set, BlendNativePreparationBatches batches,
        BlendExecutableLease? executable, int? clip, float first, float last)
    {
        // The retained worker owns preparation throughout; its cancellation token also retires the native process.
        var clocks = executable?.Runtime.Version == BlendRuntimeQualification.MeasuredVersion &&
                     set.NativeEnvironment is { } environment
            ? BlendDirectRigClockBounds.MeasureAsync(set, environment, executable, clip, first, last, batches.Token)
                .GetAwaiter().GetResult()
            : null;
        return new BlendDirectRigSurface(set, batches.Charge, executable, clocks, batches.Token);
    }

    /// <summary>Returns bounds only after every placed vertex and its authored normal pass in this window.</summary>
    internal BlendNativeSceneGeometryPhase? TryMeasure(int? clip, float first, float last, CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        try
        {
            return Measure(clip, first, last, token);
        }
        catch (NotSupportedException error) when (first < last && !SceneBoundResourceFailure.IsResourceFailure(error))
        {
            return null;
        }
        catch (ArithmeticException error) when (first < last && error is not OverflowException)
        {
            return null;
        }
    }

    private BlendNativeSceneGeometryPhase? Measure(int? clip, float first, float last, CancellationToken token)
    {
        var original = SceneSourcePoseBounds.Enclose(_source, clip, first, last, null,
            SceneSourcePoseBounds.MaximumWorkItems, _charge, token);
        var position = 0d;
        var angle = 0d;
        var amplitude = 0d;
        Span<B> differences = stackalloc B[3];
        var windows = _worlds is null ? null : new List<BlendDirectRigDestinationWindow>(_rigs.Length);
        foreach (var rig in _rigs)
        {
            _charge(rig.Evaluator.JointCount);
            var window = clip.HasValue
                ? rig.Binding.Enclose(rig.Evaluator, clip.Value, first, last, token)
                : rig.Binding.EncloseRest(rig.Evaluator, token);
            windows?.Add(window);
            var palette = original.SkinMatrices[rig.Binding.Candidate.SkinIndex];
            SceneGranny2SkinMotion? motion = null;
            var attemptedMotion = false;
            foreach (var placement in rig.Placements)
            {
                var primitive = placement.Primitive;
                // Keep point diagnostics in source order. For subdivisions, try the vertex
                // that failed on the preceding window again with the new pose and palette.
                var preferredVertex = first < last ? placement.RejectedVertex : -1;
                for (var visit = 0; visit < primitive.Vertices.Count; visit++)
                {
                    token.ThrowIfCancellationRequested();
                    _charge(1);
                    var vertex = BlendNativeSkinGeometry.VertexAtVisit(visit, preferredVertex);
                    if (clip.HasValue && placement.Coverage is { } coverage &&
                        coverage.TryGet(clip.Value, vertex, first, last, out var covered))
                    {
                        position = Math.Max(position, covered.Position);
                        angle = Math.Max(angle, covered.Angle);
                        amplitude = Math.Max(amplitude, covered.Amplitude);
                        continue;
                    }
                    var point = primitive.Vertices[vertex].Position;
                    var distance = BlendNativeSkinPositionBounds.EncloseForAdmission(placement.Weights, vertex, point,
                        point, palette, window.Palette, rig.Binding.Output.IdealSourceTransform, rig.Binding.MeshWorld,
                        differences, _positionLimit, out _, token, original, rig.Binding.Candidate.SkinIndex, _charge);
                    if (distance > _positionLimit && window.RootComponentPalettes(_charge, token) is { Count: > 0 } images)
                    {
                        var acrossImages = 0d;
                        foreach (var image in images)
                        {
                            acrossImages = Math.Max(acrossImages, BlendNativeSkinPositionBounds.EncloseForAdmission(
                                placement.Weights, vertex, point, point, palette, image, rig.Binding.Output.IdealSourceTransform,
                                rig.Binding.MeshWorld, differences, _positionLimit, out _, token, original,
                                rig.Binding.Candidate.SkinIndex, _charge));
                        }
                        distance = Math.Min(distance, acrossImages);
                    }
                    if (distance > _positionLimit && first < last)
                    {
                        if (!attemptedMotion)
                        {
                            motion = BlendDirectRigMotion.TryPrepare(window, original, _charge, token);
                            attemptedMotion = true;
                        }
                        if (motion is not null)
                        {
                            _charge(3);
                            distance = BlendDirectRigMotion.Refine(motion, original, rig.Binding.Candidate.SkinIndex,
                                placement.Weights, vertex, point, distance, token);
                        }
                    }
                    if (!double.IsFinite(distance) || distance > _positionLimit)
                    {
                        if (first == last)
                        {
                            throw new NotSupportedException(FormattableString.Invariant(
                                $"{placement.Describe(vertex, clip, first)} position bound {distance:R} exceeds {_positionLimit:R} m."));
                        }
                        placement.RememberRejection(vertex);
                        return null;
                    }
                    var normal = BlendSkinNormalComparison.Enclose(primitive, vertex, palette, window.Palette,
                        rig.Binding.Output.IdealSourceTransform, rig.NormalOutput, token);
                    var lengthChange = (normal.SourceDocumentLength - B.Exact(1)).Magnitude();
                    if (normal.BothZero || !double.IsFinite(lengthChange) || !double.IsFinite(normal.MaximumErrorDegrees) ||
                        normal.MaximumErrorDegrees > BlendFidelityBounds.AngleMaximumDegrees)
                    {
                        if (first == last)
                        {
                            throw new NotSupportedException(FormattableString.Invariant(
                                $"{placement.Describe(vertex, clip, first)} normal direction is unqualified ({normal.MaximumErrorDegrees:R} degrees, stored-zero pair {normal.BothZero})."));
                        }
                        placement.RememberRejection(vertex);
                        return null;
                    }
                    position = Math.Max(position, distance);
                    angle = Math.Max(angle, normal.MaximumErrorDegrees);
                    amplitude = Math.Max(amplitude, lengthChange);
                    if (clip.HasValue)
                    {
                        placement.Coverage?.Remember(clip.Value, vertex, first, last,
                            new BlendDirectRigVertexCoverage.Bounds(distance, normal.MaximumErrorDegrees, lengthChange));
                    }
                }
            }
        }
        token.ThrowIfCancellationRequested();
        if (windows is not null)
        {
            _worlds!.Include(original, windows, token);
        }
        return new BlendNativeSceneGeometryPhase(clip, VertexCount, position, angle, amplitude, 0);
    }

    private sealed record Rig(BlendDirectRigDestinationBinding Binding, BlendDirectRigEvaluator Evaluator,
        SceneAffineMatrixEnvelope NormalOutput)
    {
        internal List<Placement> Placements { get; } = [];
    }

    private sealed class Placement(int node, int primitiveIndex, ScenePrimitive primitive, BlendNativeSkinWeights weights)
    {
        private int _rejectedVertex = -1;
        internal ScenePrimitive Primitive { get; } = primitive;
        internal BlendNativeSkinWeights Weights { get; } = weights;
        internal BlendDirectRigVertexCoverage? Coverage { get; set; }
        internal int RejectedVertex => Volatile.Read(ref _rejectedVertex);
        internal void RememberRejection(int vertex) => Volatile.Write(ref _rejectedVertex, vertex);

        internal string Describe(int vertex, int? clip, float time)
        {
            var phase = clip.HasValue ? FormattableString.Invariant($"clip {clip} at {time:R} s") : "rest";
            return FormattableString.Invariant($"Direct node {node}, primitive {primitiveIndex}, vertex {vertex}, {phase}");
        }
    }
}
