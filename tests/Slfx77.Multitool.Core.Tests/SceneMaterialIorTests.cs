using System.Numerics;
using Slfx77.Multitool.Core.Models;
using Xunit;

namespace Slfx77.Multitool.Core.Tests;

/// <summary>Checks dielectric index defaults, the effective-infinity sentinel and portable validation boundaries.</summary>
public sealed class SceneMaterialIorTests
{
    /// <summary>Existing unlit callers keep the conventional index without introducing a lighting map.</summary>
    [Fact]
    public void ExistingConstructorRetainsDefaultIndex()
    {
        var material = new SceneMaterial("baked", Vector4.One);
        Assert.Equal(1.5f, material.IndexOfRefraction);
        Assert.False(material.HasLightingMaps);
        SceneValidation.Validate(Document(material), TestContext.Current.CancellationToken);
    }

    /// <summary>Zero and the full finite index domain remain exact rather than being clamped to a dielectric default.</summary>
    /// <param name="index">An admitted dielectric index or the effective-infinity sentinel.</param>
    [Theory]
    [InlineData(0f)]
    [InlineData(1f)]
    [InlineData(1.0000001f)]
    [InlineData(1.5f)]
    [InlineData(2.42f)]
    [InlineData(float.MaxValue)]
    public void ValidIndicesRemainIndependentOfOtherFactors(float index)
    {
        var material = new SceneMaterial("lit", Vector4.One, unlit: false)
        {
            LightingModel = SceneLightingModel.MetallicRoughness,
            IndexOfRefraction = index, MetallicFactor = .25f, RoughnessFactor = .75f,
            SpecularFactor = .375f, SpecularColorFactor = new Vector3(2, .5f, .25f)
        };
        var document = Document(material);
        SceneValidation.Validate(document, TestContext.Current.CancellationToken);
        Assert.Same(material, document.Materials[0]);
        Assert.Equal(index, document.Materials[0].IndexOfRefraction);
        Assert.Equal(.375f, material.SpecularFactor);
        Assert.Equal(new Vector3(2, .5f, .25f), material.SpecularColorFactor);
    }

    /// <summary>Negative, strictly subunit and nonfinite values fail without approximation.</summary>
    /// <param name="index">An index outside the representable material domain.</param>
    [Theory]
    [InlineData(-1f)]
    [InlineData(-float.Epsilon)]
    [InlineData(float.Epsilon)]
    [InlineData(.5f)]
    [InlineData(.99999994f)]
    [InlineData(float.NaN)]
    [InlineData(float.PositiveInfinity)]
    [InlineData(float.NegativeInfinity)]
    public void InvalidIndicesFailExplicitly(float index)
    {
        var material = new SceneMaterial("lit", Vector4.One, unlit: false) { IndexOfRefraction = index };
        var error = Assert.Throws<InvalidDataException>(() => SceneValidation.Validate(
            Document(material), TestContext.Current.CancellationToken));
        Assert.Contains("Index of refraction", error.Message, StringComparison.Ordinal);
    }

    /// <summary>Unlit export cannot silently discard an authored nondefault dielectric response.</summary>
    /// <param name="index">A valid lit-material index that has no supported unlit meaning.</param>
    [Theory]
    [InlineData(0f)]
    [InlineData(1f)]
    [InlineData(2.42f)]
    public void UnlitNondefaultIndexIsRejected(float index)
    {
        var material = new SceneMaterial("baked", Vector4.One) { IndexOfRefraction = index };
        var error = Assert.Throws<InvalidDataException>(() => SceneValidation.Validate(
            Document(material), TestContext.Current.CancellationToken));
        Assert.Contains("unlit", error.Message, StringComparison.Ordinal);
    }

    /// <summary>Creates a material-only scene without adding unrelated geometry or image validation requirements.</summary>
    private static ModelDocument Document(SceneMaterial material)
    {
        return new ModelDocument("fixture", "ior",
            [new SceneDefinition("scene", [])], [], [], [material]);
    }
}
