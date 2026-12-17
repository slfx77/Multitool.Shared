// SPDX-License-Identifier: 0BSD

using System.Text.Json;
using System.Text.Json.Serialization;

namespace Slfx77.Multitool.Core.Models.Inspection.Dump;

/// <summary>Writes every retained SceneAttributeStream value, including state outside ordinary generated properties.</summary>
internal sealed class ModelDumpAttributeJsonConverter : JsonConverter<SceneAttributeStream>
{
    /// <summary>Creates the converter registered explicitly in the generated dump context.</summary>
    public ModelDumpAttributeJsonConverter()
    {
    }

    /// <summary>Rejects reading because this versioned diagnostic schema is an output contract.</summary>
    public override SceneAttributeStream Read(ref Utf8JsonReader reader, Type typeToConvert,
        JsonSerializerOptions options)
    {
        throw new NotSupportedException("Model dumps are write-only.");
    }

    /// <summary>Preserves exact source values and bytes while sharing the write's cancellation and output bounds.</summary>
    public override void Write(Utf8JsonWriter writer, SceneAttributeStream value, JsonSerializerOptions options)
    {
        var session = ModelDumpJsonSession.Get(options);
        session.Check(writer);
        writer.WriteStartObject();
        session.WriteStringProperty(writer, "name", value.Name);
        session.WriteStringProperty(writer, "semantic", value.Semantic);
        writer.WriteString("domain", value.Domain.ToString());
        writer.WriteString("componentType", value.ComponentType.ToString());
        writer.WriteNumber("componentByteSize", value.ComponentByteSize);
        writer.WriteNumber("components", value.Components);
        writer.WriteNumber("count", value.Count);
        writer.WriteNumber("byteStride", value.ByteStride);
        writer.WriteNumber("byteLength", value.ByteLength);
        writer.WriteBoolean("normalized", value.Normalized);
        writer.WriteString("colorSpace", value.ColorSpace.ToString());
        writer.WriteString("colorSpaceProvenance", value.ColorSpaceProvenance.ToString());
        session.WriteStringProperty(writer, "colorSpaceEvidence", value.ColorSpaceEvidence);
        writer.WritePropertyName("data");
        session.WriteBytes(writer, value.Content);
        writer.WriteEndObject();
        session.Check(writer);
    }
}
