// SPDX-License-Identifier: 0BSD

using System.Numerics;
using SharpGLTF.Schema2;
using SixLabors.ImageSharp.PixelFormats;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Models.Export;
using Slfx77.Multitool.Media.Images;
using Slfx77.Multitool.Media.Models;
using Xunit;
using Image = SixLabors.ImageSharp.Image;

namespace Slfx77.Multitool.Media.Tests.Models;

/// <summary>Checks source blend RGB decomposition, per-primitive material variants and explicit lossy fallback evidence.</summary>
public sealed class ModelGltfBlendPreparationTests
{
    private const long ImageBudget = 32L * 1024 * 1024;
    private static readonly Vector4 BaseFactor = new(.5f, .25f, .75f, .5f);
    private static readonly Vector4 UniformColor = new(.5f, 1, .25f, .5f);

    /// <summary>Each admitted RGB family becomes independent emission and background transmission with neutral reflection.</summary>
    /// <param name="family">The source and destination blend factors.</param>
    [Theory]
    [InlineData("one-one")]
    [InlineData("zero-source-color")]
    [InlineData("source-color-source-color")]
    [InlineData("source-alpha-one")]
    [InlineData("zero-zero")]
    public void UniformUnlitRgbBecomesEmissionAndTransmission(string family)
    {
        var material = SourceMaterial(family);
        var source = Document(material, [Primitive("uniform", UniformColor)]);
        var inputVertices = source.Meshes[0].Primitives[0].Vertices.ToArray();
        var inputIndices = source.Meshes[0].Primitives[0].Indices.ToArray();
        var plan = Plan(source);
        Assert.True(AlphaRow(plan.Fidelity).IsPending);

        var result = ModelGltfLowering.Apply(plan, ImageBudget, TestContext.Current.CancellationToken);

        var primitive = Assert.Single(Assert.Single(result.Document.Meshes).Primitives);
        var output = result.Document.Materials[primitive.MaterialIndex!.Value];
        var sampled = BaseFactor * UniformColor;
        var color = Rgb(sampled);
        var emission = family switch
        {
            "one-one" => color,
            "source-color-source-color" => color * color,
            "source-alpha-one" => color * sampled.W,
            _ => Vector3.Zero
        };
        var transmission = family switch
        {
            "zero-source-color" or "source-color-source-color" => color,
            "zero-zero" => Vector3.Zero,
            _ => Vector3.One
        };
        AssertTransmission(output, primitive, emission, transmission);
        AssertRgbEquation(material.RenderState!.Blend!, sampled, output, primitive);
        AssertResolvedAlpha(plan, result);
        Assert.Same(material, source.Materials[0]);
        Assert.Same(material.Source, source.Materials[0].Source);
        Assert.NotNull(source.Materials[0].RenderState);
        Assert.Equal(BaseFactor, source.Materials[0].BaseColor);
        Assert.Equal(inputVertices, source.Meshes[0].Primitives[0].Vertices);
        Assert.Equal(inputIndices, source.Meshes[0].Primitives[0].Indices);
        Assert.Equal(inputVertices.Select(vertex => vertex.Position),
            primitive.Vertices.Select(vertex => vertex.Position));
        Assert.Equal(inputIndices, primitive.Indices);
    }

    /// <summary>The legacy source-free additive declaration means source-alpha times source RGB plus unchanged background.</summary>
    [Fact]
    public void LegacyAdditiveUsesSourceAlphaTimesSourceColor()
    {
        var original = new SceneMaterial("legacy", BaseFactor, alphaMode: SceneAlphaMode.Additive);
        var source = Document(original, [Primitive("legacy", UniformColor)]);
        var plan = Plan(source);
        Assert.True(AlphaRow(plan.Fidelity).IsPending);

        var result = ModelGltfLowering.Apply(plan, ImageBudget, TestContext.Current.CancellationToken);

        var primitive = Assert.Single(Assert.Single(result.Document.Meshes).Primitives);
        var sampled = BaseFactor * UniformColor;
        AssertTransmission(result.Document.Materials[primitive.MaterialIndex!.Value], primitive,
            Rgb(sampled) * sampled.W, Vector3.One);
        AssertResolvedAlpha(plan, result);
        Assert.Equal(SceneAlphaMode.Additive, source.Materials[0].AlphaMode);
        Assert.Null(source.Materials[0].Source);
        Assert.Null(source.Materials[0].RenderState);
    }

