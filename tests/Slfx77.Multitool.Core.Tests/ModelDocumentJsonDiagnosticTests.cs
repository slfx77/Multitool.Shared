// SPDX-License-Identifier: 0BSD

using System.Globalization;
using System.Text.Json;
using Slfx77.Multitool.Core.Documents;
using Slfx77.Multitool.Core.Models;
using Xunit;
using static Slfx77.Multitool.Core.Tests.ModelDumpJsonTestHelper;

namespace Slfx77.Multitool.Core.Tests;

/// <summary>Checks exact diagnostic expressions and typed scalar representations without catalog resolution.</summary>
public sealed class ModelDocumentJsonDiagnosticTests
{
    /// <summary>Diagnostic source text and resource expressions remain different without resolving any catalog.</summary>
    [Fact]
    public void WritesRawAndResourceDiagnosticsWithExactNestedText()
    {
        const string sourceText = "  if (x) { return \"{0}\"; }\r\n\t\u0000\n";
        var raw = DocumentText.Raw(sourceText);
        var resource =
            DocumentText.Resource("missing.resource.key", raw, DocumentText.Resource("nested.key", " literal "));
        using var json = Dump(DiagnosticDocument(raw, resource));
        var diagnostics = json.RootElement.GetProperty("document").GetProperty("diagnostics");
        Assert.Equal(2, diagnostics.GetArrayLength());
        var writtenRaw = diagnostics[0].GetProperty("message");
        Assert.Equal("raw", writtenRaw.GetProperty("kind").GetString());
        Assert.Equal(sourceText, writtenRaw.GetProperty("value").GetString());
        Assert.Empty(writtenRaw.GetProperty("arguments").EnumerateArray());
        var writtenResource = diagnostics[1].GetProperty("message");
        Assert.Equal("resource", writtenResource.GetProperty("kind").GetString());
        Assert.Equal("missing.resource.key", writtenResource.GetProperty("value").GetString());
        Assert.Equal(resource.RetainedCharacterCount, writtenResource.GetProperty("retainedCharacterCount").GetInt64());
        Assert.Equal(resource.TextNodeCount, writtenResource.GetProperty("textNodeCount").GetInt32());
        var arguments = writtenResource.GetProperty("arguments");
        Assert.Equal("documentText", arguments[0].GetProperty("type").GetString());
        Assert.Equal(sourceText, arguments[0].GetProperty("value").GetProperty("value").GetString());
        Assert.Equal("nested.key", arguments[1].GetProperty("value").GetProperty("value").GetString());
        Assert.Equal(" literal ",
            arguments[1].GetProperty("value").GetProperty("arguments")[0].GetProperty("value").GetString());
    }

    /// <summary>Every admitted integer width, floating bit pattern and decimal scale has an exact typed encoding.</summary>
    [Fact]
    public void WritesTypedDiagnosticNumericArgumentsWithoutPrecisionLoss()
    {
        object?[] values =
        [
            null, "literal", '\ud800', true, byte.MaxValue, sbyte.MinValue, short.MinValue,
            ushort.MaxValue, int.MinValue, uint.MaxValue, long.MinValue, ulong.MaxValue, Int128.MinValue,
            UInt128.MaxValue, (nint)(-42), (nuint)42,
            BitConverter.Int16BitsToHalf(unchecked(0x7e35)),
            BitConverter.Int32BitsToSingle(unchecked((int)0xffc12345)),
            BitConverter.Int64BitsToDouble(unchecked(0x7ff0000000000042)),
            BitConverter.Int32BitsToSingle(int.MinValue), double.NegativeInfinity,
            new decimal(0, 0, 0, true, 7), ScenePrimitivePurpose.Collision
        ];
        using var json = Dump(DiagnosticDocument(DocumentText.Resource("types", values)));
        var arguments = json.RootElement.GetProperty("document").GetProperty("diagnostics")[0]
            .GetProperty("message").GetProperty("arguments");
        Assert.Equal(values.Length, arguments.GetArrayLength());
        Assert.Equal("null", arguments[0].GetProperty("type").GetString());
        Assert.Equal(JsonValueKind.Null, arguments[0].GetProperty("value").ValueKind);
        Scalar(arguments[1], "string", "literal");
        Assert.Equal("char", arguments[2].GetProperty("type").GetString());
        Assert.Equal(0xd800, arguments[2].GetProperty("value").GetInt32());
        Assert.Equal("bool", arguments[3].GetProperty("type").GetString());
        Assert.True(arguments[3].GetProperty("value").GetBoolean());
        (string Tag, string Value)[] integers =
        [
            ("byte", "255"), ("sbyte", "-128"), ("int16", "-32768"), ("uint16", "65535"),
            ("int32", "-2147483648"), ("uint32", "4294967295"), ("int64", "-9223372036854775808"),
            ("uint64", "18446744073709551615"), ("int128", "-170141183460469231731687303715884105728"),
            ("uint128", "340282366920938463463374607431768211455"), ("nint", "-42"), ("nuint", "42")
        ];
        for (var index = 0; index < integers.Length; index++)
        {
            Scalar(arguments[index + 4], integers[index].Tag, integers[index].Value);
        }

        Scalar(arguments[16], "half", "NaN");
        Assert.Equal("7e35", arguments[16].GetProperty("bits").GetString());
        Scalar(arguments[17], "single", "NaN");
        Assert.Equal("ffc12345", arguments[17].GetProperty("bits").GetString());
        Scalar(arguments[18], "double", "NaN");
        Assert.Equal("7ff0000000000042", arguments[18].GetProperty("bits").GetString());
        Scalar(arguments[19], "single", "-0");
        Assert.Equal("80000000", arguments[19].GetProperty("bits").GetString());
        Scalar(arguments[20], "double", "-Infinity");
        Assert.Equal("fff0000000000000", arguments[20].GetProperty("bits").GetString());
        Scalar(arguments[21], "decimal", "0.0000000");
        Assert.Equal(new[] { 0, 0, 0, unchecked((int)0x80070000) }, Integers(arguments[21].GetProperty("bits")));
        Scalar(arguments[22], "enum", ((int)ScenePrimitivePurpose.Collision).ToString(CultureInfo.InvariantCulture));
        Assert.Equal(typeof(ScenePrimitivePurpose).AssemblyQualifiedName,
            arguments[22].GetProperty("enumType").GetString());
        Assert.Equal("System.Int32", arguments[22].GetProperty("underlyingType").GetString());
    }

