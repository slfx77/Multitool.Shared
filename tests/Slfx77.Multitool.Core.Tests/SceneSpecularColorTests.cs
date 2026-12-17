using System.Numerics;
using Slfx77.Multitool.Core.Models;
using Xunit;

namespace Slfx77.Multitool.Core.Tests;

/// <summary>Checks portable specular color values and their independent image, sampler and vertex-coordinate domains.</summary>
public sealed class SceneSpecularColorTests
{
    /// <summary>Existing materials retain neutral color and no additional lighting map by default.</summary>
    [Fact]
    public void DefaultsRetainNeutralColorWithoutActivatingUnlitLighting()
    {
        var material = new SceneMaterial("unlit", Vector4.One);
        Assert.Equal(Vector3.One, material.SpecularColorFactor);
        Assert.Null(material.SpecularColorTexture);
        Assert.False(material.HasLightingMaps);
        SceneValidation.Validate(Document(material, Primitive(false)), TestContext.Current.CancellationToken);
    }

    /// <summary>Zero, neutral and greater-than-one authored color multipliers remain unchanged and independent of strength.</summary>
    /// <param name="component">A valid nonnegative finite RGB component.</param>
    [Theory]
    [InlineData(0f)]
    [InlineData(1f)]
    [InlineData(2.5f)]
    [InlineData(float.MaxValue)]
    public void FiniteNonnegativeColorIsNotClamped(float component)
    {
        var factor = new Vector3(component, .25f, 1.5f);
        var material = new SceneMaterial("lit", Vector4.One, unlit: false)
            { SpecularColorFactor = factor, SpecularFactor = .125f };
        SceneValidation.Validate(Document(material, Primitive(false)), TestContext.Current.CancellationToken);
        Assert.Equal(factor, material.SpecularColorFactor);
        Assert.Equal(.125f, material.SpecularFactor);
    }

    /// <summary>Every component rejects negative or nonfinite authored values rather than silently repairing them.</summary>
    /// <param name="axis">The RGB component to replace.</param>
    /// <param name="component">The malformed value.</param>
    [Theory]
    [InlineData(0, -.01f)]
    [InlineData(1, -.01f)]
    [InlineData(2, -.01f)]
    [InlineData(0, float.NaN)]
    [InlineData(1, float.PositiveInfinity)]
    [InlineData(2, float.NegativeInfinity)]
    public void InvalidColorsAreRejected(int axis, float component)
    {
        var factor = Vector3.One;
        factor[axis] = component;
        var material = new SceneMaterial("lit", Vector4.One, unlit: false) { SpecularColorFactor = factor };
        var error = Assert.Throws<InvalidDataException>(() => SceneValidation.Validate(
            Document(material, Primitive(false)), TestContext.Current.CancellationToken));
        Assert.Contains("Specular color", error.Message, StringComparison.Ordinal);
    }

    /// <summary>Active color or a color texture cannot disappear through the unlit export path.</summary>
    /// <param name="mapped">Whether the incompatible input is a texture or a factor.</param>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void UnlitRejectsActiveColorAndColorMaps(bool mapped)
    {
        var material = new SceneMaterial("unlit", Vector4.One)
        {
            SpecularColorFactor = mapped ? Vector3.One : Vector3.Zero,
            SpecularColorTexture = mapped ? new SceneTextureBinding(0, 0) : null
        };
        var error = Assert.Throws<InvalidDataException>(() => SceneValidation.Validate(
            Document(material, Primitive(false)), TestContext.Current.CancellationToken));
        Assert.Contains("unlit", error.Message, StringComparison.Ordinal);
    }

    /// <summary>The new map validates its own image, sampler and signed UV index before rendering.</summary>
    /// <param name="image">The tested source image index.</param>
    /// <param name="sampler">The tested source sampler index.</param>
    /// <param name="coordinates">The tested authored coordinate set.</param>
    [Theory]
    [InlineData(1, 0, 0)]
    [InlineData(0, 1, 0)]
    [InlineData(0, 0, -1)]
    public void ColorBindingRejectsInvalidReferences(int image, int sampler, int coordinates)
    {
        var material = new SceneMaterial("lit", Vector4.One, unlit: false)
            { SpecularColorTexture = new SceneTextureBinding(image, sampler) { TextureCoordinateSet = coordinates } };
        Assert.Throws<InvalidDataException>(() => SceneValidation.Validate(
            Document(material, Primitive(false)), TestContext.Current.CancellationToken));
    }

    /// <summary>
    ///     Color can use UV1 while strength uses UV0; every primitive sharing the material must contain the selected
    ///     color coordinates.
    /// </summary>
    [Fact]
    public void IndependentColorCoordinatesAreRequiredOnEachMaterialUser()
    {
        var material = new SceneMaterial("lit", Vector4.One, unlit: false)
        {
            SpecularTexture = new SceneTextureBinding(0, 0),
            SpecularColorTexture = new SceneTextureBinding(0, 0) { TextureCoordinateSet = 1 }
        };
        SceneValidation.Validate(Document(material, Primitive(true)), TestContext.Current.CancellationToken);
        Assert.True(material.HasLightingMaps);
        Assert.Equal(0, material.SpecularTexture!.Value.TextureCoordinateSet);
        Assert.Equal(1, material.SpecularColorTexture!.Value.TextureCoordinateSet);
        Assert.Throws<InvalidDataException>(() => SceneValidation.Validate(
            Document(material, Primitive(true), Primitive(false)), TestContext.Current.CancellationToken));
    }

    /// <summary>Creates one validated triangle with an optional independently authored UV1 domain.</summary>
    private static ScenePrimitive Primitive(bool extraCoordinates)
    {
        return new ScenePrimitive("triangle",
            [
                new SceneVertex(Vector3.Zero, Vector3.UnitZ, Vector4.One, Vector2.Zero),
                new SceneVertex(Vector3.UnitX, Vector3.UnitZ, Vector4.One, Vector2.UnitX),
                new SceneVertex(Vector3.UnitY, Vector3.UnitZ, Vector4.One, Vector2.UnitY)
            ], [0, 1, 2], 0,
            additionalTextureCoordinates: extraCoordinates
                ?
                [
                    new SceneTextureCoordinates([Vector2.One, Vector2.Zero, Vector2.UnitX],
                        TestContext.Current.CancellationToken)
                ]
                : []);
    }

    /// <summary>
    ///     Supplies the indexed material domain; Core only checks the encoded image signature and never decodes this
    ///     fixture.
    /// </summary>
    private static ModelDocument Document(SceneMaterial material, params ScenePrimitive[] primitives)
    {
        return new ModelDocument("fixture", "color",
            [new SceneDefinition("scene", [0])], [new SceneNode("node", Matrix4x4.Identity, meshIndex: 0)],
            [new SceneMesh("mesh", primitives)], [material],
            [new SceneImage("image", [137, 80, 78, 71, 13, 10, 26, 10])],
            [new SceneSampler(SceneTextureWrap.Repeat, SceneTextureWrap.Repeat)]);
    }
}
