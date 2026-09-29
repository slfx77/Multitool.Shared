// SPDX-License-Identifier: 0BSD

using System.Text.Json;
using System.Text.Json.Serialization;

namespace Slfx77.Multitool.Core.Models.Inspection.Dump;

/// <summary>Streams exact retained text instead of allocating a complete escaped UTF-8 copy.</summary>
internal sealed class ModelDumpStringJsonConverter : JsonConverter<string>
{
    /// <summary>Creates the converter registered explicitly in the generated dump context.</summary>
    public ModelDumpStringJsonConverter()
    {
    }

    /// <summary>Rejects reading because this versioned diagnostic schema is an output contract.</summary>
    public override string Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
    {
        throw new NotSupportedException("Model dumps are write-only.");
    }

    /// <summary>Preserves ordinary strings and the explicit malformed-UTF-16 representation.</summary>
    public override void Write(Utf8JsonWriter writer, string value, JsonSerializerOptions options)
    {
        ModelDumpJsonSession.Get(options).WriteString(writer, value);
    }
}
