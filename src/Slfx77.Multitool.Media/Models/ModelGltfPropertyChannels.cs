// SPDX-License-Identifier: 0BSD

using System.Globalization;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Models.Export;

namespace Slfx77.Multitool.Media.Models;

/// <summary>Admits projected material factors and exact texture occurrences through shared numeric pointer channels.</summary>
/// <remarks>Node-visibility tracks are planned and lowered by <see cref="ModelGltfVisibilityChannels" />.</remarks>
internal static class ModelGltfPropertyChannels
{
    /// <summary>Plans each exact material group without accepting dropped or partially emitted properties.</summary>
    /// <param name="source">The original document and rest material factors.</param>
    /// <param name="clip">The original clip.</param>
    /// <param name="clipIndex">The original clip ordinal.</param>
    /// <param name="draw">Original-to-output material identities.</param>
    /// <param name="materials">The material plans before texture preparation.</param>
    /// <param name="budget">Shared document expansion budget.</param>
    /// <param name="limitations">Receives explicit unsupported group reasons.</param>
    /// <param name="token">Cancels grouping, conversion and range certification.</param>
    /// <returns>One conversion or refusal row for each original target group, and the node-visibility rows.</returns>
    internal static IEnumerable<ModelFidelityRow> Plan(ModelDocument source, SceneAnimation clip, int clipIndex,
        ModelGltfDrawPlan draw, IReadOnlyDictionary<int, ModelGltfMaterialPlan> materials,
        ModelGltfSplineBudget budget, List<string> limitations, CancellationToken token)
    {
        for (var index = 0; index < clip.PropertyTracks.Count; index++)
        {
            token.ThrowIfCancellationRequested();
            var curve = clip.PropertyTracks[index].Curve;
            if (curve.Spline is null && !ModelGltfSourceCurves.IsSource(curve.Interpolation))
            {
                continue;
            }

            yield return CurveRow(curve, clipIndex, index, limitations, token);
        }

        foreach (var group in Groups(clip, token))
        {
            if (group[0].Target.Kind == ScenePropertyKind.NodeVisibility)
            {
                continue;
            }

            var groupTarget = ModelGltfPropertyBinding.GroupTarget(group[0].Target);
            var feature = "animation/property-targets/" + groupTarget.Index.ToString(CultureInfo.InvariantCulture) +
                          (groupTarget.Kind == ScenePropertyKind.MaterialBaseColor
                              ? string.Empty
                              : "/" + groupTarget.Kind + "/" +
                                groupTarget.LayerIndex.ToString(CultureInfo.InvariantCulture));
            var target = new SceneElementRef(SceneElementKind.Animation, clipIndex);
            ModelFidelityRow row;
            try
            {
                var curve = Build(source, clip, group, draw, materials, token, out _, out var bytes, out var error,
                    out var visualError, out var visualBound);
                budget.Reserve(curve.Times.Count);
                budget.ReserveMorphBytes(bytes);
                const string description =
                    "Independent property components become a required KHR_animation_pointer channel. " +
                    "Original material/layer identity and rest components survive resource compaction. Source declarations remain metadata. " +
                    "Curve/clock conversion and affine source-factor projection share 0.0000005 absolute component error; " +
                    "union-knot packing reserves another 0.0000005. The emitted polynomial is bounded within the target property domain.";
                row = visualError <= 0
                    ? new ModelFidelityRow(target, feature, ModelFidelityOutcome.Converted,
                        "animation.material-pointer", description,
                        new ModelFidelityBounds(
                            "combined property conversion, clock, affine and packing component error", "component",
                            2 * ModelGltfPropertyCurves.StageAllowance, error))
                    : new ModelFidelityRow(target, feature, ModelFidelityOutcome.Approximated,
                        "animation.material-pointer",
                        description + string.Create(CultureInfo.InvariantCulture,
                            $" Where a driving source clock rounds and no narrower span meets that allowance, the imperceptible time tier draws a smooth affine retime instead of exact held steps (the property tracks' /clock/time rows); after the same projection and packing it adds at most {visualError:R} component error there, and at most {visualBound:R} at the tier's full time bound, which is this row's declared bound."),
                        new ModelFidelityBounds(
                            "combined property conversion, clock, affine and packing component error", "component",
                            Math.Max(2 * ModelGltfPropertyCurves.StageAllowance, visualBound),
                            Math.Max(error, visualError)));
            }
            catch (Exception exception) when (exception is NotSupportedException or ArithmeticException
                                                  or InvalidDataException)
            {
                limitations.Add(exception.Message);
                row = new ModelFidelityRow(target, feature, ModelFidelityOutcome.Degraded,
                    "animation.property-unsupported", exception.Message);
            }

            yield return row;
        }

        foreach (var row in ModelGltfVisibilityChannels.Plan(clip, clipIndex, budget, limitations, token))
        {
            yield return row;
        }
    }

