// SPDX-License-Identifier: 0BSD

using System.Text.Json.Nodes;
using Slfx77.Multitool.Core.Models;

namespace Slfx77.Multitool.Media.Models;

/// <summary>
///     Lowers source morph curves through the common tangent conversion and retains their source-indexed
///     declarations.
/// </summary>
internal static class ModelGltfMorphChannels
{
    /// <summary>Finds nonstandard source curve or clock declarations that require metadata and explicit lowering.</summary>
    internal static bool HasMetadata(SceneAnimation clip, CancellationToken token)
    {
        foreach (var track in clip.MorphTracks)
        {
            token.ThrowIfCancellationRequested();
            if (HasMetadata(track))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>Whether one morph channel declares a source curve or a clock that ordinary glTF omits.</summary>
    /// <param name="track">The original source channel.</param>
    /// <returns>True when the channel needs a source-indexed metadata row.</returns>
    internal static bool HasMetadata(SceneMorphTrack track)
    {
        return ModelGltfSourceCurves.IsSource(track.Interpolation) || track.Clock is not null;
    }

    /// <summary>
    ///     Shares old morph payloads, creates derivative data only for admitted Hermite/TBC channels, and retimes clocked
    ///     channels.
    /// </summary>
    internal static IEnumerable<SceneMorphTrack> Lower(SceneAnimation clip, CancellationToken token)
    {
        return Lower(clip, null, token);
    }

    /// <summary>Lowers retained morph targets while deriving clocks from the complete original clip.</summary>
    /// <param name="clip">The original immutable channel and timeline domain.</param>
    /// <param name="layers">Optional static exclusive-layer omissions already reported by draw planning.</param>
    /// <param name="token">Cancels channel lowering.</param>
    /// <returns>Original-node channels for the selected geometry only.</returns>
    internal static IEnumerable<SceneMorphTrack> Lower(SceneAnimation clip, ModelGltfLayerPlan? layers,
        CancellationToken token)
    {
        (double Seconds, bool Repeats, bool Commensurate)? window =
            ModelGltfClockLowering.HasClock(clip, token) ? ModelGltfClockLowering.Window(clip, token) : null;
        foreach (var track in clip.MorphTracks)
        {
            token.ThrowIfCancellationRequested();
            if (ModelGltfExclusiveMorphs.Omits(layers, track.NodeIndex))
            {
                continue;
            }

            var lowered = LowerOne(ModelGltfClockLowering.WithoutClock(track), token);
            yield return window is { } timeline && (clip.Clock is not null || track.Clock is not null)
                ? ModelGltfClockLowering.Retime(lowered, clip, track, timeline, token)
                : lowered;
        }
    }

    /// <summary>Lowers one clock-free morph channel to LINEAR, STEP or CUBICSPLINE keys in its own source time.</summary>
    /// <param name="track">
    ///     A morph channel without a clock; clocks are applied afterwards by
    ///     <see cref="ModelGltfClockLowering" />.
    /// </param>
    /// <param name="token">Cancels curve conversion.</param>
    /// <returns>The original track unless a Hermite or TBC source curve needs derivative conversion.</returns>
    /// <exception cref="NotSupportedException">The track still declares a clock.</exception>
    internal static SceneMorphTrack LowerOne(SceneMorphTrack track, CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        if (track.Clock is not null)
        {
            throw new NotSupportedException("Declared morph clocks require explicit GLB timeline lowering.");
        }

        if (!ModelGltfSourceCurves.IsSource(track.Interpolation))
        {
            return track;
        }

        var result = ModelGltfSourceCurves.Lower(track.Times, track.Weights, track.TargetCount, track.Interpolation,
            track.TbcParameters, track.TbcEndpoints, token);
        return new SceneMorphTrack(track.NodeIndex, track.TargetCount, track.Times, result.Values,
            result.Interpolation);
    }

    /// <summary>Bounds every retained morph declaration and its parameter vectors before JSON allocation.</summary>
    internal static long Reservation(SceneAnimation clip, CancellationToken token)
    {
        long bytes = 0;
        foreach (var track in clip.MorphTracks)
        {
            token.ThrowIfCancellationRequested();
            if (HasMetadata(track))
            {
                bytes += 512 + ModelGltfSourceCurves.Reservation(track.TbcParameters, track.TbcEndpoints);
            }

            if (bytes > ModelGltfCarriers.MaximumMetadataBytes)
            {
                throw new NotSupportedException("The GLB morph-channel metadata exceeds the four MiB carrier budget.");
            }
        }

        return bytes;
    }

    /// <summary>Retains exact source morph ordinals, target width, interpolation, supplied TBC declarations and clocks.</summary>
    internal static JsonArray Create(SceneAnimation clip, CancellationToken token)
    {
        var result = new JsonArray();
        for (var index = 0; index < clip.MorphTracks.Count; index++)
        {
            token.ThrowIfCancellationRequested();
            var track = clip.MorphTracks[index];
            if (!HasMetadata(track))
            {
                continue;
            }

            var row = new JsonObject
            {
                ["sourceTrack"] = index, ["sourceNode"] = track.NodeIndex,
                ["targetCount"] = track.TargetCount, ["interpolation"] = track.Interpolation.ToString()
            };
            ModelGltfSourceCurves.AppendMetadata(row, track.TbcParameters, track.TbcEndpoints, token);
            if (track.Clock is { } clock)
            {
                row["clock"] = ModelGltfClockLowering.Descriptor(clock);
            }

            result.Add(row);
        }

        return result;
    }
}
