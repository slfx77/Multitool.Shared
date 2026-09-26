// SPDX-License-Identifier: 0BSD
using System.Globalization;
using System.Text.Json.Nodes;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Models.Export;

namespace Slfx77.Multitool.Media.Models;

/// <summary>Lowers declared clip and track clocks into standard glTF keys over one output window per clip.</summary>
/// <remarks>The stage runs after each channel's own lowering, so it only retimes LINEAR, STEP and CUBICSPLINE keys.
/// A track is sampled at T(C(tau)): the clip clock C first, then the track clock T, as <see cref="ScenePoseEvaluator"/>
/// does. The composed map is enumerated as admitted affine pieces (<see cref="ModelGltfClockMap"/>). Keys are inserted at
/// piece boundaries from the channel's own curve, authored keys inside a piece are moved to their mapped output
/// times, CUBICSPLINE tangents are scaled by the clock rate and swapped where time runs backwards, and adjacent pieces
/// share a key where they meet continuously. glTF times must increase strictly, so at a Loop wrap the ending piece's
/// last key moves one Float32 step earlier. Emitted key displacement has an independent ULP bound. Affine clock
/// rounding is admitted only with an analytic channel-value certificate in output meters, degrees or normalized
/// component ratio, including any earlier certified curve conversion. Other spans subdivide or become exact held
/// runs on the Float32 output lattice. STEP transitions use exact source-key indices. A repeating cycle beyond the window is metadata,
/// because glTF has no repeat setting. The source document, its keys and its clocks are never modified.</remarks>
internal static class ModelGltfClockLowering
{
    /// <summary>The accepted displacement of an emitted key time from its exact mapped instant, in ulp of the emitted time.</summary>
    internal const double MaximumKeyTimeErrorUlp = 2;
    /// <summary>Bounds scalar morph clock pieces and keys before allocation, reserving bounded scratch for later packing.</summary>
    internal const int MaximumScalarMorphKeys = 65_536;
    private const int MaximumRepetitions = 64;
    private const double CommensurateTolerance = 1e-6;
    private const double UnitTolerance = 1e-6;

    /// <summary>Finds clip, transform, Euler, morph or property clocks; matrix-track clocks are not lowered here.</summary>
    /// <param name="clip">The source clip.</param>
    /// <param name="token">Cancels track traversal.</param>
    /// <returns>Whether this stage has a clock to lower or to retain as metadata.</returns>
    internal static bool HasClock(SceneAnimation clip, CancellationToken token)
    {
        if (clip.Clock is not null) return true;
        foreach (var track in clip.TransformTracks)
        {
            token.ThrowIfCancellationRequested();
            if (track.Clock is not null) return true;
        }
        foreach (var track in clip.EulerRotationTracks)
        {
            token.ThrowIfCancellationRequested();
            if (track.Clock is not null) return true;
        }
        foreach (var track in clip.MorphTracks)
        {
            token.ThrowIfCancellationRequested();
            if (track.Clock is not null) return true;
        }
        foreach (var track in clip.MorphTargetTracks)
        {
            token.ThrowIfCancellationRequested();
            if (track.Clock is not null) return true;
        }
        foreach (var track in clip.PropertyTracks)
        {
            token.ThrowIfCancellationRequested();
            if (track.Clock is not null) return true;
        }
        return false;
    }

    /// <summary>Chooses the clip's output window: one clip-clock period, or a common window for per-track clocks.</summary>
    /// <param name="clip">The source clip with at least one clock.</param>
    /// <param name="token">Cancels track traversal.</param>
    /// <returns>The window in seconds, whether any lowered clock repeats, and whether every repeating period divides the window.</returns>
    /// <remarks>With a clip clock the window is its <see cref="ModelGltfClockMap.Extent"/>, and nested track clocks repeat
    /// with it. Without one, keyed tracks contribute their clock extent or, when unclocked, their last key time; the
    /// window is the smallest multiple (up to 64) of the longest repeating period that covers every extent and that
    /// each repeating period divides to within one part in a million, otherwise the longest extent.</remarks>
    internal static (double Seconds, bool Repeats, bool Commensurate) Window(SceneAnimation clip, CancellationToken token)
    {
        if (clip.Clock is { } clipClock) return (ModelGltfClockMap.Extent(clipClock), ModelGltfClockMap.Repeats(clipClock), true);
        double extent = 0;
        var periods = new List<double>();
        foreach (var track in clip.TransformTracks)
        {
            token.ThrowIfCancellationRequested();
            if (track.State != SceneAnimationChannelState.Keyed) continue;
            Accumulate(track.Clock, track.Times.Count == 0 ? 0 : track.Times[^1], track.Spline?.StopSeconds, ref extent, periods);
        }
        foreach (var track in clip.EulerRotationTracks)
        {
            token.ThrowIfCancellationRequested();
            if (!ModelGltfEulerChannels.HasKeyedAxis(track)) continue;
            var last = Math.Max(AxisStop(track.X), Math.Max(AxisStop(track.Y), AxisStop(track.Z)));
            Accumulate(track.Clock, last, null, ref extent, periods);
        }
        foreach (var track in clip.MorphTracks)
        {
            token.ThrowIfCancellationRequested();
            Accumulate(track.Clock, track.Times.Count == 0 ? 0 : track.Times[^1], null, ref extent, periods);
        }
        foreach (var track in clip.MorphTargetTracks)
        {
            token.ThrowIfCancellationRequested();
            var weight = track.Weight;
            if (weight.State != SceneAnimationChannelState.Keyed) continue;
            Accumulate(track.Clock, weight.Times.Count == 0 ? 0 : weight.Times[^1], weight.Spline?.StopSeconds, ref extent, periods);
        }
        foreach (var track in clip.PropertyTracks)
        {
            token.ThrowIfCancellationRequested();
            var curve = track.Curve;
            if (curve.State != SceneAnimationChannelState.Keyed) continue;
            Accumulate(track.Clock, curve.Times.Count == 0 ? 0 : curve.Times[^1], curve.Spline?.StopSeconds, ref extent, periods);
        }
        if (periods.Count == 0) return (extent, false, true);
        var longest = periods.Max();
        var need = Math.Max(extent, longest);
        for (var count = 1; count <= MaximumRepetitions; count++)
        {
            var candidate = count * longest;
            if (candidate < need * (1 - 1e-12)) continue;
            if (periods.TrueForAll(period => Divides(candidate, period))) return (candidate, true, true);
        }
        return (need, true, false);
    }

