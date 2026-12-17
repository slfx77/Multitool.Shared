// SPDX-License-Identifier: 0BSD

using System.Security.Cryptography;
using System.Text.Json;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Models.Inspection.Dump;
using Xunit;

namespace Slfx77.Multitool.Core.Tests;

/// <summary>Checks exact palette dumps independently of palette rendering or export interpretation.</summary>
public sealed class ScenePaletteDumpTests
{
    /// <summary>Original bytes, ordered colors and tables, source locations and rule evidence survive the real dump path.</summary>
    [Fact]
    public void DumpPreservesPaletteBytesEntriesRulesAndOrderedAuxiliaryTables()
    {
        byte[] original = [0, 31, 63, 1, 2, 3];
        byte[] tableBytes = [255, 0, 17, 0, 255];
        var location = new SceneSourceLocation(" archive:17 ", " palette:4 ", 29, original.Length);
        var tableLocation = new SceneSourceLocation(" archive:17 ", " table:9 ", 53, tableBytes.Length);
        var palette = new ScenePalette(" same ", ScenePaletteEncoding.Vga6, " Native.Palette ", original,
            [new ScenePaletteEntry(0, 124, 252, 0), new ScenePaletteEntry(4, 8, 12, 255)],
            new ScenePaletteRule("vga6.shift.left2", SceneValueProvenance.ReverseEngineered, " A\uD800B "),
            location, [1, 0],
            new ScenePaletteRule("source.transparent.indices", SceneValueProvenance.Authored, " indices\r\n "),
            [
                new ScenePaletteTable(" duplicate ", " native.index8 ", " Native.Map ", tableBytes, tableLocation,
                    new ScenePaletteRule("source.map.lookup", SceneValueProvenance.Assumed, " table evidence ")),
                new ScenePaletteTable(" duplicate ", "opaque", "Native.Map", [])
            ]);

        using var json = ModelDumpJsonTestHelper.Dump(Document(palette));
        var actual = json.RootElement.GetProperty("document").GetProperty("palettes")[0];
        Assert.Equal(" same ", actual.GetProperty("name").GetString());
        Assert.Equal("Vga6", actual.GetProperty("encoding").GetString());
        Assert.Equal(" Native.Palette ", actual.GetProperty("container").GetString());
        AssertLocation(actual.GetProperty("location"), " palette:4 ", 29, original.Length);
        Assert.True(actual.GetProperty("hasOriginalContent").GetBoolean());
        Assert.Equal(original.Length, actual.GetProperty("originalByteLength").GetInt32());
        Assert.Equal(Convert.ToHexStringLower(SHA256.HashData(original)),
            actual.GetProperty("originalSha256").GetString());
        Assert.Equal(original, actual.GetProperty("originalContent").GetBytesFromBase64());
        var entries = actual.GetProperty("entries");
        Assert.Equal(2, entries.GetArrayLength());
        AssertEntry(entries[0], 0, 124, 252, 0);
        AssertEntry(entries[1], 4, 8, 12, 255);
        var expansion = actual.GetProperty("expansionRule");
        Assert.Equal("vga6.shift.left2", expansion.GetProperty("id").GetString());
        Assert.Equal("ReverseEngineered", expansion.GetProperty("provenance").GetString());
        Assert.Equal("utf16le", expansion.GetProperty("evidence").GetProperty("encoding").GetString());
        Assert.Equal(new byte[] { 0x20, 0, 0x41, 0, 0, 0xD8, 0x42, 0, 0x20, 0 },
            expansion.GetProperty("evidence").GetProperty("codeUnits").GetBytesFromBase64());
        int[] expectedTransparentIndices = [1, 0];
        Assert.Equal(expectedTransparentIndices,
            ModelDumpJsonTestHelper.Integers(actual.GetProperty("transparentIndices")));
        var transparency = actual.GetProperty("transparencyRule");
        Assert.Equal("source.transparent.indices", transparency.GetProperty("id").GetString());
        Assert.Equal("Authored", transparency.GetProperty("provenance").GetString());
        Assert.Equal(" indices\r\n ", transparency.GetProperty("evidence").GetString());
        var tables = actual.GetProperty("auxiliaryTables");
        Assert.Equal(2, tables.GetArrayLength());
        Assert.Equal(" duplicate ", tables[0].GetProperty("name").GetString());
        Assert.Equal(" native.index8 ", tables[0].GetProperty("encoding").GetString());
        Assert.Equal(" Native.Map ", tables[0].GetProperty("container").GetString());
        AssertLocation(tables[0].GetProperty("location"), " table:9 ", 53, tableBytes.Length);
        Assert.Equal(tableBytes.Length, tables[0].GetProperty("byteLength").GetInt32());
        Assert.Equal(Convert.ToHexStringLower(SHA256.HashData(tableBytes)),
            tables[0].GetProperty("sha256").GetString());
        Assert.Equal(tableBytes, tables[0].GetProperty("content").GetBytesFromBase64());
        var interpretation = tables[0].GetProperty("interpretation");
        Assert.Equal("source.map.lookup", interpretation.GetProperty("id").GetString());
        Assert.Equal("Assumed", interpretation.GetProperty("provenance").GetString());
        Assert.Equal(" table evidence ", interpretation.GetProperty("evidence").GetString());
        Assert.Equal(" duplicate ", tables[1].GetProperty("name").GetString());
        Assert.Equal("opaque", tables[1].GetProperty("encoding").GetString());
        Assert.Equal(0, tables[1].GetProperty("byteLength").GetInt32());
        Assert.Equal(Convert.ToHexStringLower(SHA256.HashData(Array.Empty<byte>())),
            tables[1].GetProperty("sha256").GetString());
        Assert.Empty(tables[1].GetProperty("content").GetBytesFromBase64());
        Assert.Equal(JsonValueKind.Null, tables[1].GetProperty("location").ValueKind);
        Assert.Equal(JsonValueKind.Null, tables[1].GetProperty("interpretation").ValueKind);
    }

