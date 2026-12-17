using System.Numerics;
using SharpGLTF.Schema2;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Media.Models;
using Xunit;

namespace Slfx77.Multitool.Media.Tests;

/// <summary>Checks decoded GLB skin data and independently weighted world-space points.</summary>
public sealed class SceneSkinFidelityTests
{
    private static readonly int[] Palette = [9, 2, 7, 0, 8, 1, 6, 3, 5, 4];
    private static readonly float[] BindTranslations = [11, -7, 3, 9, 0, 5, 2, 4, -2, 8];

    private static readonly float[] Weights =
    [
        1 / 16f, 1 / 16f, 1 / 16f, 1 / 16f, 1 / 16f,
        1 / 16f, 1 / 16f, 1 / 16f, 3 / 16f, 5 / 16f
    ];

    /// <summary>Ten influences, reversed palette identities and explicit inverse binds survive actual binary serialization.</summary>
    [Fact]
    public void TenInfluencesAndAuthoredBindsProduceTheExpectedWorldPoint()
    {
        var source = Fixture();
        var model = RoundTrip(source);
        var skin = model.LogicalSkins[0];
        Assert.Equal(Palette, skin.Joints.Select(static joint => joint.LogicalIndex));
        Assert.Equal(source.Skins[0].InverseBindMatrices, skin.InverseBindMatrices);
        Assert.Same(model.LogicalNodes[10], skin.Skeleton);
        var primitive = model.LogicalMeshes[0].Primitives[0];
        var positions = primitive.GetVertexAccessor("POSITION").AsVector3Array();
        var weighted = Vector3.Zero;
        for (var set = 0; set < 3; set++)
        {
            var jointAccessor = primitive.GetVertexAccessor("JOINTS_" + set);
            var weightAccessor = primitive.GetVertexAccessor("WEIGHTS_" + set);
            Assert.Equal(EncodingType.UNSIGNED_SHORT, jointAccessor.Encoding);
            Assert.Equal(EncodingType.FLOAT, weightAccessor.Encoding);
            var joints = jointAccessor.AsVector4Array()[1];
            var weights = weightAccessor.AsVector4Array()[1];
            for (var slot = 0; slot < 4; slot++)
            {
                var influence = set * 4 + slot;
                if (influence >= 10)
                {
                    Assert.Equal(0, weights[slot]);
                    Assert.Equal(0, joints[slot]);
                    continue;
                }

                Assert.Equal(influence, joints[slot]);
                Assert.Equal(Weights[influence], weights[slot]);
                var paletteIndex = (int)joints[slot];
                weighted += Vector3.Transform(positions[1], skin.InverseBindMatrices[paletteIndex] *
                                                            skin.Joints[paletteIndex].WorldMatrix) * weights[slot];
            }
        }

        // Independent weighted sums: bind X=61/16, joint Y=87/16, root Z=10.
        Assert.Equal(new Vector3(1 + 61 / 16f, 87 / 16f, 10), weighted);
    }

    /// <summary>Duplicate mesh, node, skin and clip labels cannot merge two indexed instances or bindings.</summary>
    [Fact]
    public void DuplicateLabelsKeepSeparateSkinBindingsOnSharedMeshInstances()
    {
        var model = RoundTrip(Fixture());
        Assert.Equal(2, model.LogicalSkins.Count);
        Assert.Same(model.LogicalMeshes[0], model.LogicalNodes[11].Mesh);
        Assert.Same(model.LogicalMeshes[0], model.LogicalNodes[12].Mesh);
        Assert.Same(model.LogicalSkins[0], model.LogicalNodes[11].Skin);
        Assert.Same(model.LogicalSkins[1], model.LogicalNodes[12].Skin);
        Assert.NotSame(model.LogicalNodes[11].Skin, model.LogicalNodes[12].Skin);
        Assert.Equal("same", model.LogicalSkins[0].Name);
        Assert.Equal("same", model.LogicalSkins[1].Name);
        Assert.Equal(20, model.LogicalNodes[12].LocalMatrix.M41);
        Assert.Equal(11, model.LogicalSkins[0].InverseBindMatrices[0].M41);
        Assert.Equal(12, model.LogicalSkins[1].InverseBindMatrices[0].M41);
    }

