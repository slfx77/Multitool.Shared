// SPDX-License-Identifier: 0BSD

using System.Globalization;
using System.Text.Json.Nodes;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Models.Export;

namespace Slfx77.Multitool.Media.Models;

/// <summary>
///     Admits declared animation clocks explicitly and carries clocks, nonvisual timing and text events by original
///     clip index.
/// </summary>
internal static class ModelGltfAnimationMetadata
{
    /// <summary>The versioned root carrier for source animation timing and ordered text events.</summary>
    internal const string ExtrasName = "multitoolAnimationMetadata";

    /// <summary>Finds unlowered Squad curves before the direct graph path can interpret quaternion inner points as keys.</summary>
    /// <param name="clip">The original clip, including any ordinary channels beside Squad.</param>
    /// <param name="token">Cancels between source declarations.</param>
    /// <returns>
    ///     True when the clip still carries a Squad track; the model writer lowers it, under either normalization policy,
    ///     through <see cref="ModelGltfGamebryoSquadRotation" />.
    /// </returns>
    internal static bool HasGamebryoSquad(SceneAnimation clip, CancellationToken token)
    {
        foreach (var track in clip.TransformTracks)
        {
            token.ThrowIfCancellationRequested();
            if (track.Interpolation == SceneInterpolation.GamebryoSquad)
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>Reports each lowered or unsupported clock and each exactly retained nonvisual metadata collection.</summary>
    /// <param name="clip">The immutable source clip.</param>
    /// <param name="index">Its original document ordinal, independent of its display name.</param>
    /// <param name="splineBudget">Shared document-wide derived-key accounting.</param>
    /// <param name="outputFactor">Source-unit and requested output-scale factor for local curve bounds.</param>
    /// <param name="limitations">Receives reasons that prevent publication rather than silently changing playback.</param>
    /// <param name="token">Cancels traversal of track declarations.</param>
    internal static IEnumerable<ModelFidelityRow> Plan(SceneAnimation clip, int index, double outputFactor,
        ModelGltfSplineBudget splineBudget, List<string> limitations,
        CancellationToken token)
    {
        var target = new SceneElementRef(SceneElementKind.Animation, index);
        for (var track = 0; track < clip.TransformTracks.Count; track++)
        {
            token.ThrowIfCancellationRequested();
            var channel = clip.TransformTracks[track];
            var clocked = clip.Clock is not null || channel.Clock is not null;
            if (channel.GrannyCurve is not null)
            {
                foreach (var row in ModelGltfGrannyNumeric.Plan(clip, channel, index, track, outputFactor,
                             splineBudget, limitations, token))
                {
                    yield return row;
                }
            }

            foreach (var row in ModelGltfTransformChannels.Plan(channel, clocked, index, track, outputFactor,
                         splineBudget, limitations, token))
            {
                yield return row;
            }
        }

        for (var track = 0; track < clip.MorphTracks.Count; track++)
        {
            token.ThrowIfCancellationRequested();
            var morph = clip.MorphTracks[track];
            if (ModelGltfSourceCurves.IsSource(morph.Interpolation))
            {
                yield return ModelGltfSourceCurves.Plan(morph.Times, morph.Weights, morph.TargetCount,
                    morph.Interpolation,
                    morph.TbcParameters, morph.TbcEndpoints, index, track, "morph-tracks", limitations, token);
            }
        }

        for (var track = 0; track < clip.MorphTargetTracks.Count; track++)
        {
            token.ThrowIfCancellationRequested();
            if (!IsUnicodeText(clip.MorphTargetTracks[track].SourcePolicy?.Evidence, token))
            {
                yield return InvalidTextRow(target,
                    "animation/morph-target-tracks/" + track.ToString(CultureInfo.InvariantCulture) + "/source-policy",
                    limitations);
            }
        }

        for (var track = 0; track < clip.EulerRotationTracks.Count; track++)
        {
            token.ThrowIfCancellationRequested();
            if (!IsUnicodeText(clip.EulerRotationTracks[track].SourcePolicy?.Evidence, token))
            {
                yield return InvalidTextRow(target,
                    "animation/euler-rotation-tracks/" + track.ToString(CultureInfo.InvariantCulture) +
                    "/source-policy", limitations);
            }
        }

        foreach (var row in ModelGltfClockLowering.Plan(clip, index, splineBudget, limitations, token, outputFactor))
        {
            yield return row;
        }

        for (var track = 0; track < clip.MatrixTracks.Count; track++)
        {
            token.ThrowIfCancellationRequested();
            if (clip.MatrixTracks[track].Clock is not null && clip.MatrixTracks[track].GrannySrt is null &&
                clip.MatrixTracks[track].Granny2Srt is null)
            {
                yield return MatrixClockRow(target,
                    "animation/matrix-tracks/" + track.ToString(CultureInfo.InvariantCulture) + "/clock", limitations);
            }
        }

        if (clip.Timing is not null || clip.Events.Count != 0 || clip.Clock is not null ||
            HasChannelMetadata(clip, token))
        {
            if (!IsUnicodeText(clip.Name, token))
            {
                yield return InvalidTextRow(target, "animation/name", limitations);
            }
        }

        if (clip.Timing is { } timing)
        {
            yield return !IsUnicodeText(timing.RawRateUnit, token) || !IsUnicodeText(timing.Evidence, token)
                ? InvalidTextRow(target, "animation/timing", limitations)
                : new ModelFidelityRow(target, "animation/timing", ModelFidelityOutcome.Metadata,
                    "animation.timing-metadata",
                    "The declared frame rate, original rate/unit, provenance and evidence are retained in source-indexed root metadata. They do not change standard GLB key times.");
        }

        if (clip.Events.Count != 0)
        {
            var valid = true;
            foreach (var item in clip.Events)
            {
                token.ThrowIfCancellationRequested();
                valid &= IsUnicodeText(item.Text, token);
            }

            yield return !valid
                ? InvalidTextRow(target, "animation/events", limitations)
                : new ModelFidelityRow(target, "animation/events", ModelFidelityOutcome.Metadata,
                    "animation.events-metadata",
                    "Every text event retains its original ordinal, source time and text in root metadata. Standard GLB playback does not execute these events.");
        }
    }

    /// <summary>Finds source transform or morph declarations retained by the shared animation carrier.</summary>
    internal static bool HasChannelMetadata(SceneAnimation clip, CancellationToken token)
    {
        return ModelGltfTransformChannels.HasMetadata(clip, token) || ModelGltfMorphChannels.HasMetadata(clip, token) ||
               clip.MorphTargetTracks.Count != 0 || clip.PropertyTracks.Count != 0 ||
               clip.EulerRotationTracks.Count != 0 || clip.MatrixTracks.Any(static track =>
                   track.GrannySrt is not null || track.Granny2Srt is not null ||
                   ModelGltfSingletonMatrix.IsSupported(track));
    }

    /// <summary>Blocks publication of a matrix-track clock, which the clock stage does not lower.</summary>
    private static ModelFidelityRow MatrixClockRow(SceneElementRef target, string feature, List<string> limitations)
    {
        const string reason =
            "Declared matrix-track clocks require explicit timeline lowering, which this writer does not provide for matrix channels; unchanged source keys would not preserve their playback behavior.";
        limitations.Add(reason);
        return new ModelFidelityRow(target, feature, ModelFidelityOutcome.Degraded, "animation.clock-unsupported",
            reason);
    }

    /// <summary>Reports source text that ordinary JSON cannot preserve without replacing an unpaired UTF-16 code unit.</summary>
    private static ModelFidelityRow InvalidTextRow(SceneElementRef target, string feature, List<string> limitations)
    {
        const string reason =
            "Animation metadata contains unpaired UTF-16 code units. The GLB JSON carrier cannot retain those units exactly and does not replace them silently.";
        limitations.Add(reason);
        return new ModelFidelityRow(target, feature, ModelFidelityOutcome.Degraded, "animation.text-unsupported",
            reason);
    }

    /// <summary>Checks paired UTF-16 without normalization or replacement, accepting null as an absent optional field.</summary>
    /// <param name="text">The original source field.</param>
    /// <param name="token">Cancels bounded intervals of long-text traversal.</param>
    /// <returns>True when every surrogate belongs to a valid high/low pair.</returns>
    private static bool IsUnicodeText(string? text, CancellationToken token)
    {
        if (text is null)
        {
            return true;
        }

        for (var index = 0; index < text.Length; index++)
        {
            if ((index & 1023) <= 1)
            {
                token.ThrowIfCancellationRequested();
            }

            if (!char.IsSurrogate(text[index]))
            {
                continue;
            }

            if (!char.IsHighSurrogate(text[index]) || index + 1 == text.Length || !char.IsLowSurrogate(text[index + 1]))
            {
                return false;
            }

            index++;
        }

        return true;
    }

    /// <summary>Prevents direct carrier creation from replacing malformed source text after admission was bypassed.</summary>
    internal static void RequireUnicodeText(string? text, CancellationToken token)
    {
        if (!IsUnicodeText(text, token))
        {
            throw new NotSupportedException(
                "The GLB animation metadata carrier cannot preserve unpaired UTF-16 code units.");
        }
    }

    /// <summary>
    ///     Rejects declarations without a direct-path carrier, including linear-slot targets, allowing the explicit
    ///     version-two native matrix clocks.
    /// </summary>
    /// <param name="source">The original document, or an admitted model writer's already lowered document.</param>
    /// <param name="token">Cancels checks before graph allocation.</param>
    /// <remarks>
    ///     A linear-slot node that a component, Euler or basis channel targets (<see cref="SceneLinearRestFidelity.Targets" />
    ///     )
    ///     is refused first, before any clip-specific refusal: the hierarchy would write its exact rest as a glTF matrix,
    ///     and a glTF node cannot hold a matrix beside TRS channels. The model writer's lowered document holds no such
    ///     node; an undriven linear-slot node keeps the matrix path.
    /// </remarks>
    internal static void RequireLegacyAdmission(ModelDocument source, CancellationToken token)
    {
        var linearTargets = SceneLinearRestFidelity.Targets(source, token);
        if (linearTargets.Count != 0)
        {
            throw new NotSupportedException(string.Create(CultureInfo.InvariantCulture,
                $"Node {linearTargets[0]} keeps an exact linear-slot rest beside component, Euler or basis channels; a glTF node cannot hold that matrix beside TRS channels. The model GLB writer lowers it and reports the approximation."));
        }

        for (var index = 0; index < source.Animations.Count; index++)
        {
            token.ThrowIfCancellationRequested();
            var clip = source.Animations[index];
            var nativeMatrices = clip.MatrixTracks.Any(static track => track.GrannySrt is not null);
            if (HasGamebryoSquad(clip, token))
            {
                throw new NotSupportedException(string.Create(CultureInfo.InvariantCulture,
                    $"Animation {index} declares Gamebryo Squad; its nested FastNormalize curve requires the model writer's certified lowering before direct publication."));
            }

            if (clip.EulerRotationTracks.Count != 0 || clip.PropertyTracks.Count != 0 ||
                clip.MorphTargetTracks.Count != 0)
            {
                throw new NotSupportedException(string.Create(CultureInfo.InvariantCulture,
                    $"Animation {index} declares Euler rotation, property or per-target morph tracks that the scene GLB builder cannot preserve; explicit collection lowering is required."));
            }

            if ((clip.Clock is not null &&
                 (!nativeMatrices || clip.TransformTracks.Count != 0 || clip.MorphTracks.Count != 0)) ||
                clip.Timing is not null || clip.Events.Count != 0)
            {
                throw new NotSupportedException(string.Create(CultureInfo.InvariantCulture,
                    $"Animation {index} declares a clock, timing or text events that the direct scene GLB path cannot preserve. Use the model writer's explicit admission report."));
            }

            foreach (var track in clip.TransformTracks)
            {
                token.ThrowIfCancellationRequested();
                if (track.Clock is not null)
                {
                    throw UnsupportedTrackClock(index);
                }

                if (ModelGltfTransformChannels.HasMetadata(track) || track.Spline is not null ||
                    track.Interpolation == SceneInterpolation.BSpline)
                {
                    throw new NotSupportedException(string.Create(CultureInfo.InvariantCulture,
                        $"Animation {index} declares transform-channel states, fallback data or source interpolation requiring explicit model-writer admission and lowering."));
                }
            }

            foreach (var track in clip.MorphTracks)
            {
                token.ThrowIfCancellationRequested();
                if (track.Clock is not null)
                {
                    throw UnsupportedTrackClock(index);
                }

                if (ModelGltfSourceCurves.IsSource(track.Interpolation))
                {
                    throw new NotSupportedException(string.Create(CultureInfo.InvariantCulture,
                        $"Animation {index} declares source morph tangents requiring explicit model-writer conversion."));
                }
            }

            foreach (var track in clip.MatrixTracks)
            {
                token.ThrowIfCancellationRequested();
                if (track.Clock is not null && !nativeMatrices)
                {
                    throw UnsupportedTrackClock(index);
                }
            }
        }
    }

    /// <summary>Identifies the original clip when direct export would discard a declared per-track playback clock.</summary>
    private static NotSupportedException UnsupportedTrackClock(int index)
    {
        return new NotSupportedException(string.Create(CultureInfo.InvariantCulture,
            $"Animation {index} has a track clock that requires explicit GLB timeline lowering; unchanged keys cannot be written."));
    }

    /// <summary>Conservatively reserves every metadata byte before allocating the JSON tree, without truncating text.</summary>
    /// <param name="source">The original immutable animation declarations.</param>
    /// <param name="token">Cancels per clip and event.</param>
    /// <returns>A bounded reservation for the root carrier, zero when no metadata is declared.</returns>
    internal static long Reservation(ModelDocument source, CancellationToken token)
    {
        return Reservation(source, null, token);
    }

    /// <summary>Reserves original metadata plus clip identities newly required by static exclusive omissions.</summary>
    /// <param name="source">Original immutable clips and metadata strings.</param>
    /// <param name="layers">Optional selected-layer decisions used by carrier creation.</param>
    /// <param name="token">Cancels channel and text accounting.</param>
    /// <returns>The conservative bounded carrier size.</returns>
    internal static long Reservation(ModelDocument source, ModelGltfLayerPlan? layers, CancellationToken token)
    {
        long bytes = 0;
        foreach (var clip in source.Animations)
        {
            token.ThrowIfCancellationRequested();
            if (!ModelGltfExclusiveMorphs.Affects(clip, layers, token) &&
                clip.Timing is null && clip.Events.Count == 0 && clip.Clock is null &&
                !HasChannelMetadata(clip, token))
            {
                continue;
            }

            Add(ref bytes, 512);
            if (ModelGltfClockLowering.HasClock(clip, token))
            {
                Add(ref bytes, 512);
            }

            Add(ref bytes, ModelGltfTransformChannels.Reservation(clip, token));
            Add(ref bytes, ModelGltfMorphChannels.Reservation(clip, token));
            Add(ref bytes, ModelGltfMorphTargetMetadata.Reservation(clip, token));
            Add(ref bytes, ModelGltfPropertyMetadata.Reservation(clip, token));
            Add(ref bytes, ModelGltfEulerMetadata.Reservation(clip, token));
            Add(ref bytes, 4 + (long)clip.Name.Length * 6);
            RequireUnicodeText(clip.Name, token);
            if (clip.Timing is { } timing)
            {
                Add(ref bytes, 512);
                Add(ref bytes, 4 + (long)(timing.RawRateUnit?.Length ?? 0) * 6);
                Add(ref bytes, 4 + (long)(timing.Evidence?.Length ?? 0) * 6);
                RequireUnicodeText(timing.RawRateUnit, token);
                RequireUnicodeText(timing.Evidence, token);
            }

            foreach (var item in clip.Events)
            {
                token.ThrowIfCancellationRequested();
                Add(ref bytes, 128 + (long)item.Text.Length * 6);
                RequireUnicodeText(item.Text, token);
            }
        }

        return bytes == 0 ? 0 : bytes + 128;
    }

    /// <summary>Accumulates bounded metadata reservations without permitting integer overflow or oversized JSON allocation.</summary>
    private static void Add(ref long bytes, long amount)
    {
        if (amount > ModelGltfCarriers.MaximumMetadataBytes - bytes)
        {
            throw new NotSupportedException("The GLB animation metadata exceeds the four MiB carrier budget.");
        }

        bytes += amount;
    }

    /// <summary>
    ///     Copies clocks, rate declarations and every event exactly, preserving duplicate names and equal-time event
    ///     order.
    /// </summary>
    /// <param name="source">The original document whose standard channels were admitted and retimed separately.</param>
    /// <param name="token">Cancels per clip and event before carrier publication.</param>
    /// <param name="animationMap">Exact emitted clip correspondence, or null for legacy source-playback inference.</param>
    /// <returns>A versioned source-indexed carrier, or null for legacy documents without the new metadata.</returns>
    internal static JsonObject? Create(ModelDocument source, CancellationToken token,
        ModelGltfAnimationMap? animationMap = null)
    {
        return Create(source, null, token, animationMap);
    }

    /// <summary>Retains original clip and track metadata while mapping only the selected playback clips to output indices.</summary>
    /// <param name="source">Original clips, including the omitted exclusive alternatives.</param>
    /// <param name="layers">Optional source-bound layer decisions applied to standard channels.</param>
    /// <param name="token">Cancels channel and metadata enumeration.</param>
    /// <param name="animationMap">Exact emitted clip correspondence, or null for legacy source/layer playback inference.</param>
    /// <returns>The versioned carrier, or null when neither metadata nor selection omissions need one.</returns>
    /// <remarks>The optional fallback predicts playback from source declarations; it is not an emitted-output receipt.</remarks>
    internal static JsonObject? Create(ModelDocument source, ModelGltfLayerPlan? layers, CancellationToken token,
        ModelGltfAnimationMap? animationMap = null)
    {
        token.ThrowIfCancellationRequested();
        animationMap?.RequireCounts(source.Animations.Count, animationMap.PreparedCount);
        var clips = new JsonArray();
        var outputIndex = 0;
        for (var index = 0; index < source.Animations.Count; index++)
        {
            token.ThrowIfCancellationRequested();
            var clip = source.Animations[index];
            var selected = ModelGltfExclusiveMorphs.Filter(clip, layers, token);
            int? outputAnimation;
            if (animationMap is not null)
            {
                outputAnimation = animationMap.OutputIndex(index);
            }
            else
            {
                outputAnimation = ModelGltfTransformChannels.HasPlayback(selected, token) ? outputIndex++ : null;
            }

            if (ReferenceEquals(selected, clip) && clip.Timing is null && clip.Events.Count == 0 &&
                clip.Clock is null && !HasChannelMetadata(clip, token))
            {
                continue;
            }

            var row = new JsonObject
            {
                ["sourceAnimation"] = index, ["outputAnimation"] = outputAnimation,
                ["name"] = clip.Name, ["durationSeconds"] = clip.DurationSeconds
            };
            if (clip.Clock is { } clock)
            {
                row["clock"] = ModelGltfClockLowering.Descriptor(clock);
            }

            if (outputAnimation is not null && ModelGltfClockLowering.HasClock(clip, token))
            {
                row["outputWindowSeconds"] = ModelGltfClockLowering.Window(clip, token).Seconds;
            }

            if (clip.Timing is { } timing)
            {
                row["timing"] = new JsonObject
                {
                    ["framesPerSecond"] = timing.FramesPerSecond, ["rawRate"] = timing.RawRate,
                    ["rawRateUnit"] = timing.RawRateUnit, ["provenance"] = timing.Provenance.ToString(),
                    ["evidence"] = timing.Evidence
                };
            }

            if (clip.Events.Count != 0)
            {
                var events = new JsonArray();
                for (var ordinal = 0; ordinal < clip.Events.Count; ordinal++)
                {
                    token.ThrowIfCancellationRequested();
                    var item = clip.Events[ordinal];
                    events.Add(new JsonObject
                        { ["ordinal"] = ordinal, ["timeSeconds"] = item.TimeSeconds, ["text"] = item.Text });
                }

                row["events"] = events;
            }

            if (ModelGltfTransformChannels.HasMetadata(clip, token))
            {
                row["transformTracks"] = ModelGltfTransformChannels.Create(clip, token);
            }

            if (ModelGltfMorphChannels.HasMetadata(clip, token))
            {
                row["morphTracks"] = ModelGltfMorphChannels.Create(clip, token);
            }

            if (clip.MorphTargetTracks.Count != 0)
            {
                row["morphTargetTracks"] = ModelGltfMorphTargetMetadata.Create(clip, token);
            }

            if (clip.PropertyTracks.Count != 0)
            {
                row["propertyTracks"] = ModelGltfPropertyMetadata.Create(clip, token);
            }

            if (clip.EulerRotationTracks.Count != 0)
            {
                row["eulerRotationTracks"] = ModelGltfEulerMetadata.Create(clip, token);
            }

            clips.Add(row);
        }

        return clips.Count == 0 ? null : new JsonObject { ["version"] = 1, ["clips"] = clips };
    }
}
