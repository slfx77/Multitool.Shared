using System.Numerics;
using Slfx77.Multitool.Core.Models;
using Xunit;

namespace Slfx77.Multitool.Core.Tests;

/// <summary>Checks explicit lighting identity, immutable emission values and conservative material admission.</summary>
public sealed class SceneMaterialLightingTests
{
    /// <summary>Nondefault PBR factor values alone never change an existing adapter's lighting model.</summary>
    [Fact]
    public void FactorsDoNotInferPbrOrChangeExistingUnlitDefaults()
    {
        var material = new SceneMaterial("surface", Vector4.One)
        {
            MetallicFactor = 1,
            RoughnessFactor = 0,
            SpecularFactor = 0.25f
        };
        SceneValidation.Validate(Document(material), TestContext.Current.CancellationToken);
        Assert.Equal(SceneLightingModel.Lambert, material.LightingModel);
        Assert.True(material.Unlit);
        Assert.Equal(Vector3.Zero, material.EmissiveFactor);
        Assert.Equal(1f, material.EmissiveStrength);
        Assert.Null(material.EmissiveTexture);
        Assert.False(material.HasLightingMaps);
    }

    /// <summary>Known model identities validate independently of emission; zero and full emission retain their exact values.</summary>
    /// <param name="model">The explicit source lighting model.</param>
    /// <param name="identity">Its stable numeric identity.</param>
    [Theory]
    [InlineData(SceneLightingModel.Lambert, 0)]
    [InlineData(SceneLightingModel.MetallicRoughness, 1)]
    public void LightingModelsRetainStableIdentity(SceneLightingModel model, int identity)
    {
        var material = new SceneMaterial("surface", Vector4.One, unlit: false)
        {
            LightingModel = model,
            EmissiveFactor = new Vector3(0, 0.5f, 1)
        };
        SceneValidation.Validate(Document(material), TestContext.Current.CancellationToken);
        Assert.Equal(identity, (int)model);
        Assert.Equal(new Vector3(0, 0.5f, 1), material.EmissiveFactor);
    }

    /// <summary>Undefined model values fail at scene validation before exporter or native renderer allocation.</summary>
    /// <param name="value">An unsupported numeric policy.</param>
    [Theory]
    [InlineData(-1)]
    [InlineData(4)]
    [InlineData(int.MaxValue)]
    public void UndefinedLightingModelsAreRejected(int value)
    {
        var material = new SceneMaterial("surface", Vector4.One, unlit: false)
            { LightingModel = (SceneLightingModel)value };
        Assert.Throws<InvalidDataException>(() => SceneValidation.Validate(Document(material),
            TestContext.Current.CancellationToken));
    }

    /// <summary>Source specular lighting is structurally representable but cannot silently enter an existing renderer.</summary>
    /// <param name="model">A source lighting response without an admitted legacy implementation.</param>
    [Theory]
    [InlineData(SceneLightingModel.Phong)]
    [InlineData(SceneLightingModel.BlinnPhong)]
    public void SourceLightingModelsRequireExplicitLowering(SceneLightingModel model)
    {
        var document = Document(new SceneMaterial("source", Vector4.One, unlit: false) { LightingModel = model });
        SceneValidation.ValidateStructure(document, TestContext.Current.CancellationToken);
        Assert.Throws<InvalidDataException>(() =>
            SceneValidation.Validate(document, TestContext.Current.CancellationToken));
    }

    /// <summary>Every emission component is checked for the finite unit range defined by core glTF.</summary>
    /// <param name="red">The linear red multiplier.</param>
    /// <param name="green">The linear green multiplier.</param>
    /// <param name="blue">The linear blue multiplier.</param>
    [Theory]
    [InlineData(-0.001f, 0.5f, 0.5f)]
    [InlineData(0.5f, 1.001f, 0.5f)]
    [InlineData(0.5f, 0.5f, float.NaN)]
    [InlineData(float.NaN, 0.5f, 0.5f)]
    [InlineData(0.5f, float.NaN, 0.5f)]
    [InlineData(0.5f, float.PositiveInfinity, 0.5f)]
    [InlineData(0.5f, 0.5f, float.NegativeInfinity)]
    public void InvalidEmissionIsRejected(float red, float green, float blue)
    {
        var material = new SceneMaterial("surface", Vector4.One, unlit: false)
            { EmissiveFactor = new Vector3(red, green, blue) };
        Assert.Throws<InvalidDataException>(() => SceneValidation.Validate(Document(material),
            TestContext.Current.CancellationToken));
    }