    /// <summary>Two uniform primitives sharing one source material receive the different constant emissions they require.</summary>
    [Fact]
    public void DifferentUniformColorsProduceSeparateMaterialVariants()
    {
        var secondColor = new Vector4(1, .5f, .5f, 1);
        var material = SourceMaterial("one-one");
        var source = Document(material, [Primitive("first", UniformColor), Primitive("second", secondColor)]);
        var plan = Plan(source);

        var result = ModelGltfLowering.Apply(plan, ImageBudget, TestContext.Current.CancellationToken);

        var primitives = Assert.Single(result.Document.Meshes).Primitives;
        Assert.Equal(2, primitives.Count);
        Assert.NotEqual(primitives[0].MaterialIndex, primitives[1].MaterialIndex);
        AssertTransmission(result.Document.Materials[primitives[0].MaterialIndex!.Value], primitives[0],
            Rgb(BaseFactor * UniformColor), Vector3.One);
        AssertTransmission(result.Document.Materials[primitives[1].MaterialIndex!.Value], primitives[1],
            Rgb(BaseFactor * secondColor), Vector3.One);
        AssertResolvedAlpha(plan, result);
        Assert.Single(source.Materials);
        Assert.All(source.Meshes[0].Primitives, primitive => Assert.Equal(0, primitive.MaterialIndex));
        Assert.Equal(UniformColor, source.Meshes[0].Primitives[0].Vertices[0].Color);
        Assert.Equal(secondColor, source.Meshes[0].Primitives[1].Vertices[0].Color);
    }

    /// <summary>
    ///     Varying emission or lit source color uses the declared brightness-to-alpha approximation instead of false RGB
    ///     fidelity.
    /// </summary>
    /// <param name="lit">Whether source illumination, rather than varying vertex RGB, prevents constant emission.</param>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task UnrepresentableEmissionUsesExplicitDegradedBrightnessFallback(bool lit)
    {
        var material = SourceMaterial("one-one", !lit, true);
        var primitive = Primitive("fallback", UniformColor, !lit);
        var imageBytes = PngExporter.WritePngToMemory(1, 1, [31, 127, 223, 41]);
        var source = Document(material, [primitive], imageBytes);
        var plan = Plan(source);
        Assert.True(AlphaRow(plan.Fidelity).IsPending);

        var result = ModelGltfLowering.Apply(plan, ImageBudget, TestContext.Current.CancellationToken);

        var outputPrimitive = Assert.Single(Assert.Single(result.Document.Meshes).Primitives);
        var output = result.Document.Materials[outputPrimitive.MaterialIndex!.Value];
        Assert.Equal(SceneAlphaMode.Blend, output.AlphaMode);
        Assert.Equal(0, output.TransmissionFactor);
        Assert.Null(output.TransmissionTexture);
        var alpha = AlphaRow(result.Fidelity);
        Assert.Equal(ModelFidelityOutcome.Degraded, alpha.Outcome);
        Assert.Contains("brightness", alpha.Description, StringComparison.OrdinalIgnoreCase);
        var texture = Assert.IsType<SceneTextureBinding>(output.Texture);
        using var stream = new MemoryStream(result.Document.Images[texture.ImageIndex].CopyContent(), false);
        using var decoded = await Image.LoadAsync<Rgba32>(stream, TestContext.Current.CancellationToken);
        Assert.Equal(new Rgba32(31, 127, 223, 223), decoded[0, 0]);
        Assert.Equal(imageBytes, source.Images[0].CopyContent());
        Assert.Equal(primitive.Vertices, source.Meshes[0].Primitives[0].Vertices);
        Assert.Same(material, source.Materials[0]);
        AssertResolvedAlpha(plan, result);
    }

