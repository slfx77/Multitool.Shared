using System.Numerics;
using Slfx77.Multitool.Core.Models;
using Xunit;

namespace Slfx77.Multitool.Core.Tests;

/// <summary>Checks owned authored UV sets and exact per-material, per-primitive coordinate domains.</summary>
public sealed class SceneTextureCoordinatesTests
{
    /// <summary>Caller mutations cannot change coordinates or set order, and values outside the unit interval remain authored.</summary>
    [Fact]
    public void CoordinatesAndPrimitiveSetOrderAreOwned()
    {
        Vector2[] values = [new(-2, 3), new(4, -5), new(6, 7)];
        var first = new SceneTextureCoordinates(values, TestContext.Current.CancellationToken);
        var second = Coordinates(2);
        SceneTextureCoordinates[] sets = [first, second];
        var primitive = Primitive("surface", sets);
        values[0] = Vector2.Zero;
        sets[0] = second;

        Assert.Same(first, primitive.AdditionalTextureCoordinates[0]);
        Assert.Same(second, primitive.AdditionalTextureCoordinates[1]);
        Assert.Equal(new Vector2(-2, 3), first.Values[0]);
        Assert.Equal(new Vector2(4, -5), first.Values[1]);
        Assert.Equal(Vector2.Zero, primitive.Vertices[0].TexCoord);
        var collection = Assert.IsAssignableFrom<IList<Vector2>>(first.Values);
        Assert.True(collection.IsReadOnly);
        Assert.Throws<NotSupportedException>(() => collection[0] = Vector2.One);
        SceneValidation.Validate(Document(Material(0, 1), primitive), TestContext.Current.CancellationToken);
    }

    /// <summary>The existing positional binding and its two-value deconstruction retain UV0 by default.</summary>
    [Fact]
    public void ExistingBindingConstructionAndDeconstructionRemainCompatible()
    {
        var binding = new SceneTextureBinding(7, 11);
        var (image, sampler) = binding;
        Assert.Equal(7, image);
        Assert.Equal(11, sampler);
        Assert.Equal(0, binding.TextureCoordinateSet);
        Assert.Equal(3, (binding with { TextureCoordinateSet = 3 }).TextureCoordinateSet);
        Assert.Equal(0, binding.TextureCoordinateSet);
    }

    /// <summary>All six material slots can select separate authored sets without modifying UV0 or each other's bindings.</summary>
    [Fact]
    public void SixMaterialSlotsAcceptIndependentCoordinateSets()
    {
        var material = new SceneMaterial("surface", Vector4.One, Binding(0), unlit: false)
        {
            LightingModel = SceneLightingModel.MetallicRoughness,
            NormalTexture = Binding(1),
            MetallicRoughnessTexture = Binding(2),
            SpecularTexture = Binding(3),
            OcclusionTexture = Binding(4),
            EmissiveTexture = Binding(5),
            EmissiveFactor = Vector3.One
        };
        var primitive = Primitive("surface",
            [Coordinates(1), Coordinates(2), Coordinates(3), Coordinates(4), Coordinates(5)]);
        SceneValidation.Validate(Document(material, primitive), TestContext.Current.CancellationToken);

        Assert.Equal(0, material.Texture!.Value.TextureCoordinateSet);
        Assert.Equal(1, material.NormalTexture!.Value.TextureCoordinateSet);
        Assert.Equal(2, material.MetallicRoughnessTexture!.Value.TextureCoordinateSet);
        Assert.Equal(3, material.SpecularTexture!.Value.TextureCoordinateSet);
        Assert.Equal(4, material.OcclusionTexture!.Value.TextureCoordinateSet);
        Assert.Equal(5, material.EmissiveTexture!.Value.TextureCoordinateSet);
        Assert.Equal(new Vector2(5, -5), primitive.AdditionalTextureCoordinates[4].Values[0]);
    }

    /// <summary>A positive UV binding on an unused material has no primitive domain to require.</summary>
    [Fact]
    public void UnusedPositiveBindingDoesNotRequireAnInventedVertexDomain()
    {
        SceneValidation.Validate(Document(Material(0, 3)), TestContext.Current.CancellationToken);
    }