    /// <summary>Copies a transform track without its clock, sharing no mutable state with the source.</summary>
    /// <param name="track">The source track.</param>
    /// <returns>The same track when it has no clock; otherwise a clock-free copy for the per-channel lowering stages.</returns>
    internal static SceneTransformTrack WithoutClock(SceneTransformTrack track) => track.Clock is null ? track :
        new(track.NodeIndex, track.Property, track.Times, track.Values, track.Interpolation, null, track.State,
            track.StaticValue, track.Spline, track.TbcParameters, track.TbcEndpoints, track.SourcePolicy);

    /// <summary>Copies a morph track without its clock.</summary>
    /// <param name="track">The source track.</param>
    /// <returns>The same track when it has no clock; otherwise a clock-free copy.</returns>
    internal static SceneMorphTrack WithoutClock(SceneMorphTrack track) => track.Clock is null ? track :
        new(track.NodeIndex, track.TargetCount, track.Times, track.Weights, track.Interpolation, null,
            track.TbcParameters, track.TbcEndpoints, track.SourcePolicy);

    /// <summary>Writes a clock's exact fields for the root metadata carrier.</summary>
    /// <param name="clock">The source clock.</param>
    /// <returns>Frequency, phase, start, stop and cycle, unmodified.</returns>
    internal static JsonObject Descriptor(SceneAnimationClock clock) => new()
    {
        ["frequency"] = clock.Frequency, ["phaseSeconds"] = clock.PhaseSeconds, ["startSeconds"] = clock.StartSeconds,
        ["stopSeconds"] = clock.StopSeconds, ["cycle"] = clock.Cycle.ToString()
    };

    /// <summary>Retimes an already lowered transform channel.</summary>
    /// <param name="lowered">The clock-free LINEAR, STEP or CUBICSPLINE channel.</param>
    /// <param name="clip">The source clip, supplying the clip clock.</param>
    /// <param name="source">The source track, supplying the track clock and source policy.</param>
    /// <param name="window">The clip's output window.</param>
    /// <param name="token">Cancels enumeration and emission.</param>
    /// <param name="outputFactor">The same positive translation-unit factor used by writer admission.</param>
    /// <returns>A new channel whose keys are in output time.</returns>
    internal static SceneTransformTrack Retime(SceneTransformTrack lowered, SceneAnimation clip, SceneTransformTrack source,
        (double Seconds, bool Repeats, bool Commensurate) window, CancellationToken token, double outputFactor = 1)
    {
        var rotation = lowered.Property == SceneTransformProperty.Rotation;
        var result = RetimeKeysWithPrecision(lowered.Times, lowered.Values, rotation ? 4 : 3, lowered.Interpolation, rotation,
            clip.Clock, source.Clock, window, ModelGltfClockPrecision.Transform(source, outputFactor, token), token);
        return new(lowered.NodeIndex, lowered.Property, result.Times, result.Values, result.Interpolation, sourcePolicy: source.SourcePolicy);
    }

    /// <summary>Retimes derived Euler quaternion keys without reusing their source-conversion angular allowance.</summary>
    /// <param name="lowered">The clock-free quaternion keys certified by the Euler lowering stage.</param>
    /// <param name="clip">The original clip supplying its outer clock.</param>
    /// <param name="source">The original independently keyed scalar axes and their common inner clock.</param>
    /// <param name="window">The common clip output window.</param>
    /// <param name="token">Cancels source certification, clock partitioning and unpublished emission.</param>
    /// <returns>Quaternion keys within the Euler key cap and combined source-conversion/clock error of one tenth of a degree.</returns>
    internal static SceneTransformTrack RetimeEuler(SceneTransformTrack lowered, SceneAnimation clip, SceneEulerRotationTrack source,
        (double Seconds, bool Repeats, bool Commensurate) window, CancellationToken token)
    {
        var precision = EulerPrecision(source, token);
        var result = RetimeKeysWithPrecision(lowered.Times, lowered.Values, 4, lowered.Interpolation, true,
            clip.Clock, source.Clock, window, precision, token, ModelGltfEulerRotation.MaximumKeys);
        return new(lowered.NodeIndex, SceneTransformProperty.Rotation, result.Times, result.Values, result.Interpolation,
            sourcePolicy: source.SourcePolicy);
    }

    /// <summary>Retimes an already lowered morph channel.</summary>
    /// <param name="lowered">The clock-free LINEAR, STEP or CUBICSPLINE channel.</param>
    /// <param name="clip">The source clip, supplying the clip clock.</param>
    /// <param name="source">The source track, supplying the track clock and source policy.</param>
    /// <param name="window">The clip's output window.</param>
    /// <param name="token">Cancels enumeration and emission.</param>
    /// <param name="maximumError">The aggregate morph allowance remaining before any subsequent packing conversion.</param>
    /// <param name="maximumKeys">Caps clock pieces and derived keys before allocation; scalar morph packing uses 65,536.</param>
    /// <returns>A new channel whose keys are in output time.</returns>
    internal static SceneMorphTrack Retime(SceneMorphTrack lowered, SceneAnimation clip, SceneMorphTrack source,
        (double Seconds, bool Repeats, bool Commensurate) window, CancellationToken token, double maximumError = 0.000001,
        int maximumKeys = ModelGltfSplineBudget.MaximumKeys)
    {
        var result = RetimeKeysWithPrecision(lowered.Times, lowered.Weights, lowered.TargetCount, lowered.Interpolation, false,
            clip.Clock, source.Clock, window, ModelGltfClockPrecision.Morph(source, maximumError, token), token, maximumKeys);
        return new(lowered.NodeIndex, lowered.TargetCount, result.Times, result.Values, result.Interpolation, sourcePolicy: source.SourcePolicy);
    }

