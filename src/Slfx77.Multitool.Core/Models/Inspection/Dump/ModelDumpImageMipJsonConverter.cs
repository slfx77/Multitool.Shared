// SPDX-License-Identifier: 0BSD

using System.Text.Json;
using System.Text.Json.Serialization;

namespace Slfx77.Multitool.Core.Models.Inspection.Dump;

/// <summary>Writes every retained SceneImageMipLevel value, including state outside ordinary generated properties.</summary>
internal sealed class ModelDumpImageMipJsonConverter : JsonConverter<SceneImageMipLevel>
{
    /// <summary>Creates the converter registered explicitly in the generated dump context.</summary>
    public ModelDumpImageMipJsonConverter()
    {
    }

    /// <summary>Rejects reading because this versioned diagnostic schema is an output contract.</summary>
    public override SceneImageMipLevel Read(ref Utf8JsonReader reader, Type typeToConvert,
        JsonSerializerOptions options)
    {
        throw new NotSupportedException("Model dumps are write-only.");
    }

    /// <summary>Preserves exact source values and bytes while sharing the write's cancellation and output bounds.</summary>
    public override void Write(Utf8JsonWriter writer, SceneImageMipLevel value, JsonSerializerOptions options)
    {
        var session = ModelDumpJsonSession.Get(options);
        session.Check(writer);
        writer.WriteStartObject();
        writer.WriteNumber("width", value.Width);
        writer.WriteNumber("height", value.Height);
        writer.WriteNumber("byteLength", value.ByteLength);
        writer.WritePropertyName("content");
        session.WriteBytes(writer, value.Content);
        writer.WriteEndObject();
        session.Check(writer);
    }
}
