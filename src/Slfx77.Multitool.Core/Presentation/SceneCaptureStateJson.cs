using System.Buffers;
using System.Numerics;
using System.Text;
using System.Text.Json;
using Slfx77.Multitool.Core.Models;

namespace Slfx77.Multitool.Core.Presentation;

/// <summary>
///     Reads and writes bounded, invariant legacy or layered scene capture state without application or native
///     dependencies.
/// </summary>
public static class SceneCaptureStateJson
{
    /// <summary>The unchanged maximum version-one UTF-8 JSON payload, including whitespace.</summary>
    public const int MaximumUtf8Bytes = 16 * 1024;

    /// <summary>The maximum layered, authored or source-framed UTF-8 JSON payload, including whitespace.</summary>
    public const int MaximumLayeredUtf8Bytes = 512 * 1024;

    private static readonly string[] StateFields =
    [
        "version", "sceneIndex", "width", "height", "camera", "lens",
        "background", "lightDirection", "ambient", "lightIntensity", "wireframe", "clipIndex", "clipTimeSeconds",
        "presentationTimeSeconds"
    ];

    private static readonly string[] LayeredStateFields = [.. StateFields, "animationLayers"];
    private static readonly string[] FramedStateFields = [.. LayeredStateFields, "preferredAspectRatio"];
    private static readonly string[] LayerFields = ["clipIndex", "timeSeconds", "weight"];
    private static readonly string[] CameraFields = ["position", "forward", "right", "up"];
    private static readonly string[] LensFields = ["kind", "verticalExtent", "near", "far"];

    private static readonly string[] AuthoredPerspectiveFields =
        ["kind", "fieldOfViewRadians", "aspectRatio", "near", "far"];

    private static readonly string[] AuthoredOrthographicFields = ["kind", "xMagnitude", "yMagnitude", "near", "far"];

    /// <summary>Writes one compact, invariant capture state with explicit camera basis and independent clocks.</summary>
    /// <param name="state">The already validated immutable scene specification.</param>
    /// <returns>
    ///     Unchanged version-one JSON for legacy selection, version two for explicit layers, or version three
    ///     for exact authored lenses with optional layers. Version four adds nonnull source framing and retains
    ///     either lens form and the null-versus-empty layer distinction; numbers remain culture invariant.
    /// </returns>
    /// <exception cref="ArgumentNullException">The state is null.</exception>
    public static string ToJson(SceneCaptureState state)
    {
        ArgumentNullException.ThrowIfNull(state);
        var version = state.AnimationLayers is null ? 1 : 2;
        if (state.Lens.IsAuthored)
        {
            version = 3;
        }

        if (state.PreferredAspectRatio is not null)
        {
            version = 4;
        }

        var buffer = new ArrayBufferWriter<byte>(1024);
        using (var writer = new Utf8JsonWriter(buffer))
        {
            writer.WriteStartObject();
            writer.WriteNumber("version", version);
            writer.WriteNumber("sceneIndex", state.SceneIndex);
            writer.WriteNumber("width", state.Width);
            writer.WriteNumber("height", state.Height);
            if (state.PreferredAspectRatio is { } aspect)
            {
                writer.WriteNumber("preferredAspectRatio", aspect);
            }

            writer.WriteStartObject("camera");
            WriteVector(writer, "position", state.Camera.Position);
            WriteVector(writer, "forward", state.Camera.Forward);
            WriteVector(writer, "right", state.Camera.Right);
            WriteVector(writer, "up", state.Camera.Up);
            writer.WriteEndObject();
            WriteLens(writer, state.Lens);
            WriteVector(writer, "background", state.Background);
            WriteVector(writer, "lightDirection", state.LightDirection);
            WriteVector(writer, "ambient", state.Ambient);
            writer.WriteNumber("lightIntensity", state.LightIntensity);
            writer.WriteBoolean("wireframe", state.Wireframe);
            if (state.ClipIndex is { } clip)
            {
                writer.WriteNumber("clipIndex", clip);
            }
            else
            {
                writer.WriteNull("clipIndex");
            }

            writer.WriteNumber("clipTimeSeconds", state.ClipTimeSeconds);
            writer.WriteNumber("presentationTimeSeconds", state.PresentationTimeSeconds);
            if (state.AnimationLayers is { } layers)
            {
                writer.WriteStartArray("animationLayers");
                foreach (var layer in layers)
                {
                    writer.WriteStartObject();
                    writer.WriteNumber("clipIndex", layer.ClipIndex);
                    writer.WriteNumber("timeSeconds", layer.TimeSeconds);
                    writer.WriteNumber("weight", layer.Weight);
                    writer.WriteEndObject();
                }

                writer.WriteEndArray();
            }
            else if (state.Lens.IsAuthored || state.PreferredAspectRatio is not null)
            {
                writer.WriteNull("animationLayers");
            }

            writer.WriteEndObject();
        }

        return Encoding.UTF8.GetString(buffer.WrittenSpan);
    }

