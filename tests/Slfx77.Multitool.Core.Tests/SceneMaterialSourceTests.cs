using System.Numerics;
using Slfx77.Multitool.Core.Models;
using Xunit;

namespace Slfx77.Multitool.Core.Tests;

/// <summary>Checks exact source material retention independently of portable renderer or writer admission.</summary>
public sealed class SceneMaterialSourceTests
{
    /// <summary>Undeclared optional values remain distinct from explicit zero, one, or default-like factors.</summary>
    [Fact]
    public void UndeclaredFactorsDoNotAcquirePortableDefaults()
    {
        var absent = new SceneMaterialSource(Vector4.One, true, SceneLightingModel.Lambert);
        Assert.Empty(absent.Layers);
        Assert.Null(absent.AmbientColor);
        Assert.Null(absent.SpecularColor);
        Assert.Null(absent.Glossiness);
        Assert.Null(absent.EmissiveColor);
        Assert.Null(absent.EmissiveMultiplier);
        Assert.Null(absent.IndexOfRefraction);
        Assert.Null(absent.MetallicFactor);
        Assert.Null(absent.RoughnessFactor);
        Assert.Null(absent.SpecularFactor);
        Assert.Null(absent.NormalScale);
        Assert.Null(absent.OcclusionStrength);
        Assert.Null(absent.NormalGreen);
        Assert.Null(absent.TransmissionFactor);

        var declared = new SceneMaterialSource(Vector4.One, true, SceneLightingModel.Lambert,
            ambientColor: Vector3.Zero, specularColor: Vector3.One, glossiness: 0,
            emissiveColor: Vector3.Zero, emissiveMultiplier: 1, indexOfRefraction: 1.5f,
            metallicFactor: 0, roughnessFactor: 1, specularFactor: 1, normalScale: 1, occlusionStrength: 1,
            transmissionFactor: 0);
        Assert.Equal(Vector3.Zero, declared.AmbientColor);
        Assert.Equal(Vector3.One, declared.SpecularColor);
        Assert.Equal(0f, declared.Glossiness);
        Assert.Equal(Vector3.Zero, declared.EmissiveColor);
        Assert.Equal(1f, declared.EmissiveMultiplier);
        Assert.Equal(1.5f, declared.IndexOfRefraction);
        Assert.Equal(0f, declared.MetallicFactor);
        Assert.Equal(1f, declared.RoughnessFactor);
        Assert.Equal(1f, declared.SpecularFactor);
        Assert.Equal(1f, declared.NormalScale);
        Assert.Equal(1f, declared.OcclusionStrength);
        Assert.Equal(0f, declared.TransmissionFactor);
    }

    /// <summary>Finite signed and HDR source values survive without clamping, multiplying, or deriving other factors.</summary>
    [Fact]
    public void SignedHdrAndIndependentSourceFactorsRemainExact()
    {
        var negativeZero = BitConverter.Int32BitsToSingle(unchecked((int)0x80000000));
        var source = new SceneMaterialSource(new Vector4(-2, 7, float.MaxValue, negativeZero), true,
            SceneLightingModel.MetallicRoughness, ambientColor: new Vector3(-1, 2, 3),
            specularColor: new Vector3(4, -5, 6), glossiness: 200, emissiveColor: new Vector3(-3, 12, 1),
            emissiveMultiplier: -4, indexOfRefraction: -2, metallicFactor: 2, roughnessFactor: -3,
            specularFactor: float.MaxValue, normalScale: -5, occlusionStrength: 7, transmissionFactor: -2);
        Assert.Equal(new Vector4(-2, 7, float.MaxValue, negativeZero), source.BaseColor);
        Assert.Equal(unchecked((int)0x80000000), BitConverter.SingleToInt32Bits(source.BaseColor.W));
        Assert.True(source.Unlit);
        Assert.Equal(SceneLightingModel.MetallicRoughness, source.LightingModel);
        Assert.Equal(new Vector3(-1, 2, 3), source.AmbientColor);
        Assert.Equal(new Vector3(4, -5, 6), source.SpecularColor);
        Assert.Equal(200f, source.Glossiness);
        Assert.Equal(new Vector3(-3, 12, 1), source.EmissiveColor);
        Assert.Equal(-4f, source.EmissiveMultiplier);
        Assert.Equal(-2f, source.IndexOfRefraction);
        Assert.Equal(2f, source.MetallicFactor);
        Assert.Equal(-3f, source.RoughnessFactor);
        Assert.Equal(float.MaxValue, source.SpecularFactor);
        Assert.Equal(-5f, source.NormalScale);
        Assert.Equal(7f, source.OcclusionStrength);
        Assert.Equal(-2f, source.TransmissionFactor);
    }

