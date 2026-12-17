// SPDX-License-Identifier: 0BSD

using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Models.Inspection;
using Xunit;

namespace Slfx77.Multitool.Core.Tests;

/// <summary>Checks explicit palette references and payload-free texture inspection without name-based inference.</summary>
public sealed class ScenePaletteInspectionTests
{
    /// <summary>Only document-aware inspection resolves a name, while both forms retain the exact palette ordinal.</summary>
    [Fact]
    public void PaletteLabelsAreResolvedFromExactDocumentIndices()
    {
        var first = Palette("same");
        var second = Palette("same");
        var document = Document([first, second], [Image(1), Image(0), Image(null)]);

        var standalone = ModelTextureInspector.Inspect(document.Images[0], 0, TestContext.Current.CancellationToken);
        var metadata = new ModelInfoDocument(document, TestContext.Current.CancellationToken);

        Assert.Equal(1, standalone.PaletteIndex);
        Assert.Null(standalone.Palette);
        Assert.Equal(1, metadata.Textures[0].PaletteIndex);
        Assert.Equal(0, metadata.Textures[1].PaletteIndex);
        Assert.Equal("same", metadata.Textures[0].Palette);
        Assert.Equal("same", metadata.Textures[1].Palette);
        Assert.Null(metadata.Textures[2].PaletteIndex);
        Assert.Null(metadata.Textures[2].Palette);
        var exact = ModelTextureInspector.Inspect(0, Document([Palette("unused"), Palette("selected")], [Image(1)]),
            TestContext.Current.CancellationToken);
        Assert.Equal("selected", exact.Palette);
        Assert.Equal(1, exact.PaletteIndex);
    }

    /// <summary>Unknown or absent content never weakens the explicit palette reference's document bounds.</summary>
    [Fact]
    public void InvalidPaletteReferencesAreRejectedWithoutGuessing()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => Image(-1));
        var document = Document([Palette("same")], [Image(1)]);
        Assert.Throws<InvalidDataException>(() => SceneValidation.ValidateStructure(document,
            TestContext.Current.CancellationToken));
        Assert.Throws<InvalidDataException>(() => ModelTextureInspector.Inspect(0, document,
            TestContext.Current.CancellationToken));
        Assert.Throws<ArgumentOutOfRangeException>(() => ModelTextureInspector.Inspect(-1, document,
            TestContext.Current.CancellationToken));
        Assert.Throws<ArgumentOutOfRangeException>(() => ModelTextureInspector.Inspect(1, document,
            TestContext.Current.CancellationToken));
    }

    /// <summary>Repeated palette labels count against the retained texture metadata budget even when the palette is shared.</summary>
    [Fact]
    public void ResolvedPaletteNamesParticipateInTextureTextAdmission()
    {
        var palette = Palette(new string('p', ScenePalette.MaximumNameCharacters));
        var count = ModelInfoDocument.MaximumTextureTextCharacters / palette.Name.Length + 1;
        var bound = Document([palette], Enumerable.Repeat(Image(0), count));
        var unbound = Document([palette], Enumerable.Repeat(Image(null), count));

        Assert.Throws<InvalidDataException>(() => new ModelInfoDocument(bound, TestContext.Current.CancellationToken));
        Assert.Equal(count, new ModelInfoDocument(unbound, TestContext.Current.CancellationToken).Textures.Count);
    }

    /// <summary>Cancellation precedes palette resolution or any encoded-content inspection.</summary>
    [Fact]
    public void DocumentAwareInspectionHonorsCancellation()
    {
        using var cancellation = new CancellationTokenSource();
        cancellation.Cancel();
        var document = Document([Palette("same")], [Image(0)]);

        var failure = Assert.Throws<OperationCanceledException>(() => ModelTextureInspector.Inspect(0, document,
            cancellation.Token));

        Assert.Equal(cancellation.Token, failure.CancellationToken);
    }

    /// <summary>Creates unresolved indexed content; palette binding never fabricates pixel bytes.</summary>
    private static SceneImage Image(int? palette)
    {
        return new SceneImage("same", new SceneImageSource("IMG",
            new SceneTextureDescriptor(channels: SceneTextureChannels.Indexed), null,
            missingReason: "source unavailable", paletteIndex: palette));
    }

    /// <summary>Creates an explicitly interpreted palette whose raw color remains reader-owned evidence.</summary>
    private static ScenePalette Palette(string name)
    {
        return new ScenePalette(name, ScenePaletteEncoding.Rgb8, "PAL", null,
            [new ScenePaletteEntry(1, 2, 3, 255)], new ScenePaletteRule("reader", SceneValueProvenance.Authored));
    }

    /// <summary>Creates one independent palette and image domain without decoding source data.</summary>
    private static ModelDocument Document(IEnumerable<ScenePalette> palettes, IEnumerable<SceneImage> images)
    {
        return new ModelDocument("fixture", "same", [new SceneDefinition("scene", [])], [], [], images: images,
            palettes: palettes);
    }
}
