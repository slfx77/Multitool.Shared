// SPDX-License-Identifier: 0BSD

using System.Text;
using System.Text.Json.Nodes;
using SharpGLTF.Schema2;
using Slfx77.Multitool.Core.Models;

namespace Slfx77.Multitool.Media.Models;

/// <summary>Retains ordinary authored matrix bits as source-only evidence beside standard factored playback.</summary>
internal static class ModelGltfSingletonMatrixMetadata
{
    /// <summary>The source-only carrier is distinct from the executable native matrix animation protocol.</summary>
    internal const string ExtrasName = "multitoolMatrixSources";

    /// <summary>Records exact clip/track/helper identities and binary source matrices without activating a second sampler.</summary>
    /// <param name="graph">The complete standard playback graph.</param>
    /// <param name="source">The unchanged source document with independent rest and clip matrices.</param>
    /// <param name="plan">Completed local factor recipes and exact source identities.</param>
    /// <param name="layers">The same retained playback clip selection used by the writer.</param>
    /// <param name="token">Cancels source scans and accessor generation.</param>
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
        var retained = plan.Tracks.Where(static track =>
                track.Factors.Input.Origin == ModelGltfAnimatedAffineOrigin.SingletonMatrix)
            .ToLookup(static track => track.AnimationIndex);
        if (retained.Count == 0)
        {
            return;
        }

        var extras = graph.Extras as JsonObject ??
                     throw new InvalidDataException("The model writer's root carriers are missing.");
        long reservation = Encoding.UTF8.GetByteCount(extras.ToJsonString()) + 256;
        foreach (var group in retained)
        {
            token.ThrowIfCancellationRequested();
            var clip = source.Animations[group.Key];
            ModelGltfAnimationMetadata.RequireUnicodeText(clip.Name, token);
            reservation = checked(reservation + 2048 + 6L * clip.Name.Length +
                                  6L * (clip.SourcePolicy?.Evidence?.Length ?? 0) +
                                  6L * (clip.SourcePolicy?.AccumulationRoot?.Evidence?.Length ?? 0) +
                                  6L * (clip.SourcePolicy?.AccumulationRoot?.SourceName?.Length ?? 0));
            foreach (var evidence in group.Select(static item => item.Source.SourcePolicy?.Evidence))
            {
                ModelGltfAnimationMetadata.RequireUnicodeText(evidence, token);
                reservation = checked(reservation + 2048 + 6L * (evidence?.Length ?? 0));
            }

            if (reservation > ModelGltfCarriers.MaximumMetadataBytes)
            {
                throw new NotSupportedException(
                    "Retained singleton matrix metadata exceeds the existing four MiB carrier allowance.");
            }
        }

        var clips = new JsonArray();
        var outputIndex = 0;
        for (var index = 0; index < source.Animations.Count; index++)
        {
            token.ThrowIfCancellationRequested();
            var clip = source.Animations[index];
            int? output;
            if (animationMap is not null)
            {
                output = animationMap.OutputIndex(index);
            }
            else
            {
                var selected = ModelGltfExclusiveMorphs.Filter(clip, layers, token);
                output = ModelGltfTransformChannels.HasPlayback(selected, token) ? outputIndex++ : null;
            }

            if (!retained.Contains(index))
            {
                continue;
            }

            var tracks = retained[index].ToArray();
            var raw = new SceneAnimation(clip.Name, [], matrixTracks: tracks.Select(static track => track.Source),
                durationSeconds: clip.DurationSeconds, clock: clip.Clock, sourcePolicy: clip.SourcePolicy);
            var encoded = SceneGltfMatrixAnimationBuilder.CreateClip(graph, raw, index, output, token, 2);
            var encodedTracks = encoded["tracks"]!.AsArray();
            for (var track = 0; track < tracks.Length; track++)
            {
                encodedTracks[track]!["sourceTrack"] = tracks[track].TrackIndex;
                encodedTracks[track]!["helperNode"] = plan.Recipes[tracks[track].Source.NodeIndex].HelperNodeIndex;
            }

            clips.Add(encoded);
        }

        if (animationMap is null && outputIndex != graph.LogicalAnimations.Count)
        {
            throw new InvalidDataException(
                "The retained singleton source/output clip map differs from the encoded animation domain.");
        }

        extras[ExtrasName] = new JsonObject
            { ["version"] = 1, ["execution"] = "sourceMetadataOnly", ["clips"] = clips };
        if (Encoding.UTF8.GetByteCount(extras.ToJsonString()) > ModelGltfCarriers.MaximumMetadataBytes)
        {
            throw new NotSupportedException("The complete GLB source metadata exceeds the four MiB carrier allowance.");
        }

        token.ThrowIfCancellationRequested();
    }
}