    /// <summary>Retimes a lowered scalar using its original tangent or spline conversion certificate.</summary>
    /// <param name="lowered">The clock-free standard width-one channel derived from the scalar target.</param>
    /// <param name="clip">The source clip, supplying the outer clock.</param>
    /// <param name="source">The original scalar target, supplying its source curve, clock and source policy.</param>
    /// <param name="window">The admitted clip output window.</param>
    /// <param name="token">Cancels source certification, clock enumeration and emission.</param>
    /// <returns>A width-one channel within the reserved curve/clock allowance and 65,536-key scalar cap.</returns>
    internal static SceneMorphTrack RetimeScalar(SceneMorphTrack lowered, SceneAnimation clip, SceneMorphTargetTrack source,
        (double Seconds, bool Repeats, bool Commensurate) window, CancellationToken token)
    {
        var precision = ModelGltfClockPrecision.MorphTarget(source, ModelGltfMorphTargetChannels.StageAllowance, token);
        var result = RetimeKeysWithPrecision(lowered.Times, lowered.Weights, lowered.TargetCount, lowered.Interpolation, false,
            clip.Clock, source.Clock, window, precision, token, MaximumScalarMorphKeys);
        return new(lowered.NodeIndex, lowered.TargetCount, result.Times, result.Values, result.Interpolation, sourcePolicy: source.SourcePolicy);
    }

