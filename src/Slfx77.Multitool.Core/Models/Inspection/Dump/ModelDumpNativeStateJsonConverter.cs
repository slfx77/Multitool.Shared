// SPDX-License-Identifier: 0BSD

using System.Text.Json;
using System.Text.Json.Serialization;

namespace Slfx77.Multitool.Core.Models.Inspection.Dump;

/// <summary>Writes every retained SceneNativeState value, including state outside ordinary generated properties.</summary>
internal sealed class ModelDumpNativeStateJsonConverter : JsonConverter<SceneNativeState>
{
    /// <summary>Creates the converter registered explicitly in the generated dump context.</summary>
    public ModelDumpNativeStateJsonConverter()
    {
    }

    /// <summary>Rejects reading because this versioned diagnostic schema is an output contract.</summary>
    public override SceneNativeState Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
    {
        throw new NotSupportedException("Model dumps are write-only.");
    }

    /// <summary>Preserves exact source values and bytes while sharing the write's cancellation and output bounds.</summary>
    public override void Write(Utf8JsonWriter writer, SceneNativeState value, JsonSerializerOptions options)
    {
        var session = ModelDumpJsonSession.Get(options);
        session.Check(writer);
        writer.WriteStartObject();
        session.WriteProperty(writer, "target", value.Target);
        session.WriteStringProperty(writer, "kind", value.Kind);
        writer.WriteNumber("version", value.Version);
        session.WriteStringProperty(writer, "payloadJson", value.PayloadJson);
        session.WriteProperty(writer, "sourceLocation", value.SourceLocation);
        writer.WriteBoolean("hasRawContent", value.HasRawContent);
        writer.WriteNumber("rawByteLength", value.RawByteLength);
        writer.WritePropertyName("rawContent");
        if (value.HasRawContent)
        {
            session.WriteBytes(writer, value.RawContent);
        }
        else
        {
            writer.WriteNullValue();
        }

        writer.WriteEndObject();
        session.Check(writer);
    }
}
