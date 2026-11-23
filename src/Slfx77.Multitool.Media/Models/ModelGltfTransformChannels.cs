// SPDX-License-Identifier: 0BSD

using System.Globalization;
using System.Text.Json.Nodes;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Models.Export;

namespace Slfx77.Multitool.Media.Models;

/// <summary>Lowers explicit transform-channel states and accounts for source declarations that ordinary glTF omits.</summary>
internal static class ModelGltfTransformChannels
{
    /// <summary>Identifies channel state or static-value declarations requiring the source-indexed metadata carrier.</summary>
    /// <param name="track">The original source channel.</param>
    /// <returns>Whether its explicit state, static data or clock differs from the legacy keyed contract.</returns>
    internal static bool HasMetadata(SceneTransformTrack track)
    {
        return track.State != SceneAnimationChannelState.Keyed || track.StaticValue is not null ||
               track.Spline is not null || track.GrannyCurve is not null ||
               ModelGltfSourceCurves.IsSource(track.Interpolation) ||
               track.Interpolation is SceneInterpolation.GamebryoCounterWarpedNlerp
                   or SceneInterpolation.GamebryoSquad ||
               track.Clock is not null;
    }

    /// <summary>Identifies clips with source channel declarations to preserve independently of playable output.</summary>
    /// <param name="clip">The source clip with original transform-track order.</param>
    /// <param name="token">Cancels channel traversal.</param>
    /// <returns>Whether any track requires metadata.</returns>
    internal static bool HasMetadata(SceneAnimation clip, CancellationToken token)
    {
        foreach (var track in clip.TransformTracks)
        {
            token.ThrowIfCancellationRequested();
            if (HasMetadata(track))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>Reports whether lowering retains at least one ordinary morph or transform channel.</summary>
    /// <param name="clip">The source clip before state lowering.</param>
    /// <param name="token">Cancels channel traversal.</param>
    /// <returns>True for morphs or driven transform state; curve support is admitted separately.</returns>
    internal static bool HasPlayback(SceneAnimation clip, CancellationToken token)
    {
        return clip.PropertyTracks.Count != 0 || HasStandardPlayback(clip, token);
    }

    /// <summary>Identifies clips with geometry channels independently of separately lowered material pointers.</summary>
    internal static bool HasStandardPlayback(SceneAnimation clip, CancellationToken token)
    {
        if (clip.MorphTracks.Count != 0 || clip.MorphTargetTracks.Count != 0 ||
            clip.EulerRotationTracks.Count != 0 || clip.MatrixTracks.Any(static track => track.GrannySrt is not null ||
                track.Granny2Srt is not null ||
                ModelGltfSingletonMatrix.IsSupported(track)))
        {
            return true;
        }

        foreach (var track in clip.TransformTracks)
        {
            token.ThrowIfCancellationRequested();
            if (track.State != SceneAnimationChannelState.NotDriven)
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>Distinguishes actual keyed timelines from constant-only clips with derived duration-preserving keys.</summary>
    /// <param name="clip">The original source clip.</param>
    /// <param name="token">Cancels channel traversal.</param>
    /// <returns>Whether morph or keyed transform data defines a timeline.</returns>
    internal static bool HasKeyedPlayback(SceneAnimation clip, CancellationToken token)
    {
        if (clip.MorphTracks.Count != 0 || clip.MatrixTracks.Any(static track => track.GrannySrt is not null ||
                track.Granny2Srt is not null ||
                ModelGltfSingletonMatrix.IsSupported(track)))
        {
            return true;
        }

        foreach (var track in clip.TransformTracks)
        {
            token.ThrowIfCancellationRequested();
            if (track.State == SceneAnimationChannelState.Keyed)
            {
                return true;
            }
        }

        foreach (var track in clip.MorphTargetTracks)
        {
            token.ThrowIfCancellationRequested();
            if (track.Weight.State == SceneAnimationChannelState.Keyed)
            {
                return true;
            }
        }

        foreach (var track in clip.PropertyTracks)
        {
            token.ThrowIfCancellationRequested();
            if (track.Curve.State == SceneAnimationChannelState.Keyed)
            {
                return true;
            }
        }

        foreach (var track in clip.EulerRotationTracks)
        {
            token.ThrowIfCancellationRequested();
            if (ModelGltfEulerChannels.HasKeyedAxis(track))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>Reports exact original track identities and refuses unsupported curve conversion before output allocation.</summary>
    /// <param name="track">The structurally validated source transform channel.</param>
    /// <param name="clocked">
    ///     Whether a clip or track clock applies, in which case signed source times are retimed by
    ///     <see cref="ModelGltfClockLowering" /> and the curve stages receive a clock-free view.
    /// </param>
    /// <param name="clipIndex">Its original clip index.</param>
    /// <param name="trackIndex">Its original transform-track ordinal.</param>
    /// <param name="splineBudget">Shared document-wide derived-key accounting.</param>
    /// <param name="outputFactor">The source-unit and requested output-scale factor for local translation bounds.</param>
    /// <param name="limitations">Receives unsupported source-curve reasons.</param>
    /// <param name="token">Cancels conversion admission between keys and components.</param>
    internal static IEnumerable<ModelFidelityRow> Plan(SceneTransformTrack track, bool clocked, int clipIndex,
        int trackIndex,
        double outputFactor, ModelGltfSplineBudget splineBudget, List<string> limitations, CancellationToken token)
    {
        var target = new SceneElementRef(SceneElementKind.Animation, clipIndex);
        var prefix = "animation/transform-tracks/" + trackIndex.ToString(CultureInfo.InvariantCulture);
        track = ModelGltfClockLowering.WithoutClock(track);
        if (track.Interpolation == SceneInterpolation.GamebryoCounterWarpedNlerp)
        {
            yield return ModelGltfGamebryoRotation.Plan(track, clipIndex, trackIndex, splineBudget, limitations, token);
        }
        else if (track.Interpolation == SceneInterpolation.GamebryoSquad)
        {
            yield return ModelGltfGamebryoSquadRotation.Plan(track, clipIndex, trackIndex, splineBudget, limitations,
                token);
        }

        if (track.State == SceneAnimationChannelState.NotDriven)
        {
            yield return new ModelFidelityRow(target, prefix + "/state", ModelFidelityOutcome.Metadata,
                "animation.not-driven-metadata",
                "The explicit NotDriven state, original interpolation and target/property remain in root metadata. No playback channel is emitted, so the authored base component remains active.");
        }
        else if (track.State == SceneAnimationChannelState.Constant)
        {
            yield return new ModelFidelityRow(target, prefix + "/state", ModelFidelityOutcome.Converted,
                "animation.constant-channel",
                "The exact static component becomes STEP keys at zero and a positive authored clip duration, or one key at zero when no positive duration exists. Constant rotations are normalized in the derived keys only. Original Constant state, interpolation and static values remain in metadata; these are derived output keys, not source keys.");
        }

        if (track.State == SceneAnimationChannelState.Keyed && track.StaticValue is not null)
        {
            yield return new ModelFidelityRow(target, prefix + "/fallback", ModelFidelityOutcome.Metadata,
                "animation.fallback-metadata",
                "The exact authored keyed fallback is retained in root metadata. Ordinary GLB playback retains the original keys and endpoint holds without substituting that fallback.");
        }

        if (track.State == SceneAnimationChannelState.Keyed && ModelGltfSourceCurves.IsSource(track.Interpolation))
        {
            yield return ModelGltfSourceCurves.Plan(track.Times, track.Values,
                track.Property == SceneTransformProperty.Rotation ? 4 : 3, track.Interpolation,
                track.TbcParameters, track.TbcEndpoints, clipIndex, trackIndex, "transform-tracks", limitations, token);
        }

        if (track.Spline is { StartSeconds: < 0 } && !clocked)
        {
            // Validation admits a signed spline domain; only a clock can move it into nonnegative GLB time.
            const string reason =
                "A negative spline start requires a clip or track clock; clock-free GLB key times must be nonnegative.";
            limitations.Add(reason);
            yield return new ModelFidelityRow(target, prefix + "/spline", ModelFidelityOutcome.Degraded,
                "animation.bspline-unrepresentable", reason);
        }
        else if (track.Spline is not null)
        {
            yield return ModelGltfBSpline.Plan(track, clipIndex, trackIndex, outputFactor, splineBudget, limitations,
                token);
        }
    }

    /// <summary>Emits only admitted playback channels, preserving old payloads when no new declaration requires stripping.</summary>
    /// <param name="clip">
    ///     The source clip admitted by the model writer, with its clocks classified by
    ///     <see cref="ModelGltfClockLowering" />.
    /// </param>
    /// <param name="token">Cancels per-channel work.</param>
    /// <param name="outputFactor">The translation-unit factor already admitted by the writer.</param>
    /// <returns>
    ///     Constant keys, untouched ordinary keys, retimed keys under a clip or track clock, and no channel for explicit
    ///     NotDriven state.
    /// </returns>
    internal static IEnumerable<SceneTransformTrack> Lower(SceneAnimation clip, CancellationToken token,
        double outputFactor = 1)
    {
        (double Seconds, bool Repeats, bool Commensurate)? window =
            ModelGltfClockLowering.HasClock(clip, token) ? ModelGltfClockLowering.Window(clip, token) : null;
        foreach (var track in clip.TransformTracks)
        {
            token.ThrowIfCancellationRequested();
            if (track.State == SceneAnimationChannelState.NotDriven)
            {
                continue;
            }

            if (track.State == SceneAnimationChannelState.Constant)
            {
                yield return Constant(track, clip.DurationSeconds);
                continue;
            }

            if (track.GrannyCurve is not null)
            {
                yield return ModelGltfGrannyNumeric.Prepare(clip, track, outputFactor, token).Track;
                continue;
            }

            var lowered = LowerKeyed(ModelGltfClockLowering.WithoutClock(track), token);
            yield return window is { } timeline && (clip.Clock is not null || track.Clock is not null)
                ? ModelGltfClockLowering.Retime(lowered, clip, track, timeline, token, outputFactor)
                : lowered;
        }
    }

    /// <summary>Lowers one clock-free keyed channel to LINEAR, STEP or CUBICSPLINE keys in its own source time.</summary>
    /// <param name="track">
    ///     A keyed channel without a clock; clocks are applied afterwards by
    ///     <see cref="ModelGltfClockLowering" />.
    /// </param>
    /// <param name="token">Cancels curve conversion.</param>
    /// <returns>The original track when nothing needs lowering, otherwise a derived track.</returns>
    /// <exception cref="NotSupportedException">The track still declares a clock.</exception>
    internal static SceneTransformTrack LowerKeyed(SceneTransformTrack track, CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        if (track.Clock is not null)
        {
            throw new NotSupportedException("Declared transform clocks require explicit GLB timeline lowering.");
        }

        if (track.GrannyCurve is not null)
        {
            throw new NotSupportedException("Granny component lowering requires the complete clip interval.");
        }

        if (track.Interpolation == SceneInterpolation.GamebryoCounterWarpedNlerp)
        {
            return ModelGltfGamebryoRotation.Lower(track, token);
        }

        if (track.Interpolation == SceneInterpolation.GamebryoSquad)
        {
            return ModelGltfGamebryoSquadRotation.Lower(track, token);
        }

        if (track.Spline is not null)
        {
            return ModelGltfBSpline.Lower(track, token);
        }

        if (ModelGltfSourceCurves.IsSource(track.Interpolation))
        {
            var result = ModelGltfSourceCurves.Lower(track.Times, track.Values,
                track.Property == SceneTransformProperty.Rotation ? 4 : 3, track.Interpolation,
                track.TbcParameters, track.TbcEndpoints, token);
            return new SceneTransformTrack(track.NodeIndex, track.Property, track.Times, result.Values,
                result.Interpolation);
        }

        if (track.StaticValue is not null)
        {
            return new SceneTransformTrack(track.NodeIndex, track.Property, track.Times, track.Values,
                track.Interpolation);
        }

        return track;
    }

    /// <summary>Turns an exact static component into STEP keys at zero and a positive authored duration.</summary>
    /// <param name="track">A Constant channel; its clock, if any, has no effect on a value that does not vary.</param>
    /// <param name="duration">The clip's authored duration, or null.</param>
    /// <returns>One or two derived STEP keys; rotations are normalized in the derived keys only.</returns>
    private static SceneTransformTrack Constant(SceneTransformTrack track, float? duration)
    {
        var value = track.StaticValue!;
        var times = duration is > 0 ? new[] { 0f, duration.Value } : [0f];
        var values = new float[value.Count * times.Length];
        var divisor = 1d;
        if (track.Property == SceneTransformProperty.Rotation)
        {
            double squared = 0;
            foreach (var component in value)
            {
                squared += (double)component * component;
            }

            divisor = Math.Sqrt(squared);
        }

        for (var key = 0; key < times.Length; key++)
        for (var component = 0; component < value.Count; component++)
        {
            values[key * value.Count + component] = (float)(value[component] / divisor);
        }

        return new SceneTransformTrack(track.NodeIndex, track.Property, times, values, SceneInterpolation.Step);
    }

    /// <summary>Reserves an upper bound for each retained declaration before its JSON tree is allocated.</summary>
    /// <param name="clip">The source clip with validated three- or four-component static values.</param>
    /// <param name="token">Cancels channel traversal.</param>
    /// <returns>The conservative UTF-8 byte extent of all retained transform rows.</returns>
    /// <exception cref="NotSupportedException">The rows exceed the shared four MiB metadata limit.</exception>
    internal static long Reservation(SceneAnimation clip, CancellationToken token)
    {
        long bytes = 0;
        foreach (var track in clip.TransformTracks)
        {
            token.ThrowIfCancellationRequested();
            if (HasMetadata(track))
            {
                bytes += 512 + (long)(track.StaticValue?.Count ?? 0) * 32 +
                         ModelGltfSourceCurves.Reservation(track.TbcParameters, track.TbcEndpoints) +
                         (track.Spline is null ? 0 : 512) +
                         (track.GrannyCurve is { } granny
                             ? 512 + 32L * (granny.Times.Count + (long)granny.ControlPoints.Count)
                             : 0);
            }

            if (bytes > ModelGltfCarriers.MaximumMetadataBytes)
            {
                throw new NotSupportedException(
                    "The GLB transform-channel metadata exceeds the four MiB carrier budget.");
            }
        }

        return bytes;
    }

    /// <summary>Retains explicit source state, interpolation, target, static values and clock without fabricating source keys.</summary>
    /// <param name="clip">The original clip, whose channel indices precede omission or conversion.</param>
    /// <param name="token">Cancels per-channel and component traversal.</param>
    /// <returns>Only declared state/fallback rows, in original transform-track order.</returns>
    internal static JsonArray Create(SceneAnimation clip, CancellationToken token)
    {
        var result = new JsonArray();
        for (var index = 0; index < clip.TransformTracks.Count; index++)
        {
            token.ThrowIfCancellationRequested();
            var track = clip.TransformTracks[index];
            if (!HasMetadata(track))
            {
                continue;
            }

            var row = new JsonObject
            {
                ["sourceTrack"] = index, ["sourceNode"] = track.NodeIndex,
                ["property"] = track.Property.ToString(), ["state"] = track.State.ToString(),
                ["interpolation"] = track.Interpolation.ToString()
            };
            if (track.StaticValue is { } value)
            {
                var values = new JsonArray();
                foreach (var component in value)
                {
                    token.ThrowIfCancellationRequested();
                    values.Add(JsonValue.Create(component));
                }

                row["staticValue"] = values;
            }

            ModelGltfSourceCurves.AppendMetadata(row, track.TbcParameters, track.TbcEndpoints, token);
            if (track.GamebryoSquadPolicy is { } policy)
            {
                row["gamebryoSquadPolicy"] = policy.ToString();
            }

            if (track.Spline is { } spline)
            {
                row["spline"] = ModelGltfBSpline.Descriptor(spline);
            }

            if (track.GrannyCurve is { } granny)
            {
                row["grannyCurve"] = ModelGltfGrannyNumeric.Descriptor(granny, token);
            }

            if (track.Clock is { } clock)
            {
                row["clock"] = ModelGltfClockLowering.Descriptor(clock);
            }

            result.Add(row);
        }

        return result;
    }
}
