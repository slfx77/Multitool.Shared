// SPDX-License-Identifier: 0BSD

using System.Text.Json;
using System.Text.Json.Serialization;

namespace Slfx77.Multitool.Core.Models.Inspection.Dump;

/// <summary>Writes retained palette values and exact original bytes without creating another payload copy.</summary>
internal sealed class ModelDumpPaletteJsonConverter : JsonConverter<ScenePalette>
{
    /// <summary>Creates the converter registered explicitly in the generated dump context.</summary>
    public ModelDumpPaletteJsonConverter()
    {
    }

    /// <summary>Rejects reading because this versioned diagnostic schema is an output contract.</summary>
    public override ScenePalette Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
    {
        throw new NotSupportedException("Model dumps are write-only.");
    }

    /// <summary>Preserves source order, interpretation evidence and optional original content within the shared write bounds.</summary>
    public override void Write(Utf8JsonWriter writer, ScenePalette value, JsonSerializerOptions options)
    {
        var session = ModelDumpJsonSession.Get(options);
        session.Check(writer);
        writer.WriteStartObject();
        session.WriteStringProperty(writer, "name", value.Name);
        writer.WriteString("encoding", value.Encoding.ToString());
        session.WriteStringProperty(writer, "container", value.Container);
        session.WriteProperty(writer, "location", value.Location);
        session.WriteProperty(writer, "entries", value.Entries);
        session.WriteProperty(writer, "expansionRule", value.ExpansionRule);
        session.WriteProperty(writer, "transparentIndices", value.TransparentIndices);
        session.WriteProperty(writer, "transparencyRule", value.TransparencyRule);
        session.WriteProperty(writer, "auxiliaryTables", value.AuxiliaryTables);
        writer.WriteBoolean("hasOriginalContent", value.HasOriginalContent);
        writer.WriteNumber("originalByteLength", value.OriginalByteLength);
        session.WriteStringProperty(writer, "originalSha256", value.OriginalSha256);
        writer.WritePropertyName("originalContent");
        if (value.HasOriginalContent)
        {
            session.WriteBytes(writer, value.OriginalContent);
        }
        else
        {
            writer.WriteNullValue();
        }

        writer.WriteEndObject();
        session.Check(writer);
    }
}
