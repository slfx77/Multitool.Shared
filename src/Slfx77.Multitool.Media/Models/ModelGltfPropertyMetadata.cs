// SPDX-License-Identifier: 0BSD
using System.Text.Json.Nodes;
using Slfx77.Multitool.Core.Models;

namespace Slfx77.Multitool.Media.Models;

/// <summary>Retains source property declarations separately from the derived material pointer channels.</summary>
internal static class ModelGltfPropertyMetadata
{
    /// <summary>Reserves every source declaration, fallback, TBC parameter and policy string before JSON allocation.</summary>
    /// <param name="clip">The original clip with independent property curves.</param>
    /// <param name="token">Cancels per declaration and during source policy text validation.</param>
    /// <returns>A conservative UTF-8 byte reservation within the shared four MiB metadata limit.</returns>
    /// <exception cref="NotSupportedException">The carrier exceeds its bound or cannot preserve source text exactly.</exception>
    internal static long Reservation(SceneAnimation clip, CancellationToken token)
    {
        long bytes = 0;
        foreach (var track in clip.PropertyTracks)
        {
            token.ThrowIfCancellationRequested();
            var curve = track.Curve;
            var amount = 1024 + (long)(curve.StaticValue?.Count ?? 0) * 32 +
                ModelGltfSourceCurves.Reservation(curve.TbcParameters, curve.TbcEndpoints) +
                (curve.Spline is null ? 0 : 512) + (long)(track.SourcePolicy?.Evidence?.Length ?? 0) * 6;
            if (amount > ModelGltfCarriers.MaximumMetadataBytes - bytes)
                throw new NotSupportedException("The GLB property metadata exceeds the four MiB carrier budget.");
            bytes += amount;
            ModelGltfAnimationMetadata.RequireUnicodeText(track.SourcePolicy?.Evidence, token);
        }
        return bytes;
    }

    /// <summary>Copies exact source identities and declarations without treating packed output keys as authored property keys.</summary>
    /// <param name="clip">The immutable clip before its property tracks are grouped by output pointer.</param>
    /// <param name="token">Cancels declaration, component and TBC traversal before publication.</param>
    /// <returns>One row per original property track, preserving its collection ordinal.</returns>
    /// <remarks>Source policy appears here once because the animation carrier has no separate source-policy owner.
    /// Priority remains evidence only and does not arbitrate between channels. Ordinary source key payloads remain
    /// owned by the source document; this bounded carrier records the declarations required to interpret lowering.</remarks>
    internal static JsonArray Create(SceneAnimation clip, CancellationToken token)
    {
        _ = Reservation(clip, token);
        var result = new JsonArray();
        for (var index = 0; index < clip.PropertyTracks.Count; index++)
        {
            token.ThrowIfCancellationRequested();
            var track = clip.PropertyTracks[index];
            var curve = track.Curve;
            var row = new JsonObject
            {
                ["sourceTrack"] = index, ["kind"] = track.Target.Kind.ToString(),
                ["sourceIndex"] = track.Target.Index, ["sourceLayer"] = track.Target.LayerIndex,
                ["componentCount"] = curve.ComponentCount, ["state"] = curve.State.ToString(),
                ["interpolation"] = curve.Interpolation.ToString()
            };
            if (curve.StaticValue is { } values)
            {
                var components = new JsonArray();
                foreach (var value in values)
                {
                    token.ThrowIfCancellationRequested();
                    components.Add(JsonValue.Create(value));
                }
                row["staticValue"] = components;
            }
            ModelGltfSourceCurves.AppendMetadata(row, curve.TbcParameters, curve.TbcEndpoints, token);
            if (curve.Spline is { } spline) row["spline"] = ModelGltfBSpline.Descriptor(spline);
            if (track.Clock is { } clock) row["clock"] = ModelGltfClockLowering.Descriptor(clock);
            if (track.SourcePolicy is { } policy)
                row["sourcePolicy"] = new JsonObject
                {
                    ["priority"] = policy.Priority, ["provenance"] = policy.Provenance.ToString(),
                    ["evidence"] = policy.Evidence
                };
            result.Add(row);
        }
        return result;
    }
}
