using System.Numerics;
using Slfx77.Multitool.Core.Models;
using Xunit;

namespace Slfx77.Multitool.Core.Tests;

/// <summary>Checks material source projection, retained unsupported behavior and validation of both source and summary.</summary>
public sealed class SceneMaterialSummaryTests
{
    private static readonly int[] ExpectedPrimitiveIndices = [0, 1, 2];

    /// <summary>The source owns layer order while the shared factory retains that source and its independent render state.</summary>
    [Fact]
    public void FactoryRetainsOwnedSourceAndDoesNotChangeDocumentShape()
    {
        var layer = Layer(SceneTextureLayerRole.BaseColor, new SceneTextureBinding(0, 0));
        var supplied = new List<SceneTextureLayer> { layer };
        var source = new SceneMaterialSource(new Vector4(.5f), false, SceneLightingModel.Lambert, supplied);
        var state = DisabledAlphaState();
        var material = SceneMaterial.FromSource("same", source, state, "{\"sourceBlock\":17}");
        supplied.Clear();
        var document = Document(material);

        SceneValidation.ValidateStructure(document, TestContext.Current.CancellationToken);

        Assert.Same(source, material.Source);
        Assert.Same(state, material.RenderState);
        Assert.Same(layer, Assert.Single(material.Layers));
        Assert.Equal("{\"sourceBlock\":17}", material.ExtrasJson);
        Assert.Same(material, Assert.Single(document.Materials));
        var primitive = Assert.Single(Assert.Single(document.Meshes).Primitives);
        Assert.Equal(3, primitive.Vertices.Count);
        Assert.Equal(ExpectedPrimitiveIndices, primitive.Indices);
        Assert.Equal(Vector3.UnitX, primitive.Vertices[1].Position);
    }

    /// <summary>One same-channel map folds its declared constants and result scale without losing its binding.</summary>
    /// <param name="replace">Whether the map replaces or modulates the initial source factor.</param>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void UniqueMapProjectsModulationOrReplacement(bool replace)
    {
        var binding = new SceneTextureBinding(0, 0)
        {
            Transform = new SceneTextureTransform(new Vector2(.125f, .25f), new Vector2(2, 1))
        };
        var layer = Layer(SceneTextureLayerRole.BaseColor, binding, replace,
            new Vector4(.5f, 1, .5f, 1), new Vector4(2, .5f, 1, 1));
        var source = new SceneMaterialSource(new Vector4(.5f, .25f, .75f, .5f), false,
            SceneLightingModel.Lambert, [layer]);
        var summary = SceneMaterialSummary.Derive("surface", source, DisabledAlphaState());
        var expected = replace ? new Vector4(1, .5f, .5f, 1) : new Vector4(.5f, .125f, .375f, .5f);

        Assert.Equal(binding, summary.Material.Texture);
        Assert.Equal(expected, summary.Material.BaseColor);
        Assert.True(summary.Alpha.IsExact);
        Assert.DoesNotContain(summary.Issues,
            issue => issue.Feature.StartsWith("layers/", StringComparison.Ordinal));
        var sampled = new Vector4(.5f, .25f, .75f, 1);
        Assert.Equal(layer.Evaluate(sampled, source.BaseColor), sampled * summary.Material.BaseColor);
        SceneValidation.ValidateStructure(Document(summary.Material), TestContext.Current.CancellationToken);
    }

    /// <summary>Repeated base and auxiliary color layers retain their order instead of silently choosing one base binding.</summary>
    [Fact]
    public void OrderedColorStackIsNotSilentlyFlattened()
    {
        var binding = new SceneTextureBinding(0, 0);
        SceneTextureLayer[] layers =
        [
            Layer(SceneTextureLayerRole.BaseColor, binding),
            Layer(SceneTextureLayerRole.Detail, binding),
            Layer(SceneTextureLayerRole.Dark, binding),
            Layer(SceneTextureLayerRole.Decal, binding),
            Layer(SceneTextureLayerRole.BaseColor, binding)
        ];
        var source = new SceneMaterialSource(new Vector4(.5f), false, SceneLightingModel.Lambert, layers);
        var summary = SceneMaterialSummary.Derive("stack", source, DisabledAlphaState());

        Assert.Null(summary.Material.Texture);
        Assert.Equal(layers, summary.Material.Layers);
        Assert.Contains(summary.Issues,
            issue => issue.Feature.StartsWith("layers", StringComparison.Ordinal));
        Assert.Same(source, summary.Material.Source);
        SceneValidation.ValidateStructure(Document(summary.Material), TestContext.Current.CancellationToken);
    }

