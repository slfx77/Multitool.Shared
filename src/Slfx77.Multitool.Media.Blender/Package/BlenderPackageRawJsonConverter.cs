// SPDX-License-Identifier: 0BSD

using System.Text.Json;
using System.Text.Json.Serialization;

namespace Slfx77.Multitool.Media.Blender.Package;

/// <summary>Writes an already validated JSON text verbatim so member order and escaping survive packaging.</summary>
/// <remarks>
///     Native-state payloads, extras and derivation details are stored by the document as immutable JSON text.
///     Re-serializing them through typed properties would reorder or re-escape them; this converter hands the text to the
///     writer unchanged. Reading returns the raw text of the value so a manifest deserializes to the same strings.
/// </remarks>
public sealed class BlenderPackageRawJsonConverter : JsonConverter<string>
{
    /// <summary>Returns the raw text of the next JSON value without interpreting it.</summary>
    /// <param name="reader">The reader positioned at the value.</param>
    /// <param name="typeToConvert">The declared property type, always <see cref="string" />.</param>
    /// <param name="options">The active serializer options.</param>
    /// <returns>The value's exact JSON text.</returns>
    public override string? Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
    {
        using var document = JsonDocument.ParseValue(ref reader);
        return document.RootElement.GetRawText();
    }

    /// <summary>Writes the stored JSON text as one raw value after structural validation.</summary>
    /// <param name="writer">The active writer.</param>
    /// <param name="value">Complete JSON text, such as an object-shaped payload.</param>
    /// <param name="options">The active serializer options.</param>
    /// <exception cref="ArgumentNullException">The writer is null.</exception>
    public override void Write(Utf8JsonWriter writer, string value, JsonSerializerOptions options)
    {
        ArgumentNullException.ThrowIfNull(writer);
        writer.WriteRawValue(value, false);
    }
}