    /// <summary>Ordinary opaque and alpha-coverage materials retain their existing factors and vertex colors.</summary>
    /// <param name="alphaMode">The ordinary source coverage mode.</param>
    [Theory]
    [InlineData(SceneAlphaMode.Opaque)]
    [InlineData(SceneAlphaMode.Blend)]
    public void OrdinaryCoverageMaterialsDoNotAcquireTransmission(SceneAlphaMode alphaMode)
    {
        var material = new SceneMaterial("ordinary", BaseFactor, alphaMode: alphaMode);
        var source = Document(material, [Primitive("ordinary", UniformColor)]);
        var result = ModelGltfLowering.Apply(Plan(source), ImageBudget, TestContext.Current.CancellationToken);

        var output = Assert.Single(result.Document.Materials);
        Assert.Equal(alphaMode, output.AlphaMode);
        Assert.Equal(BaseFactor, output.BaseColor);
        Assert.Equal(material.Unlit, output.Unlit);
        Assert.Equal(0, output.TransmissionFactor);
        Assert.Null(output.TransmissionTexture);
        Assert.Equal(Vector3.Zero, output.EmissiveFactor);
        Assert.Equal(source.Meshes[0].Primitives[0].Vertices, result.Document.Meshes[0].Primitives[0].Vertices);
    }

    /// <summary>Nonlinear blend textures keep exact binding identities while compacting away the unsampled original PNG.</summary>
    /// <param name="family">The source equation selecting emission or inverse-alpha tint.</param>
    /// <param name="red">The independently calculated sRGB result byte.</param>
    /// <param name="green">The independently calculated sRGB result byte.</param>
    /// <param name="blue">The independently calculated sRGB result byte.</param>
    [Theory]
    [InlineData("source-color-one", 1, 60, 195)]
    [InlineData("source-alpha-one", 7, 52, 97)]
    [InlineData("zero-one-minus-alpha", 250, 250, 250)]
    public async Task TexturedBlendDerivationPreservesSamplingAndCompactsOriginal(string family, byte red, byte green,
        byte blue)
    {
        var inverseAlpha = family == "zero-one-minus-alpha";
        var binding = TransformedBinding();
        var material = SourceMaterial(family, textured: true, textureBinding: binding);
        var original = PngExporter.WritePngToMemory(1, 1, [31, 127, 223, 41]);
        SceneSampler[] samplers =
        [
            new(SceneTextureWrap.Repeat, SceneTextureWrap.Repeat),
            new(SceneTextureWrap.MirroredRepeat, SceneTextureWrap.ClampToEdge, SceneTextureFilter.Nearest,
                SceneTextureFilter.Linear)
        ];
        var source = Document(material, [Primitive("textured", UniformColor)], original, samplers);
        var plan = Plan(source);

        var result = ModelGltfLowering.Apply(plan, ImageBudget, TestContext.Current.CancellationToken);

        var output = Assert.Single(result.Document.Materials);
        var outputBinding = Assert.IsType<SceneTextureBinding>(inverseAlpha ? output.Texture : output.EmissiveTexture);
        Assert.Equal(binding with { ImageIndex = 0, SamplerIndex = 0 }, outputBinding);
        Assert.Equal(samplers[1].WrapU, Assert.Single(result.Document.Samplers).WrapU);
        Assert.Equal(samplers[1].WrapV, result.Document.Samplers[0].WrapV);
        Assert.Equal(samplers[1].MinFilter, result.Document.Samplers[0].MinFilter);
        Assert.Equal(samplers[1].MagFilter, result.Document.Samplers[0].MagFilter);
        Assert.False(original.AsSpan().SequenceEqual(Assert.Single(result.Document.Images).CopyContent()));
        Assert.Equal(1, output.TransmissionFactor);
        Assert.Equal(1, output.IndexOfRefraction);
        Assert.Equal(0, output.RoughnessFactor);
        Assert.Equal(0, output.SpecularFactor);
        Assert.Null(output.TransmissionTexture);
        var sampled = BaseFactor * UniformColor;
        var expectedEmission = inverseAlpha
            ? Vector3.Zero
            : family == "source-color-one"
                ? Rgb(sampled) * Rgb(sampled)
                : Rgb(sampled) * sampled.W;
        Assert.Equal(expectedEmission, output.EmissiveFactor * output.EmissiveStrength);
        if (inverseAlpha)
        {
            Assert.Null(output.EmissiveTexture);
        }
        else
        {
            Assert.Null(output.Texture);
        }

        var bytes = GltfExporter.Encode(SceneGltfBuilder.Build(result.Document, GltfExportIntent.Interchange,
            TestContext.Current.CancellationToken), TestContext.Current.CancellationToken);
        var encoded = ModelRoot.ParseGLB(bytes);
        Assert.Single(encoded.LogicalImages);
        Assert.Single(encoded.LogicalTextureSamplers);
        Assert.Single(encoded.LogicalTextures);
        var encodedBinding = encoded.LogicalMaterials[0].FindChannel(inverseAlpha ? "BaseColor" : "Emissive")!.Value;
        Assert.Same(encoded.LogicalTextureSamplers[0], encodedBinding.TextureSampler);
        Assert.Equal(binding.TextureCoordinateSet, encodedBinding.TextureCoordinate);
        Assert.Equal(binding.Transform!.Value.Offset, encodedBinding.TextureTransform.Offset);
        Assert.Equal(binding.Transform.Value.Scale, encodedBinding.TextureTransform.Scale);
        Assert.Equal(binding.Transform.Value.Rotation, encodedBinding.TextureTransform.Rotation);
        Assert.Equal(binding.Transform.Value.TextureCoordinateOverride,
            encodedBinding.TextureTransform.TextureCoordinateOverride);
        using var stream = new MemoryStream(encoded.LogicalImages[0].Content.Content.ToArray(), false);
        using var decoded = await Image.LoadAsync<Rgba32>(stream, TestContext.Current.CancellationToken);
        Assert.Equal(new Rgba32(red, green, blue, 255), decoded[0, 0]);
        var pixels = Assert.Single(result.Fidelity.Rows,
            row => row.Target == new SceneElementRef(SceneElementKind.Image, 0) && row.FeatureId == "pixels");
        Assert.Equal(ModelFidelityOutcome.Converted, pixels.Outcome);
        Assert.Equal("image.only-derived-output", pixels.ReasonCode);
        AssertResolvedAlpha(plan, result);
        Assert.Equal(original, source.Images[0].CopyContent());
        Assert.Equal(binding, source.Materials[0].Texture);
        Assert.Equal(2, source.Samplers.Count);
        Assert.Equal(UniformColor, source.Meshes[0].Primitives[0].Vertices[0].Color);
    }

