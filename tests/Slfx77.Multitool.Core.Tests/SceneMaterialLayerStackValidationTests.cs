// SPDX-License-Identifier: 0BSD

using System.Numerics;
using Slfx77.Multitool.Core.Models;
using Xunit;
using static Slfx77.Multitool.Core.Tests.SceneMaterialLayerStackFixtures;

namespace Slfx77.Multitool.Core.Tests;

/// <summary>Checks the document-level layer-stack rules, each failing document beside the passing one it differs from.</summary>
public sealed class SceneMaterialLayerStackValidationTests
{
    /// <summary>An upper layer's input on UV1 fails on a primitive without UV1 and passes on one with it.</summary>
    [Fact]
    public void MissingSecondCoordinateSetFailsOnlyWhereAbsent()
    {
        var token = TestContext.Current.CancellationToken;
        var upper = Layer(Input(SceneMaterialLayerInputRole.BaseColor, Texture(1, set: 1)));
        var material = Material(Source(Stack([ColorLayer(0.5f, 0.5f, 0.5f), upper],
            Blend(1, Maskless(0.5f), Channel(SceneMaterialLayerChannel.BaseColor)))));

        SceneValidation.ValidateStructure(Document(material), token);
        var error = Assert.Throws<InvalidDataException>(() =>
            SceneValidation.ValidateStructure(Document(material, false), token));
        Assert.Equal("Texture-coordinate set 1 is absent from primitive 'triangle'.", error.Message);
    }

    /// <summary>A vertex mask reading component 3 fails against a three-component stream and passes against four.</summary>
    [Fact]
    public void ColorStreamComponentsMustCoverTheSelection()
    {
        var token = TestContext.Current.CancellationToken;
        var mask = new SceneMaterialLayerMask(1, SceneMaterialLayerMaskRemap.Identity)
        {
            Vertex = new SceneVertexAttributeSelection(ColorStream, 3, 1)
        };
        var material = Material(Source(Stack([ColorLayer(0, 0, 0), ColorLayer(1, 1, 1)],
            Blend(1, mask, Channel(SceneMaterialLayerChannel.BaseColor)))));
        const string expected =
            "Primitive 'triangle' lacks attribute 'starfield.color' (components 3..3) required by material 0.";

        SceneValidation.ValidateStructure(Document(material, attributes: [ColorStreamOf(4)]), token);
        Assert.Equal(expected, Assert.Throws<InvalidDataException>(() =>
            SceneValidation.ValidateStructure(Document(material, attributes: [ColorStreamOf(3)]), token)).Message);
        Assert.Equal(expected, Assert.Throws<InvalidDataException>(() =>
            SceneValidation.ValidateStructure(Document(material, attributes: []), token)).Message);
    }

    /// <summary>Tint, input-mask and coverage selections resolve on every primitive like blend masks.</summary>
    [Fact]
    public void EverySelectionKindIsResolved()
    {
        var token = TestContext.Current.CancellationToken;
        var tint = new SceneMaterialLayerTint(Vector4.One, SceneMaterialLayerTintOperation.Multiply,
            new SceneVertexAttributeSelection("bmt.tint", 0, 4) { DecodeSrgb = true });
        var tinted = Material(Source(Stack([
            new SceneMaterialLayer(
                [Input(SceneMaterialLayerInputRole.BaseColor, Linear(1, 1, 1))], tint)
        ])));
        var masked = Material(Source(Stack([
            Layer(Input(SceneMaterialLayerInputRole.Emissive, Linear(1, 1, 1)) with
            {
                Mask = new SceneMaterialLayerMask(1, SceneMaterialLayerMaskRemap.Identity)
                {
                    Vertex = new SceneVertexAttributeSelection("bmt.mask", 0, 1)
                }
            })
        ])));
        var covered = Material(Source(new SceneMaterialLayerStack(
            [Layer(Input(SceneMaterialLayerInputRole.Opacity, Linear(0.5f)))], [], Rule(),
            new SceneMaterialLayerOpacity(0, Rule())
                { Vertex = new SceneVertexAttributeSelection("bmt.alpha", 0, 1) })));

        foreach (var (material, name) in new[] { (tinted, "bmt.tint"), (masked, "bmt.mask"), (covered, "bmt.alpha") })
        {
            Assert.Contains("lacks attribute '" + name + "'", Assert.Throws<InvalidDataException>(() =>
                    SceneValidation.ValidateStructure(Document(material, attributes: []), token)).Message,
                StringComparison.Ordinal);
            SceneValidation.ValidateStructure(Document(material, attributes: [ColorStreamOf(4, name)]), token);
        }
    }

    /// <summary>A null selection name reads the vertex color, which every primitive has.</summary>
    [Fact]
    public void VertexColorSelectionNeedsNoStream()
    {
        var mask = new SceneMaterialLayerMask(1, SceneMaterialLayerMaskRemap.Identity)
        {
            Vertex = new SceneVertexAttributeSelection(null, 3, 1)
        };
        var material = Material(Source(Stack([ColorLayer(0, 0, 0), ColorLayer(1, 1, 1)],
            Blend(1, mask, Channel(SceneMaterialLayerChannel.BaseColor)))));
        SceneValidation.ValidateStructure(Document(material, attributes: []), TestContext.Current.CancellationToken);
    }

