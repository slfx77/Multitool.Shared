// SPDX-License-Identifier: 0BSD

using System.Globalization;
using System.Text.Json;
using Slfx77.Multitool.Core.Documents;

namespace Slfx77.Multitool.Core.Models.Inspection.Dump;

/// <summary>Writes the exact admitted diagnostic scalar union without reflection-based value serialization.</summary>
internal static class DocumentTextArgumentJsonWriter
{
    /// <summary>Preserves CLR scalar distinctions, floating bits, decimal scale and temporal provenance.</summary>
    /// <remarks>
    ///     Integer values are invariant decimal strings, avoiding accidental double conversion by consumers.
    ///     Floating values carry round-trip display strings plus IEEE bit patterns; decimal retains all four words.
    ///     Enum type metadata is descriptive only and is never used to discover or invoke a serializer.
    /// </remarks>
    internal static void Write(Utf8JsonWriter writer, object? value, ModelDumpJsonSession session)
    {
        session.Check(writer);
        writer.WriteStartObject();
        switch (value)
        {
            case null:
                writer.WriteString("type", "null");
                writer.WriteNull("value");
                break;
            case string text:
                WriteText(writer, session, "string", text); break;
            case char character:
                writer.WriteString("type", "char");
                writer.WriteNumber("value", character);
                break;
            case bool boolean:
                writer.WriteString("type", "bool");
                writer.WriteBoolean("value", boolean);
                break;
            case byte number: WriteText(writer, session, "byte", number.ToString(CultureInfo.InvariantCulture)); break;
            case sbyte number:
                WriteText(writer, session, "sbyte", number.ToString(CultureInfo.InvariantCulture)); break;
            case short number:
                WriteText(writer, session, "int16", number.ToString(CultureInfo.InvariantCulture)); break;
            case ushort number:
                WriteText(writer, session, "uint16", number.ToString(CultureInfo.InvariantCulture)); break;
            case int number: WriteText(writer, session, "int32", number.ToString(CultureInfo.InvariantCulture)); break;
            case uint number:
                WriteText(writer, session, "uint32", number.ToString(CultureInfo.InvariantCulture)); break;
            case long number: WriteText(writer, session, "int64", number.ToString(CultureInfo.InvariantCulture)); break;
            case ulong number:
                WriteText(writer, session, "uint64", number.ToString(CultureInfo.InvariantCulture)); break;
            case Int128 number:
                WriteText(writer, session, "int128", number.ToString(CultureInfo.InvariantCulture)); break;
            case UInt128 number:
                WriteText(writer, session, "uint128", number.ToString(CultureInfo.InvariantCulture)); break;
            case nint number: WriteText(writer, session, "nint", number.ToString(CultureInfo.InvariantCulture)); break;
            case nuint number:
                WriteText(writer, session, "nuint", number.ToString(CultureInfo.InvariantCulture)); break;
            case Half number:
                WriteFloating(writer, session, "half", number.ToString("R", CultureInfo.InvariantCulture),
                    BitConverter.HalfToUInt16Bits(number).ToString("x4", CultureInfo.InvariantCulture)); break;
            case float number:
                WriteFloating(writer, session, "single", number.ToString("R", CultureInfo.InvariantCulture),
                    BitConverter.SingleToUInt32Bits(number).ToString("x8", CultureInfo.InvariantCulture)); break;
            case double number:
                WriteFloating(writer, session, "double", number.ToString("R", CultureInfo.InvariantCulture),
                    BitConverter.DoubleToUInt64Bits(number).ToString("x16", CultureInfo.InvariantCulture)); break;
            case decimal number:
                WriteDecimal(writer, session, number); break;
            case DateTime time:
                WriteText(writer, session, "dateTime", time.ToString("O", CultureInfo.InvariantCulture));
                writer.WriteString("ticks", time.Ticks.ToString(CultureInfo.InvariantCulture));
                writer.WriteString("kind", time.Kind.ToString());
                writer.WriteString("binary", time.ToBinary().ToString(CultureInfo.InvariantCulture));
                break;
            case DateTimeOffset time:
                WriteText(writer, session, "dateTimeOffset", time.ToString("O", CultureInfo.InvariantCulture));
                writer.WriteString("ticks", time.Ticks.ToString(CultureInfo.InvariantCulture));
                writer.WriteString("offsetTicks", time.Offset.Ticks.ToString(CultureInfo.InvariantCulture));
                break;
            case DateOnly date:
                WriteText(writer, session, "dateOnly", date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture));
                writer.WriteNumber("dayNumber", date.DayNumber);
                break;
            case TimeOnly time:
                WriteText(writer, session, "timeOnly", time.Ticks.ToString(CultureInfo.InvariantCulture)); break;
            case TimeSpan time:
                WriteText(writer, session, "timeSpan", time.Ticks.ToString(CultureInfo.InvariantCulture)); break;
            case Guid identity:
                WriteText(writer, session, "guid", identity.ToString("D")); break;
            case Enum enumeration:
                WriteText(writer, session, "enum", enumeration.ToString("D"));
                session.WriteStringProperty(writer, "enumType", enumeration.GetType().AssemblyQualifiedName);
                session.WriteStringProperty(writer, "underlyingType",
                    enumeration.GetType().GetEnumUnderlyingType().FullName);
                break;
            case DocumentText text:
                writer.WriteString("type", "documentText");
                session.WriteProperty(writer, "value", text);
                break;
            default:
                throw new NotSupportedException(
                    $"No exact model dump contract exists for diagnostic argument {value.GetType().FullName}.");
        }

        writer.WriteEndObject();
        session.Check(writer);
    }

    /// <summary>Writes one scalar tag and exact textual value without allocating escaped output.</summary>
    private static void WriteText(Utf8JsonWriter writer, ModelDumpJsonSession session, string type, string value)
    {
        writer.WriteString("type", type);
        session.WriteStringProperty(writer, "value", value);
    }

    /// <summary>Retains IEEE payloads and signed zero even when display text cannot distinguish them.</summary>
    private static void WriteFloating(Utf8JsonWriter writer, ModelDumpJsonSession session, string type, string value,
        string bits)
    {
        WriteText(writer, session, type, value);
        writer.WriteString("bits", bits);
    }

    /// <summary>Preserves the exact decimal coefficient, scale and sign independently of formatting.</summary>
    private static void WriteDecimal(Utf8JsonWriter writer, ModelDumpJsonSession session, decimal value)
    {
        WriteText(writer, session, "decimal", value.ToString(CultureInfo.InvariantCulture));
        Span<int> bits = stackalloc int[4];
        decimal.GetBits(value, bits);
        writer.WriteStartArray("bits");
        foreach (var word in bits)
        {
            writer.WriteNumberValue(word);
        }

        writer.WriteEndArray();
    }
}
