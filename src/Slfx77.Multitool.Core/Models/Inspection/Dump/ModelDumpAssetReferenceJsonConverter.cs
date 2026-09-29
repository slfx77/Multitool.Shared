// SPDX-License-Identifier: 0BSD

using System.Text.Json;
using System.Text.Json.Serialization;
using Slfx77.Multitool.Core.Assets;

namespace Slfx77.Multitool.Core.Models.Inspection.Dump;

/// <summary>Writes every retained AssetReference value, including state outside ordinary generated properties.</summary>
internal sealed class ModelDumpAssetReferenceJsonConverter : JsonConverter<AssetReference>
{
    /// <summary>Creates the converter registered explicitly in the generated dump context.</summary>
    public ModelDumpAssetReferenceJsonConverter()
    {
    }

    /// <summary>Rejects reading because this versioned diagnostic schema is an output contract.</summary>
    public override AssetReference Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
    {
        throw new NotSupportedException("Model dumps are write-only.");
    }

    /// <summary>Preserves exact source values and bytes while sharing the write's cancellation and output bounds.</summary>
    public override void Write(Utf8JsonWriter writer, AssetReference value, JsonSerializerOptions options)
    {
        var session = ModelDumpJsonSession.Get(options);
        session.Check(writer);
        writer.WriteStartObject();
        session.WriteStringProperty(writer, "sourceId", value.SourceId);
        session.WriteStringProperty(writer, "path", value.Path);
        session.WriteStringProperty(writer, "occurrenceId", value.OccurrenceId);
        writer.WriteEndObject();
        session.Check(writer);
    }
}