    /// <summary>Parses one complete supported specification and rejects ambiguous, oversized or unsupported input.</summary>
    /// <param name="json">
    ///     At most 16 KiB for legacy version one, or 512 KiB for layered, authored or source-framed versions,
    ///     including whitespace.
    /// </param>
    /// <returns>A validated immutable specification, retaining exact serialized camera basis components.</returns>
    /// <exception cref="ArgumentNullException">The JSON is null.</exception>
    /// <exception cref="FormatException">
    ///     Input is oversized, malformed, incomplete, duplicated, unknown-versioned or outside
    ///     the capture domains.
    /// </exception>
    public static SceneCaptureState FromJson(string json)
    {
        ArgumentNullException.ThrowIfNull(json);
        if (json.Length > MaximumLayeredUtf8Bytes)
        {
            throw new FormatException("Scene capture state exceeds the 512 KiB JSON limit.");
        }

        var byteCount = Encoding.UTF8.GetByteCount(json);
        if (byteCount > MaximumLayeredUtf8Bytes)
        {
            throw new FormatException("Scene capture state exceeds the 512 KiB JSON limit.");
        }

        try
        {
            using var document = JsonDocument.Parse(json, new JsonDocumentOptions { MaxDepth = 8 });
            var element = document.RootElement;
            var number = element.ValueKind == JsonValueKind.Object &&
                         element.TryGetProperty("version", out var version) &&
                         version.ValueKind == JsonValueKind.Number && version.TryGetInt32(out var parsedVersion)
                ? parsedVersion
                : 0;
            var layered = number is 2 or 3 or 4;
            if (!layered && byteCount > MaximumUtf8Bytes)
            {
                throw new FormatException("Scene capture state exceeds the 16 KiB JSON limit.");
            }

            var fields = number switch
            {
                4 => FramedStateFields,
                2 or 3 => LayeredStateFields,
                _ => StateFields
            };
            var root = ReadObject(element, fields);
            if (number is < 1 or > 4)
            {
                throw new FormatException("Unsupported scene capture state version.");
            }

            var camera = ReadObject(root["camera"], CameraFields);
            var pose = CameraPose.FromBasis(ReadVector(camera["position"]), ReadVector(camera["forward"]),
                ReadVector(camera["right"]), ReadVector(camera["up"]));
            var authoredLens = number == 3 ||
                               (number == 4 && !root["lens"].TryGetProperty("verticalExtent", out _));
            var lens = authoredLens ? ReadAuthoredLens(root["lens"]) : ReadLens(root["lens"]);
            return new SceneCaptureState(root["sceneIndex"].GetInt32(), root["width"].GetInt32(),
                root["height"].GetInt32(),
                pose, lens, ReadVector(root["background"]), ReadVector(root["lightDirection"]),
                ReadVector(root["ambient"]),
                ReadFloat(root["lightIntensity"]), root["wireframe"].GetBoolean(),
                root["clipIndex"].ValueKind == JsonValueKind.Null ? null : root["clipIndex"].GetInt32(),
                ReadFloat(root["clipTimeSeconds"]), ReadDouble(root["presentationTimeSeconds"]),
                layered && !(number >= 3 && root["animationLayers"].ValueKind == JsonValueKind.Null)
                    ? ReadLayers(root["animationLayers"])
                    : null, number == 4 ? ReadDouble(root["preferredAspectRatio"]) : null);
        }
        catch (Exception exception) when (exception is JsonException or ArgumentException or InvalidOperationException
                                              or ArithmeticException)
        {
            throw new FormatException("Invalid scene capture state JSON.", exception);
        }
    }