    /// <summary>
    ///     A zero/zero blend drops its unsampled pixels with a dropped-image row rather than claiming a replacement
    ///     exists.
    /// </summary>
    [Fact]
    public void ZeroBlendDropsImageWithoutClaimingDerivedPixels()
    {
        var original = PngExporter.WritePngToMemory(1, 1, [31, 127, 223, 41]);
        var source = Document(SourceMaterial("zero-zero", textured: true), [Primitive("black", UniformColor)],
            original);
        var plan = Plan(source);

        var result = ModelGltfLowering.Apply(plan, ImageBudget, TestContext.Current.CancellationToken);

        Assert.Empty(result.Document.Images);
        Assert.Empty(result.Document.Samplers);
        var primitive = Assert.Single(Assert.Single(result.Document.Meshes).Primitives);
        AssertTransmission(result.Document.Materials[primitive.MaterialIndex!.Value], primitive, Vector3.Zero,
            Vector3.Zero);
        var pixels = Assert.Single(result.Fidelity.Rows,
            row => row.Target == new SceneElementRef(SceneElementKind.Image, 0) && row.FeatureId == "pixels");
        Assert.Equal(ModelFidelityOutcome.Dropped, pixels.Outcome);
        Assert.Equal("image.eliminated-by-blend", pixels.ReasonCode);
        AssertResolvedAlpha(plan, result);
        Assert.Equal(original, source.Images[0].CopyContent());
        Assert.NotNull(source.Materials[0].Texture);
    }

    /// <summary>A supported RGB pair does not bypass an independently enabled alpha test.</summary>
    [Fact]
    public void SimultaneousAlphaTestRemainsUnsupported()
    {
        var sourceMaterial = SourceMaterial("one-one");
        var tested = SceneMaterial.FromSource("tested", sourceMaterial.Source!,
            new SceneRenderState(sourceMaterial.RenderState!.Blend,
                new SceneAlphaTest(SceneCompareFunction.GreaterEqual, .5)));
        var source = Document(tested, [Primitive("tested", UniformColor)]);
        var writer = new ModelGlbWriter(ImageBudget);
        var plan = ModelGltfAdmission.Plan(source, new ModelGlbEnvironment(writer, ImageBudget),
            new ModelConvertOptions(), TestContext.Current.CancellationToken);

        Assert.False(plan.IsSupported);
        Assert.False(AlphaRow(plan.Fidelity).IsPending);
        Assert.Throws<NotSupportedException>(() =>
            ModelGltfLowering.Apply(plan, ImageBudget, TestContext.Current.CancellationToken));
        Assert.True(tested.RenderState!.AlphaTest!.Enabled);
        Assert.Same(tested, source.Materials[0]);
    }

