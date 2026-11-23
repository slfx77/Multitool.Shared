// SPDX-License-Identifier: 0BSD

using System.Text.Json.Nodes;
using Slfx77.Multitool.Core.Models;

namespace Slfx77.Multitool.Media.Models;

/// <summary>Preserves original axis declarations separately from their derived quaternion samples.</summary>
internal static class ModelGltfEulerMetadata
{
    /// <summary>Checks exact source text and reserves bounded axis and controller metadata before allocating JSON.</summary>
    /// <param name="clip">The original clip whose Euler ordinals must survive output channel grouping.</param>
    /// <param name="token">Cancels each source row and Unicode traversal.</param>
    /// <returns>A conservative reservation within the shared four MiB carrier limit.</returns>
    /// <exception cref="NotSupportedException">Source text or metadata extent cannot be preserved.</exception>
    internal static long Reservation(SceneAnimation clip, CancellationToken token)
    {
        long bytes = 0;
        foreach (var track in clip.EulerRotationTracks)
        {
            token.ThrowIfCancellationRequested();
            var amount = 1024 + ModelGltfCurveMetadata.Reservation(track.X) +
                         ModelGltfCurveMetadata.Reservation(track.Y) +
                         ModelGltfCurveMetadata.Reservation(track.Z) +
                         (long)(track.SourcePolicy?.Evidence?.Length ?? 0) * 6;
            if (amount > ModelGltfCarriers.MaximumMetadataBytes - bytes)
            {
                throw new NotSupportedException("The GLB Euler metadata exceeds the four MiB carrier budget.");
            }

            bytes += amount;
            ModelGltfAnimationMetadata.RequireUnicodeText(track.SourcePolicy?.Evidence, token);
        }

        return bytes;
    }

    /// <summary>
    ///     Copies independent axis interpretations and exact target/controller identity without inventing authored
    ///     quaternion keys.
    /// </summary>
    /// <param name="clip">The unchanged source clip.</param>
    /// <param name="token">Cancels rows, axes and tangent declarations before publication.</param>
    /// <returns>One original-indexed Euler descriptor per source track.</returns>
    internal static JsonArray Create(SceneAnimation clip, CancellationToken token)
    {
        _ = Reservation(clip, token);
        var result = new JsonArray();
        for (var index = 0; index < clip.EulerRotationTracks.Count; index++)
        {
            token.ThrowIfCancellationRequested();
            var track = clip.EulerRotationTracks[index];
            var row = new JsonObject
            {
                ["sourceTrack"] = index, ["sourceNode"] = track.NodeIndex, ["order"] = track.Order.ToString(),
                ["x"] = Axis(track.X, token), ["y"] = Axis(track.Y, token), ["z"] = Axis(track.Z, token)
            };
            if (track.Clock is { } clock)
            {
                row["clock"] = ModelGltfClockLowering.Descriptor(clock);
            }

            if (track.SourcePolicy is { } policy)
            {
                row["sourcePolicy"] = new JsonObject
                {
                    ["priority"] = policy.Priority, ["provenance"] = policy.Provenance.ToString(),
                    ["evidence"] = policy.Evidence
                };
            }

            result.Add(row);
        }

        return result;
    }

    /// <summary>Creates a separately owned descriptor using the common numeric-curve metadata implementation.</summary>
    private static JsonObject Axis(SceneCurve curve, CancellationToken token)
    {
        var row = new JsonObject();
        ModelGltfCurveMetadata.Append(row, curve, token);
        return row;
    }
}
