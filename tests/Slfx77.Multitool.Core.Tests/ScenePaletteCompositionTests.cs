// SPDX-License-Identifier: 0BSD

using System.Globalization;
using System.Numerics;
using System.Text.Json;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Models.Composition;
using Xunit;

namespace Slfx77.Multitool.Core.Tests;

/// <summary>Checks palette ownership, reference remapping and aggregate admission across independently scoped sources.</summary>
public sealed class ScenePaletteCompositionTests
{
    /// <summary>Repeated placements reuse palettes; separate documents keep distinct ordinal domains even for shared objects.</summary>
    [Fact]
    public void ResourceSharingUsesDocumentIdentityAndRemapsPaletteNativeTargets()
    {
        var palette = Palette();
        var image = new SceneImage("same", new SceneImageSource("IMG", new SceneTextureDescriptor(),
            new SceneImagePayload("IMG", [0]), paletteIndex: 0));
        var state = new SceneNativeState(new SceneElementRef(SceneElementKind.Palette, 0), "fixture.palette", 1,
            "{\"index\":0}");
        var source = Document([palette], [image], [state]);
        var independent = Document([palette], [image], [state]);

        var result = Compose(source, source, independent);

        Assert.Equal(2, result.Document.Palettes.Count);
        Assert.Equal(2, result.Document.Images.Count);
        Assert.Same(palette, result.Document.Palettes[0]);
        Assert.Same(palette, result.Document.Palettes[1]);
        Assert.Equal(0, result.Placements[0].PaletteOffset);
        Assert.Equal(0, result.Placements[1].PaletteOffset);
        Assert.Equal(1, result.Placements[2].PaletteOffset);
        Assert.Equal(0, result.Document.Images[0].Source!.PaletteIndex);
        Assert.Equal(1, result.Document.Images[1].Source!.PaletteIndex);
        Assert.Equal(0, image.Source!.PaletteIndex);
        using var metadata = JsonDocument.Parse(result.Document.ExtrasJson!);
        foreach (var map in result.Placements)
        {
            var expected = new SceneElementRef(SceneElementKind.Palette, map.PaletteOffset);
            Assert.Equal(expected, map.Map(state.Target));
            Assert.Equal(expected, result.Document.NativeStates[map.NativeStateOffset].Target);
            Assert.Equal(state.PayloadJson, result.Document.NativeStates[map.NativeStateOffset].PayloadJson);
            Assert.True(map.TryGetSource(expected, out var original));
            Assert.Equal(state.Target, original);
        }

        var range = metadata.RootElement.GetProperty("multitoolComposition").GetProperty("placements")[2]
            .GetProperty("ranges").GetProperty("palettes");
        Assert.Equal(1, range[0].GetInt32());
        Assert.Equal(1, range[1].GetInt32());
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            result.Placements[2].Map(new SceneElementRef(SceneElementKind.Palette, 1)));
    }

    /// <summary>Image rebasing preserves all owned payloads and declarations while remapping every repeated derivation input.</summary>
    [Fact]
    public void RebasedImagesSharePayloadsAndRetainDerivationOperands()
    {
        var descriptor = new SceneTextureDescriptor(1, 1);
        var original = new SceneImagePayload("IMG", [1, 2, 3]);
        var standard = new SceneStandardImagePayload(new SceneImagePayload("PNG", [4, 5]), descriptor,
            "reader conversion", "fixture evidence");
        var produced = new SceneImagePayload("PNG", [6, 7]);
        var derivation = new SceneImageDerivation("reader-recovery", [0, 0], "{\"count\":2}",
            "retained recovery", produced, descriptor);
        var source = new SceneImageSource("IMG", descriptor, original,
            new SceneSourceLocation("archive", "image", 4, 3),
            standard, [new SceneNormalZReconstruction()], derivation, SceneImageOrigin.SourceReference,
            paletteIndex: 0);
        var image = new SceneImage("derived", source, "{\"source\":true}");
        var input = new SceneImage("input", new SceneImageSource("IMG", descriptor, original));
        var first = Document([Palette()], [input]);
        var second = Document([Palette()], [input, image]);

        var result = Compose(first, second);
        var remappedImage = result.Document.Images[2];
        var remapped = remappedImage.Source!;

        Assert.NotSame(image, remappedImage);
        Assert.NotSame(source, remapped);
        Assert.Equal(1, remapped.PaletteIndex);
        Assert.Equal([1, 1], remapped.Derivation!.InputImageIndices);
        Assert.Equal([0, 0], derivation.InputImageIndices);
        Assert.Same(original, remapped.Original);
        Assert.Same(standard, remapped.StandardPayload);
        Assert.Same(produced, remapped.Derivation.Payload);
        Assert.Same(descriptor, remapped.Descriptor);
        Assert.Same(descriptor, remapped.Derivation.Descriptor);
        Assert.Same(source.Location, remapped.Location);
        Assert.Same(source.DisplayTransforms, remapped.DisplayTransforms);
        Assert.Same(image.MipLevels, remappedImage.MipLevels);
        Assert.Same(image.ExtrasJson, remappedImage.ExtrasJson);
        Assert.Equal(source.Container, remapped.Container);
        Assert.Equal(source.Origin, remapped.Origin);
        Assert.Equal(source.MissingReason, remapped.MissingReason);
        Assert.Equal(derivation.Recipe, remapped.Derivation.Recipe);
        Assert.Equal(derivation.Reason, remapped.Derivation.Reason);
        Assert.Equal(derivation.DetailsJson, remapped.Derivation.DetailsJson);
        Assert.Same(input, result.Document.Images[1]);
        Assert.Same(image, image.ReindexSource(0, 0));
        SceneValidation.ValidateStructure(result.Document, TestContext.Current.CancellationToken);
    }

    /// <summary>Each source fits its own budget; combining distinct sources must reject the aggregate before publication.</summary>
    /// <param name="budget">The independently limited palette resource.</param>
    [Theory]
    [InlineData("rows")]
    [InlineData("bytes")]
    [InlineData("text")]
    public void PaletteBudgetsCountUniqueSourceDomains(string budget)
    {
        var entries = budget == "bytes"
            ? Enumerable.Repeat(new ScenePaletteEntry(1, 2, 3, 255), ScenePalette.MaximumEntries)
            : [];
        var rule = new ScenePaletteRule("reader", SceneValueProvenance.Authored,
            budget == "text" ? new string('e', ScenePaletteRule.MaximumEvidenceCharacters) : null);
        var palette = new ScenePalette("same", ScenePaletteEncoding.Rgb8, "PAL", null, entries, rule);
        var count = budget switch { "rows" => 2049, "bytes" => 600, _ => 150 };
        var source = Document(Enumerable.Repeat(palette, count));
        var independent = Document(Enumerable.Repeat(palette, count));

        var shared = Compose(source, source);

        Assert.Equal(count, shared.Document.Palettes.Count);
        Assert.Throws<NotSupportedException>(() => Compose(source, independent));
    }

    /// <summary>Creates one explicitly interpreted palette whose label cannot act as an identity.</summary>
    private static ScenePalette Palette()
    {
        return new ScenePalette("same", ScenePaletteEncoding.Rgb8, "PAL", null,
            [new ScenePaletteEntry(1, 2, 3, 255)], new ScenePaletteRule("reader", SceneValueProvenance.Authored));
    }

    /// <summary>Creates an empty scene retaining the caller's original palette and image occurrences.</summary>
    private static ModelDocument Document(IEnumerable<ScenePalette> palettes, IEnumerable<SceneImage>? images = null,
        IEnumerable<SceneNativeState>? nativeStates = null)
    {
        return new ModelDocument("fixture", "same", [new SceneDefinition("scene", [])], [], [],
            images: images, nativeStates: nativeStates, palettes: palettes);
    }

    /// <summary>Uses independent placement names without changing shared immutable source identity.</summary>
    private static ModelCompositionResult Compose(params ModelDocument[] sources)
    {
        return ModelSceneComposer.Compose("combined",
            sources.Select((source, index) => new ModelScenePlacement(
                index.ToString(CultureInfo.InvariantCulture),
                source, Matrix4x4.Identity)), SceneUnits.Unknown,
            cancellationToken: TestContext.Current.CancellationToken);
    }
}