    /// <summary>Reports the original curve's conversion certificate independently of later clocks and vector packing.</summary>
    private static ModelFidelityRow CurveRow(SceneCurve curve, int clipIndex, int trackIndex,
        List<string> limitations, CancellationToken token)
    {
        var target = new SceneElementRef(SceneElementKind.Animation, clipIndex);
        var feature = "animation/property-tracks/" + trackIndex.ToString(CultureInfo.InvariantCulture) + "/curve";
        try
        {
            _ = ModelGltfPropertyCurves.Lower(curve, null, token);
            var error = ModelGltfClockPrecision.Property(curve, token).PriorError;
            return new ModelFidelityRow(target, feature,
                error > 0 ? ModelFidelityOutcome.Approximated : ModelFidelityOutcome.Converted,
                "animation.property-curve-lowered",
                "Numeric source tangents or B-spline spans become standard component keys. " +
                "The continuous conversion bound includes Float32 values and derivatives; any composed clock shares the remaining allowance.",
                new ModelFidelityBounds("property curve-conversion absolute component error", "component",
                    ModelGltfPropertyCurves.StageAllowance, error));
        }
        catch (Exception exception) when (exception is NotSupportedException or ArithmeticException
                                              or InvalidDataException)
        {
            limitations.Add(exception.Message);
            return new ModelFidelityRow(target, feature, ModelFidelityOutcome.Degraded,
                "animation.property-curve-unsupported", exception.Message);
        }
    }

    /// <summary>Emits the same certified numeric payload as planning, preserving original clip indices.</summary>
    /// <param name="plan">The admitted source-bound GLB plan.</param>
    /// <param name="token">Cancels between clips, targets and samples.</param>
    /// <returns>Complete bounded pointer channels, never partially published.</returns>
    internal static IReadOnlyList<ModelGltfPropertyChannel> Lower(ModelGlbPlan plan, CancellationToken token)
    {
        var result = new List<ModelGltfPropertyChannel>();
        var budget = new ModelGltfSplineBudget();
        for (var index = 0; index < plan.Document.Animations.Count; index++)
        {
            var clip = plan.Document.Animations[index];
            foreach (var group in Groups(clip, token))
            {
                if (group[0].Target.Kind == ScenePropertyKind.NodeVisibility)
                {
                    continue;
                }

                var curve = Build(plan.Document, clip, group, plan.Draw, plan.Materials, token, out var binding,
                    out var bytes, out _,
                    out _, out _);
                budget.Reserve(curve.Times.Count);
                budget.ReserveMorphBytes(bytes);
                result.Add(new ModelGltfPropertyChannel(index, plan.Draw.MaterialMap[group[0].Target.Index], binding,
                    curve));
            }
        }

        return result.AsReadOnly();
    }

    /// <summary>Groups by whole property and exact material/layer occurrence, retaining first-occurrence order.</summary>
    private static Dictionary<ScenePropertyTarget, List<ScenePropertyTrack>>.ValueCollection Groups(SceneAnimation clip,
        CancellationToken token)
    {
        var result = new Dictionary<ScenePropertyTarget, List<ScenePropertyTrack>>();
        foreach (var track in clip.PropertyTracks)
        {
            token.ThrowIfCancellationRequested();
            var target = ModelGltfPropertyBinding.GroupTarget(track.Target);
            if (!result.TryGetValue(target, out var group))
            {
                result.Add(target, group = []);
            }

            group.Add(track);
        }

        return result.Values;
    }

