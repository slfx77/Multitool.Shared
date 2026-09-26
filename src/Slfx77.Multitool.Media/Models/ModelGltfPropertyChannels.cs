// SPDX-License-Identifier: 0BSD
using System.Globalization;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Models.Export;
using Interval = Slfx77.Multitool.Media.Models.ModelGltfQuaternionInterval;

namespace Slfx77.Multitool.Media.Models;

/// <summary>Admits ordinary animated material factors and packs independently timed color and alpha into one pointer.</summary>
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
    /// <returns>One conversion or refusal row for each original target group.</returns>
    internal static IEnumerable<ModelFidelityRow> Plan(ModelDocument source, SceneAnimation clip, int clipIndex,
        ModelGltfDrawPlan draw, IReadOnlyDictionary<int, ModelGltfMaterialPlan> materials,
        ModelGltfSplineBudget budget, List<string> limitations, CancellationToken token)
    {
        for (var index = 0; index < clip.PropertyTracks.Count; index++)
        {
            token.ThrowIfCancellationRequested();
            var curve = clip.PropertyTracks[index].Curve;
            if (curve.Spline is null && !ModelGltfSourceCurves.IsSource(curve.Interpolation)) continue;
            yield return CurveRow(curve, clipIndex, index, limitations, token);
        }
        foreach (var group in Groups(clip, token))
        {
            var feature = "animation/property-targets/" + group[0].Target.Index.ToString(CultureInfo.InvariantCulture);
            var target = new SceneElementRef(SceneElementKind.Animation, clipIndex);
            ModelFidelityRow row;
            try
            {
                var curve = Build(source, clip, group, draw, materials, token, out var bytes, out var error);
                budget.Reserve(curve.Times.Count);
                budget.ReserveMorphBytes(bytes);
                row = new(target, feature, ModelFidelityOutcome.Converted, "animation.material-pointer",
                    "Independent color and alpha curves become one required KHR_animation_pointer RGBA channel. " +
                    "Original material identity and rest components survive resource compaction. Source curve and clock declarations remain metadata. " +
                    "Curve/clock conversion and union-knot packing each reserve 0.0000005 absolute component error. " +
                    "The emitted curve is continuously bounded within the material factor domain.",
                    new("additional property-vector packing component error", "component", ModelGltfPropertyCurves.StageAllowance, error));
            }
            catch (Exception exception) when (exception is NotSupportedException or ArithmeticException or InvalidDataException)
            {
                limitations.Add(exception.Message);
                row = new(target, feature, ModelFidelityOutcome.Degraded, "animation.property-unsupported", exception.Message);
            }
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
            return new(target, feature, error > 0 ? ModelFidelityOutcome.Approximated : ModelFidelityOutcome.Converted,
                "animation.property-curve-lowered", "Numeric source tangents or B-spline spans become standard component keys. " +
                "The continuous conversion bound includes Float32 values and derivatives; any composed clock shares the remaining allowance.",
                new("property curve-conversion absolute component error", "component", ModelGltfPropertyCurves.StageAllowance, error));
        }
        catch (Exception exception) when (exception is NotSupportedException or ArithmeticException or InvalidDataException)
        {
            limitations.Add(exception.Message);
            return new(target, feature, ModelFidelityOutcome.Degraded, "animation.property-curve-unsupported", exception.Message);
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
                var curve = Build(plan.Document, clip, group, plan.Draw, plan.Materials, token, out var bytes, out _);
                budget.Reserve(curve.Times.Count);
                budget.ReserveMorphBytes(bytes);
                result.Add(new(index, plan.Draw.MaterialMap[group[0].Target.Index], curve));
            }
        }
        return result.AsReadOnly();
    }

    /// <summary>Groups by exact material identity in first-occurrence order; unsupported node/layer kinds remain blocking.</summary>
    private static Dictionary<int, List<ScenePropertyTrack>>.ValueCollection Groups(SceneAnimation clip, CancellationToken token)
    {
        var result = new Dictionary<int, List<ScenePropertyTrack>>();
        foreach (var track in clip.PropertyTracks)
        {
            token.ThrowIfCancellationRequested();
            if (!result.TryGetValue(track.Target.Index, out var group)) result.Add(track.Target.Index, group = []);
            group.Add(track);
        }
        return result.Values;
    }

    /// <summary>Uses shared numeric conversion, composed clocks and certified packing for one complete RGBA target.</summary>
    /// <param name="source">Original source material defaults.</param>
    /// <param name="clip">Original clip timing.</param>
    /// <param name="group">Color and alpha drivers for one material.</param>
    /// <param name="draw">Exact selected material mapping.</param>
    /// <param name="materials">Static material preparation decisions.</param>
    /// <param name="token">Cancels preparation and certification.</param>
    /// <param name="workingBytes">Conservative numeric preparation and output payload.</param>
    /// <param name="maximumError">Continuous packing error, separate from the curve/clock bound.</param>
    /// <returns>One complete numeric RGBA sampler.</returns>
    private static ModelGltfNumericCurve Build(ModelDocument source, SceneAnimation clip, List<ScenePropertyTrack> group,
        ModelGltfDrawPlan draw, IReadOnlyDictionary<int, ModelGltfMaterialPlan> materials, CancellationToken token,
        out long workingBytes, out double maximumError)
    {
        foreach (var track in group)
        {
            token.ThrowIfCancellationRequested();
            if (track.Target.Kind is not (ScenePropertyKind.MaterialBaseColor or ScenePropertyKind.MaterialAlpha))
                throw new NotSupportedException("This property requires additional GLB pointer or rendering-extension lowering: " + track.Target.Kind);
        }
        var index = group[0].Target.Index;
        if (draw.MaterialMap[index] < 0 || !materials.TryGetValue(index, out var material))
            throw new NotSupportedException("An animated material is omitted from the selected draw domain; its property channels cannot be silently dropped.");
        var rest = source.Materials[index];
        if (rest.Source is not null || rest.RenderState is not null || material.BlendPlan is not null ||
            material.PortableMaterial.BaseColor != rest.BaseColor)
            throw new NotSupportedException("Source-backed, raster-declared or converted material factors require a verified dynamic conversion before property export.");
        var components = new List<ModelGltfNumericComponent>(4);
        var clocked = ModelGltfClockLowering.HasClock(clip, token);
        var window = clocked ? ModelGltfClockLowering.Window(clip, token) : default;
        long preparationBytes = 0;
        foreach (var track in group)
        {
            var curve = ModelGltfPropertyCurves.Lower(track.Curve, clip.DurationSeconds, token);
            if (track.Curve.State == SceneAnimationChannelState.Keyed && (clip.Clock is not null || track.Clock is not null))
                curve = ModelGltfClockLowering.RetimeProperty(curve, clip, track, window, token);
            preparationBytes = checked(preparationBytes + 32L * (curve.Times.Count + curve.Values.Count));
            if (preparationBytes > ModelGltfMorphTargetChannels.MaximumWorkingBytes / 2)
                throw new NotSupportedException("Property conversion exceeds its bounded numeric preparation payload.");
            var start = track.Target.Kind == ScenePropertyKind.MaterialAlpha ? 3 : 0;
            for (var component = 0; component < curve.Width; component++)
                components.Add(new(curve, component, start + component));
        }
        var packed = ModelGltfNumericPacking.Build(components, 4,
            [rest.BaseColor.X, rest.BaseColor.Y, rest.BaseColor.Z, rest.BaseColor.W], true, token,
            out _, out workingBytes, out maximumError, maximumKeys: ModelGltfPropertyCurves.MaximumKeys)!;
        workingBytes = checked(workingBytes + preparationBytes);
        if (workingBytes > ModelGltfMorphTargetChannels.MaximumWorkingBytes)
            throw new NotSupportedException("Property packing exceeds the bounded numeric working payload.");
        RequireUnitRange(packed, token);
        return packed;
    }

    /// <summary>Certifies every emitted RGBA value using the convex hull of each polynomial's Bezier controls.</summary>
    /// <remarks>This conservative admission can reject an in-range curve whose control hull extends outside the range.
    /// It never clamps values or accepts finite sample probes as a continuous certificate.</remarks>
    private static void RequireUnitRange(ModelGltfNumericCurve curve, CancellationToken token)
    {
        var cubic = curve.Interpolation == SceneInterpolation.CubicSpline;
        var stride = cubic ? 3 : 1;
        for (var key = 0; key < curve.Times.Count; key++)
        {
            token.ThrowIfCancellationRequested();
            for (var component = 0; component < curve.Width; component++)
            {
                var offset = (key * stride + (cubic ? 1 : 0)) * curve.Width + component;
                var value = curve.Values[offset];
                RequireUnit(Interval.Exact(value));
                if (!cubic || key + 1 == curve.Times.Count) continue;
                var next = offset + 3 * curve.Width;
                var duration = (Interval.Exact(curve.Times[key + 1]) - Interval.Exact(curve.Times[key])) / Interval.Exact(3);
                var outgoing = curve.Values[offset + curve.Width];
                var incoming = curve.Values[next - curve.Width];
                // Exact zero tangents leave endpoint values unchanged, including factor-domain boundaries.
                if (outgoing != 0) RequireUnit(Interval.Exact(value) + duration * Interval.Exact(outgoing));
                if (incoming != 0) RequireUnit(Interval.Exact(curve.Values[next]) - duration * Interval.Exact(incoming));
            }
        }
    }

    /// <summary>Refuses an unproven factor domain instead of relying on a consumer's clamping behavior.</summary>
    private static void RequireUnit(Interval value)
    {
        if (value.Low < 0 || value.High > 1 || !double.IsFinite(value.Low) || !double.IsFinite(value.High))
            throw new NotSupportedException("The complete animated material factor cannot be certified within [0, 1].");
    }
}