    /// <summary>Even an unbound coordinate set must preserve exactly one value for each render vertex.</summary>
    /// <param name="count">An incorrect count for the three-vertex primitive.</param>
    [Theory]
    [InlineData(0)]
    [InlineData(2)]
    [InlineData(4)]
    public void UnboundSetsWithWrongLengthsAreRejected(int count)
    {
        var coordinates = new SceneTextureCoordinates(Enumerable.Repeat(Vector2.Zero, count),
            TestContext.Current.CancellationToken);
        var error = Assert.Throws<InvalidDataException>(() => SceneValidation.Validate(
            Document(Material(0, 0), Primitive("surface", [coordinates])), TestContext.Current.CancellationToken));
        Assert.Contains("vertex domain", error.Message, StringComparison.Ordinal);
    }

    /// <summary>All retained coordinate sets are validated, including sets not used by a texture binding.</summary>
    /// <param name="u">The first component containing either a valid value or the malformed component.</param>
    /// <param name="v">The second component containing either a valid value or the malformed component.</param>
    [Theory]
    [InlineData(float.NaN, 0)]
    [InlineData(0, float.NaN)]
    [InlineData(float.PositiveInfinity, 0)]
    [InlineData(0, float.NegativeInfinity)]
    public void NonfiniteUnboundCoordinatesAreRejected(float u, float v)
    {
        var coordinates = new SceneTextureCoordinates([Vector2.Zero, new Vector2(u, v), Vector2.One],
            TestContext.Current.CancellationToken);
        var error = Assert.Throws<InvalidDataException>(() => SceneValidation.Validate(
            Document(Material(0, 0), Primitive("surface", [coordinates])), TestContext.Current.CancellationToken));
        Assert.Contains("finite", error.Message, StringComparison.Ordinal);
    }

    /// <summary>Every material slot rejects a negative set even when no geometry refers to the material.</summary>
    /// <param name="slot">Base color, normal, metallic-roughness, specular, occlusion or emission in that order.</param>
    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    [InlineData(4)]
    [InlineData(5)]
    public void NegativeBindingsOnUnusedMaterialsAreRejected(int slot)
    {
        var error = Assert.Throws<InvalidDataException>(() => SceneValidation.Validate(
            Document(Material(slot, -1)), TestContext.Current.CancellationToken));
        Assert.Contains("texture-coordinate set -1", error.Message, StringComparison.Ordinal);
    }

    /// <summary>A shared material's UV requirement applies to every using primitive, not just the first one.</summary>
    /// <param name="slot">The texture slot whose UV1 binding must be available on both primitives.</param>
    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    [InlineData(4)]
    [InlineData(5)]
    public void MissingSetOnSecondPrimitiveIsRejectedForEverySlot(int slot)
    {
        var first = Primitive("has UV1", [Coordinates(1)]);
        var second = Primitive("missing UV1", []);
        var error = Assert.Throws<InvalidDataException>(() => SceneValidation.Validate(
            Document(Material(slot, 1), first, second), TestContext.Current.CancellationToken));
        Assert.Contains("missing UV1", error.Message, StringComparison.Ordinal);
    }

    /// <summary>Cancellation before construction does not begin enumerating caller-owned data.</summary>
    [Fact]
    public void PreCanceledCopyDoesNotEnumerateSource()
    {
        var enumerated = false;
        var source = Enumerable.Range(0, 3).Select(index =>
        {
            enumerated = true;
            return new Vector2(index, index);
        });
        var token = new CancellationToken(true);
        var error = Assert.Throws<OperationCanceledException>(() => new SceneTextureCoordinates(source, token));
        Assert.Equal(token, error.CancellationToken);
        Assert.False(enumerated);
    }

    /// <summary>A lazy copy observes mid-enumeration cancellation, stops bounded work and disposes its enumerator.</summary>
    [Fact]
    public void CopyCancellationDisposesPartiallyReadEnumeration()
    {
        using var cancellation = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        var visited = 0;
        var disposed = false;
        var source = CancelingCoordinates(cancellation, () => visited++, () => disposed = true);
        var error = Assert.Throws<OperationCanceledException>(() =>
            new SceneTextureCoordinates(source, cancellation.Token));
        Assert.Equal(cancellation.Token, error.CancellationToken);
        Assert.InRange(visited, 513, 1025);
        Assert.True(disposed);
    }

    /// <summary>Creates an image/sampler binding addressing the requested coordinate set.</summary>
    /// <param name="set">The authored set index, including malformed values used in validation checks.</param>
    /// <returns>A binding to the fixture's sole image and sampler.</returns>
    private static SceneTextureBinding Binding(int set)
    {
        return new SceneTextureBinding(0, 0) { TextureCoordinateSet = set };
    }

