// SPDX-License-Identifier: 0BSD

using System.Numerics;
using Slfx77.Multitool.Core.Models;
using Xunit;

namespace Slfx77.Multitool.Core.Tests;

/// <summary>Checks clearcoat's independent portable declarations and complete sampling domains.</summary>
public sealed class ClearcoatMaterialTests
{
    /// <summary>Ordinary unlit materials retain their prior validity and do not acquire a clearcoat declaration.</summary>
    [Fact]
    public void ExistingDefaultsRemainCompatible()
    {
        var material = new SceneMaterial("ordinary", Vector4.One);
        var document = Document(material);
        SceneValidation.ValidateStructure(document, TestContext.Current.CancellationToken);
        SceneValidation.Validate(document, TestContext.Current.CancellationToken);
        Assert.Equal(0f, material.ClearcoatFactor);
        Assert.Equal(0f, material.ClearcoatRoughnessFactor);
        Assert.Equal(1f, material.ClearcoatNormalScale);
        Assert.Null(material.ClearcoatTexture);
        Assert.Null(material.ClearcoatRoughnessTexture);
        Assert.Null(material.ClearcoatNormalTexture);
        Assert.False(material.HasClearcoat);
        Assert.False(material.HasLightingMaps);
    }

    /// <summary>The clearcoat normal remains absent when only the base surface has an authored normal map.</summary>
    [Fact]
    public void BaseNormalMapDoesNotBecomeClearcoatNormalMap()
    {
        var baseNormal = new SceneTextureBinding(0, 0);
        var material = new SceneMaterial("coated", Vector4.One, unlit: false)
        {
            LightingModel = SceneLightingModel.MetallicRoughness,
            NormalTexture = baseNormal, NormalScale = 2,
            ClearcoatFactor = 1, ClearcoatRoughnessFactor = .125f
        };
        SceneValidation.Validate(Document(material), TestContext.Current.CancellationToken);
        Assert.Equal(baseNormal, material.NormalTexture);
        Assert.Null(material.ClearcoatNormalTexture);
        Assert.Equal(1f, material.ClearcoatNormalScale);
        Assert.Equal(1f, material.RoughnessFactor);
    }

    /// <summary>Both validation modes reject invalid intensity and roughness without changing their values.</summary>
    /// <param name="value">A nonfinite or out-of-range factor.</param>
    [Theory]
    [InlineData(-float.Epsilon)]
    [InlineData(1.01f)]
    [InlineData(float.NaN)]
    [InlineData(float.PositiveInfinity)]
    [InlineData(float.NegativeInfinity)]
    public void InvalidFactorsFailBothValidationModes(float value)
    {
        foreach (var roughness in new[] { false, true })
        {
            var material = new SceneMaterial("invalid", Vector4.One, unlit: false)
            {
                ClearcoatFactor = roughness ? 0 : value,
                ClearcoatRoughnessFactor = roughness ? value : 0
            };
            var document = Document(material);
            Assert.Contains("Clearcoat factors", Assert.Throws<InvalidDataException>(() =>
                    SceneValidation.ValidateStructure(document, TestContext.Current.CancellationToken)).Message,
                StringComparison.Ordinal);
            Assert.Contains("Clearcoat factors", Assert.Throws<InvalidDataException>(() =>
                    SceneValidation.Validate(document, TestContext.Current.CancellationToken)).Message,
                StringComparison.Ordinal);
        }
    }

    /// <summary>Normal-map scale has a finite domain without imposing the factors' unit range.</summary>
    /// <param name="value">A scale spanning finite signed values and nonfinite refusals.</param>
    /// <param name="valid">Whether the complete document must be admitted.</param>
    [Theory]
    [InlineData(-2f, true)]
    [InlineData(0f, true)]
    [InlineData(3f, true)]
    [InlineData(float.NaN, false)]
    [InlineData(float.PositiveInfinity, false)]
    [InlineData(float.NegativeInfinity, false)]
    public void NormalScalePreservesEveryFiniteValue(float value, bool valid)
    {
        var material = new SceneMaterial("normal", Vector4.One, unlit: false)
        {
            ClearcoatNormalTexture = new SceneTextureBinding(0, 0), ClearcoatNormalScale = value
        };
        var document = Document(material);
        if (valid)
        {
            SceneValidation.ValidateStructure(document, TestContext.Current.CancellationToken);
            SceneValidation.Validate(document, TestContext.Current.CancellationToken);
            Assert.Equal(value, material.ClearcoatNormalScale);
            return;
        }

        Assert.Throws<InvalidDataException>(() =>
            SceneValidation.ValidateStructure(document, TestContext.Current.CancellationToken));
        Assert.Throws<InvalidDataException>(() =>
            SceneValidation.Validate(document, TestContext.Current.CancellationToken));
    }

