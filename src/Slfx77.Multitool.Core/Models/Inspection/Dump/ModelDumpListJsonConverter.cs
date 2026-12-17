// SPDX-License-Identifier: 0BSD

using System.Text.Json;
using System.Text.Json.Serialization;

namespace Slfx77.Multitool.Core.Models.Inspection.Dump;

/// <summary>Streams an explicitly registered immutable list without buffering a complete geometry or channel array.</summary>
internal sealed class ModelDumpListJsonConverter<T> : JsonConverter<IReadOnlyList<T>>
{
    /// <summary>Creates the converter registered explicitly in the generated dump context.</summary>
    public ModelDumpListJsonConverter()
    {
    }

    /// <summary>Rejects reading because this versioned diagnostic schema is an output contract.</summary>
    public override IReadOnlyList<T> Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
    {
        throw new NotSupportedException("Model dumps are write-only.");
    }

    /// <summary>Preserves every item and its order while observing cancellation and output bounds between items.</summary>
    public override void Write(Utf8JsonWriter writer, IReadOnlyList<T> value, JsonSerializerOptions options)
    {
        var session = ModelDumpJsonSession.Get(options);
        session.Check(writer);
        writer.WriteStartArray();
        foreach (var item in value)
        {
            session.WriteValue(writer, item);
        }

        writer.WriteEndArray();
        session.Check(writer);
    }
}
