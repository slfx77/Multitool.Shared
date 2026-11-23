// SPDX-License-Identifier: 0BSD

using System.Globalization;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Models.Export;

namespace Slfx77.Multitool.Media.Models;

/// <summary>Lowers independent scalar morph drivers before packing one complete sampler per exact node.</summary>
internal static class ModelGltfMorphTargetChannels
{
    /// <summary>Half the existing normalized component allowance is reserved for packing after clock/curve conversion.</summary>
    internal const double StageAllowance = 0.0000005;

    /// <summary>Bounds retained scalar and packed numeric payload per clip, including copies made by immutable tracks.</summary>
    internal const long MaximumWorkingBytes = 128L * 1024 * 1024;

    /// <summary>Reserves clock partitions, output-key staging and immutable result copies for one scalar conversion.</summary>
    private const long ClockScratchBytes = 34L * 1024 * 1024;

    /// <summary>Prevents tiny source curves from expanding into unbounded Float32 clock partitions.</summary>
    internal const int MaximumScalarClockKeys = ModelGltfClockLowering.MaximumScalarMorphKeys;

    /// <summary>Plans complete node groups without emitting packed arrays or accepting a partially lowered group.</summary>
    /// <param name="source">The structurally validated source and exact node/mesh defaults.</param>
    /// <param name="clip">The original clip with independently clocked scalar tracks.</param>
    /// <param name="clipIndex">Original clip identity used in every fidelity row.</param>
    /// <param name="budget">Document-wide derived key budget.</param>
    /// <param name="limitations">Receives unsupported groups while preserving sibling diagnostics.</param>
    /// <param name="token">Cancels conversion and continuous packing certification.</param>
    /// <returns>One bounded packing decision for each exact target node.</returns>
    internal static IEnumerable<ModelFidelityRow> Plan(ModelDocument source, SceneAnimation clip, int clipIndex,
        ModelGltfSplineBudget budget, List<string> limitations, CancellationToken token)
    {
        for (var index = 0; index < clip.MorphTargetTracks.Count; index++)
        {
            token.ThrowIfCancellationRequested();
            if (clip.MorphTargetTracks[index].Weight.Spline is { } spline)
            {
                yield return PlanSpline(spline, clipIndex, index, limitations, token);
            }
        }

        long retainedBytes = 0;
        foreach (var group in Groups(clip, token))
        {
            token.ThrowIfCancellationRequested();
            ModelFidelityRow row;
            var feature = "animation/morph-target-nodes/" + group[0].NodeIndex.ToString(CultureInfo.InvariantCulture) +
                          "/packing";
            var target = new SceneElementRef(SceneElementKind.Animation, clipIndex);
            try
            {
                var scalars = LowerGroup(clip, group, token);
                var node = source.Nodes[group[0].NodeIndex];
                var mesh = source.Meshes[node.MeshIndex!.Value];
                _ = ModelGltfMorphPacking.Build(group, scalars, mesh.Primitives[0].MorphTargets.Count,
                    node.MorphWeights ?? mesh.MorphWeights, false, token, out var keys, out var bytes, out var error);
                retainedBytes = checked(retainedBytes + bytes);
                if (retainedBytes > MaximumWorkingBytes)
                {
                    throw new NotSupportedException(
                        "Packed scalar morph channels exceed the clip's 128 MiB numeric working budget.");
                }

                budget.Reserve(keys);
                budget.ReserveMorphBytes(bytes);
                row = new ModelFidelityRow(target, feature, ModelFidelityOutcome.Converted,
                    "animation.morph-targets-packed",
                    "Independently timed scalar targets become one complete weights sampler for this exact node. " +
                    "Untouched targets retain node overrides, mesh defaults or zero. Source declarations and target identities remain in metadata. " +
                    "Union knots preserve one-sided derivatives; interval Bezier differences bound added component error. " +
                    "Packing reserves 0.0000005 absolute component error, independently of the 0.0000005 curve/clock allowance.",
                    new ModelFidelityBounds("additional scalar-to-vector packing component error", "weight",
                        StageAllowance, error));
            }
            catch (Exception exception) when (exception is NotSupportedException or ArithmeticException
                                                  or InvalidDataException)
            {
                limitations.Add(exception.Message);
                row = new ModelFidelityRow(target, feature, ModelFidelityOutcome.Degraded,
                    "animation.morph-targets-unrepresentable", exception.Message);
            }

            yield return row;
        }
    }

