// SPDX-License-Identifier: 0BSD

using System.Numerics;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace Slfx77.Multitool.Core.Models.Inspection.Dump;

/// <summary>Writes exact Matrix4x4 components in row-major order without derived properties.</summary>
internal sealed class ModelDumpMatrix4x4JsonConverter : JsonConverter<Matrix4x4>
{
    /// <summary>Creates the converter registered explicitly in the generated dump context.</summary>
    public ModelDumpMatrix4x4JsonConverter()
    {
    }

    /// <summary>Rejects reading because this versioned diagnostic schema is an output contract.</summary>
    public override Matrix4x4 Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
    {
        throw new NotSupportedException("Model dumps are write-only.");
    }

    /// <summary>Writes each stored single directly without normalization, matrix decomposition or precision conversion.</summary>
    public override void Write(Utf8JsonWriter writer, Matrix4x4 value, JsonSerializerOptions options)
    {
        var session = ModelDumpJsonSession.Get(options);
        session.Check(writer);
        writer.WriteStartArray();
        writer.WriteNumberValue(value.M11);
        writer.WriteNumberValue(value.M12);
        writer.WriteNumberValue(value.M13);
        writer.WriteNumberValue(value.M14);
        writer.WriteNumberValue(value.M21);
        writer.WriteNumberValue(value.M22);
        writer.WriteNumberValue(value.M23);
        writer.WriteNumberValue(value.M24);
        writer.WriteNumberValue(value.M31);
        writer.WriteNumberValue(value.M32);
        writer.WriteNumberValue(value.M33);
        writer.WriteNumberValue(value.M34);
        writer.WriteNumberValue(value.M41);
        writer.WriteNumberValue(value.M42);
        writer.WriteNumberValue(value.M43);
        writer.WriteNumberValue(value.M44);
        writer.WriteEndArray();
        session.Check(writer);
    }
}
