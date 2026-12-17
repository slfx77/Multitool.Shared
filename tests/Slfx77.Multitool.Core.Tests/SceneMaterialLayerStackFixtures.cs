// SPDX-License-Identifier: 0BSD

using System.Numerics;
using Slfx77.Multitool.Core.Models;

namespace Slfx77.Multitool.Core.Tests;

/// <summary>Builds small synthetic layer stacks, generated layers and documents for the layered-material tests.</summary>
internal static class SceneMaterialLayerStackFixtures
{
    /// <summary>The vertex color stream name a Starfield reader declares.</summary>
    internal const string ColorStream = "starfield.color";

    /// <summary>The vector attribute name a Brotherhood of Steel reader declares.</summary>
    internal const string NormalStream = "bos.env.normal";

    /// <summary>The per-vertex factor stream name a Brotherhood of Steel reader declares.</summary>
    internal const string FactorStream = "bos.vertex.cf";

    /// <summary>The Brotherhood of Steel per-vertex factor: the first three Cf components over 128.</summary>
    internal static readonly SceneVertexAttributeSelection Factor = new(FactorStream, 0, 3, 1f / 128);

    private static readonly byte[] OnePixelPng = Convert.FromBase64String(
        "iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAYAAAAfFcSJAAAADUlEQVQIHWP4z8DwHwAFgAI/ScLbtAAAAABJRU5ErkJggg==");

    /// <summary>A rule with fixed synthetic evidence.</summary>
    /// <param name="id">The rule identifier.</param>
    /// <param name="provenance">The provenance.</param>
    /// <returns>The rule.</returns>
    internal static SceneMaterialRule Rule(string id = "test.engine/model",
        SceneValueProvenance provenance = SceneValueProvenance.Assumed)
    {
        return new SceneMaterialRule(id, provenance, "synthetic fixture");
    }

    /// <summary>A texture sample on sampler 0.</summary>
    /// <param name="image">The image index.</param>
    /// <param name="swizzle">The swizzle; identity when omitted.</param>
    /// <param name="set">The texture-coordinate set.</param>
    /// <returns>The sample.</returns>
    internal static SceneMaterialLayerSample Texture(int image, SceneTextureSwizzle? swizzle = null, int set = 0)
    {
        return SceneMaterialLayerSample.Texture(new SceneTextureBinding(image, 0) { TextureCoordinateSet = set },
            swizzle ?? SceneTextureSwizzle.Identity);
    }

    /// <summary>A swizzle replicating one channel into every component.</summary>
    /// <param name="channel">The channel.</param>
    /// <returns>The swizzle.</returns>
    internal static SceneTextureSwizzle Select(SceneTextureChannel channel)
    {
        return new SceneTextureSwizzle(channel, channel, channel, channel);
    }

    /// <summary>A linear constant sample.</summary>
    /// <param name="x">X.</param>
    /// <param name="y">Y.</param>
    /// <param name="z">Z.</param>
    /// <param name="w">W.</param>
    /// <returns>The sample.</returns>
    internal static SceneMaterialLayerSample Linear(float x, float y = 0, float z = 0, float w = 1)
    {
        return SceneMaterialLayerSample.Constant(new Vector4(x, y, z, w), SceneColorSpace.Linear);
    }

    /// <summary>One input.</summary>
    /// <param name="role">The role.</param>
    /// <param name="sample">The sample.</param>
    /// <returns>The input.</returns>
    internal static SceneMaterialLayerInput Input(SceneMaterialLayerInputRole role, SceneMaterialLayerSample sample)
    {
        return new SceneMaterialLayerInput(role, sample);
    }

    /// <summary>A layer of the given inputs.</summary>
    /// <param name="inputs">The inputs.</param>
    /// <returns>The layer.</returns>
    internal static SceneMaterialLayer Layer(params SceneMaterialLayerInput[] inputs)
    {
        return new SceneMaterialLayer(inputs);
    }

