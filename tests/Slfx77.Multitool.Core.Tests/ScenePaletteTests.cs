// SPDX-License-Identifier: 0BSD

using System.Security.Cryptography;
using Slfx77.Multitool.Core.Assets;
using Slfx77.Multitool.Core.Models;
using Xunit;

namespace Slfx77.Multitool.Core.Tests;

/// <summary>Checks immutable source palettes, explicit interpretations and bounded retained metadata without decoding.</summary>
public sealed class ScenePaletteTests
{
    /// <summary>Original bytes and entry order are owned while transparent indices and rule names never alter expanded colors.</summary>
    [Fact]
    public void PaletteOwnsSourceDataAndPreservesDuplicateColorsAndTableNames()
    {
        byte[] original = [1, 2, 3, 4, 5, 6, 7];
        var expectedHash = Convert.ToHexStringLower(SHA256.HashData(original));
        ScenePaletteEntry[] entries = [new(11, 22, 33, 255), new(11, 22, 33, 255), new(44, 55, 66, 128)];
        int[] transparent = [2, 0];
        var first = new ScenePaletteTable("HTBL", "native.bytes", "palette.col", [8, 9]);
        var second = new ScenePaletteTable("HTBL", "native.bytes", "palette.col", [10]);
        ScenePaletteTable[] tables = [first, second];
        var expansion = new ScenePaletteRule("bmt.expand-vga6", SceneValueProvenance.ReverseEngineered,
            "Engine shift, not inferred.");
        var transparency = new ScenePaletteRule("bmt.index-key", SceneValueProvenance.Authored);
        var location = new SceneSourceLocation("palette.col", byteOffset: 17, byteLength: original.Length);
        var palette = new ScenePalette("same label", ScenePaletteEncoding.X555, "palette.col", original,
            entries, expansion, location, transparent, transparency, tables);

        original[0] = 99;
        entries[0] = default;
        transparent[0] = 1;
        tables[0] = second;
        var copy = palette.CopyOriginalContent();
        copy[1] = 99;

        Assert.Equal(new byte[] { 1, 2, 3, 4, 5, 6, 7 }, palette.OriginalContent.ToArray());
        Assert.True(palette.HasOriginalContent);
        Assert.Equal(7, palette.OriginalByteLength);
        Assert.Equal(expectedHash, palette.OriginalSha256);
        Assert.Equal(new ScenePaletteEntry(11, 22, 33, 255), palette.Entries[0]);
        Assert.Equal(palette.Entries[0], palette.Entries[1]);
        int[] expectedTransparentIndices = [2, 0];
        Assert.Equal(expectedTransparentIndices, palette.TransparentIndices);
        Assert.Equal((byte)128, palette.Entries[2].A);
        Assert.Same(first, palette.AuxiliaryTables[0]);
        Assert.Same(second, palette.AuxiliaryTables[1]);
        Assert.Same(expansion, palette.ExpansionRule);
        Assert.Same(transparency, palette.TransparencyRule);
        Assert.Same(location, palette.Location);
        Assert.Equal(7 + 2 + 1 + 3 * 4 + 2 * 4, palette.RetainedByteLength);
        Assert.Throws<NotSupportedException>(() => ((IList<ScenePaletteEntry>)palette.Entries)[0] = default);
        Assert.Throws<NotSupportedException>(() => ((IList<int>)palette.TransparentIndices)[0] = 1);
        Assert.Throws<NotSupportedException>(() => ((IList<ScenePaletteTable>)palette.AuxiliaryTables)[0] = second);
    }

    /// <summary>Auxiliary table bytes are copied once and their source evidence remains independent from storage encoding.</summary>
    [Fact]
    public void TableOwnsExactBytesAndRetainsIndependentProvenance()
    {
        byte[] bytes = [0, 255, 1, 254];
        var expectedHash = Convert.ToHexStringLower(SHA256.HashData(bytes));
        var location = new SceneSourceLocation("source", "HICL", 64, bytes.Length);
        var rule = new ScenePaletteRule("native.ramp", SceneValueProvenance.Assumed,
            "Measured indices remain provisional.");
        var table = new ScenePaletteTable(" HICL ", "xngine.u8", "COL", bytes, location, rule);
        bytes[0] = 9;
        var copy = table.CopyContent();
        copy[1] = 9;

        Assert.Equal(new byte[] { 0, 255, 1, 254 }, table.Content.ToArray());
        Assert.Equal(4, table.ByteLength);
        Assert.Equal(expectedHash, table.Sha256);
        Assert.Equal(" HICL ", table.Name);
        Assert.Equal("xngine.u8", table.Encoding);
        Assert.Equal("COL", table.Container);
        Assert.Same(location, table.Location);
        Assert.Same(rule, table.Interpretation);
        Assert.Equal(SceneValueProvenance.Assumed, table.Interpretation!.Provenance);
    }