    /// <summary>Checks the independently observable emission and RGB tint used by ordinary glTF transmission.</summary>
    private static void AssertTransmission(SceneMaterial material, ScenePrimitive primitive, Vector3 emission,
        Vector3 transmission)
    {
        Assert.False(material.Unlit);
        Assert.Equal(SceneLightingModel.MetallicRoughness, material.LightingModel);
        Assert.Equal(SceneAlphaMode.Opaque, material.AlphaMode);
        Assert.Equal(1, material.TransmissionFactor);
        Assert.Equal(1, material.IndexOfRefraction);
        Assert.Equal(0, material.MetallicFactor);
        Assert.Equal(0, material.RoughnessFactor);
        Assert.Equal(0, material.SpecularFactor);
        Assert.Null(material.Texture);
        Assert.Null(material.TransmissionTexture);
        Assert.Null(material.EmissiveTexture);
        Assert.Equal(emission, material.EmissiveFactor * material.EmissiveStrength);
        Assert.All(primitive.Vertices, vertex =>
            Assert.Equal(transmission, Rgb(material.BaseColor) * Rgb(vertex.Color) * material.TransmissionFactor));
    }

    /// <summary>Compares represented RGB against the source equation over multiple independent background colors.</summary>
    private static void AssertRgbEquation(SceneBlendState blend, Vector4 sampled, SceneMaterial material,
        ScenePrimitive primitive)
    {
        Vector4[] backgrounds = [Vector4.Zero, new(.25f, .5f, .75f, .125f), new(1, .125f, .5f, .75f)];
        var emission = material.EmissiveFactor * material.EmissiveStrength;
        var transmission = Rgb(material.BaseColor) * Rgb(primitive.Vertices[0].Color) * material.TransmissionFactor;
        foreach (var background in backgrounds)
        {
            Assert.Equal(Rgb(blend.Evaluate(sampled, background)), emission + transmission * Rgb(background));
        }
    }