    /// <summary>Classifies every lowered clock and reserves its derived keys before any output is written.</summary>
    /// <param name="clip">The structurally validated source clip.</param>
    /// <param name="clipIndex">Its original document index.</param>
    /// <param name="budget">The document-wide derived-key budget.</param>
    /// <param name="limitations">Receives the reasons that prevent publication.</param>
    /// <param name="token">Cancels planning.</param>
    /// <param name="outputFactor">The same positive translation-unit factor used during emission.</param>
    /// <returns>Clock placement rows, channel-value certificates and the cycle row of a repeating clip.</returns>
    /// <remarks>Channels whose own lowering is refused are skipped here; their own rows already report them.</remarks>
    internal static IEnumerable<ModelFidelityRow> Plan(SceneAnimation clip, int clipIndex, ModelGltfSplineBudget budget,
        List<string> limitations, CancellationToken token, double outputFactor = 1)
    {
        if (!HasClock(clip, token)) yield break;
        var target = new SceneElementRef(SceneElementKind.Animation, clipIndex);
        if (!ModelGltfTransformChannels.HasPlayback(clip, token))
        {
            foreach (var row in MetadataRows(clip, target, "The clip has no playing channel; its clock is retained in root metadata and no animation is invented.", token))
                yield return row;
            yield break;
        }
        if (clip.DurationSeconds is not null)
        {
            yield return Refusal(target, "animation/clock", "animation.clock-duration-unsupported",
                "A clocked clip that also declares an authored duration has two competing playback intervals; no output interval is chosen.", limitations);
            yield break;
        }
        (double Seconds, bool Repeats, bool Commensurate) window;
        string? windowFailure = null;
        try
        {
            window = Window(clip, token);
            if (!double.IsFinite(window.Seconds) || window.Seconds > float.MaxValue) windowFailure = "The clock output window is not a finite Float32 time.";
        }
        catch (NotSupportedException exception)
        {
            window = default;
            windowFailure = exception.Message;
        }
        if (windowFailure is not null)
        {
            yield return Refusal(target, "animation/clock", "animation.clock-unrepresentable", windowFailure, limitations);
            yield break;
        }
        double clipError = 0;
        var clipExact = true;
        var clipFailed = false;
        var clipFailureReported = false;
        for (var index = 0; index < clip.TransformTracks.Count; index++)
        {
            token.ThrowIfCancellationRequested();
            var track = clip.TransformTracks[index];
            if (clip.Clock is null && track.Clock is null) continue;
            var feature = "animation/transform-tracks/" + index.ToString(CultureInfo.InvariantCulture) + "/clock";
            if (track.State != SceneAnimationChannelState.Keyed)
            {
                if (track.Clock is not null) yield return StaticRow(target, feature);
                continue;
            }
            SceneTransformTrack lowered;
            ModelGltfClockPrecision precision;
            try
            {
                lowered = ModelGltfTransformChannels.LowerKeyed(WithoutClock(track), token);
                precision = ModelGltfClockPrecision.Transform(track, outputFactor, token);
            }
            catch (Exception exception) when (exception is NotSupportedException or ArithmeticException or InvalidDataException) { continue; }
            var rotation = track.Property == SceneTransformProperty.Rotation;
            var row = PlanTrack(lowered.Times, lowered.Values, rotation ? 4 : 3, lowered.Interpolation, rotation, clip, track.Clock,
                window, precision, budget, target, track.Clock is null ? "animation/clock" : feature, feature + "/value",
                limitations, token, ref clipError, ref clipExact, ref clipFailed, out var valueRow);
            if (row is not null && track.Clock is not null) yield return row;
            else if (row is { Outcome: ModelFidelityOutcome.Degraded } && !clipFailureReported)
            {
                // Several channels may fail the same outer clock. Preserve its existing feature identity
                // and report it once; limitations still retain each channel failure.
                clipFailureReported = true;
                yield return row;
            }
            if (valueRow is not null) yield return valueRow;
        }
        for (var index = 0; index < clip.EulerRotationTracks.Count; index++)
        {
            token.ThrowIfCancellationRequested();
            var track = clip.EulerRotationTracks[index];
            if (clip.Clock is null && track.Clock is null) continue;
            var feature = "animation/euler-rotation-tracks/" + index.ToString(CultureInfo.InvariantCulture) + "/clock";
            ModelGltfClockPrecision precision;
            (SceneInterpolation Interpolation, float[] Times, float[] Values) lowered;
            try
            {
                precision = EulerPrecision(track, token);
                lowered = ModelGltfEulerRotation.Emit(track, token);
            }
            catch (Exception exception) when (exception is NotSupportedException or ArithmeticException or InvalidDataException)
            {
                // The source Euler row reports the refusal. Do not describe a partial clip's clocks as supported.
                clipFailed = true;
                continue;
            }
            if (!ModelGltfEulerChannels.HasKeyedAxis(track))
            {
                if (track.Clock is not null) yield return StaticRow(target, feature);
                continue;
            }
            var row = PlanTrack(lowered.Times, lowered.Values, 4, lowered.Interpolation, true, clip, track.Clock,
                window, precision, budget, target, track.Clock is null ? "animation/clock" : feature, feature + "/value",
                limitations, token, ref clipError, ref clipExact, ref clipFailed, out var valueRow,
                ModelGltfEulerRotation.MaximumKeys, numericBytesPerKey: 80);
            if (row is not null && track.Clock is not null) yield return row;
            else if (row is { Outcome: ModelFidelityOutcome.Degraded } && !clipFailureReported)
            {
                clipFailureReported = true;
                yield return row;
            }
            if (valueRow is not null) yield return valueRow;
        }
        for (var index = 0; index < clip.MorphTracks.Count; index++)
        {
            token.ThrowIfCancellationRequested();
            var track = clip.MorphTracks[index];
            if (clip.Clock is null && track.Clock is null) continue;
            var feature = "animation/morph-tracks/" + index.ToString(CultureInfo.InvariantCulture) + "/clock";
            SceneMorphTrack lowered;
            try { lowered = ModelGltfMorphChannels.LowerOne(WithoutClock(track), token); }
            catch (Exception exception) when (exception is NotSupportedException or ArithmeticException or InvalidDataException) { continue; }
            var row = PlanTrack(lowered.Times, lowered.Weights, lowered.TargetCount, lowered.Interpolation, false, clip, track.Clock,
                window, ModelGltfClockPrecision.Morph(track, token), budget, target, track.Clock is null ? "animation/clock" : feature,
                feature + "/value", limitations, token, ref clipError, ref clipExact, ref clipFailed, out var valueRow);
            if (row is not null && track.Clock is not null) yield return row;
            else if (row is { Outcome: ModelFidelityOutcome.Degraded } && !clipFailureReported)
            {
                // Several channels may fail the same outer clock. Preserve its existing feature identity
                // and report it once; limitations still retain each channel failure.
                clipFailureReported = true;
                yield return row;
            }
            if (valueRow is not null) yield return valueRow;
        }
        for (var index = 0; index < clip.MorphTargetTracks.Count; index++)
        {
            token.ThrowIfCancellationRequested();
            var track = clip.MorphTargetTracks[index];
            if (clip.Clock is null && track.Clock is null) continue;
            var feature = "animation/morph-target-tracks/" + index.ToString(CultureInfo.InvariantCulture) + "/clock";
            if (track.Weight.State != SceneAnimationChannelState.Keyed)
            {
                if (track.Clock is not null) yield return StaticRow(target, feature);
                continue;
            }
            SceneMorphTrack lowered;
            ModelGltfClockPrecision precision;
            try
            {
                lowered = ModelGltfMorphTargetChannels.LowerScalar(track, clip.DurationSeconds, token);
                precision = ModelGltfClockPrecision.MorphTarget(track, ModelGltfMorphTargetChannels.StageAllowance, token);
            }
            catch (Exception exception) when (exception is NotSupportedException or ArithmeticException or InvalidDataException) { continue; }
            var row = PlanTrack(lowered.Times, lowered.Weights, lowered.TargetCount, lowered.Interpolation, false, clip, track.Clock,
                window, precision, budget, target, track.Clock is null ? "animation/clock" : feature, feature + "/value",
                limitations, token, ref clipError, ref clipExact, ref clipFailed, out var valueRow, MaximumScalarMorphKeys);
            if (row is not null && track.Clock is not null) yield return row;
            else if (row is { Outcome: ModelFidelityOutcome.Degraded } && !clipFailureReported)
            {
                // Keep the original outer-clock identity while retaining each scalar target's value certificate.
                clipFailureReported = true;
                yield return row;
            }
            if (valueRow is not null) yield return valueRow;
        }
        for (var index = 0; index < clip.PropertyTracks.Count; index++)
        {
            token.ThrowIfCancellationRequested();
            var track = clip.PropertyTracks[index];
            if (clip.Clock is null && track.Clock is null) continue;
            var feature = "animation/property-tracks/" + index.ToString(CultureInfo.InvariantCulture) + "/clock";
            if (track.Curve.State != SceneAnimationChannelState.Keyed)
            {
                if (track.Clock is not null) yield return StaticRow(target, feature);
                continue;
            }
            ModelGltfNumericCurve lowered;
            ModelGltfClockPrecision precision;
            try
            {
                lowered = ModelGltfPropertyCurves.Lower(track.Curve, clip.DurationSeconds, token);
                precision = ModelGltfClockPrecision.Property(track.Curve, token);
            }
            catch (Exception exception) when (exception is NotSupportedException or ArithmeticException or InvalidDataException) { continue; }
            var row = PlanTrack(lowered.Times, lowered.Values, lowered.Width, lowered.Interpolation, false, clip, track.Clock,
                window, precision, budget, target, track.Clock is null ? "animation/clock" : feature, feature + "/value",
                limitations, token, ref clipError, ref clipExact, ref clipFailed, out var valueRow, ModelGltfPropertyCurves.MaximumKeys);
            if (row is not null && track.Clock is not null) yield return row;
            else if (row is { Outcome: ModelFidelityOutcome.Degraded } && !clipFailureReported)
            {
                // Keep the original outer-clock identity while retaining each property's value certificate.
                clipFailureReported = true;
                yield return row;
            }
            if (valueRow is not null) yield return valueRow;
        }
        if (clip.Clock is not null && !clipFailed)
            yield return clipExact ? IdentityRow(target, "animation/clock") : RetimedRow(target, "animation/clock", window.Seconds, clipError);
        if (window.Repeats && !clipFailed)
            yield return new(target, "animation/cycle", ModelFidelityOutcome.Metadata, "animation.cycle-metadata", CycleText(clip, window, token));
    }