    /// <summary>
    ///     Missing originals remain distinguishable from retained empty payloads, and empty transparency remains
    ///     unspecified.
    /// </summary>
    [Fact]
    public void AbsentAndExplicitlyEmptyOriginalsRemainDistinct()
    {
        var location = new SceneSourceLocation("missing", byteOffset: 10, byteLength: 27);
        var missing = Palette(location: location);
        var empty = Palette(ReadOnlyMemory<byte>.Empty);

        Assert.False(missing.HasOriginalContent);
        Assert.Null(missing.OriginalSha256);
        Assert.True(empty.HasOriginalContent);
        Assert.Equal(Convert.ToHexStringLower(SHA256.HashData(Array.Empty<byte>())), empty.OriginalSha256);
        Assert.Equal(0, missing.OriginalByteLength);
        Assert.Equal(0, empty.OriginalByteLength);
        Assert.Empty(missing.CopyOriginalContent());
        Assert.Empty(empty.CopyOriginalContent());
        Assert.Empty(missing.TransparentIndices);
        Assert.Null(missing.TransparencyRule);
        Assert.Same(location, missing.Location);
    }

    /// <summary>Transparency is an explicit bounded entry-domain declaration, never an inferred or duplicate set.</summary>
    /// <param name="failure">The invalid declaration to reject.</param>
    [Theory]
    [InlineData("missing-rule")]
    [InlineData("negative")]
    [InlineData("outside")]
    [InlineData("duplicate")]
    public void InvalidTransparentDeclarationsAreRejected(string failure)
    {
        int[] indices = failure switch { "negative" => [-1], "outside" => [3], "duplicate" => [1, 1], _ => [1] };
        var rule = failure == "missing-rule" ? null : Rule();

        Assert.ThrowsAny<ArgumentException>(() => Palette(transparentIndices: indices, transparencyRule: rule));
    }

    /// <summary>Known byte extents must match retained content without imposing any encoding-derived size formula.</summary>
    /// <param name="table">Whether the conflicting declaration belongs to an auxiliary table.</param>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void ConflictingRetainedSourceExtentsAreRejected(bool table)
    {
        var location = new SceneSourceLocation("source", byteOffset: 5, byteLength: 4);
        if (table)
        {
            Assert.Throws<ArgumentException>(() => new ScenePaletteTable("HTBL", "native", "COL", [1, 2], location));
        }
        else
        {
            Assert.Throws<ArgumentException>(() => Palette(new byte[] { 1, 2 }, location: location));
        }
    }

    /// <summary>Lazy entry and table producers stop at the first excess item and dispose their enumerators on failure.</summary>
    /// <param name="tables">Whether to exceed the auxiliary-table count rather than the expanded-entry count.</param>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void CountBoundsStopAndDisposeLazyProducers(bool tables)
    {
        var produced = 0;
        var disposed = false;
        if (tables)
        {
            var table = new ScenePaletteTable("HTBL", "native", "COL", []);
            Assert.Throws<ArgumentOutOfRangeException>(() => Palette(auxiliaryTables:
                Repeat(table, () => produced++, () => disposed = true)));
        }
        else
        {
            Assert.Throws<ArgumentOutOfRangeException>(() => Palette(entries:
                Repeat(new ScenePaletteEntry(1, 2, 3, 4), () => produced++, () => disposed = true)));
        }

        Assert.Equal((tables ? ScenePalette.MaximumAuxiliaryTables : ScenePalette.MaximumEntries) + 1, produced);
        Assert.True(disposed);
    }

    /// <summary>Repeated immutable tables still charge each declared occurrence to the combined source-byte budget.</summary>
    [Fact]
    public void CombinedByteBudgetIncludesOriginalAndEveryTableOccurrence()
    {
        var table = new ScenePaletteTable("HTBL", "native", "COL", new byte[2 * 1024 * 1024]);
        var accepted = Palette(auxiliaryTables: Enumerable.Repeat(table, 32));
        Assert.Equal(ScenePalette.MaximumRawBytes + 3L * 4, accepted.RetainedByteLength);

        Assert.Throws<ArgumentOutOfRangeException>(() => Palette(auxiliaryTables: Enumerable.Repeat(table, 33)));
        Assert.Throws<ArgumentOutOfRangeException>(() => Palette(new byte[] { 1 },
            auxiliaryTables: Enumerable.Repeat(table, 32)));
    }