    /// <summary>Requires stable planned identities and explicitly avoids claiming exact framebuffer-alpha equivalence.</summary>
    private static void AssertResolvedAlpha(ModelGlbPlan plan, ModelGltfLoweringResult result)
    {
        Assert.Equal(plan.Fidelity.Rows.Select(row => (row.Target, row.FeatureId)),
            result.Fidelity.Rows.Select(row => (row.Target, row.FeatureId)));
        Assert.Equal(0, result.Fidelity.PendingCount);
        var row = AlphaRow(result.Fidelity);
        Assert.False(row.IsPending);
        Assert.NotEqual(ModelFidelityOutcome.Exact, row.Outcome);
        var framebuffer = Assert.Single(result.Fidelity.Rows,
            value => value.Target == new SceneElementRef(SceneElementKind.Material, 0) &&
                     value.FeatureId == "render-state/framebuffer-alpha");
        Assert.Equal(ModelFidelityOutcome.Degraded, framebuffer.Outcome);
        Assert.Contains("alpha", framebuffer.Description, StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>Finds the fixed original-material alpha row, independent of output variant indices.</summary>
    private static ModelFidelityRow AlphaRow(ModelFidelityReport fidelity)
    {
        return Assert.Single(fidelity.Rows,
            row => row.Target == new SceneElementRef(SceneElementKind.Material, 0) &&
                   row.FeatureId == "material/alpha");
    }

    /// <summary>Admits the actual source-bound GLB writer plan without directly invoking its blend helper.</summary>
    private static ModelGlbPlan Plan(ModelDocument source)
    {
        var writer = new ModelGlbWriter(ImageBudget);
        var plan = ModelGltfAdmission.Plan(source, new ModelGlbEnvironment(writer, ImageBudget),
            new ModelConvertOptions(), TestContext.Current.CancellationToken);
        Assert.True(plan.IsSupported, string.Join(" ", plan.Limitations));
        return plan;
    }

    /// <summary>Creates exact source RGB and alpha equations with disabled alpha testing.</summary>
    private static SceneMaterial SourceMaterial(string family, bool unlit = true, bool textured = false,
        SceneTextureBinding? textureBinding = null)
    {
        var sourceColor = new SceneBlendTerm(Vector4.Zero, Vector4.One, SceneBlendInput.SourceColor);
        var sourceAlpha = new SceneBlendTerm(Vector4.Zero, Vector4.One, SceneBlendInput.SourceAlpha);
        var (source, destination) = family switch
        {
            "one-one" => (SceneBlendTerm.One, SceneBlendTerm.One),
            "zero-source-color" => (SceneBlendTerm.Zero, sourceColor),
            "source-color-source-color" => (sourceColor, sourceColor),
            "source-color-one" => (sourceColor, SceneBlendTerm.One),
            "source-alpha-one" => (sourceAlpha, SceneBlendTerm.One),
            "zero-one-minus-alpha" => (SceneBlendTerm.Zero,
                new SceneBlendTerm(Vector4.One, -Vector4.One, SceneBlendInput.SourceAlpha)),
            "zero-zero" => (SceneBlendTerm.Zero, SceneBlendTerm.Zero),
            _ => throw new ArgumentOutOfRangeException(nameof(family))
        };
        var colorEquation = new SceneBlendEquation(source, destination, clamp: false);
        var state = new SceneRenderState(new SceneBlendState(colorEquation, colorEquation),
            new SceneAlphaTest(SceneCompareFunction.Always, 0, enabled: false));
        var multiply =
            new SceneBlendEquation(new SceneBlendTerm(Vector4.Zero, Vector4.One, SceneBlendInput.DestinationColor),
                SceneBlendTerm.Zero);
        SceneTextureLayer[] layers = textured
            ?
            [
                new SceneTextureLayer(SceneTextureLayerRole.BaseColor, textureBinding ?? new SceneTextureBinding(0, 0),
                    SceneTextureSwizzle.Identity, multiply, multiply, Vector4.One, Vector4.One)
            ]
            : [];
        return SceneMaterial.FromSource("blend", new SceneMaterialSource(BaseFactor, unlit,
            SceneLightingModel.MetallicRoughness, layers), state);
    }

    /// <summary>Supplies a triangle with immutable linear floating-point colors and optional within-primitive variation.</summary>
    private static ScenePrimitive Primitive(string name, Vector4 color, bool varying = false)
    {
        return new ScenePrimitive(name,
        [
            new SceneVertex(Vector3.Zero, Vector3.UnitZ, color, Vector2.Zero),
            new SceneVertex(Vector3.UnitX, Vector3.UnitZ, varying ? new Vector4(1, .5f, .75f, .5f) : color,
                Vector2.UnitX),
            new SceneVertex(Vector3.UnitY, Vector3.UnitZ, color, Vector2.UnitY)
        ], [0, 1, 2], 0);
    }

    /// <summary>Creates a drawn source with explicit meter units and glTF basis so coordinate normalization is neutral.</summary>
    private static ModelDocument Document(SceneMaterial material, IReadOnlyList<ScenePrimitive> primitives,
        byte[]? png = null,
        SceneSampler[]? samplers = null)
    {
        return new ModelDocument("fixture", "blend preparation", [new SceneDefinition("scene", [0])],
            [new SceneNode("node", Matrix4x4.Identity, meshIndex: 0)], [new SceneMesh("mesh", primitives)], [material],
            png is null ? [] : [new SceneImage("base", png)],
            png is null ? [] : samplers ?? [new SceneSampler(SceneTextureWrap.Repeat, SceneTextureWrap.Repeat)],
            units: new SceneUnits(1, SceneValueProvenance.Authored),
            sourceBasis: new SceneSourceBasis(Vector3.UnitY, -Vector3.UnitZ, SceneHandedness.RightHanded,
                provenance: SceneValueProvenance.Authored));
    }

    /// <summary>Extracts RGB without giving framebuffer alpha an implied transmission interpretation.</summary>
    private static Vector3 Rgb(Vector4 value)
    {
        return new Vector3(value.X, value.Y, value.Z);
    }

    /// <summary>Names sampler one and preserves a nondefault outer UV index whose transform selects available UV0.</summary>
    private static SceneTextureBinding TransformedBinding()
    {
        return new SceneTextureBinding(0, 1)
        {
            TextureCoordinateSet = 17,
            Transform = new SceneTextureTransform(new Vector2(.25f, -.5f), new Vector2(2, .5f), .125f)
                { TextureCoordinateOverride = 0 }
        };
    }
}
