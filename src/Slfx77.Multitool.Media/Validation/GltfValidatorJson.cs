using System.Text.Json;
using System.Text.Unicode;

namespace Slfx77.Multitool.Media.Validation;

/// <summary>Reads the pin and validator reports strictly through <see cref="JsonDocument" />, without reflection.</summary>
/// <remarks>
///     Every failure is reported as <see cref="InvalidDataException" /> naming the offending context. That includes the
///     two text faults <see cref="JsonDocument" /> accepts but a later string read rejects with
///     <see cref="InvalidOperationException" />: invalid UTF-8 inside a string token, refused for the whole document by
///     <see cref="Parse" />, and an escaped lone UTF-16 surrogate, refused by <see cref="PropertyName" /> and
///     <see cref="StringValue" /> when the value is read. Every string and property name is read through those two.
/// </remarks>
internal static class GltfValidatorJson
{
    /// <summary>Parses exactly one JSON value, tolerating a leading UTF-8 byte order mark and trailing whitespace.</summary>
    /// <param name="utf8">The complete UTF-8 document.</param>
    /// <param name="context">The document name used in error messages.</param>
    /// <returns>A document the caller disposes.</returns>
    /// <exception cref="InvalidDataException">
    ///     The bytes are not valid UTF-8 or not exactly one well-formed JSON
    ///     value.
    /// </exception>
    internal static JsonDocument Parse(ReadOnlySpan<byte> utf8, string context)
    {
        if (utf8.StartsWith("\uFEFF"u8))
        {
            utf8 = utf8[3..];
        }

        // The reader does not check the UTF-8 inside string tokens and a later read would throw
        // InvalidOperationException, so the whole document is checked here, including values nothing reads.
        if (!Utf8.IsValid(utf8))
        {
            throw new InvalidDataException($"{context} is not valid UTF-8.");
        }

        try
        {
            var reader = new Utf8JsonReader(utf8, new JsonReaderOptions { MaxDepth = 64 });
            var document = JsonDocument.ParseValue(ref reader);
            try
            {
                if (reader.Read())
                {
                    throw new InvalidDataException($"{context} has content after its JSON value.");
                }
            }
            catch
            {
                document.Dispose();
                throw;
            }

            return document;
        }
        catch (JsonException error)
        {
            throw new InvalidDataException($"{context} is not well-formed JSON: {error.Message}", error);
        }
    }

    /// <summary>Returns an object's properties, refusing a non-object value and any repeated property name.</summary>
    /// <param name="element">The value that must be an object.</param>
    /// <param name="context">The object name used in error messages.</param>
    /// <returns>The properties keyed by exact (ordinal) name.</returns>
    /// <exception cref="InvalidDataException">
    ///     The value is not an object, repeats a name, or has a name that escapes
    ///     a lone UTF-16 surrogate.
    /// </exception>
    internal static Dictionary<string, JsonElement> Object(JsonElement element, string context)
    {
        if (element.ValueKind != JsonValueKind.Object)
        {
            throw new InvalidDataException($"{context} must be a JSON object.");
        }

        var properties = new Dictionary<string, JsonElement>(StringComparer.Ordinal);
        foreach (var property in element.EnumerateObject())
        {
            var name = PropertyName(property, context);
            if (!properties.TryAdd(name, property.Value))
            {
                throw new InvalidDataException($"{context} repeats the property '{name}'.");
            }
        }

        return properties;
    }

    /// <summary>Returns a property's name, refusing one that cannot be read as a string.</summary>
    /// <param name="property">A property of a parsed document.</param>
    /// <param name="context">The object name used in error messages.</param>
    /// <returns>The unescaped name.</returns>
    /// <exception cref="InvalidDataException">The name escapes a lone UTF-16 surrogate.</exception>
    internal static string PropertyName(JsonProperty property, string context)
    {
        try
        {
            return property.Name;
        }
        catch (InvalidOperationException error)
        {
            throw new InvalidDataException($"{context} has a property name that is not valid Unicode: {error.Message}",
                error);
        }
    }

