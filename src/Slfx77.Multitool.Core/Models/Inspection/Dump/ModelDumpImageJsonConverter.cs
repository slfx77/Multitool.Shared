// SPDX-License-Identifier: 0BSD

using System.Text.Json;
using System.Text.Json.Serialization;

namespace Slfx77.Multitool.Core.Models.Inspection.Dump;

/// <summary>Writes every retained SceneImage value, including state outside ordinary generated properties.</summary>
internal sealed class ModelDumpImageJsonConverter : JsonConverter<SceneImage>
{
    /// <summary>Creates the converter registered explicitly in the generated dump context.</summary>
    public ModelDumpImageJsonConverter()
    {
    }

    /// <summary>Rejects reading because this versioned diagnostic schema is an output contract.</summary>
    public override SceneImage Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
    {
        throw new NotSupportedException("Model dumps are write-only.");
    }

    /// <summary>Preserves exact source values and bytes while sharing the write's cancellation and output bounds.</summary>
    public override void Write(Utf8JsonWriter writer, SceneImage value, JsonSerializerOptions options)
    {
        var session = ModelDumpJsonSession.Get(options);
        session.Check(writer);
        writer.WriteStartObject();
        session.WriteStringProperty(writer, "name", value.Name);
        writer.WriteNumber("byteLength", value.ByteLength);
        writer.WritePropertyName("legacyContent");
        session.WriteBytes(writer, value.LegacyContent);
        session.WriteProperty(writer, "source", value.Source);
        session.WriteProperty(writer, "mipLevels", value.MipLevels);
        session.WriteStringProperty(writer, "extrasJson", value.ExtrasJson);
        writer.WriteEndObject();
        session.Check(writer);
    }
}
