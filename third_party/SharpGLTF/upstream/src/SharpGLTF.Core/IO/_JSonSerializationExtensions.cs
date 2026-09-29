using System;
using System.Diagnostics;
using System.Globalization;
using System.Numerics;
using System.Text.Json;

namespace SharpGLTF.IO;

internal static class _JSonSerializationExtensions
{
    public static bool AsBoolean(this in Utf8JsonReader reader)
    {
        switch (reader.TokenType)
        {
            case JsonTokenType.Null: return false;
            case JsonTokenType.True: return true;
            case JsonTokenType.False: return false;
            case JsonTokenType.Number: return reader.GetInt32() != 0;
            default: throw new NotImplementedException();
        }
    }

    public static string AsString(this in Utf8JsonReader reader)
    {
        switch (reader.TokenType)
        {
            case JsonTokenType.Null: return null;
            case JsonTokenType.String: return reader.GetString();
            case JsonTokenType.PropertyName: return reader.GetString();
            case JsonTokenType.True: return "true";
            case JsonTokenType.False: return "false";
            case JsonTokenType.Number: return reader.GetDecimal().ToString(CultureInfo.InvariantCulture);
            default: throw new NotImplementedException();
        }
    }

    public static object AsEnum(this in Utf8JsonReader reader, Type enumType)
    {
        if (reader.TokenType == JsonTokenType.String)
        {
            var jsonVal = reader.GetString();

            try
            {
                return Enum.Parse(enumType, jsonVal, true);
            }
            catch (ArgumentException ex)
            {
                throw new JsonException($"Value '{jsonVal}' not found in '{enumType}'", ex);
            }
        }

        if (reader.TokenType == JsonTokenType.Number)
        {
            if (reader.TryGetInt32(out var int32Val)) return Enum.ToObject(enumType, int32Val);
            if (reader.TryGetInt64(out var int64Val)) return Enum.ToObject(enumType, int64Val);
        }

        throw new NotImplementedException();
    }

    public static object GetAnyValue(this in Utf8JsonReader reader)
    {
        switch (reader.TokenType)
        {
            case JsonTokenType.Null: return null;
            case JsonTokenType.True: return true;
            case JsonTokenType.False: return false;
            case JsonTokenType.String: return reader.GetString();
            case JsonTokenType.Number: return reader.GetDecimal();
            case JsonTokenType.PropertyName: return reader.GetString();
            default: throw new NotImplementedException();
        }
    }

    public static object GetValueAs(this in Utf8JsonReader reader, Type vtype)
    {
        Debug.Assert(reader.TokenType != JsonTokenType.StartArray);
        Debug.Assert(reader.TokenType != JsonTokenType.EndArray);
        Debug.Assert(reader.TokenType != JsonTokenType.StartObject);
        Debug.Assert(reader.TokenType != JsonTokenType.EndObject);

        if (reader.TokenType == JsonTokenType.Null) return null;

        if (vtype == typeof(string))
        {
            return reader.AsString();
        }

        if (vtype == typeof(Uri))
        {
            return reader.AsStringUri();
        }

        if (vtype == typeof(bool))
        {
            return reader.AsBoolean();
        }

        if (vtype == typeof(short))
        {
            return reader.GetInt16();
        }

        if (vtype == typeof(int))
        {
            return reader.GetInt32();
        }

        if (vtype == typeof(long))
        {
            return reader.GetInt64();
        }

        if (vtype == typeof(ushort))
        {
            return reader.GetUInt16();
        }

        if (vtype == typeof(uint))
        {
            return reader.GetUInt32();
        }

        if (vtype == typeof(ulong))
        {
            return reader.GetUInt64();
        }

        if (vtype == typeof(float))
        {
            return reader.GetSingle();
        }

        if (vtype == typeof(double))
        {
            return reader.GetDouble();
        }

        if (vtype == typeof(decimal))
        {
            return reader.GetDecimal();
        }

        return Convert.ChangeType(reader.GetString(), vtype, CultureInfo.InvariantCulture);
    }


    public static T GetValueAs<T>(this in Utf8JsonReader reader)
        where T : struct
    {
        return (T)reader.GetValueAs(typeof(T));
    }

    public static bool TryWriteProperty(this Utf8JsonWriter writer, string property, object value)
    {
        switch (value)
        {
            case string vstr:
                writer.WriteString(property, vstr);
                return true;
            case Uri uri:
                writer.WriteString(property, uri.OriginalString);
                return true;
            case bool vbol:
                writer.WriteBoolean(property, vbol);
                return true;
            case byte vu8:
                writer.WriteNumber(property, vu8);
                return true;
            case ushort vu16:
                writer.WriteNumber(property, vu16);
                return true;
            case uint vu32:
                writer.WriteNumber(property, vu32);
                return true;
            case ulong vu64:
                writer.WriteNumber(property, vu64);
                return true;
            case sbyte vs8:
                writer.WriteNumber(property, vs8);
                return true;
            case short vs16:
                writer.WriteNumber(property, vs16);
                return true;
            case int vs32:
                writer.WriteNumber(property, vs32);
                return true;
            case long vs64:
                writer.WriteNumber(property, vs64);
                return true;
            case float vf32:
                writer.WriteNumber(property, vf32);
                return true;
            case double vf64:
                writer.WriteNumber(property, vf64);
                return true;
            case decimal vfxx:
                writer.WriteNumber(property, vfxx);
                return true;
            case Vector2 vvv2:
                writer.WritePropertyName(property);
                writer.WriteVector2(vvv2);
                return true;
            case Vector3 vvv3:
                writer.WritePropertyName(property);
                writer.WriteVector3(vvv3);
                return true;
            case Vector4 vvv4:
                writer.WritePropertyName(property);
                writer.WriteVector4(vvv4);
                return true;
            case Quaternion qqq4:
                writer.WritePropertyName(property);
                writer.WriteQuaternion(qqq4);
                return true;
            case Matrix4x4 mm44:
                writer.WritePropertyName(property);
                writer.WriteMatrix4x4(mm44);
                return true;
            default: return false;
        }
    }

