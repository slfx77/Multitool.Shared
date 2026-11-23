// SPDX-License-Identifier: 0BSD

using System.Text;
using System.Text.Json.Nodes;
using SharpGLTF.Schema2;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Models.Export;

namespace Slfx77.Multitool.Media.Models;

/// <summary>Retains a qualified playback selection using the actual final animation identities.</summary>
internal static class ModelGltfTimelineMetadata
{
    /// <summary>The root-only playback policy, separate from nonexecuting original-source carriers.</summary>
    internal const string Key = "multitoolAnimationTimeline";

    /// <summary>Records the interoperability requirement without changing existing per-clip approximation bounds.</summary>
    /// <param name="report">The already qualified model's complete feature report.</param>
    /// <param name="token">Cancellation while copying bounded feature rows.</param>
    /// <returns>A report retaining existing rows and one explicit timeline metadata row.</returns>
    internal static ModelFidelityReport AddFidelity(ModelFidelityReport report, CancellationToken token)
    {
        return new ModelFidelityReport(report.Rows.Append(new ModelFidelityRow(
                new SceneElementRef(SceneElementKind.Document),
                "animation/presentation-timeline", ModelFidelityOutcome.Metadata, "glb-independent-timeline",
                "Selection order, independent intervals, loops and weights are retained in multitoolAnimationTimeline. " +
                "Compatible consumers apply this policy; ordinary glTF players expose individual clips. " +
                "Every rendered dependency uses at most one selected clip, so its existing per-clip bounds apply.")),
            token);
    }

    /// <summary>Adds the bounded policy only after final animation ordering and combined-pose admission succeed.</summary>
    /// <param name="graph">The exclusively owned completed output graph.</param>
    /// <param name="timeline">The exact source-bound selected controls.</param>
    /// <param name="map">The lowering's original-to-final clip association.</param>
    /// <param name="token">Cancellation while encoding selected rows and before publication.</param>
    /// <exception cref="InvalidDataException">The graph or mappings conflict with the policy.</exception>
    /// <exception cref="NotSupportedException">Complete metadata exceeds the existing four MiB allowance.</exception>
    internal static void Apply(ModelRoot graph, SceneAnimationTimeline timeline, ModelGltfAnimationMap map,
        CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        map.RequireCounts(timeline.Document.Animations.Count, map.PreparedCount, graph.LogicalAnimations.Count);
        if (graph.Extras is not JsonObject original || original.ContainsKey(Key) ||
            original.ContainsKey("aweAnimationTimeline"))
        {
            throw new InvalidDataException("GLB timeline metadata requires unambiguous root carriers.");
        }

        var clips = new JsonArray();
        foreach (var clip in timeline.Clips)
        {
            token.ThrowIfCancellationRequested();
            var output = map.OutputIndex(clip.ClipIndex) ??
                         throw new InvalidDataException("A selected timeline clip has no final output animation.");
            clips.Add(new JsonObject
            {
                ["sourceClipIndex"] = clip.ClipIndex, ["animationIndex"] = output,
                ["intervalEndSeconds"] = clip.IntervalEndSeconds, ["loop"] = clip.Loop, ["weight"] = clip.Weight
            });
        }

        var extras = (JsonObject)original.DeepClone();
        extras.Add(Key, new JsonObject
        {
            ["version"] = 1, ["sourceAnimationCount"] = map.SourceCount,
            ["animationCount"] = map.OutputCount, ["clips"] = clips
        });
        if (Encoding.UTF8.GetByteCount(extras.ToJsonString()) > ModelGltfCarriers.MaximumMetadataBytes)
        {
            throw new NotSupportedException(
                "The complete GLB timeline metadata exceeds the four MiB carrier allowance.");
        }

        token.ThrowIfCancellationRequested();
        graph.Extras = extras;
    }
}
