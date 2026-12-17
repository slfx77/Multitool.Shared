using System.Numerics;
using System.Text;
using System.Text.Json;

namespace Slfx77.Multitool.Media.Models.Import;

/// <summary>Reads explicit source fields and retains source metadata without reflection or name matching.</summary>
internal static class GlbJson
{
    /// <summary>Returns a source array or a stable empty sequence when the optional member is absent.</summary>
    internal static IEnumerable<JsonElement> Array(JsonElement owner, string name)
    {
        if (owner.TryGetProperty(name, out var value))
        {
            foreach (var item in value.EnumerateArray())
            {
                yield return item;
            }
        }
    }

    /// <summary>Returns the source member count without materializing its elements.</summary>
    internal static int Count(JsonElement owner, string name)
    {
        return owner.TryGetProperty(name, out var value) ? value.GetArrayLength() : 0;
    }

    /// <summary>Reads one required source object by its exact array index.</summary>
    internal static JsonElement At(JsonElement owner, string name, int index)
    {
        return owner.GetProperty(name)[index];
    }

    /// <summary>Reads an optional label while preserving empty authored strings.</summary>
    internal static string Name(JsonElement owner, string fallback)
    {
        return owner.TryGetProperty("name", out var value) ? value.GetString() ?? fallback : fallback;
    }

    /// <summary>Reads an optional integer, without coercing strings or fractional values.</summary>
    internal static int Int(JsonElement owner, string name, int fallback)
    {
        return owner.TryGetProperty(name, out var value) ? value.GetInt32() : fallback;
    }

    /// <summary>Reads an optional finite scalar without clamping.</summary>
    internal static float Float(JsonElement owner, string name, float fallback)
    {
        return owner.TryGetProperty(name, out var value) ? Finite(value) : fallback;
    }

    /// <summary>Reads a finite scalar and rejects values outside the single-precision domain.</summary>
    internal static float Finite(JsonElement value)
    {
        var number = value.GetSingle();
        if (!float.IsFinite(number))
        {
            throw new InvalidDataException("GLB numeric values must be finite single-precision values.");
        }

        return number;
    }

    /// <summary>Reads an optional Boolean with the format's declared default.</summary>
    internal static bool Bool(JsonElement owner, string name, bool fallback = false)
    {
        return owner.TryGetProperty(name, out var value) ? value.GetBoolean() : fallback;
    }

    /// <summary>Reads an optional three-component vector without coordinate conversion.</summary>
    internal static Vector3 Vector3(JsonElement owner, string name, Vector3 fallback)
    {
        if (!owner.TryGetProperty(name, out var value))
        {
            return fallback;
        }

        if (value.GetArrayLength() != 3)
        {
            throw new InvalidDataException($"GLB {name} requires three components.");
        }

        return new Vector3(Finite(value[0]), Finite(value[1]), Finite(value[2]));
    }

    /// <summary>Reads an optional four-component vector without color or quaternion normalization.</summary>
    internal static Vector4 Vector4(JsonElement owner, string name, Vector4 fallback)
    {
        if (!owner.TryGetProperty(name, out var value))
        {
            return fallback;
        }

        if (value.GetArrayLength() != 4)
        {
            throw new InvalidDataException($"GLB {name} requires four components.");
        }

        return new Vector4(Finite(value[0]), Finite(value[1]), Finite(value[2]), Finite(value[3]));
    }

    /// <summary>Copies an optional complete scalar vector under the import budget.</summary>
    internal static float[]? Weights(JsonElement owner, GlbImportContext context)
    {
        if (!owner.TryGetProperty("weights", out var values))
        {
            return null;
        }

        context.Budget.Add(checked(8L * values.GetArrayLength()));
        var result = new float[values.GetArrayLength()];
        for (var index = 0; index < result.Length; index++)
        {
            context.Check(index);
            result[index] = Finite(values[index]);
        }

        return result;
    }

    /// <summary>Retains exact source index and arbitrary JSON extras in an object-shaped metadata envelope.</summary>
    internal static string Metadata(JsonElement owner, int index, GlbImportContext context)
    {
        using var stream = new MemoryStream();
        using (var writer = new Utf8JsonWriter(stream))
        {
            writer.WriteStartObject();
            writer.WriteNumber("glTFIndex", index);
            if (owner.TryGetProperty("extras", out var extras))
            {
                writer.WritePropertyName("glTFExtras");
                extras.WriteTo(writer);
            }

            writer.WriteEndObject();
        }

        context.Budget.Add(checked(stream.Length * 4));
        return Encoding.UTF8.GetString(stream.GetBuffer(), 0, checked((int)stream.Length));
    }
}