    /// <summary>A layer whose base color is one linear constant.</summary>
    /// <param name="red">Red.</param>
    /// <param name="green">Green.</param>
    /// <param name="blue">Blue.</param>
    /// <param name="alpha">Alpha.</param>
    /// <returns>The layer.</returns>
    internal static SceneMaterialLayer ColorLayer(float red, float green, float blue, float alpha = 1)
    {
        return Layer(Input(SceneMaterialLayerInputRole.BaseColor, Linear(red, green, blue, alpha)));
    }

    /// <summary>A mask with no terms: its weight is the windowed intensity.</summary>
    /// <param name="intensity">The intensity.</param>
    /// <returns>The mask.</returns>
    internal static SceneMaterialLayerMask Maskless(float intensity = 1)
    {
        return new SceneMaterialLayerMask(intensity, SceneMaterialLayerMaskRemap.Identity);
    }

    /// <summary>One channel operation.</summary>
    /// <param name="channel">The channel.</param>
    /// <param name="operation">The operator.</param>
    /// <param name="scale">The Multiply scale.</param>
    /// <param name="clamp">Whether the result is clamped.</param>
    /// <returns>The channel operation.</returns>
    internal static SceneMaterialLayerChannelBlend Channel(SceneMaterialLayerChannel channel,
        SceneMaterialLayerBlendOperation operation = SceneMaterialLayerBlendOperation.Lerp, float scale = 1,
        bool clamp = false)
    {
        return new SceneMaterialLayerChannelBlend(channel, operation, scale, clamp);
    }

    /// <summary>A blend with a fixed rule.</summary>
    /// <param name="layer">The mixed layer.</param>
    /// <param name="mask">The weight.</param>
    /// <param name="channels">The channel operations.</param>
    /// <returns>The blend.</returns>
    internal static SceneMaterialLayerBlend Blend(int layer, SceneMaterialLayerMask mask,
        params SceneMaterialLayerChannelBlend[] channels)
    {
        return new SceneMaterialLayerBlend(layer, mask, channels, Rule("test.engine.blender/Linear"));
    }

    /// <summary>A stack with a fixed evaluation rule.</summary>
    /// <param name="layers">The layers.</param>
    /// <param name="blends">The blends.</param>
    /// <returns>The stack.</returns>
    internal static SceneMaterialLayerStack Stack(IEnumerable<SceneMaterialLayer> layers,
        params SceneMaterialLayerBlend[] blends)
    {
        return new SceneMaterialLayerStack(layers, blends, Rule());
    }

    /// <summary>A lit source whose surface is the stack and whose factors are undeclared.</summary>
    /// <param name="stack">The stack.</param>
    /// <returns>The source.</returns>
    internal static SceneMaterialSource Source(SceneMaterialLayerStack stack)
    {
        return new SceneMaterialSource(Vector4.One, false, SceneLightingModel.MetallicRoughness)
        {
            LayerStack = stack
        };
    }

    /// <summary>Exact opaque state: blending and alpha testing declared disabled.</summary>
    /// <returns>The render state.</returns>
    internal static SceneRenderState OpaqueState()
    {
        var equation = new SceneBlendEquation(SceneBlendTerm.One, SceneBlendTerm.Zero);
        return new SceneRenderState(new SceneBlendState(equation, equation, false),
            new SceneAlphaTest(SceneCompareFunction.Always, 0, enabled: false));
    }

    /// <summary>Exact mask state: blending disabled and an alpha test at one half.</summary>
    /// <returns>The render state.</returns>
    internal static SceneRenderState MaskState()
    {
        var equation = new SceneBlendEquation(SceneBlendTerm.One, SceneBlendTerm.Zero);
        return new SceneRenderState(new SceneBlendState(equation, equation, false),
            new SceneAlphaTest(SceneCompareFunction.GreaterEqual, 0.5));
    }

