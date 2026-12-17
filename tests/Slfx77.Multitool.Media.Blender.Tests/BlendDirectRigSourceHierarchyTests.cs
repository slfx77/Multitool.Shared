// SPDX-License-Identifier: 0BSD

using System.Numerics;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Media.Blender.Package;
using Xunit;

namespace Slfx77.Multitool.Media.Blender.Tests;

/// <summary>Checks inspectable source helpers independently of the direct armature's deformation graph.</summary>
public sealed class BlendDirectRigSourceHierarchyTests
{
    private static readonly HashSet<int> NoJoints = [];
    private static readonly HashSet<int> TwoJoints = [0, 1];
    private static readonly int[] ReporterParents = [3, 0, 3, 4, -1];
    private static readonly int[] HelperNodes = [2, 3, 4];

    /// <summary>Reverse source order preserves both placement helpers and the mesh carrier without extra bone objects.</summary>
    [Fact]
    public void ReporterShapeRetainsOriginalHelperIndicesAndOrdinaryWorlds()
    {
        var token = TestContext.Current.CancellationToken;
        var source = ReporterShape();
        Assert.True(BlendDirectRigSourceHierarchy.TryParents(source, TwoJoints, out var parents, token));
        Assert.Equal(ReporterParents, parents);
        var mapped = BlenderPackageDirectHierarchyMapper.Map(source, token);
        Assert.Equal(1, mapped.Version);
        Assert.Equal(HelperNodes, mapped.Nodes.Select(static node => node.Node));
        var root = Matrix4x4.CreateScale(2);
        var placement = Matrix4x4.CreateTranslation(10, 20, 30) * root;
        Assert.Equal(root, Matrix(mapped.Nodes[2]));
        Assert.Equal(placement, Matrix(mapped.Nodes[1]));
        Assert.Equal(source.Nodes[3].LocalTransform, Matrix(mapped.Nodes[1].LocalMatrix));
        Assert.Equal(Matrix4x4.CreateTranslation(1, 2, 3) * placement, Matrix(mapped.Nodes[0]));
        Assert.Equal(0, source.Nodes[2].MeshIndex);
        Assert.Equal(0, source.Nodes[2].SkinIndex);
        Assert.DoesNotContain(mapped.Nodes, static node => node.Node is 0 or 1);
    }

    /// <summary>The native world dispatch can ignore stored translation even though the public local matrix reads it.</summary>
    [Fact]
    public void NativeHelperUsesFrameCompositionInsteadOfPreviewLocalMultiplication()
    {
        var token = TestContext.Current.CancellationToken;
        var frame = new SceneGranny2Frame(
            new SceneGrannySrt(new Vector3(11, 13, 17), Quaternion.Identity, Matrix4x4.Identity),
            SceneGranny2TransformComponents.None, SceneGranny2Precision.Pc24);
        var parent = Matrix4x4.CreateTranslation(2, 3, 5);
        var source = Document([new SceneNode("native helper", frame), new SceneNode("parent", parent, [0])]);
        var mapped = BlenderPackageDirectHierarchyMapper.Map(source, token);
        var actual = Matrix(mapped.Nodes[0]);
        Assert.Equal(frame.ComposeWorld(parent, token), actual);
        Assert.NotEqual(source.Nodes[0].LocalTransform * parent, actual);
        Assert.Equal(Matrix4x4.Identity, Matrix(mapped.Nodes[0].LocalMatrix));
        Assert.Equal(parent, Matrix(mapped.Nodes[1]));
    }

    /// <summary>Each root is evaluated independently and every nonjoint appears once even when names repeat.</summary>
    [Fact]
    public void IndependentRootsWithDuplicateNamesKeepTheirOwnTransforms()
    {
        var source = Document([
            new SceneNode("same", Matrix4x4.CreateTranslation(1, 0, 0)),
            new SceneNode("same", Matrix4x4.CreateTranslation(0, 2, 0))]);
        var mapped = BlenderPackageDirectHierarchyMapper.Map(source, TestContext.Current.CancellationToken);
        Assert.Equal(2, mapped.Nodes.Count);
        Assert.Equal(0, mapped.Nodes[0].Node);
        Assert.Equal(1, mapped.Nodes[1].Node);
        Assert.Equal(source.Nodes[0].LocalTransform, Matrix(mapped.Nodes[0]));
        Assert.Equal(source.Nodes[1].LocalTransform, Matrix(mapped.Nodes[1]));
    }

    /// <summary>A source helper below a joint cannot be presented as a static attachment.</summary>
    [Fact]
    public void HelperBelowJointRefusesBeforeMapping()
    {
        var source = Document([
            new SceneNode("bone", Matrix4x4.Identity, [1]),
            new SceneNode("helper", Matrix4x4.Identity)], joints: [0]);
        var token = TestContext.Current.CancellationToken;
        Assert.False(BlendDirectRigSourceHierarchy.TryParents(source, new HashSet<int> { 0 }, out _, token));
        Assert.Throws<NotSupportedException>(() => BlenderPackageDirectHierarchyMapper.Map(source, token));
    }

    /// <summary>A pure armature has no synthetic empty or redundant carrier row.</summary>
    [Fact]
    public void AllJointForestProducesNoHelperRows()
    {
        var source = Document([
            new SceneNode("root bone", Matrix4x4.Identity, [1]),
            new SceneNode("child bone", Matrix4x4.Identity)], joints: [0, 1]);
        Assert.Empty(BlenderPackageDirectHierarchyMapper.Map(source, TestContext.Current.CancellationToken).Nodes);
    }