    /// <summary>Retimes a numeric property through the same certified clip/controller clock used by other channels.</summary>
    /// <param name="lowered">Clock-free, standard numeric keys.</param>
    /// <param name="clip">The original clip supplying the outer clock.</param>
    /// <param name="source">The original property curve and inner clock.</param>
    /// <param name="window">The common clip output window.</param>
    /// <param name="token">Cancels partitioning, certification and emission.</param>
    /// <returns>Derived target-free numeric keys with absolute component-error admission.</returns>
    internal static ModelGltfNumericCurve RetimeProperty(ModelGltfNumericCurve lowered, SceneAnimation clip,
        ScenePropertyTrack source, (double Seconds, bool Repeats, bool Commensurate) window, CancellationToken token)
        => RetimeProperty(lowered, clip, source, window, token, out _);

    /// <summary>Retains the complete source conversion/clock certificate for subsequent affine factor projection.</summary>
    /// <param name="lowered">Clock-free standard numeric keys.</param>
    /// <param name="clip">The original clip and its outer clock.</param>
    /// <param name="source">The original property source curve and inner clock.</param>
    /// <param name="window">The common output window.</param>
    /// <param name="token">Cancels clock certification and key emission.</param>
    /// <param name="maximumError">The combined source conversion and clock error in source component units.</param>
    /// <returns>Standard keys using the existing absolute property error policy.</returns>
    internal static ModelGltfNumericCurve RetimeProperty(ModelGltfNumericCurve lowered, SceneAnimation clip,
        ScenePropertyTrack source, (double Seconds, bool Repeats, bool Commensurate) window, CancellationToken token,
        out double maximumError)
    {
        var precision = ModelGltfClockPrecision.Property(source.Curve, token);
        var result = RetimeKeysWithPrecision(lowered.Times, lowered.Values, lowered.Width, lowered.Interpolation,
            false, clip.Clock, source.Clock, window, precision, token, ModelGltfPropertyCurves.MaximumKeys);
        maximumError = precision.Combined(result.ValueError);
        return new(result.Times, result.Values, lowered.Width, result.Interpolation);
    }

    /// <summary>Retimes one lowered channel's keys through the composed clocks.</summary>
    /// <returns>Output times, output values in the channel's layout, the largest key-time displacement in ulp, and the
    /// output interpolation (the channel's own, except that a single held CUBICSPLINE key is written as STEP).</returns>
    internal static (float[] Times, float[] Values, double ErrorUlp, SceneInterpolation Interpolation) RetimeKeys(IReadOnlyList<float> times, IReadOnlyList<float> values,
        int width, SceneInterpolation interpolation, bool rotation, SceneAnimationClock? clipClock, SceneAnimationClock? trackClock,
        (double Seconds, bool Repeats, bool Commensurate) window, CancellationToken token)
    {
        var result = RetimeKeysWithPrecision(times, values, width, interpolation, rotation, clipClock, trackClock,
            window, ModelGltfClockPrecision.Direct(rotation), token);
        return (result.Times, result.Values, result.ErrorUlp, result.Interpolation);
    }

    /// <summary>Admits clock arithmetic against analytic curve sensitivity before emitting its keys.</summary>
    /// <param name="times">Strictly increasing lowered source times.</param>
    /// <param name="values">Values in the lowered channel layout.</param>
    /// <param name="width">Number of components per key value.</param>
    /// <param name="interpolation">LINEAR, STEP or CUBICSPLINE.</param>
    /// <param name="rotation">Whether values require quaternion angular bounds.</param>
    /// <param name="clipClock">The outer source clock, or identity.</param>
    /// <param name="trackClock">The inner source clock, or identity.</param>
    /// <param name="window">The admitted clip output window and repeat policy.</param>
    /// <param name="precision">The channel domain and its remaining conversion allowance.</param>
    /// <param name="token">Cancels bounds, partitioning and emission.</param>
    /// <param name="maximumKeys">Caps both clock partitioning and derived emission before key arrays are allocated.</param>
    /// <returns>Output keys, independent key-time error, output interpolation and clock-induced value error.</returns>
    private static (float[] Times, float[] Values, double ErrorUlp, SceneInterpolation Interpolation, double ValueError)
        RetimeKeysWithPrecision(IReadOnlyList<float> times, IReadOnlyList<float> values, int width,
        SceneInterpolation interpolation, bool rotation, SceneAnimationClock? clipClock, SceneAnimationClock? trackClock,
        (double Seconds, bool Repeats, bool Commensurate) window, ModelGltfClockPrecision precision, CancellationToken token,
        int maximumKeys = ModelGltfSplineBudget.MaximumKeys)
    {
        if (maximumKeys is < 1 or > ModelGltfSplineBudget.MaximumKeys)
            throw new ArgumentOutOfRangeException(nameof(maximumKeys));
        if (!precision.Admits(0))
            throw new NotSupportedException("The preceding source-curve conversion exceeds the channel-value allowance before clock lowering.");
        var curve = new ModelGltfLoweredCurve(times, values, width, interpolation, rotation);
        var bounds = new ModelGltfClockCurveBounds(times, values, width, interpolation, rotation, token);
        double valueError = 0;
        var pieces = interpolation == SceneInterpolation.Step
            ? ModelGltfClockMap.EnumerateStep(clipClock, trackClock, window.Seconds, curve, maximumKeys, token)
            : ModelGltfClockMap.Enumerate(clipClock, trackClock, window.Seconds, maximumKeys, token,
                (minimum, maximum, perturbation) =>
                {
                    var error = precision.Error(bounds.Error(minimum, maximum, perturbation, token), rotation);
                    if (!precision.Admits(error)) return false;
                    valueError = Math.Max(valueError, error);
                    return true;
                });
        // A held piece contributes its two end keys; any other piece may also carry every authored key.
        // The final exact composed-clock value can add one more key when the window ends at a wrap.
        long needed = pieces.Count == 0 ? 0 : 1;
        foreach (var piece in pieces)
#pragma warning disable S1244 // A hold piece is constructed with an exact zero slope.
            needed += piece.Slope == 0 ? 2 : curve.Count + 2;
#pragma warning restore S1244
        if (needed > maximumKeys)
            throw new NotSupportedException(ModelGltfClockMap.BudgetMessage);
        var outputEnd = (float)window.Seconds;
        var clipEnd = clipClock?.Map(outputEnd) ?? outputEnd;
        var sourceEnd = trackClock?.Map(clipEnd) ?? clipEnd;
        var result = Emit(curve, pieces, window.Repeats, rotation, sourceEnd, token);
        if (!double.IsFinite(result.ErrorUlp) || result.ErrorUlp > MaximumKeyTimeErrorUlp)
            throw new NotSupportedException("The output clock keys exceed the independent two-ULP time-placement bound.");
        return (result.Times, result.Values, result.ErrorUlp, result.Interpolation, valueError);
    }

