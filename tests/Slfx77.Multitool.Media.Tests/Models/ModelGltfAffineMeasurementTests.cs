// SPDX-License-Identifier: 0BSD

using System.Numerics;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Media.Models;
using Xunit;

namespace Slfx77.Multitool.Media.Tests.Models;

/// <summary>Checks static affine error against independent geometric results, including morphs and complete skin lanes.</summary>
public sealed class ModelGltfAffineMeasurementTests
{
    /// <summary>A deliberate three-by-four translation has five units of error before the requested output scaling.</summary>
    [Fact]
    public void HelperOffsetMeasuresKnownEuclideanErrorAndOutputFactor()
    {
        var mesh = Mesh(2);
        var before = Document([new SceneNode("original", Matrix4x4.Identity, meshIndex: 0)], [0], mesh);
        var after = Document([
            new SceneNode("original", Matrix4x4.Identity, meshIndex: 0),
            new SceneNode("helper", Matrix4x4.CreateTranslation(3, 4, 0), [0])
        ], [1], mesh);

        var error = ModelGltfAffineMeasurement.Measure(before, after, 2.5, TestContext.Current.CancellationToken);

        Assert.Equal(12.5, error);
        Assert.Equal(Matrix4x4.Identity, before.Nodes[0].LocalTransform);
        Assert.Equal(new Vector3(2, 0, 0), before.Meshes[0].Primitives[0].Vertices[0].Position);
    }

    /// <summary>The fifth skin lane changes a point by ten units; the same unbound influence buffers remain rigid.</summary>
    /// <param name="bound">Whether the placement actually binds the complete five-lane skin.</param>
    /// <param name="expected">The independent weighted error; joint and mesh origins remain zero.</param>
    [Theory]
    [InlineData(true, 10)]
    [InlineData(false, 0)]
    public void CompleteSkinLanesAreMeasuredWithoutApplyingSkinnedMeshWorld(bool bound, double expected)
    {
        var influences = new SceneSkinInfluences(5,
            [0, 1, 2, 3, 4, 0, 1, 2, 3, 4, 0, 1, 2, 3, 4],
            [
                .125f, .125f, .125f, .125f, .5f, .125f, .125f, .125f, .125f, .5f,
                .125f, .125f, .125f, .125f, .5f
            ]);
        var mesh = Mesh(10, influences);
        var skin = new SceneSkin("rig", [2, 3, 4, 5, 6],
            Enumerable.Repeat(Matrix4x4.Identity, 5), 1);
        var nodes = new List<SceneNode>
        {
            new("placement", Matrix4x4.CreateScale(100), meshIndex: 0, skinIndex: bound ? 0 : null),
            new("skeleton", Matrix4x4.Identity, [2, 3, 4, 5, 6])
        };
        for (var index = 0; index < 5; index++)
        {
            nodes.Add(new SceneNode("joint", Matrix4x4.Identity));
        }

        var before = Document(nodes, [0, 1], mesh, [skin]);
        nodes[1] = new SceneNode("skeleton", Matrix4x4.Identity, [2, 3, 4, 5, 7]);
        nodes.Add(new SceneNode("fifth-joint helper", Matrix4x4.CreateScale(3, 1, 1), [6]));
        var after = Document(nodes, [0, 1], mesh, [skin]);

        var error = ModelGltfAffineMeasurement.Measure(before, after, 1, TestContext.Current.CancellationToken);

        // The fifth joint moves X=10 to X=30; its exact half weight contributes 10.
        // The placement's X100 transform affects only the unbound case, whose static transform did not change.
        Assert.Equal(expected, error);
        Assert.Equal(5, influences.InfluencesPerVertex);
        Assert.Equal(Matrix4x4.Identity, skin.InverseBindMatrices[4]);
        Assert.Equal(new[] { 2, 3, 4, 5, 6 }, before.Nodes[1].Children);
    }

    /// <summary>Static morph measurement uses an authored node override when present and otherwise inherits mesh defaults.</summary>
    /// <param name="nodeOverride">Whether to override the mesh's quarter weight with a three-quarter instance weight.</param>
    /// <param name="expected">The morphed X position, which equals the error from doubling its X coordinate.</param>
    [Theory]
    [InlineData(false, 4)]
    [InlineData(true, 8)]
    public void DefaultMorphWeightsRespectInstanceOverrides(bool nodeOverride, double expected)
    {
        var target = new SceneMorphTarget("shift", Enumerable.Repeat(new Vector3(8, 0, 0), 3));
        var mesh = Mesh(2, target: target, weights: [.25f]);
        float[]? weights = nodeOverride ? [.75f] : null;
        var original = new SceneNode("morphed", Matrix4x4.Identity, meshIndex: 0, morphWeights: weights);
        var before = Document([original], [0], mesh);
        var after = Document([
            new SceneNode("morphed", Matrix4x4.Identity, meshIndex: 0, morphWeights: weights),
            new SceneNode("helper", Matrix4x4.CreateScale(2, 1, 1), [0])
        ], [1], mesh);

        var error = ModelGltfAffineMeasurement.Measure(before, after, 1, TestContext.Current.CancellationToken);

        Assert.Equal(expected, error);
        Assert.Equal(new Vector3(8, 0, 0), target.PositionDeltas[0]);
        Assert.Equal(.25f, mesh.MorphWeights![0]);
    }

