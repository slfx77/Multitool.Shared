using System.Numerics;
using System.Text.Json;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Media.Models.Import;
using Xunit;

namespace Slfx77.Multitool.Media.Tests;

/// <summary>Checks real GLB strip and fan import against independent expected topology and unchanged vertex domains.</summary>
public sealed class SceneGlbTriangleTopologyTests
{
    /// <summary>
    ///     Indexed strips and fans retain repeated source indices and alternate strip winding across degenerate
    ///     triangles.
    /// </summary>
    /// <param name="mode">The authored glTF triangle-strip or triangle-fan mode.</param>
    [Theory]
    [InlineData(5)]
    [InlineData(6)]
    public void IndexedTopologyPreservesDegeneratesAndEveryVertexAttribute(int mode)
    {
        var source = GlbImportFixture.Encode(Source());
        var baseline =
            SceneGlbImporter.Read(source, "triangles", cancellationToken: TestContext.Current.CancellationToken);
        var bytes = GlbImportFixture.Edit(source, root => root["meshes"]![0]!["primitives"]![0]!["mode"] = mode);
        var unchanged = bytes.ToArray();
        var document =
            SceneGlbImporter.Read(bytes, "expanded", cancellationToken: TestContext.Current.CancellationToken);
        int[] expected = mode == 5
            ? [4, 1, 1, 3, 1, 1, 1, 3, 0, 5, 0, 3]
            : [4, 1, 1, 4, 1, 3, 4, 3, 0, 4, 0, 5];
        Assert.Equal(expected, document.Meshes[0].Primitives[0].Indices);
        Assert.Equal(unchanged, bytes);
        AssertDomains(baseline, document);
        using var metadata = JsonDocument.Parse(document.ExtrasJson!);
        Assert.Equal(mode, metadata.RootElement.GetProperty("glTF").GetProperty("meshes")[0]
            .GetProperty("primitives")[0].GetProperty("mode").GetInt32());
    }

    /// <summary>Nonindexed topology uses consecutive source vertices without copying vertices into triangle order.</summary>
    /// <param name="mode">The authored glTF triangle-strip or triangle-fan mode.</param>
    [Theory]
    [InlineData(5)]
    [InlineData(6)]
    public void NonindexedTopologyPreservesTheOriginalVertexDomain(int mode)
    {
        var source = GlbImportFixture.Encode(Source());
        var baseline =
            SceneGlbImporter.Read(source, "triangles", cancellationToken: TestContext.Current.CancellationToken);
        var bytes = GlbImportFixture.Edit(source, root =>
        {
            var primitive = root["meshes"]![0]!["primitives"]![0]!.AsObject();
            primitive["mode"] = mode;
            primitive.Remove("indices");
        });
        var document =
            SceneGlbImporter.Read(bytes, "nonindexed", cancellationToken: TestContext.Current.CancellationToken);
        int[] expected = mode == 5
            ? [0, 1, 2, 3, 2, 1, 2, 3, 4, 5, 4, 3]
            : [0, 1, 2, 0, 2, 3, 0, 3, 4, 0, 4, 5];
        Assert.Equal(expected, document.Meshes[0].Primitives[0].Indices);
        AssertDomains(baseline, document);
    }