    /// <summary>Plans one retimed channel, charging its extra keys and folding its result into the clip totals.</summary>
    /// <remarks>A positive numericBytesPerKey reserves the complete expanded payload in addition to the caller's
    /// existing source-curve reservation; zero preserves the established accounting of other channel families.</remarks>
    /// <returns>The track's row, or null when the track contributes to the clip row only and succeeded.</returns>
    private static ModelFidelityRow? PlanTrack(IReadOnlyList<float> times, IReadOnlyList<float> values, int width,
        SceneInterpolation interpolation, bool rotation, SceneAnimation clip, SceneAnimationClock? trackClock,
        (double Seconds, bool Repeats, bool Commensurate) window, ModelGltfClockPrecision precision,
        ModelGltfSplineBudget budget, SceneElementRef target, string feature, string valueFeature,
        List<string> limitations, CancellationToken token, ref double clipError, ref bool clipExact, ref bool clipFailed,
        out ModelFidelityRow? valueRow, int maximumKeys = ModelGltfSplineBudget.MaximumKeys, int numericBytesPerKey = 0)
    {
        valueRow = null;
        (float[] Times, float[] Values, double ErrorUlp, SceneInterpolation Interpolation, double ValueError) result;
        try
        {
            result = RetimeKeysWithPrecision(times, values, width, interpolation, rotation, clip.Clock, trackClock,
                window, precision, token, maximumKeys);
        }
        catch (Exception exception) when (exception is NotSupportedException or ArithmeticException)
        {
            clipFailed = true;
            var code = exception.Message is ModelGltfClockMap.BudgetMessage or ModelGltfClockMap.RoundingBudgetMessage
                ? "animation.clock-budget-exceeded" : "animation.clock-unrepresentable";
            return Refusal(target, feature, code, exception.Message, limitations);
        }
        try
        {
            var extra = result.Times.Length - times.Count;
            if (extra > 0) budget.Reserve(extra);
            if (numericBytesPerKey > 0) budget.ReserveMorphBytes((long)numericBytesPerKey * result.Times.Length);
        }
        catch (NotSupportedException exception)
        {
            clipFailed = true;
            return Refusal(target, feature, "animation.clock-budget-exceeded", exception.Message, limitations);
        }
        var identity = result.ValueError <= 0 && result.Interpolation == interpolation && SameKeys(times, values, result.Times, result.Values);
        clipError = Math.Max(clipError, result.ErrorUlp);
        clipExact &= identity;
        valueRow = ValueRow(target, valueFeature, precision, result.ValueError);
        if (trackClock is null) return null;
        return identity ? IdentityRow(target, feature) : RetimedRow(target, feature, window.Seconds, result.ErrorUlp);
    }

    /// <summary>Emits output keys for every piece, joining pieces and applying the wrap and collision rules.</summary>
    /// <remarks>Each piece contributes a key at its start, its authored keys strictly inside its source range, and,
    /// for LINEAR and CUBICSPLINE, a key at its end. STEP pieces need no end key because the next piece's start key
    /// takes over at that instant. Values are one-sided in the direction time runs, so a STEP span played backwards
    /// holds the key before each authored key, and CUBICSPLINE tangents are the slope times the source derivative.</remarks>
    private static (float[] Times, float[] Values, double ErrorUlp, SceneInterpolation Interpolation) Emit(ModelGltfLoweredCurve curve,
        List<ModelGltfClockPiece> pieces, bool repeats, bool rotation, float sourceEnd, CancellationToken token)
    {
        var width = curve.Width;
        var step = curve.Interpolation == SceneInterpolation.Step;
        var cubic = curve.Interpolation == SceneInterpolation.CubicSpline;
        var keys = new ModelGltfClockKeyList(width, cubic);
        foreach (var piece in pieces)
        {
            token.ThrowIfCancellationRequested();
#pragma warning disable S1244 // A hold piece is constructed with an exact zero slope; a tolerance would treat slow playback as a hold.
            var hold = piece.Slope == 0;
#pragma warning restore S1244
            if (hold || !(piece.OutputStop > piece.OutputStart))
            {
                var held = Value(curve, piece.SourceStart, false);
                keys.Push(piece.OutputStart, held, null, null, true);
                if (!step && piece.OutputStop > piece.OutputStart) keys.Push(piece.OutputStop, (double[])held.Clone(), null, null, true);
                continue;
            }
            var slope = piece.Slope;
            var rising = slope > 0;
            keys.Push(piece.OutputStart, Value(curve, piece.SourceStart, !rising), null,
                cubic ? Scaled(curve, piece.SourceStart, !rising, slope) : null, true);
            var low = Math.Min(piece.SourceStart, piece.SourceStop);
            var high = Math.Max(piece.SourceStart, piece.SourceStop);
            var first = curve.UpperBound(low);
            var last = first;
            while (last < curve.Count && curve.Time(last) < high) last++;
            for (var ordinal = 0; ordinal < last - first; ordinal++)
            {
                if ((ordinal & 1023) == 0) token.ThrowIfCancellationRequested();
                var key = rising ? first + ordinal : last - 1 - ordinal;
                var value = new double[width];
                if (step && !rising) curve.Value(curve.Time(key), true, value);
                else curve.KeyValue(key, value);
                double[]? incoming = null, outgoing = null;
                if (cubic)
                {
                    incoming = new double[width];
                    outgoing = new double[width];
                    curve.KeyTangent(key, !rising, incoming);
                    curve.KeyTangent(key, rising, outgoing);
                    for (var component = 0; component < width; component++)
                    {
                        incoming[component] *= slope;
                        outgoing[component] *= slope;
                    }
                }
                keys.Push(piece.OutputStart + (curve.Time(key) - piece.SourceStart) / slope, value, incoming, outgoing, false);
            }
            if (!step)
                keys.Push(piece.OutputStop, Value(curve, piece.SourceStop, rising),
                    cubic ? Scaled(curve, piece.SourceStop, rising, slope) : null, null, true);
        }
        if (pieces.Count != 0)
        {
            // A piece ends at a one-sided limit. An inner loop can wrap exactly when an outer clamp starts
            // holding, so the final value must come from the actual composed clocks at emitted output time.
            // Push preserves the preceding limit within the existing key-time bound when values differ.
            var final = pieces[^1];
            keys.Push(final.OutputStop, Value(curve, sourceEnd, false), null, null, true);
        }
        if (!repeats) keys.TrimHolds(token);
        var arrays = keys.ToArrays(rotation, UnitTolerance, token);
        if (!cubic || arrays.Times.Length != 1) return (arrays.Times, arrays.Values, arrays.ErrorUlp, curve.Interpolation);
        // One key is a hold. glTF and document validation both need two keys for CUBICSPLINE, and a hold has no
        // tangents to keep, so the value is written as a STEP key.
        var single = new float[width];
        Array.Copy(arrays.Values, width, single, 0, width);
        return (arrays.Times, single, arrays.ErrorUlp, SceneInterpolation.Step);
    }

