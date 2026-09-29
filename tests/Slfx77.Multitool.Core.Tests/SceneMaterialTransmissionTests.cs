using System.Numerics;
using Slfx77.Multitool.Core.Models;
using Xunit;

namespace Slfx77.Multitool.Core.Tests;

/// <summary>Checks independent surface transmission and complete material binding domains before consumer admission.</summary>
public sealed class SceneMaterialTransmissionTests
{
    /// <summary>Existing materials remain nontransmissive without activating a lighting-map requirement.</summary>
    [Fact]
    public void ExistingMaterialDefaultsRemainCompatible()
    {
        var material = new SceneMaterial("ordinary", Vector4.One);
        var document = Document(material);

        SceneValidation.ValidateStructure(document, TestContext.Current.CancellationToken);
        SceneValidation.Validate(document, TestContext.Current.CancellationToken);

        Assert.Equal(0f, material.TransmissionFactor);
        Assert.Null(material.TransmissionTexture);
        Assert.False(material.HasLightingMaps);
    }

    /// <summary>Transmission preserves its own sampling domain without changing alpha, refraction or emission factors.</summary>
    [Fact]
    public void TransmissionBindingAndFactorRetainIndependentAppearance()
    {
        var binding = new SceneTextureBinding(0, 0)
        {
            Transform = new SceneTextureTransform(new Vector2(.25f, .5f), new Vector2(2, -1))
                { TextureCoordinateOverride = 1 }
        };
        var material = new SceneMaterial("transmission", new Vector4(.25f, .5f, .75f, .375f), unlit: false)
        {
            LightingModel = SceneLightingModel.MetallicRoughness,
            TransmissionFactor = 1, TransmissionTexture = binding,
            IndexOfRefraction = 1, SpecularFactor = 0, MetallicFactor = 0, RoughnessFactor = 0,
            EmissiveFactor = new Vector3(.125f, .25f, .5f)
        };
        var document = Document(material);

        SceneValidation.ValidateStructure(document, TestContext.Current.CancellationToken);
        SceneValidation.Validate(document, TestContext.Current.CancellationToken);

        Assert.Same(material, document.Materials[0]);
        Assert.Equal(binding, material.TransmissionTexture);
        Assert.True(material.HasLightingMaps);
        Assert.Equal(SceneAlphaMode.Opaque, material.AlphaMode);
        Assert.Equal(.375f, material.BaseColor.W);
        Assert.Equal(1f, material.IndexOfRefraction);
        Assert.Equal(0f, material.SpecularFactor);
        Assert.Equal(new Vector3(.125f, .25f, .5f), material.EmissiveFactor);
    }

    /// <summary>Neither structural nor strict validation silently clamps an invalid portable transmission value.</summary>
    /// <param name="factor">A nonfinite or out-of-range factor.</param>
    [Theory]
    [InlineData(-float.Epsilon)]
    [InlineData(1.01f)]
    [InlineData(float.NaN)]
    [InlineData(float.PositiveInfinity)]
    [InlineData(float.NegativeInfinity)]
    public void InvalidTransmissionFactorFailsBothValidationModes(float factor)
    {
        var document = Document(new SceneMaterial("invalid", Vector4.One, unlit: false)
            { TransmissionFactor = factor });

        var structural = Assert.Throws<InvalidDataException>(() =>
            SceneValidation.ValidateStructure(document, TestContext.Current.CancellationToken));
        var strict = Assert.Throws<InvalidDataException>(() =>
            SceneValidation.Validate(document, TestContext.Current.CancellationToken));

        Assert.Contains("Transmission factor", structural.Message, StringComparison.Ordinal);
        Assert.Contains("Transmission factor", strict.Message, StringComparison.Ordinal);
    }