    /// <summary>A material derived from its source by Shared's summary.</summary>
    /// <param name="source">The source.</param>
    /// <param name="state">The render state; exact opaque when omitted.</param>
    /// <returns>The material.</returns>
    internal static SceneMaterial Material(SceneMaterialSource source, SceneRenderState? state = null)
    {
        return SceneMaterial.FromSource("layered", source, state ?? OpaqueState());
    }

    /// <summary>A normalized UInt8 color stream over three vertices.</summary>
    /// <param name="components">The component count.</param>
    /// <param name="name">The stream name.</param>
    /// <returns>The stream.</returns>
    internal static SceneAttributeStream ColorStreamOf(int components, string name = ColorStream)
    {
        var bytes = Enumerable.Repeat((byte)128, 3 * components).ToArray();
        return new SceneAttributeStream(name, "COLOR", SceneAttributeDomain.Vertex, SceneAttributeComponentType.UInt8,
            components, 3, bytes, true);
    }

    /// <summary>A Float32 stream over three vertices with every component zero.</summary>
    /// <param name="name">The stream name.</param>
    /// <param name="components">The component count.</param>
    /// <returns>The stream.</returns>
    internal static SceneAttributeStream FloatStreamOf(string name, int components)
    {
        return new SceneAttributeStream(name, "VECTOR", SceneAttributeDomain.Vertex,
            SceneAttributeComponentType.Float32, components, 3, new byte[3 * components * 4]);
    }

    /// <summary>One triangle using the given material, with optional UV1 and attribute streams.</summary>
    /// <param name="name">The primitive name.</param>
    /// <param name="material">The material index.</param>
    /// <param name="secondSet">Whether the primitive carries UV1.</param>
    /// <param name="attributes">The attribute streams.</param>
    /// <param name="faces">An optional face list, needed by Face-domain streams.</param>
    /// <returns>The primitive.</returns>
    internal static ScenePrimitive Triangle(string name, int material, bool secondSet,
        IEnumerable<SceneAttributeStream> attributes, SceneFaceList? faces = null)
    {
        SceneVertex[] vertices =
        [
            new(Vector3.Zero, Vector3.UnitZ, Vector4.One, Vector2.Zero),
            new(Vector3.UnitX, Vector3.UnitZ, Vector4.One, Vector2.UnitX),
            new(Vector3.UnitY, Vector3.UnitZ, Vector4.One, Vector2.UnitY)
        ];
        return new ScenePrimitive(name, vertices, [0, 1, 2], material,
            additionalTextureCoordinates: secondSet
                ? [new SceneTextureCoordinates([Vector2.Zero, Vector2.UnitX, Vector2.UnitY])]
                : null)
        {
            Attributes = attributes.ToArray(),
            Faces = faces
        };
    }

    /// <summary>A document of one triangle using material 0, three images and one sampler.</summary>
    /// <param name="material">The material.</param>
    /// <param name="secondSet">Whether the triangle carries UV1.</param>
    /// <param name="attributes">The attribute streams; a four-component color stream when omitted.</param>
    /// <param name="animations">Optional animation clips.</param>
    /// <returns>The document.</returns>
    internal static ModelDocument Document(SceneMaterial material, bool secondSet = true,
        IEnumerable<SceneAttributeStream>? attributes = null, IEnumerable<SceneAnimation>? animations = null)
    {
        return Document([material], [Triangle("triangle", 0, secondSet, attributes ?? [ColorStreamOf(4)])],
            animations);
    }

