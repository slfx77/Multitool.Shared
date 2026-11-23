using System.Numerics;
using SharpGLTF.Schema2;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Media.Models;
using Xunit;

namespace Slfx77.Multitool.Media.Tests;

/// <summary>Checks that every optional material map reaches its own glTF channel and nothing else changes.</summary>
/// <remarks>
///     <para>
///         Ten retail SpeedTree materials declined export on <em>"maps beyond diffuse"</em> because the shared
///         model could hold only a base color. These cases cover the four bindings that closed that gap —
///         normal, metallic-roughness, specular and occlusion — which are exactly the channels the native
///         writers already emit, so carrying them is transport rather than interpretation.
///     </para>
///     <para>
///         Five channels with one shared image would be indistinguishable if each were asserted only to have
///         <em>a</em> texture, so every channel here is bound through its own sampler with a distinct wrap and
///         filter pair. A builder that routed the normal image into the occlusion channel would still produce
///         a valid document and would still pass a weaker assertion; it fails these.
///     </para>
///     <para>
///         The last two cases are the other half of the claim: a document that sets none of these bindings must
///         emit precisely what it emitted before, and a surface that cannot light them must be refused rather
///         than silently stripped.
///     </para>
/// </remarks>
public sealed class SceneMaterialMapsTests
{
    private const int BaseColorSampler = 0;
    private const int NormalSampler = 1;
    private const int LightingSampler = 2;
    private const int SpecularSampler = 3;
    private const int OcclusionSampler = 4;

    /// <summary>Decodes the fixed one-pixel PNG literal shared by all map occurrences in the material fixture.</summary>
    /// <returns>A newly allocated copy of the encoded PNG bytes.</returns>
    private static byte[] Png()
    {
        return Convert.FromBase64String(
            "iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAYAAAAfFcSJAAAADUlEQVQIHWP4z8DwHwAFgAI/ScLbtAAAAABJRU5ErkJggg==");
    }

    /// <summary>Five samplers whose wrap and filter pairs are all different, so a crossed binding is visible.</summary>
    private static SceneSampler[] Samplers()
    {
        return
        [
            new SceneSampler(SceneTextureWrap.Repeat, SceneTextureWrap.Repeat, SceneTextureFilter.Nearest,
                SceneTextureFilter.Nearest),
            new SceneSampler(SceneTextureWrap.ClampToEdge, SceneTextureWrap.Repeat, SceneTextureFilter.Linear,
                SceneTextureFilter.Nearest),
            new SceneSampler(SceneTextureWrap.Repeat, SceneTextureWrap.ClampToEdge, SceneTextureFilter.Nearest,
                SceneTextureFilter.Linear),
            new SceneSampler(SceneTextureWrap.MirroredRepeat, SceneTextureWrap.Repeat, SceneTextureFilter.Linear,
                SceneTextureFilter.Linear),
            new SceneSampler(SceneTextureWrap.Repeat, SceneTextureWrap.MirroredRepeat, SceneTextureFilter.Nearest,
                SceneTextureFilter.Nearest)
        ];
    }

    /// <summary>
    ///     Creates one indexed triangle with the supplied material, one encoded image and five deliberately distinct
    ///     samplers.
    /// </summary>
    /// <param name="material">The material under test, including invalid bindings used by refusal assertions.</param>
    /// <returns>The unvalidated scene fixture with fixed geometry and resource domains.</returns>
    private static ModelDocument Document(SceneMaterial material)
    {
        var vertices = new SceneVertex[]
        {
            new(Vector3.Zero, Vector3.UnitZ, Vector4.One, Vector2.Zero),
            new(Vector3.UnitX, Vector3.UnitZ, Vector4.One, Vector2.UnitX),
            new(Vector3.UnitY, Vector3.UnitZ, Vector4.One, Vector2.UnitY)
        };
        return new ModelDocument("maps", "surface",
            [new SceneDefinition("only", [0])],
            [new SceneNode("only", Matrix4x4.Identity, meshIndex: 0)],
            [new SceneMesh("only", [new ScenePrimitive("draw", vertices, [0, 1, 2], 0)])],
            [material], [new SceneImage("shared", Png())], Samplers());
    }

