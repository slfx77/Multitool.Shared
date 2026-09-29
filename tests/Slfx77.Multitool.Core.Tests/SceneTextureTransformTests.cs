using System.Numerics;
using Slfx77.Multitool.Core.Models;
using Xunit;

namespace Slfx77.Multitool.Core.Tests;

/// <summary>Checks affine UV semantics, original binding identity and scene-level transform admission.</summary>
public sealed class SceneTextureTransformTests
{
    /// <summary>Existing bindings keep their original source set and no transform allocation or semantic change.</summary>
    [Fact]
    public void ExistingBindingsRetainIdentityMapping()
    {
        var binding = new SceneTextureBinding(3, 5) { TextureCoordinateSet = 4 };
        Assert.Null(binding.Transform);
        Assert.Equal(4, binding.EffectiveTextureCoordinateSet);
        Assert.Equal(Matrix3x2.Identity, SceneTextureTransform.Identity.ToMatrix());
        Assert.Equal((3, 5), (binding.ImageIndex, binding.SamplerIndex));
    }

    /// <summary>
    ///     The published matrix applies nonuniform/reflected scale, counterclockwise rotation and translation in that
    ///     order.
    /// </summary>
    [Fact]
    public void TransformUsesScaleThenRotationThenOffset()
    {
        var transform = new SceneTextureTransform(new Vector2(5, -3), new Vector2(2, -4), MathF.PI / 2);
        // (3,2) -> (6,-8) -> (8,6) -> (13,3), independently of matrix implementation.
        var actual = Vector2.Transform(new Vector2(3, 2), transform.ToMatrix());
        Assert.InRange(actual.X, 12.99999f, 13.00001f);
        Assert.InRange(actual.Y, 2.99999f, 3.00001f);
        var collapsed = new SceneTextureTransform(new Vector2(-4, 7), Vector2.Zero, 2);
        Assert.Equal(new Vector2(-4, 7), Vector2.Transform(new Vector2(999, -42), collapsed.ToMatrix()));
    }

    /// <summary>An override selects the present source domain while retaining the original fallback identity and coordinates.</summary>
    [Fact]
    public void OverrideDoesNotRewriteTheOriginalBindingOrVertices()
    {
        var binding = new SceneTextureBinding(0, 0)
        {
            TextureCoordinateSet = 7,
            Transform = SceneTextureTransform.Identity with { TextureCoordinateOverride = 0 }
        };
        var scene = Document(binding);
        SceneValidation.Validate(scene, TestContext.Current.CancellationToken);
        Assert.Equal(7, binding.TextureCoordinateSet);
        Assert.Equal(0, binding.EffectiveTextureCoordinateSet);
        Assert.Equal(new Vector2(-2, 3), scene.Meshes[0].Primitives[0].Vertices[0].TexCoord);
        Assert.Empty(scene.Meshes[0].Primitives[0].AdditionalTextureCoordinates);
        var invalid = binding with
        {
            Transform = SceneTextureTransform.Identity with { TextureCoordinateOverride = 1 }
        };
        Assert.Throws<InvalidDataException>(() =>
            SceneValidation.Validate(Document(invalid), TestContext.Current.CancellationToken));
    }

    /// <summary>Invalid transform values are rejected before either serialization or native staging can use them.</summary>
    /// <param name="field">The malformed offset, scale, rotation or coordinate override.</param>
    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    [InlineData(4)]
    [InlineData(5)]
    public void InvalidParametersFailSceneValidation(int field)
    {
        var transform = field switch
        {
            0 => SceneTextureTransform.Identity with { Offset = new Vector2(float.NaN, 0) },
            1 => SceneTextureTransform.Identity with { Offset = new Vector2(0, float.PositiveInfinity) },
            2 => SceneTextureTransform.Identity with { Scale = new Vector2(float.NegativeInfinity, 1) },
            3 => SceneTextureTransform.Identity with { Scale = new Vector2(1, float.NaN) },
            4 => SceneTextureTransform.Identity with { Rotation = float.PositiveInfinity },
            _ => SceneTextureTransform.Identity with { TextureCoordinateOverride = -1 }
        };
        Assert.Throws<InvalidDataException>(() => transform.ToMatrix());
        Assert.Throws<InvalidDataException>(() => SceneValidation.Validate(
            Document(new SceneTextureBinding(0, 0) { Transform = transform }), TestContext.Current.CancellationToken));
    }

    /// <summary>Creates one indexed scene without loading image pixels or inventing additional UV sets.</summary>
    /// <param name="binding">The binding under validation.</param>
    /// <returns>A complete source domain with one image, sampler, material, mesh and placement.</returns>
    private static ModelDocument Document(SceneTextureBinding binding)
    {
        var primitive = new ScenePrimitive("triangle",
        [
            new SceneVertex(Vector3.Zero, Vector3.UnitZ, Vector4.One, new Vector2(-2, 3)),
            new SceneVertex(Vector3.UnitX, Vector3.UnitZ, Vector4.One, Vector2.UnitX),
            new SceneVertex(Vector3.UnitY, Vector3.UnitZ, Vector4.One, Vector2.UnitY)
        ], [0, 1, 2], 0);
        return new ModelDocument("UV transform", "synthetic",
            [new SceneDefinition("scene", [0])], [new SceneNode("node", Matrix4x4.Identity, meshIndex: 0)],
            [new SceneMesh("mesh", [primitive])], [new SceneMaterial("surface", Vector4.One, binding)],
            [new SceneImage("image", [137, 80, 78, 71, 13, 10, 26, 10])], [new SceneSampler()]);
    }
}