    /// <summary>Out-of-range child identities are refused rather than silently omitted from the source forest.</summary>
    [Theory]
    [InlineData(-1)]
    [InlineData(2)]
    public void InvalidChildReferenceRefuses(int child)
    {
        var source = Document([
            new SceneNode("parent", Matrix4x4.Identity, [child]),
            new SceneNode("other", Matrix4x4.Identity)]);
        RefusesForest(source);
    }

    /// <summary>Repeated edges and multiple parents are both ambiguous even when the transforms happen to match.</summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void DuplicateOrMultipleParentsRefuse(bool separateParents)
    {
        var source = Document([
            new SceneNode("a", Matrix4x4.Identity, separateParents ? [2] : [2, 2]),
            new SceneNode("b", Matrix4x4.Identity, separateParents ? [2] : []),
            new SceneNode("child", Matrix4x4.Identity)]);
        RefusesForest(source);
    }

    /// <summary>Cycles are refused even when another component supplies an otherwise valid root.</summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void CyclicComponentRefuses(bool selfCycle)
    {
        var source = Document([
            new SceneNode("a", Matrix4x4.Identity, selfCycle ? [0] : [1]),
            new SceneNode("b", Matrix4x4.Identity, selfCycle ? [] : [0]),
            new SceneNode("valid root", Matrix4x4.Identity)]);
        RefusesForest(source);
    }

    /// <summary>The declared node bound is applied before a parent array or world traversal is admitted.</summary>
    [Theory]
    [InlineData(0)]
    [InlineData(65537)]
    public void EmptyOrOverBudgetForestRefuses(int count)
    {
        var node = new SceneNode("root", Matrix4x4.Identity);
        RefusesForest(Document(Enumerable.Repeat(node, count)));
    }

    /// <summary>The last supported node count remains admissible and does not rely on recursive traversal.</summary>
    [Fact]
    public void MaximumNodeCountRemainsSupported()
    {
        var node = new SceneNode("root", Matrix4x4.Identity);
        var source = Document(Enumerable.Repeat(node, 65536));
        Assert.True(BlendDirectRigSourceHierarchy.TryParents(source, NoJoints, out var parents,
            TestContext.Current.CancellationToken));
        Assert.Equal(65536, parents.Length);
        Assert.All(parents, static parent => Assert.Equal(-1, parent));
    }

    /// <summary>Malformed original helper matrices cannot become apparently valid source-world metadata.</summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void NonfiniteOrProjectiveWorldRefuses(bool projective)
    {
        var transform = Matrix4x4.Identity;
        if (projective)
        {
            transform.M14 = .5f;
        }
        else
        {
            transform.M41 = float.NaN;
        }
        var source = Document([new SceneNode("invalid helper", transform)]);
        Assert.Throws<NotSupportedException>(() =>
            BlenderPackageDirectHierarchyMapper.Map(source, TestContext.Current.CancellationToken));
    }

    /// <summary>Both admission and mapping retain caller cancellation instead of producing a partial helper list.</summary>
    [Fact]
    public void CanceledCallerCannotPublishAHelperManifest()
    {
        var source = ReporterShape();
        var token = new CancellationToken(true);
        Assert.Equal(token, Assert.Throws<OperationCanceledException>(() =>
            BlendDirectRigSourceHierarchy.TryParents(source, TwoJoints, out _, token)).CancellationToken);
        Assert.Equal(token, Assert.Throws<OperationCanceledException>(() =>
            BlenderPackageDirectHierarchyMapper.Map(source, token)).CancellationToken);
    }

    private static ModelDocument ReporterShape() => Document([
        new SceneNode("Bip01", Matrix4x4.Identity, [1]),
        new SceneNode("wrist", Matrix4x4.Identity),
        new SceneNode("mesh carrier", Matrix4x4.CreateTranslation(1, 2, 3), meshIndex: 0, skinIndex: 0),
        new SceneNode("Bip01_2", Matrix4x4.CreateTranslation(10, 20, 30), [0, 2]),
        new SceneNode("yup", Matrix4x4.CreateScale(2), [3])], joints: [0, 1]);

    private static ModelDocument Document(IEnumerable<SceneNode> nodes, int[]? joints = null) => new(
        "fixture", "source helpers", [new SceneDefinition("scene", [])], nodes,
        [new SceneMesh("mesh", [BlendTestScenes.Quad()])],
        skins: joints is null ? [] : [new SceneSkin("rig", joints,
            Enumerable.Repeat(Matrix4x4.Identity, joints.Length))]);

    private static void RefusesForest(ModelDocument source)
    {
        var token = TestContext.Current.CancellationToken;
        Assert.False(BlendDirectRigSourceHierarchy.TryParents(source, NoJoints, out _, token));
        Assert.Throws<NotSupportedException>(() => BlenderPackageDirectHierarchyMapper.Map(source, token));
    }

    private static Matrix4x4 Matrix(BlenderPackageDirectNodeManifest node) => Matrix(node.WorldMatrix);

    private static Matrix4x4 Matrix(IReadOnlyList<float> values)
    {
        Assert.Equal(16, values.Count);
        return new Matrix4x4(values[0], values[1], values[2], values[3],
            values[4], values[5], values[6], values[7],
            values[8], values[9], values[10], values[11],
            values[12], values[13], values[14], values[15]);
    }
}