    /// <summary>Emission strength retains zero, fractional and HDR multipliers without altering the bounded RGB factor.</summary>
    /// <param name="strength">A finite nonnegative multiplier, including values beyond the unit RGB range.</param>
    [Theory]
    [InlineData(0f)]
    [InlineData(0.5f)]
    [InlineData(1f)]
    [InlineData(32f)]
    [InlineData(float.MaxValue)]
    public void EmissiveStrengthRetainsTheFullNonnegativeDomain(float strength)
    {
        var material = new SceneMaterial("emission", Vector4.One, unlit: false)
        {
            EmissiveFactor = new Vector3(0.25f, 0.5f, 0.75f), EmissiveStrength = strength
        };
        SceneValidation.Validate(Document(material), TestContext.Current.CancellationToken);
        Assert.Equal(strength, material.EmissiveStrength);
        Assert.Equal(new Vector3(0.25f, 0.5f, 0.75f), material.EmissiveFactor);
        Assert.False(material.HasLightingMaps);
    }

    /// <summary>Malformed scalar strength fails before either an exporter or renderer consumes the material.</summary>
    /// <param name="strength">A negative or nonfinite multiplier.</param>
    [Theory]
    [InlineData(-0.001f)]
    [InlineData(float.NaN)]
    [InlineData(float.PositiveInfinity)]
    [InlineData(float.NegativeInfinity)]
    public void InvalidEmissiveStrengthIsRejected(float strength)
    {
        var material = new SceneMaterial("emission", Vector4.One, unlit: false) { EmissiveStrength = strength };
        var error = Assert.Throws<InvalidDataException>(() =>
            SceneValidation.Validate(Document(material), TestContext.Current.CancellationToken));
        Assert.Contains("Emissive strength", error.Message, StringComparison.Ordinal);
    }

    /// <summary>Even a currently black emission factor cannot hide an unlit strength that interchange would discard.</summary>
    /// <param name="strength">A valid nondefault strength with no emitted RGB or texture.</param>
    [Theory]
    [InlineData(0f)]
    [InlineData(2f)]
    public void UnlitNondefaultEmissiveStrengthIsRejected(float strength)
    {
        var material = new SceneMaterial("baked", Vector4.One) { EmissiveStrength = strength };
        var error = Assert.Throws<InvalidDataException>(() =>
            SceneValidation.Validate(Document(material), TestContext.Current.CancellationToken));
        Assert.Contains("unlit", error.Message, StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>Active emission is rejected on unlit materials instead of being discarded by interchange export.</summary>
    [Fact]
    public void ActiveUnlitEmissionIsRejected()
    {
        var material = new SceneMaterial("surface", Vector4.One) { EmissiveFactor = Vector3.UnitY };
        var error = Assert.Throws<InvalidDataException>(() => SceneValidation.Validate(Document(material),
            TestContext.Current.CancellationToken));
        Assert.Contains("unlit", error.Message, StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>A zero emission factor does not permit silently dropping an unlit emissive texture binding.</summary>
    [Fact]
    public void UnlitEmissiveBindingIsRejectedEvenWithZeroFactor()
    {
        var material = new SceneMaterial("surface", Vector4.One) { EmissiveTexture = new SceneTextureBinding(0, 0) };
        Assert.True(material.HasLightingMaps);
        var error = Assert.Throws<InvalidDataException>(() => SceneValidation.Validate(Document(material),
            TestContext.Current.CancellationToken));
        Assert.Contains("unlit", error.Message, StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>Replacing the caller's material array cannot alter the scene's retained PBR or emission values.</summary>
    [Fact]
    public void SceneSnapshotRetainsImmutableLightingAndEmission()
    {
        var retained = new SceneMaterial("surface", Vector4.One, unlit: false)
        {
            LightingModel = SceneLightingModel.MetallicRoughness,
            EmissiveFactor = new Vector3(0.25f, 0.5f, 0.75f), EmissiveStrength = 8f
        };
        SceneMaterial[] materials = [retained];
        var document = new ModelDocument("fixture", "lighting", [new SceneDefinition("scene", [])], [], [],
            materials);
        materials[0] = new SceneMaterial("replacement", Vector4.Zero);
        SceneValidation.Validate(document, TestContext.Current.CancellationToken);
        Assert.Same(retained, document.Materials[0]);
        Assert.Equal(SceneLightingModel.MetallicRoughness, document.Materials[0].LightingModel);
        Assert.Equal(new Vector3(0.25f, 0.5f, 0.75f), document.Materials[0].EmissiveFactor);
        Assert.Equal(8f, document.Materials[0].EmissiveStrength);
    }

    /// <summary>Creates a minimal valid scene that still subjects an unreferenced surface to material validation.</summary>
    /// <param name="material">The immutable material under validation.</param>
    /// <returns>A scene without geometry, images or samplers.</returns>
    private static ModelDocument Document(SceneMaterial material)
    {
        return new ModelDocument("fixture", "lighting", [new SceneDefinition("scene", [])], [], [], [material]);
    }
}