    /// <summary>Evaluates a one-sided value into a new buffer.</summary>
    private static double[] Value(ModelGltfLoweredCurve curve, double seconds, bool fromBelow)
    {
        var value = new double[curve.Width];
        curve.Value(seconds, fromBelow, value);
        return value;
    }

    /// <summary>Evaluates a one-sided derivative scaled by the clock rate into a new buffer.</summary>
    private static double[] Scaled(ModelGltfLoweredCurve curve, double seconds, bool fromBelow, double slope)
    {
        var derivative = new double[curve.Width];
        curve.Derivative(seconds, fromBelow, derivative);
        for (var component = 0; component < derivative.Length; component++) derivative[component] *= slope;
        return derivative;
    }

    /// <summary>Compares retimed keys with the lowered keys bit for bit.</summary>
    private static bool SameKeys(IReadOnlyList<float> times, IReadOnlyList<float> values, float[] outputTimes, float[] outputValues)
    {
        if (times.Count != outputTimes.Length || values.Count != outputValues.Length) return false;
        for (var index = 0; index < outputTimes.Length; index++)
            if (BitConverter.SingleToInt32Bits(times[index]) != BitConverter.SingleToInt32Bits(outputTimes[index])) return false;
        for (var index = 0; index < outputValues.Length; index++)
            if (BitConverter.SingleToInt32Bits(values[index]) != BitConverter.SingleToInt32Bits(outputValues[index])) return false;
        return true;
    }

    /// <summary>Returns one independently keyed axis endpoint while constants contribute no timeline.</summary>
    private static float AxisStop(SceneCurve curve) => curve.State != SceneAnimationChannelState.Keyed ? 0 :
        Math.Max(curve.Times.Count == 0 ? 0 : curve.Times[^1], curve.Spline?.StopSeconds ?? 0);

    /// <summary>Retains the complete source Euler certificate without charging its keys to the document budget twice.</summary>
    private static ModelGltfClockPrecision EulerPrecision(SceneEulerRotationTrack source, CancellationToken token)
    {
        var analysis = ModelGltfEulerRotation.Analyze(source, token);
        if (!analysis.IsSupported) throw new NotSupportedException(analysis.Reason);
        return ModelGltfClockPrecision.Euler(analysis.MaximumErrorRadians <= 0 ? 0 : analysis.MaximumErrorDegrees);
    }

    /// <summary>Adds one keyed track's extent and, when its clock repeats, its period.</summary>
    private static void Accumulate(SceneAnimationClock? clock, float lastKey, float? splineStop, ref double extent, List<double> periods)
    {
        if (clock is null)
        {
            extent = Math.Max(extent, Math.Max(lastKey, splineStop ?? lastKey));
            return;
        }
        var clockExtent = ModelGltfClockMap.Extent(clock);
        extent = Math.Max(extent, clockExtent);
        if (ModelGltfClockMap.Repeats(clock)) periods.Add(clockExtent);
    }

    /// <summary>Whether a positive period divides a window to within one part in a million.</summary>
    private static bool Divides(double window, double period)
    {
        var ratio = window / period;
        return Math.Abs(ratio - Math.Round(ratio)) <= CommensurateTolerance * Math.Max(1, ratio);
    }

    /// <summary>Retains clocks of channels that do not vary with time.</summary>
    private static ModelFidelityRow StaticRow(SceneElementRef target, string feature) =>
        new(target, feature, ModelFidelityOutcome.Metadata, "animation.clock-metadata",
            "The channel does not vary with time (NotDriven or Constant), so its clock has no playback effect; the clock is retained in root metadata.");

