// SPDX-License-Identifier: 0BSD

using System.Numerics;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Models.Export;
using Slfx77.Multitool.Media.Blender.Package;
using Xunit;

namespace Slfx77.Multitool.Media.Blender.Tests;

/// <summary>Checks exact layout ownership, all-clip conflicts and versioned package declarations without creating files.</summary>
public sealed class BlendNativeHierarchyLayoutTests
{
    private static readonly int[] RootNode = [0];
    private static readonly int[] ChildNode = [1];
    private static readonly int[] DuplicateNodes = [0, 0];
    private static readonly int[] AbsentNode = [2];
    private static readonly SceneTrs IdentityTrs = new(Vector3.Zero, Quaternion.Identity, Vector3.One);

    /// <summary>Selected node identities are privately copied and cannot be reused on another document.</summary>
    [Fact]
    public void SelectionOwnsOriginalIndicesAndSourceIdentity()
    {
        var source = Document();
        int[] indices = [0];
        var layout = BlendNativeHierarchyLayout.Create(source, indices, TestContext.Current.CancellationToken);
        indices[0] = 1;
        Assert.Same(source, layout.Source);
        Assert.Equal(2, layout.NodeCount);
        Assert.True(layout.IsDirectMatrix(0));
        Assert.False(layout.IsDirectMatrix(1));
        layout.RequireSource(source);
        Assert.Throws<ArgumentException>(() => layout.RequireSource(Document()));
        Assert.Throws<ArgumentException>(() =>
            BlendNativeHierarchyLayout.Create(source, DuplicateNodes, TestContext.Current.CancellationToken));
        Assert.Throws<ArgumentException>(() =>
            BlendNativeHierarchyLayout.Create(source, AbsentNode, TestContext.Current.CancellationToken));
        Assert.Throws<OperationCanceledException>(() =>
            BlendNativeHierarchyLayout.Create(source, RootNode, new CancellationToken(true)));
    }

    /// <summary>Conflicts in later original clips cannot erase ordinary rest components on a selected object.</summary>
    /// <param name="kind">Component, Euler or constant post-transform execution.</param>
    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    public void SelectedNodeRejectsEveryTransformExecutionKind(int kind)
    {
        var axis = new SceneCurve(1, [0, 1], [0, 1]);
        var conflict = kind switch
        {
            0 => new SceneAnimation("same", [],
                transformTracks:
                [new SceneTransformTrack(0, SceneTransformProperty.Translation, [0, 1], [0, 0, 0, 1, 0, 0])]),
            1 => new SceneAnimation("same", [],
                eulerRotationTracks: [new SceneEulerRotationTrack(0, SceneEulerOrder.Xyz, axis, axis, axis)]),
            _ => new SceneAnimation("same", [], transformBases: [new SceneTransformBasis(0, Matrix4x4.Identity)],
                durationSeconds: 1)
        };
        var source = Document([Motion(), conflict]);
        Assert.Throws<NotSupportedException>(() =>
            BlendNativeHierarchyLayout.Create(source, RootNode, TestContext.Current.CancellationToken));
    }

    /// <summary>Native-policy and matrix-only nodes cannot silently revert to an ordinary component layout.</summary>
    [Fact]
    public void RequiredDirectNodesAndCompleteEvidenceCannotBeOmitted()
    {
        var source = new ModelDocument("test", "layout", [new SceneDefinition("scene", [0])],
            [new SceneNode("same", Matrix4x4.Identity, [1]), new SceneNode("same", IdentityTrs)], []);
        Assert.Throws<NotSupportedException>(() =>
            BlendNativeHierarchyLayout.Create(source, ChildNode, TestContext.Current.CancellationToken));
        var layout = BlendNativeHierarchyLayout.Create(source, RootNode, TestContext.Current.CancellationToken);
        Assert.Throws<ArgumentException>(() =>
            layout.RequireFidelity(new ModelFidelityReport([]), TestContext.Current.CancellationToken));
        Assert.Throws<ArgumentException>(() =>
            layout.RequireFidelity(Report(1), TestContext.Current.CancellationToken));
        layout.RequireFidelity(Report(2), TestContext.Current.CancellationToken);
    }

    /// <summary>Version thirteen has an explicit static route and retains original clip metadata whenever clips exist.</summary>
    /// <param name="animated">Whether an ordinary descendant executes a component clip.</param>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void PackageUsesExplicitVersionAndOnlySelectedNodeDeclaration(bool animated)
    {
        var source = Document(animated ? [Motion()] : []);
        var layout = BlendNativeHierarchyLayout.Create(source, RootNode, TestContext.Current.CancellationToken);
        var request = new BlenderPackageRequest(source, BlendTestWriter.Options(), Report(2), [], null, null,
            nativeHierarchyLayout: layout);
        var manifest = BlenderPackageWriter.BuildManifest(request, TestContext.Current.CancellationToken);
        Assert.Equal(BlenderPackageManifest.NativeHierarchyLayoutPackageVersion, manifest.PackageVersion);
        Assert.Equal(BlenderPackageManifest.AnimationPackageVersion, manifest.EvaluationVersion);
        Assert.True(manifest.Nodes[0].DirectMatrix);
        Assert.Null(manifest.Nodes[1].DirectMatrix);
        Assert.NotNull(manifest.Nodes[0].Trs);
        Assert.NotNull(manifest.Nodes[1].Trs);
        if (animated)
        {
            Assert.Equal(1, Assert.Single(Assert.Single(manifest.Animations!).Channels).Node);
            Assert.Equal(0, Assert.Single(manifest.AnimationSources!).SourceIndex);
        }
        else
        {
            Assert.Null(manifest.Animations);
            Assert.Null(manifest.AnimationSources);
        }
    }

    /// <summary>Creates duplicate names with stable original indices and ordinary authored component rests.</summary>
    private static ModelDocument Document(IEnumerable<SceneAnimation>? clips = null)
    {
        return new ModelDocument("test", "layout", [new SceneDefinition("scene", [0])],
            [new SceneNode("same", IdentityTrs, [1]), new SceneNode("same", IdentityTrs)], [], animations: clips);
    }

    /// <summary>Drives only the ordinary descendant; the selected parent's rest must remain independent.</summary>
    private static SceneAnimation Motion()
    {
        return new SceneAnimation("same", [], transformTracks:
            [new SceneTransformTrack(1, SceneTransformProperty.Translation, [0, 1], [0, 0, 0, 1, 0, 0])],
            durationSeconds: 1);
    }

    /// <summary>Supplies explicit finite test evidence to exercise declaration gating independently of the proof producer.</summary>
    private static ModelFidelityReport Report(int count)
    {
        return new ModelFidelityReport(Enumerable.Range(0, count).Select(static index =>
            new ModelFidelityRow(new SceneElementRef(SceneElementKind.Node, index), "transform/world-composition",
                ModelFidelityOutcome.Approximated, BlendReasonCodes.NodeWorldCompositionBounded,
                "Test layout evidence.",
                new ModelFidelityBounds("output world", "matrix-component", .001, .001))));
    }
}