    /// <summary>Returns a required property of one JSON value kind.</summary>
    /// <param name="properties">The object's properties.</param>
    /// <param name="name">The exact property name.</param>
    /// <param name="kind">The required value kind; <see cref="JsonValueKind.True" /> admits either Boolean.</param>
    /// <param name="context">The object name used in error messages.</param>
    /// <returns>The property value.</returns>
    /// <exception cref="InvalidDataException">The property is missing or has another kind.</exception>
    internal static JsonElement Required(Dictionary<string, JsonElement> properties, string name, JsonValueKind kind,
        string context)
    {
        if (!properties.TryGetValue(name, out var value))
        {
            throw new InvalidDataException($"{context} is missing '{name}'.");
        }

        var matches = kind == JsonValueKind.True
            ? value.ValueKind is JsonValueKind.True or JsonValueKind.False
            : value.ValueKind == kind;
        if (!matches)
        {
            throw new InvalidDataException($"{context} field '{name}' must be a JSON {Describe(kind)}.");
        }

        return value;
    }

    /// <summary>Returns a required string property.</summary>
    /// <param name="properties">The object's properties.</param>
    /// <param name="name">The exact property name.</param>
    /// <param name="context">The object name used in error messages.</param>
    /// <returns>The string value.</returns>
    /// <exception cref="InvalidDataException">
    ///     The property is missing, not a string, or escapes a lone UTF-16
    ///     surrogate.
    /// </exception>
    internal static string RequiredString(Dictionary<string, JsonElement> properties, string name, string context)
    {
        return StringValue(Required(properties, name, JsonValueKind.String, context), name, context);
    }

    /// <summary>Returns a string value, refusing another kind and a string that cannot be read.</summary>
    /// <param name="value">The value that must be a string.</param>
    /// <param name="name">The property name used in error messages.</param>
    /// <param name="context">The object name used in error messages.</param>
    /// <returns>The unescaped string.</returns>
    /// <exception cref="InvalidDataException">The value is not a string or escapes a lone UTF-16 surrogate.</exception>
    internal static string StringValue(JsonElement value, string name, string context)
    {
        if (value.ValueKind != JsonValueKind.String)
        {
            throw new InvalidDataException($"{context} field '{name}' must be a JSON string.");
        }

        try
        {
            return value.GetString()!;
        }
        catch (InvalidOperationException error)
        {
            throw new InvalidDataException($"{context} field '{name}' is not valid Unicode: {error.Message}", error);
        }
    }

    /// <summary>Returns a required Boolean property.</summary>
    /// <param name="properties">The object's properties.</param>
    /// <param name="name">The exact property name.</param>
    /// <param name="context">The object name used in error messages.</param>
    /// <returns>The Boolean value.</returns>
    /// <exception cref="InvalidDataException">The property is missing or not a Boolean.</exception>
    internal static bool RequiredBoolean(Dictionary<string, JsonElement> properties, string name, string context)
    {
        return Required(properties, name, JsonValueKind.True, context).GetBoolean();
    }

    /// <summary>Returns a required integral property, refusing fractions, exponents and out-of-range values.</summary>
    /// <param name="properties">The object's properties.</param>
    /// <param name="name">The exact property name.</param>
    /// <param name="context">The object name used in error messages.</param>
    /// <returns>The exact 64-bit integer.</returns>
    /// <exception cref="InvalidDataException">The property is missing or not an integer.</exception>
    internal static long RequiredInteger(Dictionary<string, JsonElement> properties, string name, string context)
    {
        return Integer(Required(properties, name, JsonValueKind.Number, context), name, context);
    }

    /// <summary>Returns an integral number exactly as written.</summary>
    /// <param name="value">A number value.</param>
    /// <param name="name">The property name used in error messages.</param>
    /// <param name="context">The object name used in error messages.</param>
    /// <returns>The exact 64-bit integer.</returns>
    /// <exception cref="InvalidDataException">The number is fractional, exponential or out of range.</exception>
    internal static long Integer(JsonElement value, string name, string context)
    {
        if (value.ValueKind != JsonValueKind.Number || !value.TryGetInt64(out var number))
        {
            throw new InvalidDataException($"{context} field '{name}' must be an integer.");
        }

        return number;
    }

    /// <summary>Names a value kind for an error message.</summary>
    /// <param name="kind">The required kind.</param>
    /// <returns>A lowercase JSON type name.</returns>
    private static string Describe(JsonValueKind kind)
    {
        return kind switch
        {
            JsonValueKind.Object => "object",
            JsonValueKind.Array => "array",
            JsonValueKind.String => "string",
            JsonValueKind.Number => "number",
            JsonValueKind.True or JsonValueKind.False => "Boolean",
            _ => "value"
        };
    }
}
