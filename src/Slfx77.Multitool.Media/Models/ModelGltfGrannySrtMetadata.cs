// SPDX-License-Identifier: 0BSD

using System.Text;
using System.Text.Json.Nodes;
using SharpGLTF.Schema2;
using Slfx77.Multitool.Core.Models;

namespace Slfx77.Multitool.Media.Models;

/// <summary>Retains raw native sources as explicitly nonexecuting evidence beside ordinary factored GLB channels.</summary>
internal static class ModelGltfGrannySrtMetadata
{
    /// <summary>The source-only carrier never activates the native matrix-animation import protocol.</summary>
    internal const string ExtrasName = "multitoolGrannySrtSources";

    /// <summary>Preserves complete raw scalar bits, original clip/track identities and actual helper/output correspondence.</summary>
    /// <param name="graph">The completed ordinary playback graph.</param>
    /// <param name="source">The unchanged original clip and track identities.</param>
    /// <param name="plan">Completed factor recipes retaining their original source owners.</param>
    /// <param name="layers">The source-bound selection used for legacy playback inference.</param>
    /// <param name="token">Cancels source traversal and metadata publication.</param>
    /// <param name="animationMap">Exact emitted clip correspondence, or null for legacy source/layer playback inference.</param>
    /// <remarks>
    ///     Without a supplied map, playback inference and its count check are retained for existing callers;
    ///     that fallback is not an emitted-output identity receipt.
    /// </remarks>
    internal static void Apply(ModelRoot graph, ModelDocument source, ModelGltfGrannySrtPlan plan,
        ModelGltfLayerPlan layers, CancellationToken token, ModelGltfAnimationMap? animationMap = null)
    {
        token.ThrowIfCancellationRequested();
        animationMap?.RequireCounts(source.Animations.Count, animationMap.PreparedCount, graph.LogicalAnimations.Count);
        ModelGltfSingletonMatrixMetadata.Apply(graph, source, plan, layers, token, animationMap);
        if (!plan.Tracks.Any(static track => track.Source.GrannySrt is not null))
        {
            return;
        }

        token.ThrowIfCancellationRequested();
        var extras = graph.Extras as JsonObject ??
                     throw new InvalidDataException("The model writer's root carriers are missing.");
        long jsonReservation = Encoding.UTF8.GetByteCount(extras.ToJsonString()) + 1024;
        long binaryReservation = 0;
        foreach (var clip in source.Animations)
        {
            foreach (var track in clip.MatrixTracks)
            {
                token.ThrowIfCancellationRequested();
                if (track.GrannySrt is not { } srt)
                {
                    continue;
                }

                jsonReservation = checked(jsonReservation + 4096 + 6L * (track.SourcePolicy?.Evidence?.Length ?? 0));
                binaryReservation = checked(binaryReservation + 1024 + Bytes(srt.Translation) + Bytes(srt.Rotation));
                foreach (var row in srt.ScaleRows)
                {
                    binaryReservation = checked(binaryReservation + Bytes(row));
                }
            }

            jsonReservation = checked(jsonReservation + 1024 + 6L * (clip.SourcePolicy?.Evidence?.Length ?? 0) +
                                      6L * (clip.SourcePolicy?.AccumulationRoot?.Evidence?.Length ?? 0) +
                                      6L * (clip.SourcePolicy?.AccumulationRoot?.SourceName?.Length ?? 0));
            if (jsonReservation > ModelGltfCarriers.MaximumMetadataBytes ||
                binaryReservation > ModelGltfAnimatedAffineConversion.MaximumWorkingBytes)
            {
                throw new NotSupportedException(
                    "The retained Granny sources exceed the existing metadata or binary working allowance.");
            }
        }

        var clips = new JsonArray();
        var outputIndex = 0;
        for (var clipIndex = 0; clipIndex < source.Animations.Count; clipIndex++)
        {
            token.ThrowIfCancellationRequested();
            var clip = source.Animations[clipIndex];
            int? output;
            if (animationMap is not null)
            {
                output = animationMap.OutputIndex(clipIndex);
            }
            else
            {
                var selected = ModelGltfExclusiveMorphs.Filter(clip, layers, token);
                output = ModelGltfTransformChannels.HasPlayback(selected, token) ? outputIndex++ : null;
            }

            var tracks = new JsonArray();
            for (var trackIndex = 0; trackIndex < clip.MatrixTracks.Count; trackIndex++)
            {
                var track = clip.MatrixTracks[trackIndex];
                if (track.GrannySrt is null)
                {
                    continue;
                }

                var encoded = SceneGltfGrannySrtBuilder.Track(graph, track, token);
                encoded["sourceTrack"] = trackIndex;
                encoded["helperNode"] = plan.Recipes[track.NodeIndex].HelperNodeIndex;
                tracks.Add(encoded);
            }

            var entry = new JsonObject
            {
                ["sourceAnimation"] = clipIndex, ["outputAnimation"] = output,
                ["durationSeconds"] = clip.DurationSeconds, ["tracks"] = tracks
            };
            if (clip.Clock is { } clock)
            {
                entry["clock"] = SceneGltfGrannySrtBuilder.Clock(graph, clock, token);
            }

            if (clip.SourcePolicy is { } policy)
            {
                entry["sourcePolicy"] = SceneGltfGrannySrtBuilder.ClipPolicy(graph, policy, token);
            }

            clips.Add(entry);
        }

        if (animationMap is null && outputIndex != graph.LogicalAnimations.Count)
        {
            throw new InvalidDataException(
                "The retained Granny source/output clip map differs from the encoded animation domain.");
        }

        extras[ExtrasName] = new JsonObject
        {
            ["version"] = 1, ["execution"] = "sourceMetadataOnly", ["clips"] = clips
        };
        if (Encoding.UTF8.GetByteCount(extras.ToJsonString()) > ModelGltfCarriers.MaximumMetadataBytes)
        {
            throw new NotSupportedException("The complete GLB source metadata exceeds the four MiB carrier budget.");
        }

        token.ThrowIfCancellationRequested();
    }

    /// <summary>Reserves source numeric copies and accessor overhead without reusing generated-key counts.</summary>
    private static long Bytes(SceneGrannyCurve? curve)
    {
        return curve is null
            ? 0
            : checked(512 + sizeof(float) * 3L * (curve.Times.Count + (long)curve.ControlPoints.Count + 1));
    }
}