    /// <summary>Reads an exact field set, rejecting duplicate, omitted and unknown property names at every object level.</summary>
    /// <param name="element">The required object.</param>
    /// <param name="fields">Its exact case-sensitive field names for the selected version.</param>
    /// <returns>A bounded field lookup referencing the parser's document lifetime.</returns>
    /// <exception cref="FormatException">The element is not an object or its field set is not exact.</exception>
    private static Dictionary<string, JsonElement> ReadObject(JsonElement element, ReadOnlySpan<string> fields)
    {
        if (element.ValueKind != JsonValueKind.Object)
        {
            throw new FormatException("Capture state requires an object.");
        }

        var result = new Dictionary<string, JsonElement>(fields.Length, StringComparer.Ordinal);
        foreach (var property in element.EnumerateObject())
        {
            if (!fields.Contains(property.Name) || !result.TryAdd(property.Name, property.Value))
            {
                throw new FormatException("Capture state contains an unknown or duplicate property.");
            }
        }

        if (result.Count != fields.Length)
        {
            throw new FormatException("Capture state omits required properties.");
        }

        return result;
    }

    /// <summary>Reads exact ordered layer samples without accepting unknown fields, duplicate properties or excess rows.</summary>
    /// <param name="element">A required version-two layer array.</param>
    /// <returns>Bounded samples subsequently owned and domain-validated by the capture state.</returns>
    /// <exception cref="FormatException">The shape, fields, numeric values or row count are invalid.</exception>
    private static SceneAnimationLayer[] ReadLayers(JsonElement element)
    {
        if (element.ValueKind != JsonValueKind.Array ||
            element.GetArrayLength() > SceneCaptureState.MaximumAnimationLayers)
        {
            throw new FormatException("Capture state requires a bounded animation layer array.");
        }

        var layers = new SceneAnimationLayer[element.GetArrayLength()];
        for (var index = 0; index < layers.Length; index++)
        {
            var row = ReadObject(element[index], LayerFields);
            layers[index] = new SceneAnimationLayer(row["clipIndex"].GetInt32(), ReadFloat(row["timeSeconds"]),
                ReadFloat(row["weight"]));
        }

        return layers;
    }

    /// <summary>Reads one lens without inferring a named view or replacing its clipping distances.</summary>
    /// <param name="element">An exact version-one lens object.</param>
    /// <returns>The validated perspective or orthographic lens.</returns>
    /// <exception cref="FormatException">The projection identifier is unsupported.</exception>
    private static CameraLens ReadLens(JsonElement element)
    {
        var fields = ReadObject(element, LensFields);
        var extent = ReadFloat(fields["verticalExtent"]);
        var near = ReadFloat(fields["near"]);
        var far = ReadFloat(fields["far"]);
        return fields["kind"].GetString() switch
        {
            "perspective" => CameraLens.Perspective(extent, near, far),
            "orthographic" => CameraLens.Orthographic(extent, near, far),
            _ => throw new FormatException("Unsupported capture lens kind.")
        };
    }

    /// <summary>Writes old lenses unchanged and authored lenses with exact source values and explicit infinite far.</summary>
    /// <param name="writer">The active bounded capture writer.</param>
    /// <param name="lens">The immutable free or authored projection.</param>
    private static void WriteLens(Utf8JsonWriter writer, CameraLens lens)
    {
        writer.WriteStartObject("lens");
        writer.WriteString("kind", lens.IsPerspective ? "perspective" : "orthographic");
        if (!lens.IsAuthored)
        {
            writer.WriteNumber("verticalExtent", lens.VerticalExtent);
            writer.WriteNumber("near", lens.Near);
            writer.WriteNumber("far", lens.Far);
        }
        else
        {
            if (lens.IsPerspective)
            {
                writer.WriteNumber("fieldOfViewRadians", lens.AuthoredFieldOfViewRadians!.Value);
                if (lens.AuthoredAspectRatio is { } aspect)
                {
                    writer.WriteNumber("aspectRatio", aspect);
                }
                else
                {
                    writer.WriteNull("aspectRatio");
                }
            }
            else
            {
                writer.WriteNumber("xMagnitude", lens.AuthoredHorizontalHalfExtent!.Value);
                writer.WriteNumber("yMagnitude", lens.AuthoredVerticalHalfExtent!.Value);
            }

            writer.WriteNumber("near", lens.SourceNear);
            if (lens.SourceFar is { } far)
            {
                writer.WriteNumber("far", far);
            }
            else
            {
                writer.WriteNull("far");
            }
        }

        writer.WriteEndObject();
    }