    public static bool TryWriteValue(this Utf8JsonWriter writer, object value)
    {
        switch (value)
        {
            case string vstr:
                writer.WriteStringValue(vstr);
                return true;
            case Uri uri:
                writer.WriteUri(uri);
                return true;
            case bool vbol:
                writer.WriteBooleanValue(vbol);
                return true;
            case byte vu8:
                writer.WriteNumberValue(vu8);
                return true;
            case ushort vu16:
                writer.WriteNumberValue(vu16);
                return true;
            case uint vu32:
                writer.WriteNumberValue(vu32);
                return true;
            case ulong vu64:
                writer.WriteNumberValue(vu64);
                return true;
            case sbyte vs8:
                writer.WriteNumberValue(vs8);
                return true;
            case short vs16:
                writer.WriteNumberValue(vs16);
                return true;
            case int vs32:
                writer.WriteNumberValue(vs32);
                return true;
            case long vs64:
                writer.WriteNumberValue(vs64);
                return true;
            case float vf32:
                writer.WriteNumberValue(vf32);
                return true;
            case double vf64:
                writer.WriteNumberValue(vf64);
                return true;
            case decimal vfxx:
                writer.WriteNumberValue(vfxx);
                return true;
            case Vector2 vvv2:
                writer.WriteVector2(vvv2);
                return true;
            case Vector3 vvv3:
                writer.WriteVector3(vvv3);
                return true;
            case Vector4 vvv4:
                writer.WriteVector4(vvv4);
                return true;
            case Quaternion qqq4:
                writer.WriteQuaternion(qqq4);
                return true;
            case Matrix4x4 mm44:
                writer.WriteMatrix4x4(mm44);
                return true;
            default: return false;
        }
    }

    public static void WriteVector2(this Utf8JsonWriter writer, Vector2 v)
    {
        writer.WriteStartArray();
        writer.WriteNumberValue(v.X);
        writer.WriteNumberValue(v.Y);
        writer.WriteEndArray();
    }

    public static void WriteVector3(this Utf8JsonWriter writer, Vector3 v)
    {
        writer.WriteStartArray();
        writer.WriteNumberValue(v.X);
        writer.WriteNumberValue(v.Y);
        writer.WriteNumberValue(v.Z);
        writer.WriteEndArray();
    }

    public static void WriteVector4(this Utf8JsonWriter writer, Vector4 v)
    {
        writer.WriteStartArray();
        writer.WriteNumberValue(v.X);
        writer.WriteNumberValue(v.Y);
        writer.WriteNumberValue(v.Z);
        writer.WriteNumberValue(v.W);
        writer.WriteEndArray();
    }

    public static void WriteQuaternion(this Utf8JsonWriter writer, Quaternion q)
    {
        writer.WriteStartArray();
        writer.WriteNumberValue(q.X);
        writer.WriteNumberValue(q.Y);
        writer.WriteNumberValue(q.Z);
        writer.WriteNumberValue(q.W);
        writer.WriteEndArray();
    }

    public static void WriteMatrix4x4(this Utf8JsonWriter writer, Matrix4x4 m)
    {
        writer.WriteStartArray();
        writer.WriteNumberValue(m.M11);
        writer.WriteNumberValue(m.M12);
        writer.WriteNumberValue(m.M13);
        writer.WriteNumberValue(m.M14);
        writer.WriteNumberValue(m.M21);
        writer.WriteNumberValue(m.M22);
        writer.WriteNumberValue(m.M23);
        writer.WriteNumberValue(m.M24);
        writer.WriteNumberValue(m.M31);
        writer.WriteNumberValue(m.M32);
        writer.WriteNumberValue(m.M33);
        writer.WriteNumberValue(m.M34);
        writer.WriteNumberValue(m.M41);
        writer.WriteNumberValue(m.M42);
        writer.WriteNumberValue(m.M43);
        writer.WriteNumberValue(m.M44);
        writer.WriteEndArray();
    }

    public static Uri AsStringUri(this in Utf8JsonReader reader)
    {
        // https://github.com/dotnet/runtime/blob/main/src/libraries/System.Text.Json/src/System/Text/Json/Serialization/Converters/Value/UriConverter.cs

        var uriString = reader.GetString();

        if (!Uri.TryCreate(uriString, UriKind.RelativeOrAbsolute, out var value))
        {
            value = new Uri(uriString, UriKind.RelativeOrAbsolute);
        }

        return value;
    }

    public static void WriteUri(this Utf8JsonWriter writer, Uri value)
    {
        // https://github.com/dotnet/runtime/blob/main/src/libraries/System.Text.Json/src/System/Text/Json/Serialization/Converters/Value/UriConverter.cs

        if (value is null)
        {
            writer.WriteNullValue();
            return;
        }

        writer.WriteStringValue(value.OriginalString);
    }
}