    /// <summary>Emits ordinary weight tracks after independently lowering every source controller.</summary>
    /// <param name="source">Original node identities and authored rest weights.</param>
    /// <param name="clip">The admitted source clip.</param>
    /// <param name="token">Cancels all allocations and per-group work.</param>
    /// <returns>Complete standard morph channels with stable original node identities.</returns>
    internal static IEnumerable<SceneMorphTrack> Lower(ModelDocument source, SceneAnimation clip,
        CancellationToken token)
    {
        return Lower(source, clip, null, token);
    }

    /// <summary>Packs retained node groups without changing the original clip's shared clock window.</summary>
    /// <param name="source">Original node and mesh defaults.</param>
    /// <param name="clip">Original scalar tracks and timeline declarations.</param>
    /// <param name="layers">Optional static exclusive choices already reported by draw planning.</param>
    /// <param name="token">Cancels grouping and numeric lowering.</param>
    /// <returns>Complete weight channels for retained original nodes.</returns>
    internal static IEnumerable<SceneMorphTrack> Lower(ModelDocument source, SceneAnimation clip,
        ModelGltfLayerPlan? layers, CancellationToken token)
    {
        long retainedBytes = 0;
        foreach (var group in Groups(clip, token))
        {
            token.ThrowIfCancellationRequested();
            if (ModelGltfExclusiveMorphs.Omits(layers, group[0].NodeIndex))
            {
                continue;
            }

            var scalars = LowerGroup(clip, group, token);
            var node = source.Nodes[group[0].NodeIndex];
            var mesh = source.Meshes[node.MeshIndex!.Value];
            var track = ModelGltfMorphPacking.Build(group, scalars, mesh.Primitives[0].MorphTargets.Count,
                node.MorphWeights ?? mesh.MorphWeights, true, token, out _, out var bytes, out _)!;
            retainedBytes = checked(retainedBytes + bytes);
            if (retainedBytes > MaximumWorkingBytes)
            {
                throw new NotSupportedException(
                    "Packed scalar morph channels exceed the clip's 128 MiB numeric working budget.");
            }

            yield return track;
        }
    }

    /// <summary>Retains each source node's stable first-occurrence order without merging shared-mesh instances.</summary>
    /// <param name="clip">The source clip with structurally unique scalar target identities.</param>
    /// <param name="token">Cancels grouping between tracks.</param>
    /// <returns>Owned groups borrowing immutable source tracks, ordered by each node's first occurrence.</returns>
    private static Dictionary<int, List<SceneMorphTargetTrack>>.ValueCollection Groups(SceneAnimation clip,
        CancellationToken token)
    {
        var nodes = new Dictionary<int, List<SceneMorphTargetTrack>>();
        foreach (var track in clip.MorphTargetTracks)
        {
            token.ThrowIfCancellationRequested();
            if (!nodes.TryGetValue(track.NodeIndex, out var group))
            {
                nodes.Add(track.NodeIndex, group = []);
            }

            group.Add(track);
        }

        return nodes.Values;
    }

