// SPDX-License-Identifier: 0BSD

using System.Text.Json;
using System.Text.Json.Serialization;

namespace Slfx77.Multitool.Core.Models.Inspection.Dump;

/// <summary>Keeps ordinary sampler dumps byte-compatible while preserving optional anisotropy intent exactly.</summary>
internal sealed class ModelDumpSamplerJsonConverter : JsonConverter<SceneSampler>
{
    /// <summary>Creates the converter registered in the generated dump context.</summary>
    public ModelDumpSamplerJsonConverter()
    {
    }

    /// <inheritdoc />
    public override SceneSampler Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options) =>
        throw new NotSupportedException("Model dumps are write-only.");

    /// <inheritdoc />
    public override void Write(Utf8JsonWriter writer, SceneSampler value, JsonSerializerOptions options)
    {
        var session = ModelDumpJsonSession.Get(options);
        session.Check(writer);
        writer.WriteStartObject();
        session.WriteProperty(writer, "wrapU", value.WrapU);
        session.WriteProperty(writer, "wrapV", value.WrapV);
        session.WriteProperty(writer, "minFilter", value.MinFilter);
        session.WriteProperty(writer, "magFilter", value.MagFilter);
        writer.WriteBoolean("usesMipmaps", value.UsesMipmaps);
        if (value.Anisotropy is { } anisotropy)
        {
            writer.WriteStartObject("anisotropy");
            if (anisotropy.Maximum is { } maximum) writer.WriteNumber("maximum", maximum);
            else writer.WriteNull("maximum");
            writer.WriteEndObject();
        }
        writer.WriteEndObject();
        session.Check(writer);
    }
}