    /// <summary>A red-channel source specular mask cannot become an alpha-channel binding without deriving new image content.</summary>
    [Fact]
    public void SpecularChannelChangeRequiresAnExplicitDerivedImage()
    {
        var red = new SceneTextureSwizzle(SceneTextureChannel.Red, SceneTextureChannel.Red,
            SceneTextureChannel.Red, SceneTextureChannel.Red);
        var equation = Modulate();
        var layer = new SceneTextureLayer(SceneTextureLayerRole.Specular, new SceneTextureBinding(0, 0),
            red, equation, equation, Vector4.One, Vector4.One);
        var source = new SceneMaterialSource(Vector4.One, false, SceneLightingModel.MetallicRoughness,
            [layer], specularFactor: .5f);
        var summary = SceneMaterialSummary.Derive("red mask", source, DisabledAlphaState());

        Assert.Null(summary.Material.SpecularTexture);
        Assert.Same(red, Assert.Single(summary.Material.Layers).Swizzle);
        Assert.Contains(summary.Issues,
            issue => issue.Description.Contains("Channel", StringComparison.OrdinalIgnoreCase));
        SceneValidation.ValidateStructure(Document(summary.Material), TestContext.Current.CancellationToken);
    }

    /// <summary>Portable range limits are explicit while exact source colors and supported HDR specular factors survive.</summary>
    [Fact]
    public void SourceColorRangesAreRetainedWhilePortableFactorsAreClipped()
    {
        var baseColor = new Vector4(-2, 3, .25f, 2);
        var specular = new Vector3(-1, 4, .5f);
        var source = new SceneMaterialSource(baseColor, false, SceneLightingModel.MetallicRoughness,
            specularColor: specular, specularFactor: 3);
        var summary = SceneMaterialSummary.Derive("wide range", source, DisabledAlphaState());

        Assert.Equal(baseColor, source.BaseColor);
        Assert.Equal(specular, summary.Material.SpecularColor);
        Assert.Equal(new Vector4(0, 1, .25f, 1), summary.Material.BaseColor);
        Assert.Equal(new Vector3(0, 4, .5f), summary.Material.SpecularColorFactor);
        Assert.Equal(1f, summary.Material.SpecularFactor);
        Assert.NotEmpty(summary.Issues);
        SceneValidation.ValidateStructure(Document(summary.Material), TestContext.Current.CancellationToken);
    }

    /// <summary>
    ///     Representable HDR emission becomes bounded color times strength without multiplying away original source
    ///     values.
    /// </summary>
    [Fact]
    public void HdrEmissionFactorsPreserveTheirProductAndSourceRepresentation()
    {
        var emission = new Vector3(4, 2, 1);
        var source = new SceneMaterialSource(Vector4.One, false, SceneLightingModel.MetallicRoughness,
            emissiveColor: emission, emissiveMultiplier: 3);
        var summary = SceneMaterialSummary.Derive("emitter", source, DisabledAlphaState());

        Assert.Equal(emission, source.EmissiveColor);
        Assert.Equal(3f, source.EmissiveMultiplier);
        Assert.Equal(new Vector3(12, 6, 3), summary.Material.EmissiveFactor * summary.Material.EmissiveStrength);
        Assert.InRange(summary.Material.EmissiveFactor.X, 0f, 1f);
        Assert.InRange(summary.Material.EmissiveFactor.Y, 0f, 1f);
        Assert.InRange(summary.Material.EmissiveFactor.Z, 0f, 1f);
        Assert.True(summary.Material.EmissiveStrength > 1);
        SceneValidation.ValidateStructure(Document(summary.Material), TestContext.Current.CancellationToken);
    }

