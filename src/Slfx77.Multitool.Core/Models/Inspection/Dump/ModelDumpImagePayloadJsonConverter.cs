// SPDX-License-Identifier: 0BSD

using System.Text.Json;
using System.Text.Json.Serialization;

namespace Slfx77.Multitool.Core.Models.Inspection.Dump;

/// <summary>Writes every retained SceneImagePayload value, including state outside ordinary generated properties.</summary>
internal sealed class ModelDumpImagePayloadJsonConverter : JsonConverter<SceneImagePayload>
{
    /// <summary>Creates the converter registered explicitly in the generated dump context.</summary>
    public ModelDumpImagePayloadJsonConverter()
    {
    }

    /// <summary>Rejects reading because this versioned diagnostic schema is an output contract.</summary>
    public override SceneImagePayload Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
    {
        throw new NotSupportedException("Model dumps are write-only.");
    }

    /// <summary>Preserves exact source values and bytes while sharing the write's cancellation and output bounds.</summary>
    public override void Write(Utf8JsonWriter writer, SceneImagePayload value, JsonSerializerOptions options)
    {
        var session = ModelDumpJsonSession.Get(options);
        session.Check(writer);
        if (session.WriteImagePayloadPlaceholder(writer, value))
        {
            return;
        }

        writer.WriteStartObject();
        session.WriteStringProperty(writer, "container", value.Container);
        writer.WriteNumber("byteLength", value.ByteLength);
        session.WriteStringProperty(writer, "sha256", value.Sha256);
        writer.WritePropertyName("content");
        session.WriteBytes(writer, value.Content);
        writer.WriteEndObject();
        session.Check(writer);
    }
}