    /// <summary>A document of the given materials and primitives, one mesh, three images and one sampler.</summary>
    /// <param name="materials">The materials.</param>
    /// <param name="primitives">The primitives.</param>
    /// <param name="animations">Optional animation clips.</param>
    /// <returns>The document.</returns>
    internal static ModelDocument Document(IEnumerable<SceneMaterial> materials, IEnumerable<ScenePrimitive> primitives,
        IEnumerable<SceneAnimation>? animations = null)
    {
        return new ModelDocument("fixture", "layered material", [new SceneDefinition("scene", [0])],
            [new SceneNode("mesh", Matrix4x4.Identity, meshIndex: 0)], [new SceneMesh("mesh", primitives)],
            materials,
            [new SceneImage("a", OnePixelPng), new SceneImage("b", OnePixelPng), new SceneImage("c", OnePixelPng)],
            [new SceneSampler(SceneTextureWrap.Repeat, SceneTextureWrap.Repeat)], animations);
    }

    /// <summary>The Brotherhood of Steel PS2 reflection generator of the V-ENV binding brief.</summary>
    /// <returns>The generator.</returns>
    internal static SceneTextureCoordinateGenerator BosPs2Generator()
    {
        return new SceneTextureCoordinateGenerator(SceneTextureCoordinateGeneratorKind.ViewSphereScreen, NormalStream,
            new Vector2(192, 192), 0.375f, new Vector2(0.07f, 0.07f), new Vector2(1024, 477.8667f),
            new Vector2(128, 128), SceneTextureCoordinateInterpolation.ScreenLinear,
            Rule("bmt.bos.world.env/ps2", SceneValueProvenance.ReverseEngineered));
    }

    /// <summary>
    ///     The Brotherhood of Steel reflection layer: Environment role, color = source times destination alpha plus
    ///     destination with a clamp, alpha = destination, the given generator and vertex factor, and the sample clamp
    ///     that saturates the modulated env color before the add as the game does, Ce = min(255, floor(Te Cf / 128))
    ///     (V-ENV binding brief).
    /// </summary>
    /// <param name="generator">The coordinate generator, or null.</param>
    /// <param name="factor">The vertex factor, or null.</param>
    /// <param name="binding">The binding; image 2 on set 0 when omitted.</param>
    /// <returns>The layer.</returns>
    internal static SceneTextureLayer EnvironmentLayer(SceneTextureCoordinateGenerator? generator,
        SceneVertexAttributeSelection? factor, SceneTextureBinding? binding = null)
    {
        var add = new SceneBlendEquation(
            new SceneBlendTerm(Vector4.Zero, Vector4.One, SceneBlendInput.DestinationAlpha),
            SceneBlendTerm.One);
        var keep = new SceneBlendEquation(SceneBlendTerm.Zero, SceneBlendTerm.One, clamp: false);
        return new SceneTextureLayer(SceneTextureLayerRole.Environment, binding ?? new SceneTextureBinding(2, 0),
            new SceneTextureSwizzle(SceneTextureChannel.Red, SceneTextureChannel.Green, SceneTextureChannel.Blue,
                SceneTextureChannel.One), add, keep, Vector4.One, Vector4.One, false, generator, factor, true);
    }

    /// <summary>A base color layer multiplying its sample by the accumulation, as the projection admits.</summary>
    /// <param name="binding">The binding.</param>
    /// <returns>The layer.</returns>
    internal static SceneTextureLayer BaseLayer(SceneTextureBinding binding)
    {
        var modulate = new SceneBlendEquation(
            new SceneBlendTerm(Vector4.Zero, Vector4.One, SceneBlendInput.DestinationColor), SceneBlendTerm.Zero,
            clamp: false);
        return new SceneTextureLayer(SceneTextureLayerRole.BaseColor, binding, SceneTextureSwizzle.Identity, modulate,
            modulate, Vector4.One, Vector4.One);
    }