    /// <summary>Creates a lit material with exactly one texture slot bound.</summary>
    /// <param name="slot">Base color, normal, metallic-roughness, specular, occlusion or emission in that order.</param>
    /// <param name="set">The selected authored coordinate index.</param>
    /// <returns>A material whose unrelated factors and slots are valid defaults.</returns>
    private static SceneMaterial Material(int slot, int set)
    {
        return slot switch
        {
            0 => new SceneMaterial("surface", Vector4.One, Binding(set), unlit: false),
            1 => new SceneMaterial("surface", Vector4.One, unlit: false) { NormalTexture = Binding(set) },
            2 => new SceneMaterial("surface", Vector4.One, unlit: false) { MetallicRoughnessTexture = Binding(set) },
            3 => new SceneMaterial("surface", Vector4.One, unlit: false) { SpecularTexture = Binding(set) },
            4 => new SceneMaterial("surface", Vector4.One, unlit: false) { OcclusionTexture = Binding(set) },
            5 => new SceneMaterial("surface", Vector4.One, unlit: false) { EmissiveTexture = Binding(set) },
            _ => throw new ArgumentOutOfRangeException(nameof(slot))
        };
    }

    /// <summary>Creates three finite authored values that identify their additional coordinate set.</summary>
    /// <param name="set">The distinguishable finite offset.</param>
    /// <returns>An owned three-value domain.</returns>
    private static SceneTextureCoordinates Coordinates(int set)
    {
        return new SceneTextureCoordinates(
            [new Vector2(set, -set), new Vector2(set + 1, -set), new Vector2(set, 1 - set)],
            TestContext.Current.CancellationToken);
    }

    /// <summary>Creates indexed geometry with ordinary UV0 and the supplied additional coordinate sets.</summary>
    /// <param name="name">A primitive label used to distinguish validation failures.</param>
    /// <param name="coordinates">Already owned sets beginning with UV1.</param>
    /// <returns>A valid single-triangle primitive bound to material zero.</returns>
    private static ScenePrimitive Primitive(string name, IEnumerable<SceneTextureCoordinates> coordinates)
    {
        return new ScenePrimitive(name,
        [
            new SceneVertex(Vector3.Zero, Vector3.UnitZ, Vector4.One, Vector2.Zero),
            new SceneVertex(Vector3.UnitX, Vector3.UnitZ, Vector4.One, Vector2.UnitX),
            new SceneVertex(Vector3.UnitY, Vector3.UnitZ, Vector4.One, Vector2.UnitY)
        ], [0, 1, 2], 0, additionalTextureCoordinates: coordinates);
    }

    /// <summary>Creates a complete scene with one valid PNG and sampler, optionally leaving its material unused.</summary>
    /// <param name="material">The material under validation.</param>
    /// <param name="primitives">Optional primitives sharing the material.</param>
    /// <returns>An otherwise valid scene containing the exact supplied geometry.</returns>
    private static ModelDocument Document(SceneMaterial material, params ScenePrimitive[] primitives)
    {
        var png = Convert.FromBase64String(
            "iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAQAAAC1HAwCAAAAC0lEQVR42mP8/x8AAwMCAO+jr8cAAAAASUVORK5CYII=");
        return new ModelDocument("fixture", "coordinates",
            [new SceneDefinition("scene", primitives.Length == 0 ? [] : [0])],
            primitives.Length == 0 ? [] : [new SceneNode("surface", Matrix4x4.Identity, meshIndex: 0)],
            primitives.Length == 0 ? [] : [new SceneMesh("surface", primitives)],
            [material], [new SceneImage("pixel", png)],
            [new SceneSampler(SceneTextureWrap.Repeat, SceneTextureWrap.Repeat)]);
    }

    /// <summary>Supplies more than one cancellation-check interval and signals disposal even after a partial copy.</summary>
    /// <param name="cancellation">Canceled after a bounded prefix has been yielded.</param>
    /// <param name="visited">Records each requested value without retaining the values.</param>
    /// <param name="disposed">Records enumeration cleanup.</param>
    /// <returns>A lazy source whose pending remainder must not be copied after cancellation.</returns>
    private static IEnumerable<Vector2> CancelingCoordinates(CancellationTokenSource cancellation,
        Action visited, Action disposed)
    {
        try
        {
            for (var index = 0; index < 4096; index++)
            {
                visited();
                if (index == 512)
                {
                    cancellation.Cancel();
                }

                yield return new Vector2(index, index);
            }
        }
        finally
        {
            disposed();
        }
    }
}