    /// <summary>Phong glossiness remains unresolved source behavior instead of acquiring an undocumented roughness formula.</summary>
    [Fact]
    public void PhongGlossinessRetainsAnExplicitLoweringIssue()
    {
        var source = new SceneMaterialSource(Vector4.One, false, SceneLightingModel.Phong,
            glossiness: 128, specularColor: new Vector3(.5f));
        var summary = SceneMaterialSummary.Derive("phong", source, DisabledAlphaState());

        Assert.Equal(SceneLightingModel.Phong, source.LightingModel);
        Assert.Equal(128f, summary.Material.Glossiness);
        Assert.Null(source.RoughnessFactor);
        Assert.Equal(1f, summary.Material.RoughnessFactor);
        Assert.Contains(summary.Issues,
            issue => issue.Description.Contains("glossiness", StringComparison.OrdinalIgnoreCase) ||
                     issue.Description.Contains("Phong", StringComparison.OrdinalIgnoreCase));
        SceneValidation.ValidateStructure(Document(summary.Material), TestContext.Current.CancellationToken);
    }

    /// <summary>The normal green convention and evidence survive projection without an implicit pixel inversion.</summary>
    [Fact]
    public void DownNormalGreenRetainsEvidenceAndRequiresLowering()
    {
        var convention = new SceneNormalGreenConvention(SceneNormalGreen.Down,
            SceneValueProvenance.ReverseEngineered, " fixture tangent convention ");
        var source = new SceneMaterialSource(Vector4.One, false, SceneLightingModel.Lambert,
            [Layer(SceneTextureLayerRole.Normal, new SceneTextureBinding(0, 0), true)],
            normalGreen: convention);
        var summary = SceneMaterialSummary.Derive("normal", source, DisabledAlphaState());
        var document = Document(summary.Material);
        var before = document.Images[0].CopyContent();

        SceneValidation.ValidateStructure(document, TestContext.Current.CancellationToken);

        Assert.Same(convention, summary.Material.NormalGreen);
        Assert.Equal(" fixture tangent convention ", summary.Material.NormalGreen!.Evidence);
        Assert.Contains(summary.Issues,
            issue => issue.Description.Contains("green", StringComparison.OrdinalIgnoreCase));
        Assert.Equal(before, document.Images[0].CopyContent());
    }

    /// <summary>Independently supplied portable fields cannot disagree with the deterministic source projection.</summary>
    /// <param name="changeBaseColor">Whether the disagreement is in base color or roughness.</param>
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void InconsistentIndependentSummaryIsRejected(bool changeBaseColor)
    {
        var source = new SceneMaterialSource(new Vector4(.5f), false, SceneLightingModel.Lambert,
            roughnessFactor: .75f);
        var material = new SceneMaterial("inconsistent", changeBaseColor ? Vector4.One : source.BaseColor,
            unlit: false)
        {
            Source = source,
            RenderState = DisabledAlphaState(),
            RoughnessFactor = changeBaseColor ? .75f : .25f
        };

        Assert.Throws<InvalidDataException>(() =>
            SceneValidation.ValidateStructure(Document(material), TestContext.Current.CancellationToken));
    }

    /// <summary>
    ///     Bindings hidden in an unsupported layer still require valid images, samplers and complete primitive UV
    ///     domains.
    /// </summary>
    /// <param name="invalidDomain">Zero selects an image index, one a sampler index and two an unavailable UV set.</param>
    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    public void HiddenSourceBindingsAreValidated(int invalidDomain)
    {
        var binding = new SceneTextureBinding(invalidDomain == 0 ? 7 : 0, invalidDomain == 1 ? 7 : 0)
        {
            TextureCoordinateSet = invalidDomain == 2 ? 1 : 0
        };
        var source = new SceneMaterialSource(Vector4.One, false, SceneLightingModel.Lambert,
            [Layer(SceneTextureLayerRole.Parallax, binding)]);
        var summary = SceneMaterialSummary.Derive("hidden invalid input", source, DisabledAlphaState());
        Assert.Null(summary.Material.Texture);
        Assert.NotEmpty(summary.Issues);

        Assert.Throws<InvalidDataException>(() =>
            SceneValidation.ValidateStructure(Document(summary.Material), TestContext.Current.CancellationToken));
    }