    /// <summary>
    ///     A Lambert surface carrying normal, metallic-roughness, specular and occlusion maps through independent
    ///     samplers.
    /// </summary>
    private static SceneMaterial FullyMapped()
    {
        return new SceneMaterial("lit", Vector4.One, new SceneTextureBinding(0, BaseColorSampler), unlit: false)
        {
            NormalTexture = new SceneTextureBinding(0, NormalSampler),
            NormalScale = 0.75f,
            MetallicRoughnessTexture = new SceneTextureBinding(0, LightingSampler),
            MetallicFactor = 0.25f,
            RoughnessFactor = 0.5f,
            SpecularTexture = new SceneTextureBinding(0, SpecularSampler),
            SpecularFactor = 0.125f,
            OcclusionTexture = new SceneTextureBinding(0, OcclusionSampler),
            OcclusionStrength = 0.625f
        };
    }

    /// <summary>
    ///     Validates the source, exports it through the viewer glTF route and reparses the encoded GLB for independent
    ///     channel inspection.
    /// </summary>
    /// <param name="source">The source document retained unchanged by this helper.</param>
    /// <returns>The reparsed glTF model; validation and export failures propagate under the active test token.</returns>
    private static ModelRoot RoundTrip(ModelDocument source)
    {
        SceneValidation.Validate(source, TestContext.Current.CancellationToken);
        var graph = SceneGltfBuilder.Build(source, GltfExportIntent.Viewer, TestContext.Current.CancellationToken);
        return ModelRoot.ParseGLB(GltfExporter.Encode(graph, TestContext.Current.CancellationToken));
    }

    /// <summary>Resolves a required named channel from the first reparsed material.</summary>
    /// <param name="model">The exported glTF model inspected by the test.</param>
    /// <param name="name">The exact glTF channel name expected to exist.</param>
    /// <returns>The channel value; a missing material or channel fails rather than substituting defaults.</returns>
    private static MaterialChannel Channel(ModelRoot model, string name)
    {
        return model.LogicalMaterials[0].FindChannel(name)!.Value;
    }

    /// <summary>Checks distinct wrap/filter checkpoints on all five exported channels to expose crossed source bindings.</summary>
    [Fact]
    public void EveryMapReachesItsOwnChannelThroughItsOwnSampler()
    {
        // One image and five samplers: the sampler is what identifies which binding arrived where, so a
        // builder that sent the normal binding to the occlusion channel fails here rather than passing.
        var model = RoundTrip(Document(FullyMapped()));

        Assert.Equal(TextureInterpolationFilter.NEAREST, Channel(model, "BaseColor").TextureSampler!.MagFilter);
        Assert.Equal(TextureWrapMode.CLAMP_TO_EDGE, Channel(model, "Normal").TextureSampler!.WrapS);
        Assert.Equal(TextureWrapMode.CLAMP_TO_EDGE, Channel(model, "MetallicRoughness").TextureSampler!.WrapT);
        Assert.Equal(TextureWrapMode.MIRRORED_REPEAT, Channel(model, "SpecularFactor").TextureSampler!.WrapS);
        Assert.Equal(TextureWrapMode.MIRRORED_REPEAT, Channel(model, "Occlusion").TextureSampler!.WrapT);
    }

    /// <summary>Requires five nonnull, distinct exported samplers so channels cannot pass by accidentally sharing one binding.</summary>
    [Fact]
    public void TheFiveChannelsAreBoundToFiveDistinctSamplers()
    {
        // The previous case would also pass if two channels happened to share a sampler that satisfied both
        // assertions. Requiring all five to be distinct removes that escape.
        var model = RoundTrip(Document(FullyMapped()));
        var samplers = new[] { "BaseColor", "Normal", "MetallicRoughness", "SpecularFactor", "Occlusion" }
            .Select(name => Channel(model, name).TextureSampler).ToArray();

        Assert.Equal(5, samplers.Distinct().Count());
        Assert.All(samplers, sampler => Assert.NotNull(sampler));
    }

    /// <summary>
    ///     Checks the five distinct normal, metallic, roughness, specular and occlusion factors in their exported
    ///     channels.
    /// </summary>
    [Fact]
    public void EveryScalarFactorReachesItsOwnChannel()
    {
        // Five floats, all distinct, so transposing any pair is a failure rather than a coincidence.
        var model = RoundTrip(Document(FullyMapped()));

        Assert.Equal(0.75f, Channel(model, "Normal").GetFactor("NormalScale"));
        Assert.Equal(0.25f, Channel(model, "MetallicRoughness").GetFactor("MetallicFactor"));
        Assert.Equal(0.5f, Channel(model, "MetallicRoughness").GetFactor("RoughnessFactor"));
        Assert.Equal(0.125f, Channel(model, "SpecularFactor").GetFactor("SpecularFactor"));
        Assert.Equal(0.625f, Channel(model, "Occlusion").GetFactor("OcclusionStrength"));
    }

