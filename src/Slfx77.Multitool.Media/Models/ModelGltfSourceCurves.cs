// SPDX-License-Identifier: 0BSD

using System.Globalization;
using System.Text.Json.Nodes;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Models.Export;

namespace Slfx77.Multitool.Media.Models;

/// <summary>
///     Converts normalized-segment source tangents into glTF derivatives without resampling or changing source
///     buffers.
/// </summary>
internal static class ModelGltfSourceCurves
{
    /// <summary>Identifies source curve policies whose tangent units differ from ordinary glTF channels.</summary>
    internal static bool IsSource(SceneInterpolation interpolation)
    {
        return interpolation is SceneInterpolation.Hermite or SceneInterpolation.Tbc;
    }

    /// <summary>Validates output representability before publishing a source-indexed conversion decision.</summary>
    /// <param name="times">The strictly ordered source seconds.</param>
    /// <param name="values">Source Hermite triples or TBC values.</param>
    /// <param name="width">Complete components per value.</param>
    /// <param name="interpolation">The source curve policy.</param>
    /// <param name="parameters">Exact named TBC parameters, or null for Hermite.</param>
    /// <param name="endpoints">Explicit source TBC boundary tangents, if required.</param>
    /// <param name="clipIndex">The original clip index.</param>
    /// <param name="trackIndex">The original track ordinal within its domain.</param>
    /// <param name="domain">The stable transform-tracks or morph-tracks domain.</param>
    /// <param name="limitations">Receives output representations that cannot be published.</param>
    /// <param name="token">Cancels key/component traversal.</param>
    internal static ModelFidelityRow Plan(IReadOnlyList<float> times, IReadOnlyList<float> values, int width,
        SceneInterpolation interpolation, IReadOnlyList<SceneTbcParameters>? parameters,
        SceneTbcEndpointTangents? endpoints,
        int clipIndex, int trackIndex, string domain, List<string> limitations, CancellationToken token)
    {
        var feature = "animation/" + domain + "/" + trackIndex.ToString(CultureInfo.InvariantCulture) +
                      "/interpolation";
        string? failure = null;
        try
        {
            SceneSourceCurveConversion.Validate(times, values, width, interpolation, parameters, endpoints, token);
        }
        catch (NotSupportedException exception)
        {
            failure = WriterReason(exception.Message);
        }
        catch (InvalidDataException exception)
        {
            failure = exception.Message;
        }
        catch (ArithmeticException exception)
        {
            failure = exception.Message;
        }

        if (failure is not null)
        {
            limitations.Add(failure);
            return new ModelFidelityRow(new SceneElementRef(SceneElementKind.Animation, clipIndex), feature,
                ModelFidelityOutcome.Degraded,
                "animation.curve-unrepresentable",
                "Source tangent conversion is not representable as finite nonvanishing float32 GLB derivatives: " +
                failure);
        }

        return new ModelFidelityRow(new SceneElementRef(SceneElementKind.Animation, clipIndex), feature,
            ModelFidelityOutcome.Converted,
            "animation.source-curve-converted", times.Count == 1
                ? "The single source value becomes one STEP key. Unused source tangents have no playback effect; original interpolation and supplied TBC declarations remain in metadata."
                : "Normalized source Hermite/TBC tangents become per-second cubic derivatives using their respective adjacent intervals. Unused outside tangents become zero. Original interpolation and supplied named TBC declarations remain in metadata; source buffers are unchanged.");
    }

    /// <summary>Creates derived float32 derivative triples, or one held value, after source admission.</summary>
    /// <param name="times">The original strictly ordered key times.</param>
    /// <param name="values">The source Hermite triples or TBC key values.</param>
    /// <param name="width">The complete component width.</param>
    /// <param name="interpolation">The admitted source curve policy.</param>
    /// <param name="parameters">Source TBC parameters, absent for Hermite.</param>
    /// <param name="endpoints">Explicit TBC boundary tangents when multiple keys exist.</param>
    /// <param name="token">Cancels between keys and during component conversion.</param>
    /// <exception cref="NotSupportedException">Output extent or derivative magnitude cannot be represented.</exception>
    /// <exception cref="ArithmeticException">TBC tangent evaluation cannot represent an intermediate source tangent.</exception>
    /// <returns>The ordinary glTF policy and independent values, leaving every source buffer unchanged.</returns>
    internal static (SceneInterpolation Interpolation, float[] Values) Lower(IReadOnlyList<float> times,
        IReadOnlyList<float> values, int width, SceneInterpolation interpolation,
        IReadOnlyList<SceneTbcParameters>? parameters, SceneTbcEndpointTangents? endpoints, CancellationToken token)
    {
        try
        {
            return SceneSourceCurveConversion.Lower(times, values, width, interpolation, parameters, endpoints, token);
        }
        catch (NotSupportedException exception) when (WriterReason(exception.Message) != exception.Message)
        {
            throw new NotSupportedException(WriterReason(exception.Message), exception);
        }
    }

    /// <summary>Preserves the established writer diagnostic while the shared conversion remains target-neutral.</summary>
    /// <param name="reason">The neutral conversion failure.</param>
    /// <returns>The existing GLB-specific extent wording or the unchanged shared reason.</returns>
    private static string WriterReason(string reason)
    {
        return reason == "The derived curve exceeds the supported float-array extent."
            ? "The derived GLB curve exceeds the supported float-array extent."
            : reason;
    }

    /// <summary>Reserves exact named parameter/vector metadata conservatively before allocating JSON nodes.</summary>
    internal static long Reservation(IReadOnlyList<SceneTbcParameters>? parameters, SceneTbcEndpointTangents? endpoints)
    {
        return (long)(parameters?.Count ?? 0) * 192 +
               (endpoints is null ? 0 : 128 + ((long)endpoints.StartOutgoing.Count + endpoints.EndIncoming.Count) * 32);
    }

    /// <summary>Preserves supplied T/C/B names and source endpoint vectors without replacing them with derived derivatives.</summary>
    internal static void AppendMetadata(JsonObject row, IReadOnlyList<SceneTbcParameters>? parameters,
        SceneTbcEndpointTangents? endpoints, CancellationToken token)
    {
        if (parameters is not null)
        {
            var items = new JsonArray();
            for (var key = 0; key < parameters.Count; key++)
            {
                token.ThrowIfCancellationRequested();
                var value = parameters[key];
                items.Add(new JsonObject
                {
                    ["sourceKey"] = key, ["tension"] = value.Tension,
                    ["continuity"] = value.Continuity, ["bias"] = value.Bias
                });
            }

            row["tbcParameters"] = items;
        }

        if (endpoints is not null)
        {
            row["tbcEndpoints"] = new JsonObject
            {
                ["startOutgoing"] = Values(endpoints.StartOutgoing, token),
                ["endIncoming"] = Values(endpoints.EndIncoming, token)
            };
        }
    }

    /// <summary>Copies only bounded metadata vectors, with explicit numeric JSON nodes.</summary>
    private static JsonArray Values(IReadOnlyList<float> values, CancellationToken token)
    {
        var output = new JsonArray();
        foreach (var value in values)
        {
            token.ThrowIfCancellationRequested();
            output.Add(JsonValue.Create(value));
        }

        return output;
    }
}
