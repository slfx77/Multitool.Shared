using System.Numerics;
using Slfx77.Multitool.Core.Models;
using Xunit;
using static Slfx77.Multitool.Core.Tests.ScenePoseTestScenes;

namespace Slfx77.Multitool.Core.Tests;

/// <summary>Checks exact scene/node/instance identity and matrix-only hierarchy behavior.</summary>
public sealed class ScenePoseHierarchyTests
{
    /// <summary>Children may precede parents; selected draws do not remove other source-indexed matrix entries.</summary>
    [Fact]
    public void ExactHierarchyKeepsShearSingularityAndSceneSelection()
    {
        var shear = Matrix4x4.Identity;
        shear.M12 = 2;
        var source = new SceneDocument("fixture", "same",
            [new SceneDefinition("same", [2]), new SceneDefinition("same", [1])],
            [new SceneNode("same", shear, meshIndex: 0),
             new SceneNode("same", Matrix4x4.CreateScale(0, -2, 1), meshIndex: 0),
             new SceneNode("same", Matrix4x4.CreateTranslation(10, 3, 0), [0])], [Triangle()]);
        var evaluator = new ScenePoseEvaluator(source);
        var first = evaluator.CreateWorkspace(0, cancellationToken: TestContext.Current.CancellationToken);
        evaluator.EvaluateRest(first, cancellationToken: TestContext.Current.CancellationToken);
        Assert.Equal(new ScenePoseInstance(0, 0, 0, null), Assert.Single(first.Instances));
        Assert.Equal(3, first.WorldMatrices.Length);
        Assert.Equal(shear, first.LocalMatrices.Span[0]);
        Assert.Equal(new Vector3(11, 5, 0), first.GetWorldPositions(0).Span[1]);
        Assert.Equal(source.Nodes[1].LocalTransform, first.WorldMatrices.Span[1]);
        var second = evaluator.CreateWorkspace(1, cancellationToken: TestContext.Current.CancellationToken);
        evaluator.EvaluateRest(second, cancellationToken: TestContext.Current.CancellationToken);
        Assert.Equal(1, Assert.Single(second.Instances).NodeIndex);
        Assert.Equal(Vector3.Zero, second.GetWorldPositions(0).Span[1]);
        Assert.Equal(new Vector3(0, -2, 0), second.GetWorldPositions(0).Span[2]);
        Assert.Equal(shear, source.Nodes[0].LocalTransform);
    }

    /// <summary>Meshes, coincident vertices and large source indices are never welded or narrowed by pose preparation.</summary>
    [Fact]
    public void SharedMeshInstancesRetainLargeOrderedVertexDomains()
    {
        var vertices = Enumerable.Repeat(Vertices()[0], 65538).ToArray();
        vertices[65536] = new SceneVertex(new Vector3(2, 0, 0), Vector3.UnitZ, new Vector4(.12345f, .5f, .2f, 1), Vector2.UnitX);
        int[] indices = [65536, 0, 65537];
        var primitive = new ScenePrimitive("same", vertices, indices);
        var source = new SceneDocument("fixture", "same", [new SceneDefinition("same", [0, 1])],
            [new SceneNode("same", Matrix4x4.Identity, meshIndex: 0),
             new SceneNode("same", Matrix4x4.CreateTranslation(7, 0, 0), meshIndex: 0)], [new SceneMesh("same", [primitive])]);
        vertices[65536] = Vertices()[0];
        var evaluator = new ScenePoseEvaluator(source);
        var pose = evaluator.CreateWorkspace(0, cancellationToken: TestContext.Current.CancellationToken);
        evaluator.EvaluateRest(pose, cancellationToken: TestContext.Current.CancellationToken);
        Assert.Equal(2, pose.Instances.Count);
        Assert.Equal(65538, pose.GetWorldPositions(0).Length);
        Assert.Equal(new Vector3(2, 0, 0), pose.GetWorldPositions(0).Span[65536]);
        Assert.Equal(new Vector3(9, 0, 0), pose.GetWorldPositions(1).Span[65536]);
        Assert.Equal(indices, primitive.Indices);
        Assert.Equal(.12345f, primitive.Vertices[65536].Color.X);
    }

    /// <summary>A deep valid forest evaluates iteratively without requiring recursive call depth.</summary>
    [Fact]
    public void DeepHierarchyUsesEveryOriginalParent()
    {
        const int count = 4096;
        var nodes = Enumerable.Range(0, count).Select(index => new SceneNode("same", Matrix4x4.CreateTranslation(1, 0, 0),
            index + 1 < count ? [index + 1] : [], meshIndex: index + 1 == count ? 0 : null)).ToArray();
        var source = new SceneDocument("fixture", "deep", [new SceneDefinition("same", [0])], nodes, [Triangle()]);
        var evaluator = new ScenePoseEvaluator(source);
        var pose = evaluator.CreateWorkspace(0, cancellationToken: TestContext.Current.CancellationToken);
        evaluator.EvaluateRest(pose, cancellationToken: TestContext.Current.CancellationToken);
        Assert.Equal(new Vector3(count + 1, 0, 0), pose.GetWorldPositions(0).Span[1]);
        Assert.Equal(count - 1, Assert.Single(pose.Instances).NodeIndex);
    }
}