    /// <summary>Original node origins contribute evidence even when the source contains no drawn geometry.</summary>
    [Fact]
    public void NodeOriginsAreMeasuredWithoutMeshes()
    {
        var node = new SceneNode("empty", Matrix4x4.CreateTranslation(2, 0, 0));
        var before = Document([node], [0]);
        var after = Document([node, new SceneNode("helper", Matrix4x4.CreateScale(2), [0])], [1]);

        Assert.Equal(6, ModelGltfAffineMeasurement.Measure(before, after, 3, TestContext.Current.CancellationToken));
    }

    /// <summary>The source correspondence guard prevents geometry changes from being disguised as transform error.</summary>
    [Fact]
    public void ChangedPreparedMeshRejectsMeasurement()
    {
        var node = new SceneNode("placement", Matrix4x4.Identity, meshIndex: 0);
        var before = Document([node], [0], Mesh(2));
        var after = Document([node], [0], Mesh(3));

        Assert.Throws<InvalidDataException>(() => ModelGltfAffineMeasurement.Measure(before, after, 1,
            TestContext.Current.CancellationToken));
    }

    /// <summary>Absolute target positions cannot be reinterpreted as relative deltas by the static error path.</summary>
    [Fact]
    public void UnloweredAbsoluteMorphRejectsMeasurement()
    {
        var target =
            new SceneMorphTarget("absolute", [], absolutePositions: Enumerable.Repeat(new Vector3(8, 0, 0), 3));
        var mesh = Mesh(2, target: target, weights: [1]);
        var source = Document([new SceneNode("placement", Matrix4x4.Identity, meshIndex: 0)], [0], mesh);

        Assert.Throws<NotSupportedException>(() => ModelGltfAffineMeasurement.Measure(source, source, 1,
            TestContext.Current.CancellationToken));
    }

    /// <summary>Cancellation and node limits fail before allocating composed world tables or reporting a partial maximum.</summary>
    [Fact]
    public void CancellationAndOversizedGraphsRejectMeasurement()
    {
        var node = new SceneNode("node", Matrix4x4.Identity);
        var source = Document([node], [0]);
        Assert.Throws<OperationCanceledException>(() => ModelGltfAffineMeasurement.Measure(source, source, 1,
            new CancellationToken(true)));

        var oversized = Document(Enumerable.Repeat(node, 65_537), [0]);
        Assert.Throws<InvalidDataException>(() => ModelGltfAffineMeasurement.Measure(oversized, oversized, 1,
            TestContext.Current.CancellationToken));
    }

    /// <summary>Creates a nondegenerate triangle whose three vertices have the same analytically convenient X coordinate.</summary>
    /// <param name="x">The unchanged base X coordinate.</param>
    /// <param name="influences">Optional complete authored influence lanes.</param>
    /// <param name="target">Optional relative or explicitly unsupported absolute morph target.</param>
    /// <param name="weights">Optional mesh-wide default morph weights.</param>
    /// <returns>One immutable reusable prepared mesh.</returns>
    private static SceneMesh Mesh(float x, SceneSkinInfluences? influences = null,
        SceneMorphTarget? target = null, IEnumerable<float>? weights = null)
    {
        SceneVertex[] vertices =
        [
            new(new Vector3(x, 0, 0), Vector3.UnitX, Vector4.One, Vector2.Zero),
            new(new Vector3(x, 1, 0), Vector3.UnitX, Vector4.One, Vector2.UnitX),
            new(new Vector3(x, 0, 1), Vector3.UnitX, Vector4.One, Vector2.UnitY)
        ];
        return new SceneMesh("triangle", [
            new ScenePrimitive("triangle", vertices, [0, 1, 2],
                morphTargets: target is null ? null : [target], skinInfluences: influences)
        ], morphWeights: weights);
    }

    /// <summary>Snapshots scene membership while sharing exact prepared mesh and skin objects across before and after graphs.</summary>
    /// <param name="nodes">Original nodes followed by optional affine helpers.</param>
    /// <param name="roots">The explicit topological roots of the one test scene.</param>
    /// <param name="mesh">The shared prepared mesh, or null for origin-only checks.</param>
    /// <param name="skins">The unchanged skin palettes, when supplied.</param>
    /// <returns>A source or factored graph with identical source identity and no unrelated rendering state.</returns>
    private static ModelDocument Document(IEnumerable<SceneNode> nodes, IEnumerable<int> roots, SceneMesh? mesh = null,
        IEnumerable<SceneSkin>? skins = null)
    {
        return new ModelDocument("fixture", "affine measurement", [new SceneDefinition("scene", roots)],
            nodes, mesh is null ? [] : [mesh], skins: skins, sourceIdentity: "generation:2/occurrence:3");
    }
}