    /// <summary>
    ///     A generator declaring every member with a non-default value: the PS2 constants, perspective-correct
    ///     interpolation and a static average with its rule.
    /// </summary>
    /// <returns>The generator.</returns>
    internal static SceneTextureCoordinateGenerator PopulatedGenerator()
    {
        return new SceneTextureCoordinateGenerator(SceneTextureCoordinateGeneratorKind.ViewSphereScreen, NormalStream,
            new Vector2(192, 192), 0.375f, new Vector2(0.07f, 0.07f), new Vector2(1024, 477.8667f),
            new Vector2(128, 128), SceneTextureCoordinateInterpolation.PerspectiveCorrect,
            Rule("bmt.bos.world.env/ps2", SceneValueProvenance.ReverseEngineered))
        {
            StaticAverageSample = new Vector3(0.25f, 0.5f, 0.75f),
            StaticAverageRule = Rule("test.static-average/uniform-sphere")
        };
    }

    /// <summary>
    ///     A valid stack declaring every member with a non-default value somewhere: a tinted base layer with a signed
    ///     normal on UV1 and a masked emissive constant, a cover layer mixed by a shifted, saturating, detailed mask
    ///     through Multiply, NormalReoriented and SplitBurnDodge, shifted coverage and an untyped feature.
    /// </summary>
    /// <returns>The stack; its bindings use images 0 to 2, sampler 0 and coordinate sets 0 and 1.</returns>
    internal static SceneMaterialLayerStack PopulatedStack()
    {
        var parameter = new SceneMaterialSourceParameter("intensity", 0.75, SceneValueProvenance.Authored);
        var emissiveMask = new SceneMaterialLayerMask(0.75f, new SceneMaterialLayerMaskRemap(-0.25f, 1))
        {
            Texture = Texture(2, Select(SceneTextureChannel.Red)),
            Rule = Rule("test.engine.blender/ColorEmissiveMask", SceneValueProvenance.ReverseEngineered),
            SourceParameters = [parameter]
        };
        var tint = new SceneMaterialLayerTint(new Vector4(1, 0.5f, 0.25f, 0.5f), SceneMaterialLayerTintOperation.Lerp,
            new SceneVertexAttributeSelection(ColorStream, 0, 4) { DecodeSrgb = true });
        var baseLayer = new SceneMaterialLayer(
        [
            Input(SceneMaterialLayerInputRole.BaseColor, Texture(0)) with { SourceSlot = 0 },
            Input(SceneMaterialLayerInputRole.Normal, Texture(1, set: 1)) with
            {
                NormalEncoding = SceneNormalEncoding.SignedXyReconstructZ,
                SourceSlot = 1
            },
            Input(SceneMaterialLayerInputRole.Emissive,
                    SceneMaterialLayerSample.Constant(new Vector4(1, 0.5f, 0.25f, 1), SceneColorSpace.Srgb)) with
                {
                    Mask = emissiveMask
                }
        ], tint, "base")
        {
            NormalScale = -2
        };
        var coverLayer = new SceneMaterialLayer(
        [
            Input(SceneMaterialLayerInputRole.BaseColor, Linear(0.25f, 0.5f, 0.75f)),
            Input(SceneMaterialLayerInputRole.Opacity, Texture(2, Select(SceneTextureChannel.Alpha))),
            Input(SceneMaterialLayerInputRole.Roughness, Linear(0.625f))
        ], label: "cover");
        var mask = new SceneMaterialLayerMask(1.5f, new SceneMaterialLayerMaskRemap(0.25f, 0.5f))
        {
            Texture = Texture(2, Select(SceneTextureChannel.Red)),
            Vertex = new SceneVertexAttributeSelection(ColorStream, 3, 1),
            Detail = Texture(1, Select(SceneTextureChannel.Green), 1),
            VertexShift = new SceneMaterialLayerMaskRemap(0.125f, 0.75f),
            Saturate = true
        };
        var blend = new SceneMaterialLayerBlend(1, mask,
        [
            Channel(SceneMaterialLayerChannel.BaseColor, SceneMaterialLayerBlendOperation.Multiply, 2, true),
            Channel(SceneMaterialLayerChannel.Normal, SceneMaterialLayerBlendOperation.NormalReoriented),
            Channel(SceneMaterialLayerChannel.Roughness, SceneMaterialLayerBlendOperation.SplitBurnDodge)
        ], Rule("test.engine.blender/PositionContrast", SceneValueProvenance.ReverseEngineered), [parameter]);
        var opacity = new SceneMaterialLayerOpacity(1, Rule("test.engine.alpha/PositionContrast"), [parameter])
        {
            Vertex = new SceneVertexAttributeSelection(null, 3, 1),
            Remap = new SceneMaterialLayerMaskRemap(0.5f, 0.25f),
            VertexShift = new SceneMaterialLayerMaskRemap(0.25f, 0.5f)
        };
        return new SceneMaterialLayerStack([baseLayer, coverLayer], [blend], Rule("test.engine/2LayerStandard"),
            opacity, [new SceneMaterialSummaryIssue("decal", "A decal the reader does not type.")]);
    }