    /// <summary>Yields metadata rows for every clock of a clip that has no playing channel.</summary>
    private static IEnumerable<ModelFidelityRow> MetadataRows(SceneAnimation clip, SceneElementRef target, string description,
        CancellationToken token)
    {
        if (clip.Clock is not null) yield return new(target, "animation/clock", ModelFidelityOutcome.Metadata, "animation.clock-metadata", description);
        for (var index = 0; index < clip.TransformTracks.Count; index++)
        {
            token.ThrowIfCancellationRequested();
            if (clip.TransformTracks[index].Clock is not null)
                yield return StaticRow(target, "animation/transform-tracks/" + index.ToString(CultureInfo.InvariantCulture) + "/clock");
        }
        for (var index = 0; index < clip.EulerRotationTracks.Count; index++)
        {
            token.ThrowIfCancellationRequested();
            if (clip.EulerRotationTracks[index].Clock is not null)
                yield return StaticRow(target, "animation/euler-rotation-tracks/" + index.ToString(CultureInfo.InvariantCulture) + "/clock");
        }
        for (var index = 0; index < clip.MorphTargetTracks.Count; index++)
        {
            token.ThrowIfCancellationRequested();
            if (clip.MorphTargetTracks[index].Clock is not null)
                yield return StaticRow(target, "animation/morph-target-tracks/" + index.ToString(CultureInfo.InvariantCulture) + "/clock");
        }
        for (var index = 0; index < clip.PropertyTracks.Count; index++)
        {
            token.ThrowIfCancellationRequested();
            if (clip.PropertyTracks[index].Clock is not null)
                yield return StaticRow(target, "animation/property-tracks/" + index.ToString(CultureInfo.InvariantCulture) + "/clock");
        }
    }

    /// <summary>Reports an unchanged timeline.</summary>
    private static ModelFidelityRow IdentityRow(SceneElementRef target, string feature) =>
        new(target, feature, ModelFidelityOutcome.Exact, "animation.clock-identity",
            "The composed clock maps output time onto source time one to one over every key, so the standard keys are unchanged. The clock is retained in root metadata.");

    /// <summary>Reports retimed keys with the established key-time displacement.</summary>
    private static ModelFidelityRow RetimedRow(SceneElementRef target, string feature, double window, double errorUlp) =>
        new(target, feature, ModelFidelityOutcome.Converted, "animation.clock-retimed", string.Create(CultureInfo.InvariantCulture,
            $"Keys are retimed through the clip clock and then the track clock into one output window of {window:R} s. This row bounds only output key placement. Each channel's /clock/value row separately reports any approximation caused by source-clock arithmetic, including prior certified curve-conversion error. Spans without an admitted value bound subdivide or become exact held runs at Float32 output instants; STEP source-key transitions are exact. CUBICSPLINE tangents follow the clock rate and direction. The source clock is retained in root metadata."),
            new("output key time", "ulp", MaximumKeyTimeErrorUlp, errorUlp));

    /// <summary>Reports the channel-value certificate independently from the output key-placement bound.</summary>
    /// <param name="target">The original animation identity.</param>
    /// <param name="feature">The original channel's clock-value feature.</param>
    /// <param name="precision">The precision domain and earlier conversion certificate.</param>
    /// <param name="clockError">The largest admitted additional error over the clock's affine spans.</param>
    /// <returns>An explicit approximation row when arithmetic introduces additional value error.</returns>
    private static ModelFidelityRow ValueRow(SceneElementRef target, string feature, ModelGltfClockPrecision precision,
        double clockError) => new(target, feature,
        clockError > 0 || precision.PriorError > 0 ? ModelFidelityOutcome.Approximated : ModelFidelityOutcome.Exact,
        "animation.clock-value-bounded", string.Create(CultureInfo.InvariantCulture,
            $"Analytic curve bounds admit at most {clockError:R} {precision.Unit} additional channel error from source-clock arithmetic. The preceding source-curve certificate contributes {precision.PriorError:R} {precision.Unit}; their outward-rounded aggregate stays within {precision.Maximum:R} {precision.Unit}. Output key placement retains its separate two-ULP bound. This certificate excludes key-value storage rounding and conversion stages without a declared aggregate bound, which require zero additional clock error."),
        new(precision.Domain, precision.Unit, precision.Maximum, precision.Combined(clockError)));

    /// <summary>Reports a refused clock and records the limitation.</summary>
    private static ModelFidelityRow Refusal(SceneElementRef target, string feature, string code, string reason, List<string> limitations)
    {
        limitations.Add(reason);
        return new(target, feature, ModelFidelityOutcome.Degraded, code, reason);
    }

    /// <summary>Describes what a player must do to reproduce a repeating cycle.</summary>
    private static string CycleText(SceneAnimation clip, (double Seconds, bool Repeats, bool Commensurate) window, CancellationToken token)
    {
        var text = string.Create(CultureInfo.InvariantCulture,
            $"glTF has no repeat setting. The output covers one window of {window.Seconds:R} s under the separate clock-placement and channel-value bounds; the repeating Loop or Reverse cycle is retained in root metadata. ");
        if (!window.Commensurate)
            return text + "The repeating track periods have no common multiple within 64 repetitions, so a player that repeats the clip restarts every track together, which the source does not.";
        var holds = false;
        if (clip.Clock is null)
        {
            foreach (var track in clip.TransformTracks)
            {
                token.ThrowIfCancellationRequested();
                holds |= track.State == SceneAnimationChannelState.Keyed && (track.Clock is null || !ModelGltfClockMap.Repeats(track.Clock));
            }
            foreach (var track in clip.EulerRotationTracks)
            {
                token.ThrowIfCancellationRequested();
                holds |= ModelGltfEulerChannels.HasKeyedAxis(track) && (track.Clock is null || !ModelGltfClockMap.Repeats(track.Clock));
            }
            foreach (var track in clip.MorphTracks) holds |= track.Clock is null || !ModelGltfClockMap.Repeats(track.Clock);
            foreach (var track in clip.MorphTargetTracks)
            {
                token.ThrowIfCancellationRequested();
                holds |= track.Weight.State == SceneAnimationChannelState.Keyed && (track.Clock is null || !ModelGltfClockMap.Repeats(track.Clock));
            }
            foreach (var track in clip.PropertyTracks)
            {
                token.ThrowIfCancellationRequested();
                holds |= track.Curve.State == SceneAnimationChannelState.Keyed && (track.Clock is null || !ModelGltfClockMap.Repeats(track.Clock));
            }
        }
        return holds
            ? text + "Every repeating period divides the window, but the clip also holds tracks that do not repeat; a player that repeats the clip restarts them too."
            : text + "Every repeating period divides the window, so a player can reproduce its cycle schedule by repeating the clip every window.";
    }
}