    /// <summary>
    ///     Requires one logical image and the same image object in every channel despite the five independent sampler
    ///     bindings.
    /// </summary>
    [Fact]
    public void AllFiveImagesShareOneEncodedPayload()
    {
        // Carrying five bindings must not duplicate the image five times; the document declared exactly one.
        var model = RoundTrip(Document(FullyMapped()));

        Assert.Single(model.LogicalImages);
        Assert.All(new[] { "BaseColor", "Normal", "MetallicRoughness", "SpecularFactor", "Occlusion" },
            name => Assert.Same(model.LogicalImages[0], Channel(model, name).Texture!.PrimaryImage));
    }

    /// <summary>Checks specular-extension presence with its map and absence from the normal-only Lambert control.</summary>
    [Fact]
    public void SpecularIsDeclaredOnlyWhenASpecularMapIsCarried()
    {
        // Existing Lambert adapters declare the specular extension only when they supply its map.
        var withSpecular = RoundTrip(Document(FullyMapped()));
        var withoutSpecular = RoundTrip(Document(
            new SceneMaterial("lit", Vector4.One, new SceneTextureBinding(0, BaseColorSampler), unlit: false)
            {
                NormalTexture = new SceneTextureBinding(0, NormalSampler)
            }));

        Assert.Contains("KHR_materials_specular", withSpecular.ExtensionsUsed);
        Assert.DoesNotContain("KHR_materials_specular", withoutSpecular.ExtensionsUsed);
        Assert.NotNull(Channel(withoutSpecular, "Normal").Texture);
    }

    /// <summary>
    ///     Checks a base-only lit material keeps absent optional textures, black emission, no extensions and
    ///     dielectric/rough factors.
    /// </summary>
    [Fact]
    public void AMaterialThatSetsNoNewMapEmitsWhatItAlwaysDid()
    {
        // The compatibility half. A lit material with only a base color must still carry no normal, occlusion
        // or specular texture, and must keep the fully dielectric, fully rough factors this builder has
        // always written, so existing documents are byte-for-byte unaffected by the new bindings.
        var model = RoundTrip(Document(
            new SceneMaterial("lit", Vector4.One, new SceneTextureBinding(0, BaseColorSampler), unlit: false)));

        Assert.Null(Channel(model, "Normal").Texture);
        Assert.Null(Channel(model, "Occlusion").Texture);
        Assert.Null(Channel(model, "MetallicRoughness").Texture);
        Assert.Null(Channel(model, "Emissive").Texture);
        Assert.Equal(new Vector4(0, 0, 0, 1), Channel(model, "Emissive").Color);
        Assert.Empty(model.ExtensionsUsed);
        Assert.Equal(0f, Channel(model, "MetallicRoughness").GetFactor("MetallicFactor"));
        Assert.Equal(1f, Channel(model, "MetallicRoughness").GetFactor("RoughnessFactor"));
    }

    /// <summary>Encoded GLB retains linear emission, the exact non-base sampler and one shared encoded image.</summary>
    /// <param name="lightingModel">The explicit source lighting model, without inference from factors.</param>
    [Theory]
    [InlineData(SceneLightingModel.Lambert)]
    [InlineData(SceneLightingModel.MetallicRoughness)]
    public void EmissionReachesItsOwnChannelAndSampler(SceneLightingModel lightingModel)
    {
        var material = new SceneMaterial("emissive", Vector4.One, new SceneTextureBinding(0, BaseColorSampler),
            unlit: false)
        {
            LightingModel = lightingModel,
            EmissiveTexture = new SceneTextureBinding(0, OcclusionSampler),
            EmissiveFactor = new Vector3(0.25f, 0.5f, 0.75f)
        };
        var model = RoundTrip(Document(material));
        var emissive = Channel(model, "Emissive");
        Assert.Equal(new Vector4(0.25f, 0.5f, 0.75f, 1), emissive.Color);
        Assert.Equal(TextureWrapMode.MIRRORED_REPEAT, emissive.TextureSampler!.WrapT);
        Assert.NotSame(Channel(model, "BaseColor").TextureSampler, emissive.TextureSampler);
        Assert.Same(Assert.Single(model.LogicalImages), emissive.Texture!.PrimaryImage);
        Assert.DoesNotContain("KHR_materials_emissive_strength", model.ExtensionsUsed);
    }

