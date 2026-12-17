using System.Numerics;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.WinUI.Direct3D12.Scenes;
using Xunit;

namespace Slfx77.Multitool.WinUI.Direct3D12.Tests;

/// <summary>Checks per-map coordinate selection across original vertex identities and rigid basis packing.</summary>
public sealed class SceneTextureCoordinateSelectionTests
{
    /// <summary>Each material map may share an image while selecting a different authored coordinate domain.</summary>
    [Fact]
    public void EveryMapUsesItsOwnSetWithoutAGpuSlotIndexLimit()
    {
        var source = Primitive();
        var material = new SceneMaterial("maps", Vector4.One, Binding(7), unlit: false)
        {
            NormalTexture = Binding(1), OcclusionTexture = Binding(2),
            MetallicRoughnessTexture = Binding(3), SpecularTexture = Binding(4), EmissiveTexture = Binding(5),
            SpecularColorTexture = Binding(6), TransmissionTexture = Binding(8)
        };
        var selection = new SceneTextureCoordinateSelection(source, material);
        for (var index = 0; index < source.Vertices.Count; index++)
        {
            var vertex = source.Vertices[index];
            var selected = selection.Read(index, vertex.TexCoord);
            Assert.Equal(Coordinate(7, index), selected.BaseColor);
            Assert.Equal(Coordinate(1, index), selected.Normal);
            Assert.Equal(Coordinate(2, index), selected.Occlusion);
            Assert.Equal(Coordinate(3, index), selected.MetallicRoughness);
            Assert.Equal(Coordinate(4, index), selected.Specular);
            Assert.Equal(Coordinate(5, index), selected.Emissive);
            Assert.Equal(Coordinate(6, index), selected.SpecularColor);
            Assert.Equal(Coordinate(8, index), selected.Transmission);

            var packed = SceneGpuVertex.FromRigidBasis(vertex, Vector3.One, Vector3.UnitZ,
                new Vector4(1, 0, 0, -1), Matrix4x4.CreateScale(2, 3, 4), selected);
            Assert.Equal(selected.BaseColor, packed.TexCoord);
            Assert.Equal(selected.Normal, packed.NormalTexCoord);
            Assert.Equal(selected.Occlusion, packed.OcclusionTexCoord);
            Assert.Equal(selected.MetallicRoughness, packed.MetallicRoughnessTexCoord);
            Assert.Equal(selected.Specular, packed.SpecularTexCoord);
            Assert.Equal(selected.Emissive, packed.EmissiveTexCoord);
            Assert.Equal(selected.SpecularColor, packed.SpecularColorTexCoord);
            Assert.Equal(selected.Transmission, packed.TransmissionTexCoord);
            Assert.Equal(new Vector3(2, 0, 0), packed.Tangent);
            Assert.Equal(new Vector3(0, -3, 0), packed.Bitangent);
        }
    }

    /// <summary>Old callers and absent maps retain the original primary coordinates, including wrap-range values.</summary>
    [Fact]
    public void DefaultMaterialKeepsTheOriginalPrimaryCoordinates()
    {
        var primitive = Primitive();
        var selection = new SceneTextureCoordinateSelection(primitive, null);
        var primary = new Vector2(-3.25f, 9.5f);
        var selected = selection.Read(1, primary);
        Assert.Equal(
            new SceneGpuTextureCoordinates(primary, primary, primary, primary, primary, primary, primary, primary,
                primary, primary, primary),
            selected);
    }

    /// <summary>Unvalidated direct callers cannot replace an absent authored coordinate domain with UV0.</summary>
    /// <param name="coordinateSet">A negative index or an index beyond all source domains.</param>
    [Theory]
    [InlineData(-1)]
    [InlineData(9)]
    public void MissingSetsAreRejectedInsteadOfFallingBack(int coordinateSet)
    {
        var material = new SceneMaterial("invalid", Vector4.One, Binding(coordinateSet));
        Assert.Throws<InvalidDataException>(() => new SceneTextureCoordinateSelection(Primitive(), material));
    }

    /// <summary>A zero transmission factor cannot bypass validation of its retained map's coordinate domain.</summary>
    /// <param name="coordinateSet">A negative index or an index beyond the available authored domains.</param>
    [Theory]
    [InlineData(-1)]
    [InlineData(9)]
    public void ZeroTransmissionFactorDoesNotBypassMapCoordinateValidation(int coordinateSet)
    {
        var material = new SceneMaterial("inactive transmission", Vector4.One, unlit: false)
        {
            LightingModel = SceneLightingModel.MetallicRoughness,
            TransmissionFactor = 0,
            TransmissionTexture = Binding(coordinateSet)
        };

        Assert.Throws<InvalidDataException>(() => new SceneTextureCoordinateSelection(Primitive(), material));
    }

    /// <summary>Creates independently identifiable coordinate domains with a repeated position and distinct vertex identities.</summary>
    /// <returns>Three original vertices and eight additional owned coordinate sets.</returns>
    private static ScenePrimitive Primitive()
    {
        return new ScenePrimitive("uv domains",
            Enumerable.Range(0, 3).Select(index => new SceneVertex(Vector3.Zero, Vector3.UnitZ,
                Vector4.One, Coordinate(0, index))), [0, 1, 2],
            additionalTextureCoordinates: Enumerable.Range(1, 8).Select(set => new SceneTextureCoordinates(
                Enumerable.Range(0, 3).Select(index => Coordinate(set, index)))));
    }

    /// <summary>Returns a map binding whose source identity remains the same across independent UV selections.</summary>
    /// <param name="set">The authored coordinate-set index.</param>
    /// <returns>An exact same-image/sampler binding with the supplied coordinate selection.</returns>
    private static SceneTextureBinding Binding(int set)
    {
        return new SceneTextureBinding(0, 0) { TextureCoordinateSet = set };
    }

    /// <summary>Supplies distinct, unquantized values for every source set and vertex.</summary>
    /// <param name="set">The source set index.</param>
    /// <param name="vertex">The original vertex index.</param>
    /// <returns>A pair deliberately containing negative and greater-than-one coordinates.</returns>
    private static Vector2 Coordinate(int set, int vertex)
    {
        return new Vector2(set * 10.25f + vertex, -set - vertex * 0.375f);
    }
}