    /// <summary>Creates six distinct vertices with ordered skin, morph, color, tangent and multiple-UV attributes.</summary>
    /// <returns>A valid triangle source whose six indices can independently be reinterpreted as a strip or fan.</returns>
    private static ModelDocument Source()
    {
        var vertices = Enumerable.Range(0, 6).Select(index => new SceneVertex(
            new Vector3(index / 2, index % 2, 0), Vector3.UnitZ,
            new Vector4(index / 10f, .3f, .7f, 1), new Vector2(index / 4f, index / 8f))).ToArray();
        var primitive = new ScenePrimitive("source", vertices, [4, 1, 1, 3, 0, 5], 0,
            morphTargets:
            [
                new SceneMorphTarget("pose",
                    Enumerable.Range(0, 6).Select(index => new Vector3(index / 10f, 0, 0)),
                    Enumerable.Range(0, 6).Select(index => new Vector3(0, index / 20f, 0)),
                    Enumerable.Range(0, 6).Select(index => new Vector3(0, 0, index / 30f)))
            ],
            skinInfluences: new SceneSkinInfluences(2, Enumerable.Range(0, 12).Select(index => index % 2),
                Enumerable.Range(0, 12).Select(index => index % 2 == 0 ? .25f : .75f)),
            tangents: new SceneTangents(Enumerable.Range(0, 6)
                .Select(index => new Vector4(1, 0, 0, index % 2 == 0 ? 1 : -1))),
            additionalTextureCoordinates:
            [
                new SceneTextureCoordinates(
                    Enumerable.Range(0, 6).Select(index => new Vector2(-index, index + 1)),
                    TestContext.Current.CancellationToken)
            ]);
        return new ModelDocument("fixture", "topology", [new SceneDefinition("scene", [0, 1])],
            [
                new SceneNode("mesh", new SceneTrs(Vector3.Zero, Quaternion.Identity, Vector3.One), meshIndex: 0,
                    skinIndex: 0, morphWeights: [.5f]),
                new SceneNode("joint-a", Matrix4x4.Identity, [2]), new SceneNode("joint-b", Matrix4x4.Identity)
            ],
            [new SceneMesh("mesh", [primitive], morphWeights: [.25f])],
            [new SceneMaterial("unlit", Vector4.One, unlit: true)],
            skins: [new SceneSkin("skin", [1, 2], [Matrix4x4.Identity, Matrix4x4.Identity])]);
    }

    /// <summary>Compares the independently imported triangle baseline's complete attribute and binding domains.</summary>
    /// <param name="baseline">The source imported without changing its triangle-list mode.</param>
    /// <param name="actual">The normalized strip or fan import.</param>
    private static void AssertDomains(ModelDocument baseline, ModelDocument actual)
    {
        var expected = baseline.Meshes[0].Primitives[0];
        var primitive = actual.Meshes[0].Primitives[0];
        Assert.Equal(6, primitive.Vertices.Count);
        Assert.Equal(expected.Vertices, primitive.Vertices);
        Assert.Equal(expected.MaterialIndex, primitive.MaterialIndex);
        Assert.Equal(expected.ColorEncoding, primitive.ColorEncoding);
        Assert.Equal(expected.Tangents!.Values, primitive.Tangents!.Values);
        Assert.Equal(Assert.Single(expected.AdditionalTextureCoordinates).Values,
            Assert.Single(primitive.AdditionalTextureCoordinates).Values);
        Assert.Equal(expected.SkinInfluences!.InfluencesPerVertex, primitive.SkinInfluences!.InfluencesPerVertex);
        Assert.Equal(expected.SkinInfluences.JointIndices, primitive.SkinInfluences.JointIndices);
        Assert.Equal(expected.SkinInfluences.Weights, primitive.SkinInfluences.Weights);
        var expectedMorph = Assert.Single(expected.MorphTargets);
        var morph = Assert.Single(primitive.MorphTargets);
        Assert.Equal(expectedMorph.Name, morph.Name);
        Assert.Equal(expectedMorph.PositionDeltas, morph.PositionDeltas);
        Assert.Equal(expectedMorph.NormalDeltas, morph.NormalDeltas);
        Assert.Equal(expectedMorph.TangentDeltas, morph.TangentDeltas);
        Assert.Equal(baseline.Meshes[0].MorphWeights, actual.Meshes[0].MorphWeights);
        Assert.Equal(baseline.Nodes[0].MorphWeights, actual.Nodes[0].MorphWeights);
        Assert.Equal(baseline.Skins[0].JointNodeIndices, actual.Skins[0].JointNodeIndices);
        Assert.Equal(baseline.Skins[0].InverseBindMatrices, actual.Skins[0].InverseBindMatrices);
    }
}