    /// <summary>Supported standard sets retain authored skin poses and the transform inherited by a skinned node's child.</summary>
    [Theory]
    [InlineData(4, 5.5f, 3.5f)]
    [InlineData(8, 4.4375f, 5.375f)]
    public void StandardInfluenceSetsPreserveWorldPoseAndTransformedInstanceChildren(int influenceCount,
        float expectedX, float expectedY)
    {
        float[] weights = influenceCount == 4
            ? [1 / 8f, 1 / 4f, 1 / 8f, 1 / 2f]
            : [1 / 16f, 1 / 16f, 2 / 16f, 2 / 16f, 3 / 16f, 3 / 16f, 2 / 16f, 2 / 16f];
        var baseline = Fixture();
        var nodes = baseline.Nodes.ToList();
        nodes[12] = new SceneNode("same", Matrix4x4.CreateTranslation(20, 0, 0), [13], 0, skinIndex: 1);
        nodes.Add(new SceneNode("child", Matrix4x4.CreateTranslation(0, 6, 0)));
        var influences = new SceneSkinInfluences(influenceCount,
            Enumerable.Range(0, 3).SelectMany(_ => Enumerable.Range(0, influenceCount)),
            Enumerable.Range(0, 3).SelectMany(_ => weights));
        var primitive = new ScenePrimitive("same", baseline.Meshes[0].Primitives[0].Vertices, [0, 1, 2],
            skinInfluences: influences);
        var source = new ModelDocument("fixture", "standard-skins", baseline.Scenes, nodes,
            [new SceneMesh("same", [primitive])], skins: baseline.Skins);
        var model = RoundTrip(source);
        var output = model.LogicalMeshes[0].Primitives[0];
        var vertex = output.GetVertexAccessor("POSITION").AsVector3Array()[1];
        for (var skinIndex = 0; skinIndex < 2; skinIndex++)
        {
            var skin = model.LogicalSkins[skinIndex];
            Assert.Equal(Palette, skin.Joints.Select(static joint => joint.LogicalIndex));
            Assert.Equal(source.Skins[skinIndex].InverseBindMatrices, skin.InverseBindMatrices);
            Assert.Same(skin, model.LogicalNodes[11 + skinIndex].Skin);
            var world = Vector3.Zero;
            for (var set = 0; set < influenceCount / 4; set++)
            {
                var actualJoints = output.GetVertexAccessor("JOINTS_" + set).AsVector4Array()[1];
                var actualWeights = output.GetVertexAccessor("WEIGHTS_" + set).AsVector4Array()[1];
                for (var slot = 0; slot < 4; slot++)
                {
                    var influence = set * 4 + slot;
                    Assert.Equal(influence, actualJoints[slot]);
                    Assert.Equal(weights[influence], actualWeights[slot]);
                    var paletteIndex = (int)actualJoints[slot];
                    world += Vector3.Transform(vertex,
                                 skin.InverseBindMatrices[paletteIndex] * skin.Joints[paletteIndex].WorldMatrix) *
                             actualWeights[slot];
                }
            }

            // Standard skinning uses joint transforms; skin1's authored inverse binds add one to X.
            Assert.Equal(new Vector3(expectedX + skinIndex, expectedY, 10), world);
        }

        Assert.Equal(20, model.LogicalNodes[12].LocalMatrix.M41);
        Assert.Equal(new Vector3(20, 6, 0), Vector3.Transform(Vector3.Zero, model.LogicalNodes[13].WorldMatrix));
        Assert.Same(model.LogicalNodes[12], model.LogicalNodes[13].VisualParent);
    }

    /// <summary>Fixtures place joints before their parent and bind mesh instances by exact skin index.</summary>
    private static ModelDocument Fixture()
    {
        var nodes = Enumerable.Range(0, 10).Select(index =>
            new SceneNode("same", Matrix4x4.CreateTranslation(0, index + 1, 0))).ToList();
        nodes.Add(new SceneNode("same", Matrix4x4.CreateTranslation(0, 0, 10), Enumerable.Range(0, 10)));
        nodes.Add(new SceneNode("same", Matrix4x4.Identity, meshIndex: 0, skinIndex: 0));
        nodes.Add(new SceneNode("same", Matrix4x4.CreateTranslation(20, 0, 0), meshIndex: 0, skinIndex: 1));
        var first = new SceneSkin("same", Palette, BindTranslations.Select(x => Matrix4x4.CreateTranslation(x, 0, 0)),
            10);
        var second = new SceneSkin("same", Palette,
            BindTranslations.Select(x => Matrix4x4.CreateTranslation(x + 1, 0, 0)), 10);
        var influences = new SceneSkinInfluences(10, Enumerable.Range(0, 3).SelectMany(_ => Enumerable.Range(0, 10)),
            Enumerable.Range(0, 3).SelectMany(_ => Weights));
        var primitive = new ScenePrimitive("same",
        [
            new SceneVertex(Vector3.Zero, Vector3.UnitZ, Vector4.One, Vector2.Zero),
            new SceneVertex(Vector3.UnitX, Vector3.UnitZ, Vector4.One, Vector2.UnitX),
            new SceneVertex(Vector3.UnitY, Vector3.UnitZ, Vector4.One, Vector2.UnitY)
        ], [0, 1, 2], skinInfluences: influences);
        return new ModelDocument("fixture", "same", [new SceneDefinition("same", [10, 11, 12])], nodes,
            [new SceneMesh("same", [primitive])], skins: [first, second]);
    }

    /// <summary>Uses the public writer and parser, never private writer buffers.</summary>
    private static ModelRoot RoundTrip(ModelDocument source)
    {
        return ModelRoot.ParseGLB(GltfExporter.Encode(
            SceneGltfBuilder.Build(source, GltfExportIntent.Viewer, TestContext.Current.CancellationToken),
            TestContext.Current.CancellationToken));
    }
}