    /// <summary>Rule evidence and repeated table metadata count toward the palette's aggregate UTF-16 bound.</summary>
    [Fact]
    public void CombinedTextBudgetIncludesAuxiliaryInterpretationEvidence()
    {
        var rule = new ScenePaletteRule("native", SceneValueProvenance.ReverseEngineered,
            new string('e', ScenePaletteRule.MaximumEvidenceCharacters));
        var table = new ScenePaletteTable("HTBL", "native", "COL", [], interpretation: rule);
        var accepted = Palette(auxiliaryTables: Enumerable.Repeat(table, 15));

        Assert.True(accepted.RetainedTextCharacters > 15L * ScenePaletteRule.MaximumEvidenceCharacters);
        Assert.Throws<ArgumentOutOfRangeException>(() => Palette(auxiliaryTables: Enumerable.Repeat(table, 16)));
    }

    /// <summary>Source and asset-occurrence text participate in aggregate accounting, independently of display labels.</summary>
    [Fact]
    public void RetainedTextAccountingIncludesCompleteSourceProvenance()
    {
        var asset = new AssetReference("catalog", "palette.bin", "slot:2");
        var location = new SceneSourceLocation("source", "row:7", 0, 1, asset);
        var rule = new ScenePaletteRule("exact", SceneValueProvenance.Authored, "evidence");
        var palette = new ScenePalette("name", ScenePaletteEncoding.Rgb8, "COL", new byte[] { 1 }, [], rule, location);
        var expected = "nameCOLexactevidencesourcerow:7catalogpalette.binslot:2".Length;

        Assert.Equal(expected, palette.RetainedTextCharacters);
        Assert.Equal(1, palette.RetainedByteLength);
    }

    /// <summary>Unknown encodings are explicit, while undefined enums and excessive metadata fail at construction.</summary>
    [Fact]
    public void InvalidEnumsAndOversizedMetadataAreRejected()
    {
        Assert.Equal(ScenePaletteEncoding.Unknown, Palette().Encoding);
        Assert.Throws<ArgumentOutOfRangeException>(() => new ScenePalette("name", (ScenePaletteEncoding)99,
            "COL", null, [], Rule()));
        Assert.Throws<ArgumentOutOfRangeException>(() => new ScenePaletteRule("rule", (SceneValueProvenance)99));
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            new ScenePaletteRule(new string('r', 257), SceneValueProvenance.Authored));
        Assert.Throws<ArgumentOutOfRangeException>(() => new ScenePaletteRule("rule", SceneValueProvenance.Authored,
            new string('e', ScenePaletteRule.MaximumEvidenceCharacters + 1)));
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            new ScenePaletteTable("HTBL", new string('e', 257), "COL", []));
        Assert.Throws<ArgumentOutOfRangeException>(() => new ScenePalette(new string('n', 4097),
            ScenePaletteEncoding.Unknown, "COL", null, [], Rule()));
        Assert.Throws<ArgumentException>(() => new ScenePaletteTable(" ", "native", "COL", []));
        Assert.Throws<ArgumentException>(() => new ScenePaletteRule(" ", SceneValueProvenance.Unknown));
    }

    /// <summary>Creates a tiny unresolved-encoding palette without implying any byte-to-entry conversion.</summary>
    private static ScenePalette Palette(ReadOnlyMemory<byte>? original = null,
        IEnumerable<ScenePaletteEntry>? entries = null, SceneSourceLocation? location = null,
        IEnumerable<int>? transparentIndices = null, ScenePaletteRule? transparencyRule = null,
        IEnumerable<ScenePaletteTable>? auxiliaryTables = null)
    {
        return new ScenePalette("palette", ScenePaletteEncoding.Unknown, "COL", original,
            entries ??
            [
                new ScenePaletteEntry(1, 2, 3, 255), new ScenePaletteEntry(4, 5, 6, 128),
                new ScenePaletteEntry(7, 8, 9, 255)
            ], Rule(),
            location, transparentIndices, transparencyRule, auxiliaryTables);
    }

    /// <summary>Supplies explicit uncertainty rather than inferring an expansion from source storage labels.</summary>
    private static ScenePaletteRule Rule()
    {
        return new ScenePaletteRule("reader.expansion", SceneValueProvenance.Unknown);
    }

    /// <summary>Produces a potentially unbounded sequence with observable enumeration and guaranteed cleanup.</summary>
    private static IEnumerable<T> Repeat<T>(T value, Action produced, Action disposed)
    {
        try
        {
            while (true)
            {
                produced();
                yield return value;
            }
        }
        finally
        {
            disposed();
        }
    }
}