    /// <summary>
    ///     The old portable constructor remains usable, while retained source materials require explicit lowering for
    ///     legacy consumers.
    /// </summary>
    [Fact]
    public void LegacyMaterialsStillValidateButSourceMaterialsRequireLowering()
    {
        var portable = new SceneMaterial("portable", Vector4.One);
        SceneValidation.Validate(Document(portable), TestContext.Current.CancellationToken);
        Assert.Null(portable.Source);
        Assert.Empty(portable.Layers);

        var source = new SceneMaterialSource(Vector4.One, true, SceneLightingModel.Lambert);
        var material = SceneMaterial.FromSource("source", source, DisabledAlphaState());
        var document = Document(material);
        SceneValidation.ValidateStructure(document, TestContext.Current.CancellationToken);
        Assert.Throws<InvalidDataException>(() =>
            SceneValidation.Validate(document, TestContext.Current.CancellationToken));
    }

    /// <summary>Creates one explicit same-channel source layer with no intermediate or final clamping.</summary>
    /// <param name="role">The retained texture purpose.</param>
    /// <param name="binding">The complete source image, sampler and UV binding.</param>
    /// <param name="replace">Whether to replace the prior factor instead of multiplying it.</param>
    /// <param name="constant">Optional RGBA multipliers before the equation.</param>
    /// <param name="resultScale">Optional RGBA multipliers after the equation.</param>
    /// <returns>An immutable layer suitable for direct algebraic projection or explicit unsupported-role retention.</returns>
    private static SceneTextureLayer Layer(SceneTextureLayerRole role, SceneTextureBinding binding,
        bool replace = false, Vector4? constant = null, Vector4? resultScale = null)
    {
        var equation = replace
            ? new SceneBlendEquation(SceneBlendTerm.One, SceneBlendTerm.Zero, clamp: false)
            : Modulate();
        return new SceneTextureLayer(role, binding, SceneTextureSwizzle.Identity, equation, equation,
            resultScale ?? Vector4.One, constant ?? Vector4.One);
    }

    /// <summary>Builds source times previous accumulation without clamping the intermediate value.</summary>
    /// <returns>The componentwise modulation equation used by the independent fixture oracle.</returns>
    private static SceneBlendEquation Modulate()
    {
        return new SceneBlendEquation(new SceneBlendTerm(Vector4.Zero, Vector4.One, SceneBlendInput.DestinationColor),
            SceneBlendTerm.Zero, clamp: false);
    }

    /// <summary>Declares disabled blend and alpha testing so summary limitations are not caused by missing engine state.</summary>
    /// <returns>An immutable render state with explicit opacity behavior.</returns>
    private static SceneRenderState DisabledAlphaState()
    {
        var equation = new SceneBlendEquation(SceneBlendTerm.One, SceneBlendTerm.Zero);
        return new SceneRenderState(new SceneBlendState(equation, equation, false),
            new SceneAlphaTest(SceneCompareFunction.Always, 0, enabled: false));
    }

    /// <summary>Wraps one material in a fixed triangle with valid UV zero, one PNG and one explicit sampler.</summary>
    /// <param name="material">The material whose source and projected bindings are validated.</param>
    /// <returns>A complete small document; malformed tests vary only the supplied material.</returns>
    private static ModelDocument Document(SceneMaterial material)
    {
        var image = new SceneImage("one pixel", Convert.FromBase64String(
            "iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAQAAAC1HAwCAAAAC0lEQVR42mP8/x8AAwMCAO+aFioAAAAASUVORK5CYII="));
        return new ModelDocument("fixture", "material summary", [new SceneDefinition("scene", [0])],
            [new SceneNode("triangle", Matrix4x4.Identity, meshIndex: 0)],
            [
                new SceneMesh("triangle", [
                    new ScenePrimitive("triangle", ScenePoseTestScenes.Vertices(), [0, 1, 2],
                        0)
                ])
            ], [material], [image],
            [new SceneSampler(SceneTextureWrap.Repeat, SceneTextureWrap.Repeat)]);
    }
}