    /// <summary>Duplicate palette names retain source order and absent bytes remain distinct from a retained empty block.</summary>
    [Fact]
    public void DumpDistinguishesAbsentAndEmptyOriginalContentWithoutMergingNames()
    {
        var rule = new ScenePaletteRule("source.unknown", SceneValueProvenance.Unknown);
        var absent = new ScenePalette("same", ScenePaletteEncoding.Unknown, "opaque", null, [], rule);
        var empty = new ScenePalette("same", ScenePaletteEncoding.Rgba8, "empty", ReadOnlyMemory<byte>.Empty, [], rule);

        using var json = ModelDumpJsonTestHelper.Dump(Document(absent, empty));
        var palettes = json.RootElement.GetProperty("document").GetProperty("palettes");
        Assert.Equal(2, palettes.GetArrayLength());
        Assert.Equal("same", palettes[0].GetProperty("name").GetString());
        Assert.Equal("same", palettes[1].GetProperty("name").GetString());
        Assert.Equal("Unknown", palettes[0].GetProperty("encoding").GetString());
        Assert.Equal("Rgba8", palettes[1].GetProperty("encoding").GetString());
        Assert.False(palettes[0].GetProperty("hasOriginalContent").GetBoolean());
        Assert.True(palettes[1].GetProperty("hasOriginalContent").GetBoolean());
        Assert.Equal(JsonValueKind.Null, palettes[0].GetProperty("originalContent").ValueKind);
        Assert.Equal(JsonValueKind.Null, palettes[0].GetProperty("originalSha256").ValueKind);
        Assert.Equal(string.Empty, palettes[1].GetProperty("originalContent").GetString());
        Assert.Equal(Convert.ToHexStringLower(SHA256.HashData(Array.Empty<byte>())),
            palettes[1].GetProperty("originalSha256").GetString());
        foreach (var palette in palettes.EnumerateArray())
        {
            Assert.Equal(0, palette.GetProperty("originalByteLength").GetInt32());
            Assert.Empty(palette.GetProperty("entries").EnumerateArray());
            Assert.Empty(palette.GetProperty("transparentIndices").EnumerateArray());
            Assert.Empty(palette.GetProperty("auxiliaryTables").EnumerateArray());
            Assert.Equal(JsonValueKind.Null, palette.GetProperty("location").ValueKind);
            Assert.Equal(JsonValueKind.Null, palette.GetProperty("transparencyRule").ValueKind);
            Assert.Equal("Unknown", palette.GetProperty("expansionRule").GetProperty("provenance").GetString());
            Assert.Equal(JsonValueKind.Null, palette.GetProperty("expansionRule").GetProperty("evidence").ValueKind);
        }
    }