    /// <summary>Layer occurrences retain order and duplicate identities while the caller's mutable list remains separate.</summary>
    [Fact]
    public void LayerSnapshotPreservesOccurrenceOrderAndRejectsMutation()
    {
        var first = Layer(2);
        var second = Layer(7);
        var incoming = new List<SceneTextureLayer> { first, second, first };
        var source = new SceneMaterialSource(Vector4.One, true, SceneLightingModel.Lambert, incoming);
        incoming.Clear();
        Assert.Equal(3, source.Layers.Count);
        Assert.Same(first, source.Layers[0]);
        Assert.Same(second, source.Layers[1]);
        Assert.Same(first, source.Layers[2]);
        var collection = Assert.IsAssignableFrom<IList<SceneTextureLayer>>(source.Layers);
        Assert.True(collection.IsReadOnly);
        Assert.Throws<NotSupportedException>(() => collection[0] = second);
        Assert.Throws<NotSupportedException>(() => collection.Add(second));
    }

    /// <summary>
    ///     The maximum legal layer count succeeds; oversized lazy input stops after one excess occurrence and is
    ///     disposed.
    /// </summary>
    [Fact]
    public void BoundedLayerEnumerationStopsAndDisposesOversizedInput()
    {
        var layer = Layer(0);
        var legal = new SceneMaterialSource(Vector4.One, false, SceneLightingModel.Lambert,
            Enumerable.Repeat(layer, SceneMaterialSource.MaximumLayers));
        Assert.Equal(SceneMaterialSource.MaximumLayers, legal.Layers.Count);
        var yielded = 0;
        var disposed = false;
        Assert.Throws<ArgumentOutOfRangeException>(() => new SceneMaterialSource(Vector4.One, false,
            SceneLightingModel.Lambert, EndlessLayers()));
        Assert.Equal(SceneMaterialSource.MaximumLayers + 1, yielded);
        Assert.True(disposed);

        /// <summary>Supplies unlimited occurrences while recording enumeration progress and iterator disposal.</summary>
        /// <returns>The same immutable layer for every requested occurrence.</returns>
        IEnumerable<SceneTextureLayer> EndlessLayers()
        {
            try
            {
                while (true)
                {
                    yielded++;
                    yield return layer;
                }
            }
            finally
            {
                disposed = true;
            }
        }
    }

    /// <summary>A null layer is invalid and is never interpreted as a disabled or missing texture occurrence.</summary>
    [Fact]
    public void NullLayerOccurrencesAreRejected()
    {
        SceneTextureLayer[] layers = [Layer(0), null!];
        var exception = Assert.Throws<ArgumentException>(() => new SceneMaterialSource(Vector4.One,
            false, SceneLightingModel.Lambert, layers));
        Assert.Equal("layers", exception.ParamName);
    }