    /// <summary>Scalar emission survives without introducing a texture or replacing the source's other factors.</summary>
    [Fact]
    public void EmissionWithoutTexturePreservesItsFactor()
    {
        var material = new SceneMaterial("emissive", Vector4.One, unlit: false)
        {
            LightingModel = SceneLightingModel.MetallicRoughness,
            MetallicFactor = 0.125f,
            RoughnessFactor = 0.625f,
            EmissiveFactor = new Vector3(0.25f, 0.5f, 0.75f)
        };
        var model = RoundTrip(Document(material));
        Assert.Equal(new Vector4(material.EmissiveFactor, 1), Channel(model, "Emissive").Color);
        Assert.Null(Channel(model, "Emissive").Texture);
        Assert.Equal(material.MetallicFactor, Channel(model, "MetallicRoughness").GetFactor("MetallicFactor"));
        Assert.Equal(material.RoughnessFactor, Channel(model, "MetallicRoughness").GetFactor("RoughnessFactor"));
    }

    /// <summary>Inactive emission retains its authored binding instead of silently removing a source texture.</summary>
    [Fact]
    public void ZeroEmissionFactorRetainsItsTexture()
    {
        var material = new SceneMaterial("emissive", Vector4.One, unlit: false)
            { EmissiveTexture = new SceneTextureBinding(0, OcclusionSampler) };
        var emissive = Channel(RoundTrip(Document(material)), "Emissive");
        Assert.NotNull(emissive.Texture);
        Assert.Equal(new Vector4(0, 0, 0, 1), emissive.Color);
    }

    /// <summary>Explicit PBR retains a scalar-only specular extension while the existing Lambert export stays unchanged.</summary>
    [Fact]
    public void ExplicitPbrPreservesSpecularFactorWithoutTexture()
    {
        var pbr = RoundTrip(Document(new SceneMaterial("pbr", Vector4.One, unlit: false)
            { LightingModel = SceneLightingModel.MetallicRoughness, SpecularFactor = 0.25f }));
        Assert.Contains("KHR_materials_specular", pbr.ExtensionsUsed);
        Assert.Equal(0.25f, Channel(pbr, "SpecularFactor").GetFactor("SpecularFactor"));
        Assert.Null(Channel(pbr, "SpecularFactor").Texture);

        var lambert = RoundTrip(Document(new SceneMaterial("lambert", Vector4.One, unlit: false)
            { SpecularFactor = 0.25f }));
        Assert.DoesNotContain("KHR_materials_specular", lambert.ExtensionsUsed);
    }

    /// <summary>Builds a lit material carrying exactly one optional binding, in the named slot.</summary>
    private static SceneMaterial Bind(string slot, SceneTextureBinding binding)
    {
        var texture = new SceneTextureBinding(0, BaseColorSampler);
        return slot switch
        {
            "normal" => new SceneMaterial("lit", Vector4.One, texture, unlit: false) { NormalTexture = binding },
            "lighting" => new SceneMaterial("lit", Vector4.One, texture, unlit: false)
                { MetallicRoughnessTexture = binding },
            "specular" => new SceneMaterial("lit", Vector4.One, texture, unlit: false) { SpecularTexture = binding },
            "occlusion" => new SceneMaterial("lit", Vector4.One, texture, unlit: false) { OcclusionTexture = binding },
            "emissive" => new SceneMaterial("lit", Vector4.One, texture, unlit: false) { EmissiveTexture = binding },
            _ => throw new ArgumentOutOfRangeException(nameof(slot), slot, "Unknown binding slot.")
        };
    }

    /// <summary>Requires InvalidDataException when the selected optional map references an image outside the document.</summary>
    /// <param name="slot">The independently checked normal, lighting, specular, occlusion or emissive binding.</param>
    [Theory]
    [InlineData("normal")]
    [InlineData("lighting")]
    [InlineData("specular")]
    [InlineData("occlusion")]
    [InlineData("emissive")]
    public void EveryOptionalBindingIsRangeCheckedAgainstTheDocument(string slot)
    {
        // Each binding needs its own check. Dropping any single one of them leaves an index that reaches past
        // the image array, which is a corrupt document rather than a declined one. Each slot is covered independently.
        var material = Bind(slot, new SceneTextureBinding(9, BaseColorSampler));

        Assert.Throws<InvalidDataException>(() =>
            SceneValidation.Validate(Document(material), TestContext.Current.CancellationToken));
    }