    /// <summary>Temporal arguments retain ticks and offsets independently of formatted text or the process time zone.</summary>
    [Fact]
    public void WritesTypedDiagnosticTemporalArguments()
    {
        var dateTime = new DateTime(638900000000000123, DateTimeKind.Utc);
        var offset = new DateTimeOffset(638900000000000456, TimeSpan.FromMinutes(-345));
        var date = new DateOnly(2041, 12, 31);
        var time = new TimeOnly(863999999999);
        var span = TimeSpan.FromTicks(long.MinValue + 1);
        var guid = Guid.Parse("01234567-89ab-cdef-0123-456789abcdef");
        using var json =
            Dump(DiagnosticDocument(DocumentText.Resource("dates", dateTime, offset, date, time, span, guid)));
        var arguments = json.RootElement.GetProperty("document").GetProperty("diagnostics")[0]
            .GetProperty("message").GetProperty("arguments");
        Scalar(arguments[0], "dateTime", dateTime.ToString("O", CultureInfo.InvariantCulture));
        Assert.Equal("638900000000000123", arguments[0].GetProperty("ticks").GetString());
        Assert.Equal("Utc", arguments[0].GetProperty("kind").GetString());
        Assert.Equal(dateTime.ToBinary().ToString(CultureInfo.InvariantCulture),
            arguments[0].GetProperty("binary").GetString());
        Scalar(arguments[1], "dateTimeOffset", offset.ToString("O", CultureInfo.InvariantCulture));
        Assert.Equal("638900000000000456", arguments[1].GetProperty("ticks").GetString());
        Assert.Equal("-207000000000", arguments[1].GetProperty("offsetTicks").GetString());
        Scalar(arguments[2], "dateOnly", "2041-12-31");
        Assert.Equal(date.DayNumber, arguments[2].GetProperty("dayNumber").GetInt32());
        Scalar(arguments[3], "timeOnly", "863999999999");
        Scalar(arguments[4], "timeSpan", "-9223372036854775807");
        Scalar(arguments[5], "guid", "01234567-89ab-cdef-0123-456789abcdef");
    }

    /// <summary>Unpaired UTF-16 code units are represented exactly instead of silently becoming replacement characters.</summary>
    [Fact]
    public void WritesUnpairedUtf16InModelAndDiagnosticStringsExactly()
    {
        const string text = "A\ud800B\udc00C";
        byte[] codeUnits = [0x41, 0, 0, 0xd8, 0x42, 0, 0, 0xdc, 0x43, 0];
        var triangle = ScenePoseTestScenes.Single();
        var source = new ModelDocument("fixture", text, triangle.Scenes, triangle.Nodes, triangle.Meshes,
            diagnostics:
            [new SceneDiagnostic("fixture.text", DocumentText.Resource(text, text, DocumentText.Raw(text)))]);
        using var json = Dump(source);
        var document = json.RootElement.GetProperty("document");
        Utf16(document.GetProperty("name"), codeUnits);
        var message = document.GetProperty("diagnostics")[0].GetProperty("message");
        Utf16(message.GetProperty("value"), codeUnits);
        Utf16(message.GetProperty("arguments")[0].GetProperty("value"), codeUnits);
        Utf16(message.GetProperty("arguments")[1].GetProperty("value").GetProperty("value"), codeUnits);
    }

    /// <summary>Adds the supplied diagnostic messages to the common triangle scene with a fixed diagnostic code.</summary>
    /// <param name="messages">The message expressions whose exact JSON representation will be inspected.</param>
    /// <returns>The triangle document carrying the ordered diagnostics.</returns>
    private static ModelDocument DiagnosticDocument(params DocumentText[] messages)
    {
        var triangle = ScenePoseTestScenes.Single();
        return new ModelDocument("fixture", "same", triangle.Scenes, triangle.Nodes, triangle.Meshes,
            diagnostics: messages.Select(message => new SceneDiagnostic("fixture.exact", message)));
    }

    /// <summary>Asserts that a serialized diagnostic scalar retains its expected type tag and string value.</summary>
    /// <param name="argument">The serialized argument object.</param>
    /// <param name="type">The expected scalar type tag.</param>
    /// <param name="value">The expected serialized scalar value.</param>
    private static void Scalar(JsonElement argument, string type, string value)
    {
        Assert.Equal(type, argument.GetProperty("type").GetString());
        Assert.Equal(value, argument.GetProperty("value").GetString());
    }

    /// <summary>
    ///     Asserts that an escaped text representation declares UTF-16LE and retains the exact base64-decoded code-unit
    ///     bytes.
    /// </summary>
    /// <param name="text">The serialized text object.</param>
    /// <param name="expected">The expected little-endian UTF-16 code units, including any unpaired surrogates.</param>
    private static void Utf16(JsonElement text, byte[] expected)
    {
        Assert.Equal("utf16le", text.GetProperty("encoding").GetString());
        Assert.Equal(expected, text.GetProperty("codeUnits").GetBytesFromBase64());
    }
}
