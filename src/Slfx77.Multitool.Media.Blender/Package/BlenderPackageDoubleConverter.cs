// SPDX-License-Identifier: 0BSD

using System.Text.Json;
using System.Text.Json.Serialization;

namespace Slfx77.Multitool.Media.Blender.Package;

/// <summary>Preserves typed binary64 package endpoints and scales across independent JSON implementations.</summary>
public sealed class BlenderPackageDoubleConverter : JsonConverter<double>
{
    /// <summary>Reads one numeric token without permitting string coercion.</summary>
    public override double Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
    {
        return reader.GetDouble();
    }

    /// <summary>Writes all seventeen significant digits needed to round-trip the exact finite value.</summary>
    public override void Write(Utf8JsonWriter writer, double value, JsonSerializerOptions options)
    {
        BlenderPackageNumberWriter.Write(writer, value, "G17");
    }
}