    /// <summary>Converts scalar curves and clocks before selecting a shared output knot sequence.</summary>
    /// <param name="clip">The containing clip supplying its common clock window.</param>
    /// <param name="group">Independent target drivers for one exact node.</param>
    /// <param name="token">Cancels source conversion and bounded clock expansion.</param>
    /// <returns>Complete scalar output tracks in the group's original order.</returns>
    /// <exception cref="NotSupportedException">A conversion, clock or working-payload limit cannot be preserved.</exception>
    private static List<SceneMorphTrack> LowerGroup(SceneAnimation clip, List<SceneMorphTargetTrack> group,
        CancellationToken token)
    {
        (double Seconds, bool Repeats, bool Commensurate)? window = ModelGltfClockLowering.HasClock(clip, token)
            ? ModelGltfClockLowering.Window(clip, token)
            : null;
        var result = new List<SceneMorphTrack>(group.Count);
        long bytes = 0;
        foreach (var track in group)
        {
            token.ThrowIfCancellationRequested();
            var preparationBytes = Math.Min(MaximumWorkingBytes / 2, MaximumWorkingBytes - bytes - ClockScratchBytes);
            var lowered = LowerScalarWithBudget(track, clip.DurationSeconds, preparationBytes, token);
            if (track.Weight.State == SceneAnimationChannelState.Keyed && window is { } timeline &&
                (clip.Clock is not null || track.Clock is not null))
            {
                lowered = ModelGltfClockLowering.RetimeScalar(lowered, clip, track, timeline, token);
            }

            bytes = checked(bytes + 2L * sizeof(float) * (lowered.Times.Count + (long)lowered.Weights.Count));
            if (bytes > MaximumWorkingBytes / 2)
            {
                throw new NotSupportedException("Scalar morph preparation exceeds its 64 MiB numeric working budget.");
            }

            result.Add(lowered);
        }

        return result;
    }

    /// <summary>Expresses a keyed scalar as a width-one morph curve for the existing numeric tangent/clock machinery.</summary>
    /// <param name="track">Original scalar curve with its target and source declarations.</param>
    /// <returns>A scalar-domain channel; it is never emitted as a complete mesh channel.</returns>
    internal static SceneMorphTrack SourceScalar(SceneMorphTargetTrack track)
    {
        var curve = track.Weight;
        if (curve.State != SceneAnimationChannelState.Keyed || curve.Spline is not null)
        {
            throw new NotSupportedException(
                "A scalar source view requires ordinary keyed data; B-splines use numeric span lowering.");
        }

        return new SceneMorphTrack(track.NodeIndex, 1, curve.Times, curve.Values, curve.Interpolation, track.Clock,
            curve.TbcParameters, curve.TbcEndpoints, track.SourcePolicy);
    }

    /// <summary>Lowers one scalar in source time without applying its containing clip or controller clock.</summary>
    /// <param name="track">An exact scalar target and its immutable source curve.</param>
    /// <param name="duration">Authored clip duration used only for a constant's held output interval.</param>
    /// <param name="token">Cancels tangent conversion and certification.</param>
    /// <returns>A clock-free standard width-one morph channel.</returns>
    internal static SceneMorphTrack LowerScalar(SceneMorphTargetTrack track, float? duration, CancellationToken token)
    {
        return LowerScalarWithBudget(track, duration, MaximumWorkingBytes / 2, token);
    }

    /// <summary>Admits numeric preparation copies against remaining group storage before tangent conversion allocates.</summary>
    /// <param name="track">Exact scalar source curve.</param>
    /// <param name="duration">Authored constant hold duration, when applicable.</param>
    /// <param name="preparationBytes">Available numeric scratch after retained scalars and clock staging.</param>
    /// <param name="token">Cancels source conversion.</param>
    /// <returns>A complete standard scalar channel without its clock.</returns>
    private static SceneMorphTrack LowerScalarWithBudget(SceneMorphTargetTrack track, float? duration,
        long preparationBytes, CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        var curve = track.Weight;
        if (curve.State == SceneAnimationChannelState.Constant)
        {
            return duration is > 0
                ? new SceneMorphTrack(track.NodeIndex, 1, [0, duration.Value],
                    [curve.StaticValue![0], curve.StaticValue[0]], SceneInterpolation.Step)
                : new SceneMorphTrack(track.NodeIndex, 1, [0], [curve.StaticValue![0]], SceneInterpolation.Step);
        }

        if (curve.Spline is { } spline)
        {
            _ = AnalyzeSpline(spline, preparationBytes, token);
            var lowered = ModelGltfBSpline.LowerNumeric(spline, token);
            return new SceneMorphTrack(track.NodeIndex, 1, lowered.Times, lowered.Values, lowered.Interpolation);
        }

        // Reserve source views, normalized tangent arrays and immutable copies before any conversion allocation.
        if (curve.Times.Count > ModelGltfSplineBudget.MaximumKeys ||
            32L * (curve.Times.Count + (long)curve.Values.Count) > preparationBytes)
        {
            throw new NotSupportedException("The source scalar curve exceeds the bounded GLB preparation extent.");
        }

        if (ModelGltfSourceCurves.IsSource(curve.Interpolation) &&
            (!ModelGltfSourceTangentBounds.TryError(curve.Times, curve.Values, 1, curve.Interpolation,
                curve.TbcParameters, curve.TbcEndpoints, false, out var error, out _, token) || error > StageAllowance))
        {
            throw new NotSupportedException(
                "Scalar tangent conversion exceeds the reserved component allowance before packing.");
        }

        return ModelGltfMorphChannels.LowerOne(ModelGltfClockLowering.WithoutClock(SourceScalar(track)), token);
    }

