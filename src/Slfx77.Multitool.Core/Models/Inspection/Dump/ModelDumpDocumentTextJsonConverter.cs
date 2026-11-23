// SPDX-License-Identifier: 0BSD

using System.Text.Json;
using System.Text.Json.Serialization;
using Slfx77.Multitool.Core.Documents;

namespace Slfx77.Multitool.Core.Models.Inspection.Dump;

/// <summary>Preserves a diagnostic's source expression independently of localization or display formatting.</summary>
internal sealed class ModelDumpDocumentTextJsonConverter : JsonConverter<DocumentText>
{
    /// <summary>Creates the converter registered explicitly in the generated dump context.</summary>
    public ModelDumpDocumentTextJsonConverter()
    {
    }

    /// <summary>Rejects reading because this versioned diagnostic schema is an output contract.</summary>
    public override DocumentText Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
    {
        throw new NotSupportedException("Model dumps are write-only.");
    }

    /// <summary>Writes raw text or the exact key and ordered typed arguments without resolving a catalog.</summary>
    public override void Write(Utf8JsonWriter writer, DocumentText value, JsonSerializerOptions options)
    {
        var session = ModelDumpJsonSession.Get(options);
        session.Check(writer);
        writer.WriteStartObject();
        writer.WriteString("kind", value.IsResource ? "resource" : "raw");
        session.WriteStringProperty(writer, "value", value.SourceValue);
        writer.WriteStartArray("arguments");
        foreach (var argument in value.SourceArguments)
        {
            DocumentTextArgumentJsonWriter.Write(writer, argument, session);
        }

        writer.WriteEndArray();
        writer.WriteNumber("retainedCharacterCount", value.RetainedCharacterCount);
        writer.WriteNumber("textNodeCount", value.TextNodeCount);
        writer.WriteEndObject();
        session.Check(writer);
    }
}
