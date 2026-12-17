// SPDX-License-Identifier: 0BSD

using System.Text;
using System.Text.Json.Nodes;
using SharpGLTF.Schema2;
using Slfx77.Multitool.Core.Models;

namespace Slfx77.Multitool.Media.Models;

/// <summary>Retains original world-arithmetic declarations without activating a native transform extension.</summary>
internal static class ModelGltfHierarchyMetadata
{
    internal const string ExtrasName = "multitoolHierarchySources";

    /// <summary>Records exact source identities after the certified ordinary destination has been built.</summary>
    /// <param name="graph">The actual encoded graph with approved writer carriers already attached.</param>
    /// <param name="source">The unchanged original document, including unselected node declarations.</param>
    /// <param name="granny">Original identities whose active typed tracks select native arithmetic implicitly.</param>
    /// <param name="token">Cancels bounded reservation and JSON construction before publication.</param>
    /// <exception cref="NotSupportedException">The complete metadata would exceed the existing four MiB allowance.</exception>
    internal static void Apply(ModelRoot graph, ModelDocument source, ModelGltfGrannySrtPlan granny,
        CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        var extras = graph.Extras as JsonObject ??
                     throw new InvalidDataException("The model writer's root carriers are missing.");
        var reserved = Encoding.UTF8.GetByteCount(extras.ToJsonString()) + 256L;
        var nativeTargets = granny.Tracks.Where(static track => track.Source.GrannySrt is not null)
            .Select(static track => track.Source.NodeIndex).ToHashSet();
        var nodes = new JsonArray();
        for (var index = 0; index < source.Nodes.Count; index++)
        {
            token.ThrowIfCancellationRequested();
            var policy = source.Nodes[index].WorldComposition;
            if (policy == SceneWorldComposition.Standard && !nativeTargets.Contains(index))
            {
                continue;
            }

            reserved += 192;
            if (reserved > ModelGltfCarriers.MaximumMetadataBytes)
            {
                throw new NotSupportedException(
                    "The source hierarchy declarations exceed the four MiB carrier budget.");
            }

            nodes.Add(new JsonObject
            {
                ["sourceNode"] = index,
                ["worldComposition"] = policy.ToString(),
                ["implicitGrannyWhenTracked"] = nativeTargets.Contains(index)
            });
        }

        extras[ExtrasName] = new JsonObject
        {
            ["version"] = 1, ["execution"] = "sourceMetadataOnly", ["nodes"] = nodes
        };
        if (Encoding.UTF8.GetByteCount(extras.ToJsonString()) > ModelGltfCarriers.MaximumMetadataBytes)
        {
            throw new NotSupportedException("The complete GLB source metadata exceeds the four MiB carrier budget.");
        }

        token.ThrowIfCancellationRequested();
    }
}
