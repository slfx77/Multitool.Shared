// SPDX-License-Identifier: 0BSD

using Slfx77.Multitool.Core.Models;
using Xunit;

namespace Slfx77.Multitool.Core.Tests;

/// <summary>Checks document-wide palette admission and typed native-state target bounds without copying palette payloads.</summary>
public sealed class ScenePaletteDocumentTests
{
    /// <summary>The document accepts its exact row limit and stops a lazy producer at the first excess occurrence.</summary>
    [Fact]
    public void PaletteCountBoundStopsAndDisposesTheProducer()
    {
        var palette = Palette();
        var accepted = Document(Enumerable.Repeat(palette, ModelDocument.MaximumPalettes));
        Assert.Equal(ModelDocument.MaximumPalettes, accepted.Palettes.Count);
        Assert.Same(palette, accepted.Palettes[^1]);
        Assert.Throws<NotSupportedException>(() => ((IList<ScenePalette>)accepted.Palettes)[0] = Palette());
        var produced = 0;
        var disposed = false;

        Assert.Throws<ArgumentOutOfRangeException>(() => Document(
            Repeat(palette, () => produced++, () => disposed = true)));

        Assert.Equal(ModelDocument.MaximumPalettes + 1, produced);
        Assert.True(disposed);
    }

    /// <summary>
    ///     Repeated immutable expanded-entry storage is charged per document occurrence without allocating hundreds of
    ///     MiB.
    /// </summary>
    [Fact]
    public void AggregateDataBudgetIncludesExpandedEntriesAtItsExactBoundary()
    {
        var palette = Palette(Enumerable.Repeat(new ScenePaletteEntry(1, 2, 3, 255), ScenePalette.MaximumEntries));
        const long paletteBytes = 4L * ScenePalette.MaximumEntries;
        var count = checked((int)(ModelDocument.MaximumPaletteDataBytes / paletteBytes));
        Assert.Equal(ModelDocument.MaximumPaletteDataBytes, count * paletteBytes);
        var accepted = Document(Enumerable.Repeat(palette, count));
        Assert.Equal(count, accepted.Palettes.Count);
        Assert.Same(palette, accepted.Palettes[^1]);
        var produced = 0;
        var disposed = false;

        Assert.Throws<ArgumentOutOfRangeException>(() => Document(
            Repeat(palette, () => produced++, () => disposed = true)));

        Assert.Equal(count + 1, produced);
        Assert.True(disposed);
    }

    /// <summary>Document metadata bounds include each occurrence's rule evidence even when all occurrences share one object.</summary>
    [Fact]
    public void AggregateTextBudgetIncludesEvidenceAtItsExactBoundary()
    {
        const int paletteCharacters = 64 * 1024;
        // "p", "COL" and "r" contribute five characters; evidence supplies the exact remaining extent.
        var palette = Palette(evidence: new string('e', paletteCharacters - 5));
        var count = checked((int)(ModelDocument.MaximumPaletteTextCharacters / paletteCharacters));
        Assert.Equal(ModelDocument.MaximumPaletteTextCharacters, (long)count * paletteCharacters);
        var accepted = Document(Enumerable.Repeat(palette, count));
        Assert.Equal(count, accepted.Palettes.Count);
        var produced = 0;
        var disposed = false;

        Assert.Throws<ArgumentOutOfRangeException>(() => Document(
            Repeat(palette, () => produced++, () => disposed = true)));

        Assert.Equal(count + 1, produced);
        Assert.True(disposed);
    }

    /// <summary>Palette-native state uses exact document indices even when palette labels and instances repeat.</summary>
    /// <param name="index">The requested source palette occurrence.</param>
    /// <param name="valid">Whether the index belongs to the document's two-entry palette domain.</param>
    [Theory]
    [InlineData(0, true)]
    [InlineData(1, true)]
    [InlineData(2, false)]
    public void PaletteNativeTargetsRequireAnExistingDocumentOccurrence(int index, bool valid)
    {
        var palette = Palette();
        var state = new SceneNativeState(new SceneElementRef(SceneElementKind.Palette, index),
            "fixture.palette", 1, "{}");
        var document = Document([palette, palette], [state]);

        if (valid)
        {
            SceneValidation.ValidateStructure(document, TestContext.Current.CancellationToken);
            Assert.Equal(index, document.NativeStates[0].Target.Index);
        }
        else
        {
            Assert.Throws<InvalidDataException>(() =>
                SceneValidation.ValidateStructure(document, TestContext.Current.CancellationToken));
        }
    }

    /// <summary>Creates one bounded palette object reused across document occurrences to keep admission tests small.</summary>
    private static ScenePalette Palette(IEnumerable<ScenePaletteEntry>? entries = null, string? evidence = null)
    {
        return new ScenePalette("p", ScenePaletteEncoding.Unknown, "COL", null, entries ?? [],
            new ScenePaletteRule("r", SceneValueProvenance.Authored, evidence));
    }

    /// <summary>Builds the smallest structurally valid scene containing the requested palette and native-state domains.</summary>
    private static ModelDocument Document(IEnumerable<ScenePalette> palettes,
        IEnumerable<SceneNativeState>? states = null)
    {
        return new ModelDocument("fixture", "palette admission", [new SceneDefinition("scene", [])], [], [],
            nativeStates: states, palettes: palettes);
    }

    /// <summary>Exposes the exact first excessive occurrence and verifies disposal when document admission fails.</summary>
    private static IEnumerable<ScenePalette> Repeat(ScenePalette palette, Action produced, Action disposed)
    {
        try
        {
            while (true)
            {
                produced();
                yield return palette;
            }
        }
        finally
        {
            disposed();
        }
    }
}