    /// <summary>Converts one complete factor or texture transform through source algebra, clocks and numeric packing.</summary>
    /// <param name="source">Original source material identities and defaults.</param>
    /// <param name="clip">Original clip timing.</param>
    /// <param name="group">Drivers of one whole portable property.</param>
    /// <param name="draw">Exact selected material mapping.</param>
    /// <param name="materials">Static material preparation decisions.</param>
    /// <param name="token">Cancels preparation and certification.</param>
    /// <param name="binding">The exact ordinary pointer and its domain.</param>
    /// <param name="workingBytes">Conservative numeric preparation and output payload.</param>
    /// <param name="maximumError">
    ///     Combined conversion, clock, affine projection and packing error over the spans each
    ///     clock admits within the shared allowance.
    /// </param>
    /// <param name="visualError">
    ///     The same combined error over the spans a clock's imperceptible time tier admitted, which
    ///     is not held to the allowance; zero when no tier span exists.
    /// </param>
    /// <param name="visualBound">The same spans' combined error at the tier's full time bound; zero without a tier span.</param>
    /// <returns>One complete numeric sampler retaining untouched property components.</returns>
    private static ModelGltfNumericCurve Build(ModelDocument source, SceneAnimation clip,
        List<ScenePropertyTrack> group,
        ModelGltfDrawPlan draw, IReadOnlyDictionary<int, ModelGltfMaterialPlan> materials, CancellationToken token,
        out ModelGltfPropertyBinding binding, out long workingBytes, out double maximumError, out double visualError,
        out double visualBound)
    {
        var target = ModelGltfPropertyBinding.GroupTarget(group[0].Target);
        if (target.Kind is ScenePropertyKind.NodeVisibility or ScenePropertyKind.MaterialAmbientColor)
        {
            throw new NotSupportedException("This property requires additional GLB extension lowering: " + target.Kind);
        }

        var index = target.Index;
        if (draw.MaterialMap[index] < 0 || !materials.TryGetValue(index, out var material))
        {
            throw new NotSupportedException(
                "An animated material is omitted from the selected draw domain; its property channels cannot be silently dropped.");
        }

        var rest = source.Materials[index];
        var first = group[0];
        var firstProof =
            ModelGltfPropertyMaterialAdmission.Analyze(rest, material, first.Target.Kind, first.Target.LayerIndex,
                token);
        binding = ModelGltfPropertyBinding.Create(target, material.PortableMaterial, firstProof);
        var components = new List<ModelGltfNumericComponent>(binding.Defaults.Count);
        var clocked = ModelGltfClockLowering.HasClock(clip, token);
        var window = clocked ? ModelGltfClockLowering.Window(clip, token) : default;
        long preparationBytes = 0;
        double conversionError = 0, tierError = 0, tierBound = 0;
        foreach (var track in group)
        {
            token.ThrowIfCancellationRequested();
            var proof = ReferenceEquals(track, first)
                ? firstProof
                : ModelGltfPropertyMaterialAdmission.Analyze(rest, material, track.Target.Kind, track.Target.LayerIndex,
                    token);
            var curve = ModelGltfPropertyCurves.Lower(track.Curve, clip.DurationSeconds, token);
            var error = ModelGltfClockPrecision.Property(track.Curve, token).PriorError;
            double trackTier = 0, trackBound = 0;
            if (track.Curve.State == SceneAnimationChannelState.Keyed &&
                (clip.Clock is not null || track.Clock is not null))
            {
                curve = ModelGltfClockLowering.RetimeProperty(curve, clip, track, window, token, out error,
                    out trackTier,
                    out trackBound);
            }

            curve = ModelGltfPropertyAffine.Apply(curve, proof, error, token, out error, out var amplification,
                out var storage);
            conversionError = Math.Max(conversionError, error);
            if (trackTier > 0)
            {
                // Spans a time tier admitted carry their own source error; it takes the same projection and storage
                // rounding, but is reported rather than held to the shared allowance.
                tierError = Math.Max(tierError, ModelGltfPropertyAffine.Project(trackTier, amplification, storage));
                tierBound = Math.Max(tierBound, ModelGltfPropertyAffine.Project(trackBound, amplification, storage));
            }

            preparationBytes = checked(preparationBytes + 32L * (curve.Times.Count + curve.Values.Count));
            if (preparationBytes > ModelGltfMorphTargetChannels.MaximumWorkingBytes / 2)
            {
                throw new NotSupportedException("Property conversion exceeds its bounded numeric preparation payload.");
            }

            var start = ModelGltfPropertyBinding.ComponentOffset(track.Target.Kind);
            for (var component = 0; component < curve.Width; component++)
            {
                components.Add(new ModelGltfNumericComponent(curve, component, start + component));
            }
        }

        var packed = ModelGltfNumericPacking.Build(components, binding.Defaults.Count,
            binding.Defaults, true, token, out _, out workingBytes, out var packingError,
            maximumKeys: ModelGltfPropertyCurves.MaximumKeys)!;
        workingBytes = checked(workingBytes + preparationBytes);
        if (workingBytes > ModelGltfMorphTargetChannels.MaximumWorkingBytes)
        {
            throw new NotSupportedException("Property packing exceeds the bounded numeric working payload.");
        }

        maximumError = conversionError == 0 ? packingError :
            packingError == 0 ? conversionError : Math.BitIncrement(conversionError + packingError);
        if (maximumError > 2 * ModelGltfPropertyCurves.StageAllowance)
        {
            throw new NotSupportedException("The projected property exceeds its combined component-error allowance.");
        }

        visualError = tierError == 0 ? 0 : packingError == 0 ? tierError : Math.BitIncrement(tierError + packingError);
        visualBound = tierBound == 0 ? 0 : packingError == 0 ? tierBound : Math.BitIncrement(tierBound + packingError);
        ModelGltfPropertyRange.Require(packed, binding.Minimum, binding.Maximum, token);
        return packed;
    }
}