    /// <summary>Each clearcoat map validates its own image, sampler and effective UV binding, even at zero intensity.</summary>
    /// <param name="domain">The invalid reference domain.</param>
    [Theory]
    [InlineData("image")]
    [InlineData("sampler")]
    [InlineData("uv")]
    [InlineData("negative-uv")]
    public void EveryMapRequiresItsCompleteBindingDomain(string domain)
    {
        var binding = domain switch
        {
            "image" => new SceneTextureBinding(3, 0),
            "sampler" => new SceneTextureBinding(0, 3),
            "uv" => new SceneTextureBinding(0, 0)
                { Transform = SceneTextureTransform.Identity with { TextureCoordinateOverride = 2 } },
            "negative-uv" => new SceneTextureBinding(0, 0) { TextureCoordinateSet = -1 },
            _ => throw new ArgumentOutOfRangeException(nameof(domain))
        };
        foreach (var role in new[] { "intensity-map", "roughness-map", "normal-map" })
        {
            var document = Document(Declaration(role, binding: binding));
            Assert.Throws<InvalidDataException>(() =>
                SceneValidation.ValidateStructure(document, TestContext.Current.CancellationToken));
            Assert.Throws<InvalidDataException>(() =>
                SceneValidation.Validate(document, TestContext.Current.CancellationToken));
        }
    }

    /// <summary>Unlit consumption rejects every nondefault declaration, including maps with disabled intensity.</summary>
    /// <param name="feature">The otherwise independent clearcoat declaration.</param>
    [Theory]
    [InlineData("intensity")]
    [InlineData("roughness")]
    [InlineData("normal-scale")]
    [InlineData("intensity-map")]
    [InlineData("roughness-map")]
    [InlineData("normal-map")]
    public void UnlitCannotDiscardClearcoat(string feature)
    {
        var material = Declaration(feature, true);
        var document = Document(material);
        SceneValidation.ValidateStructure(document, TestContext.Current.CancellationToken);
        Assert.Contains("unlit", Assert.Throws<InvalidDataException>(() =>
                SceneValidation.Validate(document, TestContext.Current.CancellationToken)).Message,
            StringComparison.Ordinal);
        Assert.True(material.HasClearcoat);
    }

    /// <summary>Portable clearcoat cannot be invented beside a source summary that never declared it.</summary>
    /// <param name="feature">The ordinary field conflicting with the authoritative source.</param>
    [Theory]
    [InlineData("intensity")]
    [InlineData("roughness")]
    [InlineData("normal-scale")]
    [InlineData("intensity-map")]
    [InlineData("roughness-map")]
    [InlineData("normal-map")]
    public void SourceSummaryAgreementIncludesEveryClearcoatField(string feature)
    {
        var source = new SceneMaterialSource(Vector4.One, false, SceneLightingModel.Lambert);
        var summary = SceneMaterial.FromSource("source", source);
        SceneValidation.ValidateStructure(Document(summary), TestContext.Current.CancellationToken);
        Assert.False(summary.HasClearcoat);
        Assert.Contains("must agree", Assert.Throws<InvalidDataException>(() =>
            SceneValidation.ValidateStructure(Document(Declaration(feature, source: source)),
                TestContext.Current.CancellationToken)).Message, StringComparison.Ordinal);
    }

    /// <summary>Creates exactly one nondefault clearcoat field, without activating the other declarations.</summary>
    /// <param name="feature">The clearcoat field to populate.</param>
    /// <param name="unlit">Whether strict consumption must refuse the material.</param>
    /// <param name="source">Optional authoritative source summary.</param>
    /// <param name="binding">Optional exact texture binding for reference-domain tests.</param>
    /// <returns>A fresh immutable material with independent factor and map defaults.</returns>
    private static SceneMaterial Declaration(string feature, bool unlit = false,
        SceneMaterialSource? source = null, SceneTextureBinding? binding = null)
    {
        binding ??= new SceneTextureBinding(0, 0);
        return new SceneMaterial("declaration", Vector4.One, unlit: unlit)
        {
            Source = source,
            ClearcoatFactor = feature == "intensity" ? .5f : 0,
            ClearcoatRoughnessFactor = feature == "roughness" ? .25f : 0,
            ClearcoatNormalScale = feature == "normal-scale" ? -2 : 1,
            ClearcoatTexture = feature == "intensity-map" ? binding : null,
            ClearcoatRoughnessTexture = feature == "roughness-map" ? binding : null,
            ClearcoatNormalTexture = feature == "normal-map" ? binding : null
        };
    }

    /// <summary>Creates a complete UV0/UV1 triangle and three independently addressable image/sampler slots.</summary>
    /// <param name="material">The exact immutable appearance.</param>
    /// <param name="animation">Optional ordinary property animation retained beside static clearcoat.</param>
    /// <returns>An owned structural fixture without native resources or image decoding.</returns>
    internal static ModelDocument Document(SceneMaterial material, SceneAnimation? animation = null)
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
        return new ModelDocument("fixture", "clearcoat", [new SceneDefinition("scene", [0])],
            [new SceneNode("mesh", Matrix4x4.Identity, meshIndex: 0)], [new SceneMesh("mesh", [primitive])],
            [material],
            [new SceneImage("intensity", png), new SceneImage("roughness", png), new SceneImage("normal", png)],
            [
                new SceneSampler(SceneTextureWrap.Repeat, SceneTextureWrap.Repeat),
                new SceneSampler(SceneTextureWrap.ClampToEdge, SceneTextureWrap.ClampToEdge),
                new SceneSampler(SceneTextureWrap.MirroredRepeat, SceneTextureWrap.MirroredRepeat)
            ],
            animation is null ? [] : [animation]);
    }
}