    /// <summary>Every scalar field rejects each nonfinite category instead of silently acquiring a fallback.</summary>
    /// <param name="value">The nonfinite input used independently for all optional scalar fields.</param>
    [Theory]
    [InlineData(float.NaN)]
    [InlineData(float.PositiveInfinity)]
    [InlineData(float.NegativeInfinity)]
    public void NonfiniteScalarFactorsAreRejected(float value)
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new SceneMaterialSource(Vector4.One, false,
            SceneLightingModel.Lambert, glossiness: value));
        Assert.Throws<ArgumentOutOfRangeException>(() => new SceneMaterialSource(Vector4.One, false,
            SceneLightingModel.Lambert, emissiveMultiplier: value));
        Assert.Throws<ArgumentOutOfRangeException>(() => new SceneMaterialSource(Vector4.One, false,
            SceneLightingModel.Lambert, indexOfRefraction: value));
        Assert.Throws<ArgumentOutOfRangeException>(() => new SceneMaterialSource(Vector4.One, false,
            SceneLightingModel.Lambert, metallicFactor: value));
        Assert.Throws<ArgumentOutOfRangeException>(() => new SceneMaterialSource(Vector4.One, false,
            SceneLightingModel.Lambert, roughnessFactor: value));
        Assert.Throws<ArgumentOutOfRangeException>(() => new SceneMaterialSource(Vector4.One, false,
            SceneLightingModel.Lambert, specularFactor: value));
        Assert.Throws<ArgumentOutOfRangeException>(() => new SceneMaterialSource(Vector4.One, false,
            SceneLightingModel.Lambert, normalScale: value));
        Assert.Throws<ArgumentOutOfRangeException>(() => new SceneMaterialSource(Vector4.One, false,
            SceneLightingModel.Lambert, occlusionStrength: value));
        var transmission = Assert.Throws<ArgumentOutOfRangeException>(() => new SceneMaterialSource(Vector4.One, false,
            SceneLightingModel.Lambert, transmissionFactor: value));
        Assert.Equal("transmissionFactor", transmission.ParamName);
    }

    /// <summary>All source color fields reject nonfinite components, including alpha, without narrowing finite ranges.</summary>
    /// <param name="value">The nonfinite component substituted into each channel.</param>
    [Theory]
    [InlineData(float.NaN)]
    [InlineData(float.PositiveInfinity)]
    [InlineData(float.NegativeInfinity)]
    public void NonfiniteColorComponentsAreRejected(float value)
    {
        for (var component = 0; component < 4; component++)
        {
            var color = Vector4.One;
            color[component] = value;
            Assert.Throws<ArgumentOutOfRangeException>(() => new SceneMaterialSource(color, false,
                SceneLightingModel.Lambert));
        }

        for (var component = 0; component < 3; component++)
        {
            var color = Vector3.One;
            color[component] = value;
            Assert.Throws<ArgumentOutOfRangeException>(() => new SceneMaterialSource(Vector4.One, false,
                SceneLightingModel.Lambert, ambientColor: color));
            Assert.Throws<ArgumentOutOfRangeException>(() => new SceneMaterialSource(Vector4.One, false,
                SceneLightingModel.Lambert, specularColor: color));
            Assert.Throws<ArgumentOutOfRangeException>(() => new SceneMaterialSource(Vector4.One, false,
                SceneLightingModel.Lambert, emissiveColor: color));
        }
    }

    /// <summary>Normal-channel declarations retain exact direction, provenance, and whitespace-bearing evidence.</summary>
    [Fact]
    public void NormalGreenMetadataRemainsExactAndOptional()
    {
        const string evidence = "  source channel convention\nrevision 3  ";
        var green = new SceneNormalGreenConvention(SceneNormalGreen.Down,
            SceneValueProvenance.ReverseEngineered, evidence);
        var source = new SceneMaterialSource(Vector4.One, false, SceneLightingModel.Lambert, normalGreen: green);
        Assert.Same(green, source.NormalGreen);
        Assert.Equal(SceneNormalGreen.Down, green.Green);
        Assert.Equal(SceneValueProvenance.ReverseEngineered, green.Provenance);
        Assert.Equal(evidence, green.Evidence);
        var unknown = new SceneNormalGreenConvention(SceneNormalGreen.Up);
        Assert.Equal(SceneNormalGreen.Up, unknown.Green);
        Assert.Equal(SceneValueProvenance.Unknown, unknown.Provenance);
        Assert.Null(unknown.Evidence);
        Assert.Equal(string.Empty, new SceneNormalGreenConvention(SceneNormalGreen.Up,
            evidence: string.Empty).Evidence);
    }

    /// <summary>Invalid lighting and interpretation enums fail even when unlit or provenance is otherwise unknown.</summary>
    [Fact]
    public void UndefinedEnumDeclarationsAreRejected()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new SceneMaterialSource(Vector4.One, true,
            (SceneLightingModel)int.MaxValue));
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            new SceneNormalGreenConvention((SceneNormalGreen)int.MaxValue));
        Assert.Throws<ArgumentOutOfRangeException>(() => new SceneNormalGreenConvention(SceneNormalGreen.Up,
            (SceneValueProvenance)int.MaxValue));
    }

    /// <summary>Creates an explicit replace layer without relying on role-based combination defaults.</summary>
    /// <param name="imageIndex">The document image index retained in the binding.</param>
    /// <returns>An immutable layer with identity sampling, replacement equations, and unit scales.</returns>
    private static SceneTextureLayer Layer(int imageIndex)
    {
        var replace = new SceneBlendEquation(SceneBlendTerm.One, SceneBlendTerm.Zero, clamp: false);
        return new SceneTextureLayer(SceneTextureLayerRole.BaseColor, new SceneTextureBinding(imageIndex, 0),
            SceneTextureSwizzle.Identity, replace, replace, Vector4.One, Vector4.One);
    }
}
