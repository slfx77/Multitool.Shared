// SPDX-License-Identifier: 0BSD

using System.Text.Json.Nodes;
using Slfx77.Multitool.Core.Models;

namespace Slfx77.Multitool.Media.Models;

/// <summary>Shares bounded numeric-curve declarations across typed source animation collections.</summary>
internal static class ModelGltfCurveMetadata
{
    /// <summary>Reserves one curve's scalar fallbacks, original tangent declarations and optional spline descriptor.</summary>
    /// <param name="curve">The immutable numeric source, not its derived output samples.</param>
    /// <returns>A conservative UTF-8 extent; aggregate carrier limits remain with the owning collection.</returns>
    internal static long Reservation(SceneCurve curve)
    {
        return 512 + (long)(curve.StaticValue?.Count ?? 0) * 32 +
               ModelGltfSourceCurves.Reservation(curve.TbcParameters, curve.TbcEndpoints) +
               (curve.Spline is null ? 0 : 512);
    }

    /// <summary>Appends the source curve interpretation without copying its ordinary key payload into metadata.</summary>
    /// <param name="row">The owning source row or axis descriptor, never a node shared with another JSON parent.</param>
    /// <param name="curve">The original numeric curve and authored fallback.</param>
    /// <param name="token">Cancels component and source-tangent traversal.</param>
    internal static void Append(JsonObject row, SceneCurve curve, CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        row["componentCount"] = curve.ComponentCount;
        row["state"] = curve.State.ToString();
        row["interpolation"] = curve.Interpolation.ToString();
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
        if (curve.Spline is { } spline)
        {
            row["spline"] = ModelGltfBSpline.Descriptor(spline);
        }
    }
}