    /// <summary>Reports the original scalar spline's analytic conversion error independently of later packing.</summary>
    /// <param name="spline">Original controls and implicit rational knot domain.</param>
    /// <param name="clipIndex">Exact original clip ordinal.</param>
    /// <param name="trackIndex">Exact individual-target track ordinal.</param>
    /// <param name="limitations">Receives failures without suppressing sibling group diagnostics.</param>
    /// <param name="token">Cancels source-span traversal.</param>
    /// <returns>A bounded conversion decision or explicit refusal.</returns>
    private static ModelFidelityRow PlanSpline(SceneBSplineCurve spline, int clipIndex, int trackIndex,
        List<string> limitations, CancellationToken token)
    {
        var target = new SceneElementRef(SceneElementKind.Animation, clipIndex);
        var feature = "animation/morph-target-tracks/" + trackIndex.ToString(CultureInfo.InvariantCulture) + "/spline";
        try
        {
            var analysis = AnalyzeSpline(spline, MaximumWorkingBytes / 2, token);
            return new ModelFidelityRow(target, feature,
                analysis.Error > 0 ? ModelFidelityOutcome.Approximated : ModelFidelityOutcome.Converted,
                "animation.bspline-converted",
                "Original numeric B-spline spans become STEP, LINEAR or CUBICSPLINE scalar keys. " +
                "The continuous Bernstein bound includes emitted values, derivatives and rational-knot time displacement. " +
                "Source controls and compact encoding remain unchanged; GLB metadata retains the bounded source descriptor. " +
                "Any controller clock shares the remaining conversion allowance before independent target packing.",
                new ModelFidelityBounds("scalar B-spline conversion component error", "weight", StageAllowance,
                    analysis.Error));
        }
        catch (Exception exception) when (exception is NotSupportedException or ArithmeticException
                                              or InvalidDataException)
        {
            limitations.Add(exception.Message);
            return new ModelFidelityRow(target, feature, ModelFidelityOutcome.Degraded,
                "animation.bspline-unrepresentable", exception.Message);
        }
    }

    /// <summary>Admits spline output counts and continuous component error before allocating derived scalar keys.</summary>
    /// <param name="spline">Exact owned source controls.</param>
    /// <param name="preparationBytes">Available scalar conversion scratch after other retained buffers.</param>
    /// <param name="token">Cancels source-span analysis.</param>
    /// <returns>The numeric certificate from the same implementation used for transforms and actual emission.</returns>
    private static (double Error, double Magnitude, int KeyCount) AnalyzeSpline(SceneBSplineCurve spline,
        long preparationBytes, CancellationToken token)
    {
        var count = checked(spline.ControlPointCount - spline.Degree + 1);
        var values = (long)count * spline.ComponentCount * (spline.Degree >= 2 ? 3 : 1);
        if (count > ModelGltfSplineBudget.MaximumKeys || 32L * (count + values) > preparationBytes)
        {
            throw new NotSupportedException("Scalar B-spline expansion exceeds the bounded GLB preparation extent.");
        }

        var analysis = ModelGltfBSpline.AnalyzeNumeric(spline, token);
        if (!double.IsFinite(analysis.Error) || analysis.Error > StageAllowance)
        {
            throw new NotSupportedException(
                "Scalar B-spline conversion exceeds the reserved component allowance before clocks and packing.");
        }

        return analysis;
    }
}
