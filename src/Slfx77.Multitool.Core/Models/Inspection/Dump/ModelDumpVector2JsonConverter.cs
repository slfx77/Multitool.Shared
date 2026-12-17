// SPDX-License-Identifier: 0BSD

using System.Numerics;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace Slfx77.Multitool.Core.Models.Inspection.Dump;

/// <summary>Writes exact Vector2 components in X,Y,Z,W order without derived properties.</summary>
internal sealed class ModelDumpVector2JsonConverter : JsonConverter<Vector2>
{
    /// <summary>Creates the converter registered explicitly in the generated dump context.</summary>
    public ModelDumpVector2JsonConverter()
    {
    }

    /// <summary>Rejects reading because this versioned diagnostic schema is an output contract.</summary>
    public override Vector2 Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
    {
        throw new NotSupportedException("Model dumps are write-only.");
    }

    /// <summary>Writes each stored single directly without normalization, matrix decomposition or precision conversion.</summary>
    public override void Write(Utf8JsonWriter writer, Vector2 value, JsonSerializerOptions options)
    {
        var session = ModelDumpJsonSession.Get(options);
        session.Check(writer);
        writer.WriteStartArray();
        writer.WriteNumberValue(value.X);
        writer.WriteNumberValue(value.Y);
        writer.WriteEndArray();
        session.Check(writer);
    }
}