    /// <summary>Reads the version-three authored projection without replacing its aspect, signed extents or far policy.</summary>
    /// <param name="element">The exact authored lens object.</param>
    /// <returns>The source-faithful immutable lens using uniform viewport cropping.</returns>
    /// <exception cref="FormatException">Required fields, lens kind or numeric domains are invalid.</exception>
    private static CameraLens ReadAuthoredLens(JsonElement element)
    {
        if (element.ValueKind != JsonValueKind.Object || !element.TryGetProperty("kind", out var kind))
        {
            throw new FormatException("Capture state requires an authored lens kind.");
        }

        if (kind.GetString() == "perspective")
        {
            var fields = ReadObject(element, AuthoredPerspectiveFields);
            return CameraLens.AuthoredPerspective(ReadDouble(fields["fieldOfViewRadians"]), ReadDouble(fields["near"]),
                fields["far"].ValueKind == JsonValueKind.Null ? null : ReadDouble(fields["far"]),
                fields["aspectRatio"].ValueKind == JsonValueKind.Null ? null : ReadDouble(fields["aspectRatio"]));
        }

        if (kind.GetString() == "orthographic")
        {
            var fields = ReadObject(element, AuthoredOrthographicFields);
            return CameraLens.AuthoredOrthographic(ReadDouble(fields["xMagnitude"]), ReadDouble(fields["yMagnitude"]),
                ReadDouble(fields["near"]), ReadDouble(fields["far"]));
        }

        throw new FormatException("Unsupported authored capture lens kind.");
    }

    /// <summary>Reads exactly three finite Float32 components in source coordinate order.</summary>
    /// <param name="element">The required three-number array.</param>
    /// <returns>The unchanged serialized vector.</returns>
    /// <exception cref="FormatException">The array shape or component values are invalid.</exception>
    private static Vector3 ReadVector(JsonElement element)
    {
        if (element.ValueKind != JsonValueKind.Array || element.GetArrayLength() != 3)
        {
            throw new FormatException("Capture state vectors require exactly three numbers.");
        }

        return new Vector3(ReadFloat(element[0]), ReadFloat(element[1]), ReadFloat(element[2]));
    }

    /// <summary>Reads one finite Float32 number without coercing strings or accepting overflow.</summary>
    /// <param name="element">A JSON number.</param>
    /// <returns>The finite Float32 value.</returns>
    /// <exception cref="FormatException">The number is non-finite or outside Float32.</exception>
    private static float ReadFloat(JsonElement element)
    {
        var value = element.GetSingle();
        if (!float.IsFinite(value))
        {
            throw new FormatException("Capture state numbers must be finite.");
        }

        return value;
    }

    /// <summary>Reads one finite Float64 presentation clock without coercing strings.</summary>
    /// <param name="element">A JSON number.</param>
    /// <returns>The finite Float64 value.</returns>
    /// <exception cref="FormatException">The number is non-finite or outside Float64.</exception>
    private static double ReadDouble(JsonElement element)
    {
        var value = element.GetDouble();
        if (!double.IsFinite(value))
        {
            throw new FormatException("Capture state numbers must be finite.");
        }

        return value;
    }

    /// <summary>Writes exactly three invariant JSON numbers in source coordinate order.</summary>
    /// <param name="writer">The active compact JSON writer.</param>
    /// <param name="name">The invariant property name.</param>
    /// <param name="value">The already validated vector.</param>
    private static void WriteVector(Utf8JsonWriter writer, string name, Vector3 value)
    {
        writer.WriteStartArray(name);
        writer.WriteNumberValue(value.X);
        writer.WriteNumberValue(value.Y);
        writer.WriteNumberValue(value.Z);
        writer.WriteEndArray();
    }
}
