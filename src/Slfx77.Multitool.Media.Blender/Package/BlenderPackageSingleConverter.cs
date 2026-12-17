// SPDX-License-Identifier: 0BSD

using System.Text.Json;
using System.Text.Json.Serialization;

namespace Slfx77.Multitool.Media.Blender.Package;

/// <summary>Preserves typed binary32 package values without shortening their required round-trip precision.</summary>
public sealed class BlenderPackageSingleConverter : JsonConverter<float>
{
    /// <summary>Reads one numeric token without permitting string coercion.</summary>
    public override float Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
    {
        return reader.GetSingle();
    }

    /// <summary>Writes nine significant digits from the exactly widened finite source value.</summary>
    public override void Write(Utf8JsonWriter writer, float value, JsonSerializerOptions options)
    {
        BlenderPackageNumberWriter.Write(writer, value, "G9");
    }
}