    /// <summary>Transmission uses the same exact image, sampler and effective UV domains as other material channels.</summary>
    /// <param name="domain">The invalid binding domain.</param>
    [Theory]
    [InlineData("image")]
    [InlineData("sampler")]
    [InlineData("uv")]
    public void InvalidTransmissionBindingFailsBothValidationModes(string domain)
    {
        var binding = domain switch
        {
            "image" => new SceneTextureBinding(1, 0),
            "sampler" => new SceneTextureBinding(0, 1),
            "uv" => new SceneTextureBinding(0, 0)
                { Transform = SceneTextureTransform.Identity with { TextureCoordinateOverride = 2 } },
            _ => throw new ArgumentOutOfRangeException(nameof(domain))
        };
        var document = Document(new SceneMaterial("invalid binding", Vector4.One, unlit: false)
            { TransmissionTexture = binding });

        Assert.Throws<InvalidDataException>(() =>
            SceneValidation.ValidateStructure(document, TestContext.Current.CancellationToken));
        Assert.Throws<InvalidDataException>(() =>
            SceneValidation.Validate(document, TestContext.Current.CancellationToken));
    }

    /// <summary>Source inspection retains incompatible unlit declarations while strict consumption requires explicit lowering.</summary>
    /// <param name="mapped">Whether the declaration is a map with a zero factor rather than a nonzero scalar.</param>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void UnlitTransmissionCannotBeSilentlyConsumed(bool mapped)
    {
        var material = new SceneMaterial("unlit", Vector4.One)
        {
            TransmissionFactor = mapped ? 0 : .5f,
            TransmissionTexture = mapped ? new SceneTextureBinding(0, 0) : null
        };
        var document = Document(material);

        SceneValidation.ValidateStructure(document, TestContext.Current.CancellationToken);
        var failure = Assert.Throws<InvalidDataException>(() =>
            SceneValidation.Validate(document, TestContext.Current.CancellationToken));

        Assert.Contains("unlit", failure.Message, StringComparison.Ordinal);
        Assert.Equal(mapped, material.HasLightingMaps);
    }

    /// <summary>New ordinary fields cannot override the authoritative source summary without explicit writer lowering.</summary>
    /// <param name="mapped">Whether the conflicting ordinary field is the binding rather than the scalar.</param>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void SourceSummaryAgreementIncludesTransmission(bool mapped)
    {
        var source = new SceneMaterialSource(Vector4.One, false, SceneLightingModel.Lambert);
        var summary = SceneMaterial.FromSource("source", source);
        var conflicting = new SceneMaterial("source", Vector4.One, unlit: false)
        {
            Source = source, TransmissionFactor = mapped ? 0 : .5f,
            TransmissionTexture = mapped ? new SceneTextureBinding(0, 0) : null
        };

        SceneValidation.ValidateStructure(Document(summary), TestContext.Current.CancellationToken);
        var failure = Assert.Throws<InvalidDataException>(() =>
            SceneValidation.ValidateStructure(Document(conflicting), TestContext.Current.CancellationToken));

        Assert.Equal(0f, summary.TransmissionFactor);
        Assert.Null(summary.TransmissionTexture);
        Assert.Contains("must agree", failure.Message, StringComparison.Ordinal);
    }

    /// <summary>Creates one complete triangle with UV0, UV1 and independently indexed sampling metadata.</summary>
    /// <param name="material">The exact immutable appearance declaration to validate.</param>
    /// <returns>An owned source document without decoded image allocations.</returns>
    private static ModelDocument Document(SceneMaterial material)
    {
        SceneVertex[] vertices =
        [
            new(Vector3.Zero, Vector3.UnitZ, Vector4.One, Vector2.Zero),
            new(Vector3.UnitX, Vector3.UnitZ, Vector4.One, Vector2.UnitX),
            new(Vector3.UnitY, Vector3.UnitZ, Vector4.One, Vector2.UnitY)
        ];
        var primitive = new ScenePrimitive("triangle", vertices, [0, 1, 2], 0,
            additionalTextureCoordinates: [new SceneTextureCoordinates([Vector2.Zero, Vector2.UnitX, Vector2.UnitY])]);
        var png = Convert.FromBase64String(
            "iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAYAAAAfFcSJAAAADUlEQVQIHWP4z8DwHwAFgAI/ScLbtAAAAABJRU5ErkJggg==");
        return new ModelDocument("fixture", "transmission", [new SceneDefinition("scene", [0])],
            [new SceneNode("mesh", Matrix4x4.Identity, meshIndex: 0)], [new SceneMesh("mesh", [primitive])],
            [material], [new SceneImage("pixel", png)],
            [new SceneSampler(SceneTextureWrap.Repeat, SceneTextureWrap.ClampToEdge)]);
    }
}