    /// <summary>Both retained byte domains use bounded physical writes and preserve bytes across base64 segment boundaries.</summary>
    /// <param name="table">Whether the large payload belongs to an auxiliary table instead of the palette original.</param>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void LargePalettePayloadUsesBoundedWrites(bool table)
    {
        var bytes = Enumerable.Range(0, 1024 * 1024 + 7).Select(index => (byte)(index * 17)).ToArray();
        using var output = new ModelReportTestStream();

        ModelDocumentJsonWriter.Write(output, PayloadDocument(bytes, table), TestContext.Current.CancellationToken);

        Assert.InRange(output.WriteCount, 2, 64);
        Assert.InRange(output.MaximumWriteBytes, 1, 64 * 1024);
        Assert.True(output.CanWrite);
        using var json = JsonDocument.Parse(output.ToArray());
        var palette = json.RootElement.GetProperty("document").GetProperty("palettes")[0];
        var content = table
            ? palette.GetProperty("auxiliaryTables")[0].GetProperty("content")
            : palette.GetProperty("originalContent");
        Assert.Equal(bytes, content.GetBytesFromBase64());
    }

    /// <summary>Cancellation during either large byte domain stops output at the first bounded physical write.</summary>
    /// <param name="table">Whether cancellation occurs while streaming table bytes instead of the palette original.</param>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void CancellationDuringPaletteBytesStopsTheDump(bool table)
    {
        using var cancellation = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        using var output = new CancelingPaletteDumpStream(cancellation);
        var document = PayloadDocument(new byte[1024 * 1024], table);

        var error = Assert.ThrowsAny<OperationCanceledException>(() =>
            ModelDocumentJsonWriter.Write(output, document, cancellation.Token));

        Assert.Equal(cancellation.Token, error.CancellationToken);
        Assert.Equal(64 * 1024, output.Length);
        Assert.True(output.CanWrite);
    }

    /// <summary>Builds a document with ordinary scene data and no synthetic palette lowering.</summary>
    private static ModelDocument Document(params ScenePalette[] palettes)
    {
        var scene = ScenePoseTestScenes.Single();
        return new ModelDocument("fixture", "palette dump", scene.Scenes, scene.Nodes, scene.Meshes,
            palettes: palettes);
    }

    /// <summary>Places one large opaque block in the selected source-owned byte domain.</summary>
    private static ModelDocument PayloadDocument(byte[] bytes, bool table)
    {
        return Document(new ScenePalette("large", ScenePaletteEncoding.Unknown, "opaque",
            table ? null : bytes.AsMemory(), [],
            new ScenePaletteRule("source.unknown", SceneValueProvenance.Unknown),
            auxiliaryTables: table ? [new ScenePaletteTable("large", "opaque", "opaque", bytes)] : null));
    }

    /// <summary>Checks each integer channel in retained entry order without applying an expansion rule.</summary>
    private static void AssertEntry(JsonElement entry, byte red, byte green, byte blue, byte alpha)
    {
        Assert.Equal(red, entry.GetProperty("r").GetByte());
        Assert.Equal(green, entry.GetProperty("g").GetByte());
        Assert.Equal(blue, entry.GetProperty("b").GetByte());
        Assert.Equal(alpha, entry.GetProperty("a").GetByte());
    }

    /// <summary>Checks the original source occurrence and exact decoded-stream extent.</summary>
    private static void AssertLocation(JsonElement location, string elementIdentity, long offset, long length)
    {
        Assert.Equal(" archive:17 ", location.GetProperty("sourceIdentity").GetString());
        Assert.Equal(elementIdentity, location.GetProperty("elementIdentity").GetString());
        Assert.Equal(offset, location.GetProperty("byteOffset").GetInt64());
        Assert.Equal(length, location.GetProperty("byteLength").GetInt64());
        Assert.Equal(JsonValueKind.Null, location.GetProperty("assetReference").ValueKind);
    }

    /// <summary>Cancels at a real synchronous destination write without closing the borrowed output.</summary>
    private sealed class CancelingPaletteDumpStream(CancellationTokenSource cancellation) : MemoryStream
    {
        /// <summary>Accepts one physical block before notifying the writer's cancellation token.</summary>
        public override void Write(ReadOnlySpan<byte> buffer)
        {
            base.Write(buffer);
            cancellation.Cancel();
        }
    }
}
