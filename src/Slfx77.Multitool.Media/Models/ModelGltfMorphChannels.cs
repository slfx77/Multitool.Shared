// SPDX-License-Identifier: 0BSD
using System.Text.Json.Nodes;
using Slfx77.Multitool.Core.Models;

namespace Slfx77.Multitool.Media.Models;

/// <summary>Lowers source morph curves through the common tangent conversion and retains their source-indexed declarations.</summary>
internal static class ModelGltfMorphChannels
{
    /// <summary>Finds nonstandard source curve declarations that require metadata and explicit lowering.</summary>
    internal static bool HasMetadata(SceneAnimation clip, CancellationToken token)
    {
        foreach (var track in clip.MorphTracks)
        {
            token.ThrowIfCancellationRequested();
            if (ModelGltfSourceCurves.IsSource(track.Interpolation)) return true;
        }
        return false;
    }

    /// <summary>Shares old morph payloads and creates derivative data only for admitted Hermite/TBC channels.</summary>
    internal static IEnumerable<SceneMorphTrack> Lower(SceneAnimation clip, CancellationToken token)
    {
        foreach (var track in clip.MorphTracks)
        {
            token.ThrowIfCancellationRequested();
            if (!ModelGltfSourceCurves.IsSource(track.Interpolation)) { yield return track; continue; }
            if (track.Clock is not null) throw new NotSupportedException("Declared morph clocks require explicit GLB timeline lowering.");
            var result = ModelGltfSourceCurves.Lower(track.Times, track.Weights, track.TargetCount, track.Interpolation,
                track.TbcParameters, track.TbcEndpoints, token);
            yield return new(track.NodeIndex, track.TargetCount, track.Times, result.Values, result.Interpolation);
        }
    }

    /// <summary>Bounds every retained morph declaration and its parameter vectors before JSON allocation.</summary>
    internal static long Reservation(SceneAnimation clip, CancellationToken token)
    {
        long bytes = 0;
        foreach (var track in clip.MorphTracks)
        {
            token.ThrowIfCancellationRequested();
            if (ModelGltfSourceCurves.IsSource(track.Interpolation))
                bytes += 512 + ModelGltfSourceCurves.Reservation(track.TbcParameters, track.TbcEndpoints);
            if (bytes > ModelGltfCarriers.MaximumMetadataBytes)
                throw new NotSupportedException("The GLB morph-channel metadata exceeds the four MiB carrier budget.");
        }
        return bytes;
    }

    /// <summary>Retains exact source morph ordinals, target width, interpolation and supplied TBC declarations.</summary>
    internal static JsonArray Create(SceneAnimation clip, CancellationToken token)
    {
        var result = new JsonArray();
        for (var index = 0; index < clip.MorphTracks.Count; index++)
        {
            token.ThrowIfCancellationRequested();
            var track = clip.MorphTracks[index];
            if (!ModelGltfSourceCurves.IsSource(track.Interpolation)) continue;
            var row = new JsonObject { ["sourceTrack"] = index, ["sourceNode"] = track.NodeIndex,
                ["targetCount"] = track.TargetCount, ["interpolation"] = track.Interpolation.ToString() };
            ModelGltfSourceCurves.AppendMetadata(row, track.TbcParameters, track.TbcEndpoints, token);
            result.Add(row);
        }
        return result;
    }
}