    /// <summary>Requires InvalidDataException when the selected optional map references a sampler outside the document.</summary>
    /// <param name="slot">The independently checked optional material binding.</param>
    [Theory]
    [InlineData("normal")]
    [InlineData("lighting")]
    [InlineData("specular")]
    [InlineData("occlusion")]
    [InlineData("emissive")]
    public void EveryOptionalBindingIsRangeCheckedAgainstTheSamplers(string slot)
    {
        var material = Bind(slot, new SceneTextureBinding(0, 9));

        Assert.Throws<InvalidDataException>(() =>
            SceneValidation.Validate(Document(material), TestContext.Current.CancellationToken));
    }

    /// <summary>Checks that out-of-range and nonfinite specular strengths are refused during source validation.</summary>
    /// <param name="factor">The invalid theory value assigned to the mapped specular channel.</param>
    [Theory]
    [InlineData(-0.001f)]
    [InlineData(1.001f)]
    [InlineData(float.NaN)]
    [InlineData(float.PositiveInfinity)]
    public void ASpecularFactorOutsideItsDefinedRangeIsRefused(float factor)
    {
        // KHR_materials_specular defines specular strength on [0,1]. Passing a value outside it to SharpGLTF
        // throws from deep inside the writer; refusing it here makes the document the thing that was wrong.
        var material = new SceneMaterial("lit", Vector4.One, new SceneTextureBinding(0, BaseColorSampler),
            unlit: false) { SpecularTexture = new SceneTextureBinding(0, SpecularSampler), SpecularFactor = factor };

        Assert.Throws<InvalidDataException>(() =>
            SceneValidation.Validate(Document(material), TestContext.Current.CancellationToken));
    }

    /// <summary>Requires InvalidDataException for a mapped normal channel whose scale is NaN.</summary>
    [Fact]
    public void ANonFiniteNormalScaleIsRefused()
    {
        // Normal scale has no unit range in glTF, so it is checked for finiteness only. A NaN here would
        // reach the file and make every consumer's lighting undefined.
        var material = new SceneMaterial("lit", Vector4.One, new SceneTextureBinding(0, BaseColorSampler),
            unlit: false) { NormalTexture = new SceneTextureBinding(0, NormalSampler), NormalScale = float.NaN };

        Assert.Throws<InvalidDataException>(() =>
            SceneValidation.Validate(Document(material), TestContext.Current.CancellationToken));
    }

    /// <summary>
    ///     Checks that normal scale eight passes validation and reaches the exported channel unchanged rather than being
    ///     clamped to one.
    /// </summary>
    [Fact]
    public void ALargeButFiniteNormalScaleIsAccepted()
    {
        // The complement of the case above: finiteness is the rule, not a unit range, so a strength well
        // beyond one must pass. A check that simply clamped to [0,1] would fail here.
        var material = new SceneMaterial("lit", Vector4.One, new SceneTextureBinding(0, BaseColorSampler),
            unlit: false) { NormalTexture = new SceneTextureBinding(0, NormalSampler), NormalScale = 8f };

        SceneValidation.Validate(Document(material), TestContext.Current.CancellationToken);
        Assert.Equal(8f, Channel(RoundTrip(Document(material)), "Normal").GetFactor("NormalScale"));
    }

    /// <summary>
    ///     Requires an unlit diagnostic and InvalidDataException when an unlit surface carries a normal map that export
    ///     could otherwise discard.
    /// </summary>
    [Fact]
    public void AnUnlitSurfaceCannotCarryALightingMap()
    {
        // An unlit material has no lighting channels, so this combination would be dropped during export with
        // no diagnostic. Validation refuses it instead, which is the difference between a decline and a loss.
        var unlitWithNormal = new SceneMaterial("unlit", Vector4.One, new SceneTextureBinding(0, BaseColorSampler))
        {
            NormalTexture = new SceneTextureBinding(0, NormalSampler)
        };

        var error = Assert.Throws<InvalidDataException>(() =>
            SceneValidation.Validate(Document(unlitWithNormal), TestContext.Current.CancellationToken));

        Assert.Contains("unlit", error.Message, StringComparison.OrdinalIgnoreCase);
    }
}
