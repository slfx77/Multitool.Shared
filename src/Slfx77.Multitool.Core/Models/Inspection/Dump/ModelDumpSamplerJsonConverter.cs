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
    /// <summary>Rejects deserialization because model dumps support writing only.</summary>
    /// <param name="reader">The JSON reader, which is not advanced.</param>
    /// <param name="typeToConvert">The requested type; unused because reading is unsupported.</param>
    /// <param name="options">The serializer settings; unused because reading is unsupported.</param>
    /// <returns>No value; this method always throws.</returns>
    /// <exception cref="NotSupportedException">Every attempt to read a sampler dump is rejected.</exception>
    public override SceneSampler Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
    {
        throw new NotSupportedException("Model dumps are write-only.");
    }

    /// <inheritdoc />
    /// <summary>Writes sampler fields and optional anisotropy through the active bounded dump session.</summary>
    /// <param name="writer">The caller-owned writer receiving one sampler object.</param>
    /// <param name="value">The sampler whose wrapping, filters, mipmap use and anisotropy intent are preserved.</param>
    /// <param name="options">Serializer settings associated with the active dump session.</param>
    /// <remarks>Checks the session before and after writing; absent anisotropy is omitted and an unspecified maximum is null.</remarks>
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
            if (anisotropy.Maximum is { } maximum)
            {
                writer.WriteNumber("maximum", maximum);
            }
            else
            {
                writer.WriteNull("maximum");
            }

            writer.WriteEndObject();
        }

        writer.WriteEndObject();
        session.Check(writer);
    }
}
