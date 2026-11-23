// SPDX-License-Identifier: 0BSD

using System.Text.Json;
using System.Text.Json.Serialization;

namespace Slfx77.Multitool.Core.Models.Inspection.Dump;

/// <summary>Writes the complete closed shared display-transform union with explicit subtype identity.</summary>
internal sealed class ModelDumpDisplayTransformJsonConverter : JsonConverter<SceneImageDisplayTransform>
{
    /// <summary>Creates the converter registered explicitly in the generated dump context.</summary>
    public ModelDumpDisplayTransformJsonConverter()
    {
    }

    /// <summary>Rejects reading because this versioned diagnostic schema is an output contract.</summary>
    public override SceneImageDisplayTransform Read(ref Utf8JsonReader reader, Type typeToConvert,
        JsonSerializerOptions options)
    {
        throw new NotSupportedException("Model dumps are write-only.");
    }

    /// <summary>Retains subtype values and provenance and rejects any future subtype without a declared wire contract.</summary>
    public override void Write(Utf8JsonWriter writer, SceneImageDisplayTransform value, JsonSerializerOptions options)
    {
        if (value is not SceneNormalZReconstruction normal)
        {
            throw new NotSupportedException(
                $"No exact model dump contract exists for display transform {value.GetType().FullName}.");
        }

        var session = ModelDumpJsonSession.Get(options);
        session.Check(writer);
        writer.WriteStartObject();
        writer.WriteString("kind", "normalZReconstruction");
        writer.WriteString("provenance", normal.Provenance.ToString());
        session.WriteStringProperty(writer, "evidence", normal.Evidence);
        writer.WriteBoolean("inputSigned", normal.InputSigned);
        writer.WriteBoolean("positiveZ", normal.PositiveZ);
        writer.WriteEndObject();
        session.Check(writer);
    }
}
