// SPDX-License-Identifier: 0BSD

using System.Text.Json;
using System.Text.Json.Serialization;

namespace Slfx77.Multitool.Core.Models.Inspection.Dump;

/// <summary>Writes an ordered auxiliary palette table with its exact bytes and optional interpretation evidence.</summary>
internal sealed class ModelDumpPaletteTableJsonConverter : JsonConverter<ScenePaletteTable>
{
    /// <summary>Creates the converter registered explicitly in the generated dump context.</summary>
    public ModelDumpPaletteTableJsonConverter()
    {
    }

    /// <summary>Rejects reading because this versioned diagnostic schema is an output contract.</summary>
    public override ScenePaletteTable Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
    {
        throw new NotSupportedException("Model dumps are write-only.");
    }

    /// <summary>Shares the active write's cancellation and bounded byte serialization without copying the table.</summary>
    public override void Write(Utf8JsonWriter writer, ScenePaletteTable value, JsonSerializerOptions options)
    {
        var session = ModelDumpJsonSession.Get(options);
        session.Check(writer);
        writer.WriteStartObject();
        session.WriteStringProperty(writer, "name", value.Name);
        session.WriteStringProperty(writer, "encoding", value.Encoding);
        session.WriteStringProperty(writer, "container", value.Container);
        session.WriteProperty(writer, "location", value.Location);
        session.WriteProperty(writer, "interpretation", value.Interpretation);
        writer.WriteNumber("byteLength", value.ByteLength);
        session.WriteStringProperty(writer, "sha256", value.Sha256);
        writer.WritePropertyName("content");
        session.WriteBytes(writer, value.Content);
        writer.WriteEndObject();
        session.Check(writer);
    }
}
