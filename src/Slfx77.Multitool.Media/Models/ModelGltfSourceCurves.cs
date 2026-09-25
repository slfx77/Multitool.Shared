// SPDX-License-Identifier: 0BSD
using System.Globalization;
using System.Text.Json.Nodes;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Models.Export;

namespace Slfx77.Multitool.Media.Models;

/// <summary>Converts normalized-segment source tangents into glTF derivatives without resampling or changing source buffers.</summary>
internal static class ModelGltfSourceCurves
{
    /// <summary>Identifies source curve policies whose tangent units differ from ordinary glTF channels.</summary>
    internal static bool IsSource(SceneInterpolation interpolation) => interpolation is SceneInterpolation.Hermite or SceneInterpolation.Tbc;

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
        SceneInterpolation interpolation, IReadOnlyList<SceneTbcParameters>? parameters, SceneTbcEndpointTangents? endpoints,
        int clipIndex, int trackIndex, string domain, List<string> limitations, CancellationToken token)
    {
        var feature = "animation/" + domain + "/" + trackIndex.ToString(CultureInfo.InvariantCulture) + "/interpolation";
        string? failure = null;
        try { Traverse(times, values, width, interpolation, parameters, endpoints, null, token); }
        catch (NotSupportedException exception) { failure = exception.Message; }
        catch (InvalidDataException exception) { failure = exception.Message; }
        catch (ArithmeticException exception) { failure = exception.Message; }
        if (failure is not null)
        {
            limitations.Add(failure);
            return new(new(SceneElementKind.Animation, clipIndex), feature, ModelFidelityOutcome.Degraded,
                "animation.curve-unrepresentable", "Source tangent conversion is not representable as finite nonvanishing float32 GLB derivatives: " + failure);
        }
        return new(new(SceneElementKind.Animation, clipIndex), feature, ModelFidelityOutcome.Converted,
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
        token.ThrowIfCancellationRequested();
        var count = OutputCount(times.Count, width);
        var output = new float[count];
        Traverse(times, values, width, interpolation, parameters, endpoints, output, token);
        return (times.Count == 1 ? SceneInterpolation.Step : SceneInterpolation.CubicSpline, output);
    }

    /// <summary>Checks array arithmetic before allocation and never truncates an oversized curve.</summary>
    private static int OutputCount(int keys, int width)
    {
        var count = (long)keys * width * (keys == 1 ? 1 : 3);
        if (count > Array.MaxLength) throw new NotSupportedException("The derived GLB curve exceeds the supported float-array extent.");
        return checked((int)count);
    }

    /// <summary>Shares the admission scan and actual conversion with constant auxiliary space for each source component.</summary>
    private static void Traverse(IReadOnlyList<float> times, IReadOnlyList<float> values, int width,
        SceneInterpolation interpolation, IReadOnlyList<SceneTbcParameters>? parameters, SceneTbcEndpointTangents? endpoints,
        float[]? output, CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        _ = OutputCount(times.Count, width);
        var hermite = interpolation == SceneInterpolation.Hermite;
        if (times.Count == 1)
        {
            for (var component = 0; component < width; component++)
            {
                if ((component & 1023) == 0) token.ThrowIfCancellationRequested();
                if (output is not null) output[component] = values[(hermite ? width : 0) + component];
            }
            return;
        }
        for (var key = 0; key < times.Count; key++)
        {
            token.ThrowIfCancellationRequested();
            for (var component = 0; component < width; component++)
            {
                if ((component & 1023) == 0) token.ThrowIfCancellationRequested();
                (float Incoming, float Outgoing) pair = hermite ? default : SceneTbcTangents.GetComponent(times, values, width, parameters!,
                    endpoints, key, component, token);
                var source = (key * (hermite ? 3 : 1) + (hermite ? 1 : 0)) * width + component;
                var input = key == 0 ? 0 : Derivative(hermite ? values[source - width] : pair.Incoming,
                    (double)times[key] - times[key - 1]);
                var exit = key == times.Count - 1 ? 0 : Derivative(hermite ? values[source + width] : pair.Outgoing,
                    (double)times[key + 1] - times[key]);
                if (output is null) continue;
                var destination = (key * 3 + 1) * width + component;
                output[destination - width] = input;
                output[destination] = values[source];
                output[destination + width] = exit;
            }
        }
    }

    /// <summary>Converts one normalized tangent while refusing overflow and nonzero underflow instead of silently flattening a curve.</summary>
    private static float Derivative(float tangent, double interval)
    {
        var result = (float)(tangent / interval);
#pragma warning disable S1244 // Exact zero distinguishes an underflowed nonzero source tangent; a tolerance would reject representable curves.
        if (!float.IsFinite(result) || tangent != 0 && result == 0)
            throw new NotSupportedException("A normalized source tangent cannot be represented in float32 per-second units.");
#pragma warning restore S1244
        return result;
    }

    /// <summary>Reserves exact named parameter/vector metadata conservatively before allocating JSON nodes.</summary>
    internal static long Reservation(IReadOnlyList<SceneTbcParameters>? parameters, SceneTbcEndpointTangents? endpoints) =>
        (long)(parameters?.Count ?? 0) * 192 +
        (endpoints is null ? 0 : 128 + ((long)endpoints.StartOutgoing.Count + endpoints.EndIncoming.Count) * 32);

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
                items.Add(new JsonObject { ["sourceKey"] = key, ["tension"] = value.Tension,
                    ["continuity"] = value.Continuity, ["bias"] = value.Bias });
            }
            row["tbcParameters"] = items;
        }
        if (endpoints is not null)
            row["tbcEndpoints"] = new JsonObject { ["startOutgoing"] = Values(endpoints.StartOutgoing, token),
                ["endIncoming"] = Values(endpoints.EndIncoming, token) };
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