    /// <summary>Two Vertex-domain streams with the name are ambiguous; the same name in another domain is not.</summary>
    [Fact]
    public void AmbiguousStreamsAreRejected()
    {
        var token = TestContext.Current.CancellationToken;
        var mask = new SceneMaterialLayerMask(1, SceneMaterialLayerMaskRemap.Identity)
        {
            Vertex = new SceneVertexAttributeSelection(ColorStream, 0, 1)
        };
        var material = Material(Source(Stack([ColorLayer(0, 0, 0), ColorLayer(1, 1, 1)],
            Blend(1, mask, Channel(SceneMaterialLayerChannel.BaseColor)))));
        var faceStream = new SceneAttributeStream(ColorStream, "COLOR", SceneAttributeDomain.Face,
            SceneAttributeComponentType.UInt8, 4, 1, new byte[4], true);
        var faces = new SceneFaceList([3], [0, 1, 2]);

        var twice = Document([material], [Triangle("triangle", 0, true, [ColorStreamOf(4), ColorStreamOf(4)], faces)]);
        Assert.Equal(
            "Primitive 'triangle' has more than one vertex attribute 'starfield.color' required by material 0.",
            Assert.Throws<InvalidDataException>(() => SceneValidation.ValidateStructure(twice, token)).Message);
        SceneValidation.ValidateStructure(
            Document([material], [Triangle("triangle", 0, true, [ColorStreamOf(4), faceStream], faces)]), token);
    }

    /// <summary>A source declaring both a texture program and a stack fails; each alone validates.</summary>
    [Fact]
    public void TextureProgramAndStackAreExclusive()
    {
        var token = TestContext.Current.CancellationToken;
        var program = new SceneMaterialSource(Vector4.One, false, SceneLightingModel.MetallicRoughness,
            [BaseLayer(new SceneTextureBinding(0, 0))]);
        var stack = Stack([ColorLayer(1, 1, 1)]);
        var both = new SceneMaterialSource(Vector4.One, false, SceneLightingModel.MetallicRoughness,
            [BaseLayer(new SceneTextureBinding(0, 0))]) { LayerStack = stack };

        Assert.Equal("Material 0 declares both a texture program and a layer stack.",
            Assert.Throws<InvalidDataException>(() => SceneValidation.ValidateStructure(
                Document(Material(both)), token)).Message);
        SceneValidation.ValidateStructure(Document(Material(program)), token);
        SceneValidation.ValidateStructure(Document(Material(Source(stack))), token);
    }

    /// <summary>Blend and coverage layer references must name one of the stack's layers.</summary>
    [Fact]
    public void LayerReferencesStayInsideTheStack()
    {
        var token = TestContext.Current.CancellationToken;
        var layers = new[] { ColorLayer(0, 0, 0), ColorLayer(1, 1, 1) };
        var outside =
            Material(Source(Stack(layers, Blend(2, Maskless(), Channel(SceneMaterialLayerChannel.BaseColor)))));
        var inside =
            Material(Source(Stack(layers, Blend(1, Maskless(), Channel(SceneMaterialLayerChannel.BaseColor)))));
        var coverage = Material(Source(new SceneMaterialLayerStack([layers[0]], [], Rule(),
            new SceneMaterialLayerOpacity(1, Rule()))));

        Assert.Equal("Material 0 layer stack blend 0 names layer 2 outside its 2 layers.",
            Assert.Throws<InvalidDataException>(() => SceneValidation.ValidateStructure(Document(outside), token))
                .Message);
        SceneValidation.ValidateStructure(Document(inside), token);
        Assert.Equal("Material 0 layer stack opacity names layer 1 outside its 1 layers.",
            Assert.Throws<InvalidDataException>(() => SceneValidation.ValidateStructure(Document(coverage), token))
                .Message);
    }

    /// <summary>Stack bindings, upper layers and masks included, must name the document's images.</summary>
    [Fact]
    public void StackBindingsNeedDocumentImages()
    {
        var token = TestContext.Current.CancellationToken;
        var mask = new SceneMaterialLayerMask(1, SceneMaterialLayerMaskRemap.Identity) { Detail = Texture(9) };
        var material = Material(Source(Stack([ColorLayer(0, 0, 0), ColorLayer(1, 1, 1)],
            Blend(1, mask, Channel(SceneMaterialLayerChannel.BaseColor)))));
        var valid = Material(Source(Stack([ColorLayer(0, 0, 0), ColorLayer(1, 1, 1)],
            Blend(1, new SceneMaterialLayerMask(1, SceneMaterialLayerMaskRemap.Identity) { Detail = Texture(2) },
                Channel(SceneMaterialLayerChannel.BaseColor)))));

        Assert.Equal("Invalid material layer stack image index 9 for 3 entries.",
            Assert.Throws<InvalidDataException>(() => SceneValidation.ValidateStructure(Document(material), token))
                .Message);
        SceneValidation.ValidateStructure(Document(valid), token);
    }

    /// <summary>
    ///     A document without stacks or generated layers validates exactly as before, legacy rules included: the source
    ///     material fails the legacy validation on its first legacy material rule, the one it failed before.
    /// </summary>
    [Fact]
    public void OrdinaryDocumentsAreUnaffected()
    {
        var token = TestContext.Current.CancellationToken;
        var portable = Document(new SceneMaterial("portable", Vector4.One), attributes: []);
        SceneValidation.Validate(portable, token);
        SceneValidation.ValidateStructure(portable, token);
        var source = Document(Material(new SceneMaterialSource(Vector4.One, false,
            SceneLightingModel.MetallicRoughness, [BaseLayer(new SceneTextureBinding(0, 0))])));
        SceneValidation.ValidateStructure(source, token);
        var error = Assert.Throws<InvalidDataException>(() => SceneValidation.Validate(source, token));
        Assert.Equal("Source render state requires explicit lowering before legacy material consumption.",
            error.Message);
    }
}