    /// <summary>
    ///     A source declaring every member with a non-default value: every factor, an ordinary and a generated,
    ///     factored, clamped texture layer and <see cref="PopulatedStack" />. Scene validation rejects it, since it
    ///     declares both a texture program and a stack; it exercises copies, not documents.
    /// </summary>
    /// <returns>The source.</returns>
    internal static SceneMaterialSource PopulatedSource()
    {
        var modulate = new SceneBlendEquation(
            new SceneBlendTerm(Vector4.Zero, Vector4.One, SceneBlendInput.DestinationColor), SceneBlendTerm.Zero,
            clamp: false);
        var detail = new SceneTextureLayer(SceneTextureLayerRole.Detail,
            new SceneTextureBinding(1, 0)
            {
                TextureCoordinateSet = 1,
                Transform = new SceneTextureTransform(new Vector2(0.25f, 0.5f), new Vector2(2, -1), 0.125f)
            },
            new SceneTextureSwizzle(SceneTextureChannel.Green, SceneTextureChannel.Green, SceneTextureChannel.Green,
                SceneTextureChannel.One), modulate, modulate, new Vector4(2, 2, 2, 1), new Vector4(0.5f, 0.5f, 0.5f, 1),
            true);
        return new SceneMaterialSource(new Vector4(0.5f, 0.25f, 0.75f, 0.5f), true, SceneLightingModel.Phong,
            [detail, EnvironmentLayer(PopulatedGenerator(), Factor)], new Vector3(0.125f, 0.25f, 0.375f),
            new Vector3(0.5f, 0.625f, 0.75f), 12, new Vector3(0.875f, 0.5f, 0.25f), 3, 1.25f, 0.25f, 0.75f, 0.5f, -2,
            0.625f, new SceneNormalGreenConvention(SceneNormalGreen.Down, SceneValueProvenance.Authored, "fixture"),
            new SceneMaterialPreparationRequirement("fixture.preparation", "A synthetic unresolved requirement."),
            0.125f, 0.375f, 0.875f, -0.5f)
        {
            LayerStack = PopulatedStack()
        };
    }

    /// <summary>
    ///     A valid document of two triangles carrying the color, vector and factor streams: material 0 is
    ///     <see cref="PopulatedStack" /> and material 1 a texture program of a base layer and the generated, factored,
    ///     clamped reflection layer of <see cref="PopulatedGenerator" />.
    /// </summary>
    /// <returns>The document.</returns>
    internal static ModelDocument LayeredDocument()
    {
        var stacked = Material(Source(PopulatedStack()));
        var program = Material(new SceneMaterialSource(Vector4.One, false, SceneLightingModel.MetallicRoughness,
            [BaseLayer(new SceneTextureBinding(0, 0)), EnvironmentLayer(PopulatedGenerator(), Factor)]));
        SceneAttributeStream[] attributes =
            [ColorStreamOf(4), FloatStreamOf(NormalStream, 3), FloatStreamOf(FactorStream, 3)];
        return Document([stacked, program],
            [Triangle("stacked", 0, true, attributes), Triangle("program", 1, true, attributes)]);
    }
}
