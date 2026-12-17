// SPDX-License-Identifier: 0BSD

using System.Numerics;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Models.Export;
using Slfx77.Multitool.Media.Blender.Package;
using Xunit;

namespace Slfx77.Multitool.Media.Blender.Tests;

/// <summary>Exercises actual plan/package hierarchy admission and independent rest/clip proof ownership.</summary>
public sealed class BlendGrannyHierarchyProofTests
{
    /// <summary>Static native raw matrices select direct matrix construction and complete bounds without inventing animation.</summary>
    [Fact]
    public async Task StaticNativeMatricesSelectDirectLayoutWithoutAnimation()
    {
        using var tree = new BlendTestTree();
        var token = TestContext.Current.CancellationToken;
        var document = new ModelDocument("granny1", "static native", [new SceneDefinition("scene", [0])],
        [
            new SceneNode("parent", Matrix4x4.CreateScale(2, 3, 4), [1])
                { WorldComposition = SceneWorldComposition.Granny1Pc53 },
            new SceneNode("child", Matrix4x4.Identity with { M12 = .125f, M41 = 17 })
                { WorldComposition = SceneWorldComposition.Granny1Pc53 }
        ], [], units: new SceneUnits(.1, SceneValueProvenance.Authored), sourceBasis: BlendTestScenes.YUp);
        var plan = await BlendTestWriter.PlanAsync(tree, document, BlendTestWriter.Options(2));
        var manifest = BlenderPackageWriter.BuildManifest(
            new BlenderPackageRequest(document, plan.Options, plan.Fidelity, []), token);
        Assert.Equal(BlenderPackageManifest.AnimationPackageVersion,
            manifest.EvaluationVersion ?? manifest.PackageVersion);
        Assert.Null(manifest.Animations);
        Assert.Equal(0, manifest.AnimationCount);
        Assert.All(manifest.Nodes, static node => Assert.Null(node.Trs));
        Assert.All(manifest.Nodes, static node => Assert.Equal("Granny1Pc53", node.WorldComposition));
        Assert.Equal(.125f, manifest.Nodes[1].LocalMatrix[1]);
        Assert.Equal(17f, manifest.Nodes[1].LocalMatrix[12]);
        Assert.Equal(0, manifest.Nodes[1].Parent);
        Assert.DoesNotContain(plan.Fidelity.Rows,
            static row => row.ReasonCode == BlendReasonCodes.NodeWorldCompositionUnsupported);
        for (var index = 0; index < document.Nodes.Count; index++)
        {
            var bound = BlendFidelityRows.Single(plan, BlendFidelityRows.Node(index), "transform/world-composition");
            Assert.Equal(BlendReasonCodes.NodeWorldCompositionBounded, bound.ReasonCode);
            Assert.True(bound.Bounds!.IsWithinLimit);
            Assert.True(bound.Bounds.MaximumError > 0);
            var transform = Assert.Single(BlendFidelityRows.Of(plan, BlendFidelityRows.Node(index)),
                static row => row.FeatureId == "transform");
            Assert.Equal(BlendReasonCodes.NodeMatrix, transform.ReasonCode);
            Assert.Contains("parent-inverse", transform.Description, StringComparison.Ordinal);
        }

        Assert.Empty(document.Animations);
        Assert.Equal(SceneWorldComposition.Granny1Pc53, document.Nodes[1].WorldComposition);
    }

    /// <summary>
    ///     An absent child track restores its large true-rest translation rather than inheriting the previous clip's
    ///     zero.
    /// </summary>
    [Fact]
    public async Task EveryClipStartsFromTrueRestAndKeepsDuplicateNames()
    {
        var token = TestContext.Current.CancellationToken;
        var scale = new SceneGranny1SrtCurve(SceneGrannySrt.Identity, null, null,
        [
            new SceneGrannyCurve(0, 3, [-1], [1024, 0, 0]),
            new SceneGrannyCurve(0, 3, [-1], [0, 1, 0]),
            new SceneGrannyCurve(0, 3, [-1], [0, 0, 1])
        ], token);
        var zero = new SceneGranny1SrtCurve(SceneGrannySrt.Identity,
            new SceneGrannyCurve(0, 3, [-1], [0, 0, 0]), null, cancellationToken: token);
        var parentTrack = new SceneMatrixTrack(0, scale);
        var childTrack = new SceneMatrixTrack(1, zero);
        var first = new SceneAnimation("same", [], matrixTracks: [parentTrack, childTrack], durationSeconds: 1);
        var second = new SceneAnimation("same", [], matrixTracks: [parentTrack], durationSeconds: 1);
        SceneNode[] nodes =
        [
            new("parent", Matrix4x4.Identity, [1]) { WorldComposition = SceneWorldComposition.Granny1Pc53 },
            new("child", Matrix4x4.CreateTranslation(1_048_576, 0, 0))
                { WorldComposition = SceneWorldComposition.Granny1Pc53 }
        ];
        var firstOnly = Document(nodes, [first]);
        var complete = Document(nodes, [first, second]);
        var single = BlendWorldComposition.Analyze(firstOnly, 1, token).Proof!;
        var both = BlendWorldComposition.Analyze(complete, 1, token).Proof!;
        Assert.NotNull(single);
        Assert.NotNull(both);
        Assert.Equal(3, both.PhaseCount);
        Assert.True(both.MaximumAbsoluteComponentErrors[1] > single.MaximumAbsoluteComponentErrors[1] * 100);
        var reverse = BlendWorldComposition.Analyze(Document(nodes, [second, first]), 1, token).Proof!;
        Assert.Equal(both.MaximumAbsoluteComponentErrors, reverse.MaximumAbsoluteComponentErrors);
        Assert.Throws<NotSupportedException>(() =>
            Assert.IsAssignableFrom<IList<double>>(both.MaximumAbsoluteComponentErrors)[0] = 0);

        using var tree = new BlendTestTree();
        var plan = await BlendTestWriter.PlanAsync(tree, complete);
        var manifest = BlenderPackageWriter.BuildManifest(
            new BlenderPackageRequest(complete, plan.Options, plan.Fidelity, []), token);
        var clips = manifest.Animations!;
        Assert.Equal(2, clips.Count);
        Assert.All(clips, static clip => Assert.Equal("same", clip.Name));
        Assert.Equal(0, clips[0].SourceIndex);
        Assert.Equal(1, clips[1].SourceIndex);
        Assert.Equal(2, clips[0].Channels.Count);
        Assert.Single(clips[1].Channels);
        Assert.Equal(1_048_576f, manifest.Nodes[1].LocalMatrix[12]);
        Assert.Same(scale, complete.Animations[1].MatrixTracks[0].GrannySrt);
        Assert.DoesNotContain(plan.Fidelity.Rows, static row => row.Outcome == ModelFidelityOutcome.Dropped);
    }

    /// <summary>
    ///     Visibility-only clips preserve transform rest while unsupported component animation retains an explicit
    ///     limitation.
    /// </summary>
    [Fact]
    public async Task PropertyClipIsPreservedButUnprovedComponentClipStillRefuses()
    {
        var token = TestContext.Current.CancellationToken;
        var node = new SceneNode("native", new SceneTrs(Vector3.Zero, Quaternion.Identity, Vector3.One))
            { WorldComposition = SceneWorldComposition.Granny1Pc53 };
        var visibility = new ScenePropertyTrack(new ScenePropertyTarget(ScenePropertyKind.NodeVisibility, 0),
            new SceneCurve(1, [0, 1], [1, 0], SceneInterpolation.Step));
        var clip = new SceneAnimation("visibility", [], durationSeconds: 1, propertyTracks: [visibility]);
        var document = Document([node], [clip]);
        using var tree = new BlendTestTree();
        var plan = await BlendTestWriter.PlanAsync(tree, document);
        var manifest = BlenderPackageWriter.BuildManifest(
            new BlenderPackageRequest(document, plan.Options, plan.Fidelity, []), token);
        Assert.Equal("NodeVisibility", Assert.Single(Assert.Single(manifest.Animations!).Channels).Property);
        Assert.True(BlendFidelityRows.Single(plan, BlendFidelityRows.Node(), "transform/world-composition").Bounds!
            .IsWithinLimit);

        var translation = new SceneTransformTrack(0, SceneTransformProperty.Translation, [0, 1], [0, 0, 0, 1, 0, 0]);
        var unsupported = Document([node],
            [new SceneAnimation("motion", [], transformTracks: [translation], durationSeconds: 1)]);
        var result = BlendWorldComposition.Analyze(unsupported, 1, token);
        Assert.Null(result.Proof);
        Assert.Contains("component", Assert.Single(result.Limitations).Value, StringComparison.Ordinal);
        var unsupportedPlan = await BlendTestWriter.PlanAsync(tree, unsupported);
        Assert.Contains(unsupportedPlan.Fidelity.Rows,
            static row => row.ReasonCode == BlendReasonCodes.NodeWorldCompositionUnsupported);
        Assert.Throws<NotSupportedException>(() => BlenderPackageWriter.BuildManifest(
            new BlenderPackageRequest(unsupported, unsupportedPlan.Options, unsupportedPlan.Fidelity, []), token));
        Assert.Same(translation, unsupported.Animations[0].TransformTracks[0]);
    }

    /// <summary>The combined phase budget refuses before conversion, and cancellation is not converted into a limitation row.</summary>
    [Fact]
    public void CombinedPhaseBudgetAndCancellationRemainExplicit()
    {
        var node = new SceneNode("native", Matrix4x4.Identity) { WorldComposition = SceneWorldComposition.Granny1Pc53 };
        var clip = new SceneAnimation("clock", [], durationSeconds: 1,
            clock: new SceneAnimationClock(1, 0, 0, 1, SceneAnimationCycle.Clamp));
        var document = Document(Enumerable.Repeat(node, 1024), Enumerable.Repeat(clip, 1024));
        var result = BlendWorldComposition.Analyze(document, 1, TestContext.Current.CancellationToken);
        Assert.Null(result.Proof);
        Assert.Equal(1024, result.Limitations.Count);
        Assert.Contains("1,048,576", result.Limitations[0], StringComparison.Ordinal);
        using var cancellation = new CancellationTokenSource();
        cancellation.Cancel();
        Assert.Equal(cancellation.Token, Assert.Throws<OperationCanceledException>(() =>
            BlendWorldComposition.Analyze(document, 1, cancellation.Token)).CancellationToken);
        Assert.Same(node, document.Nodes[0]);
        Assert.Same(clip, document.Animations[0]);
    }

    /// <summary>Retains exact original nodes and clips in a simple authored one-unit, source-Z-up scene.</summary>
    /// <param name="nodes">The immutable source hierarchy.</param>
    /// <param name="clips">Original clip identities.</param>
    /// <returns>A source document with no geometry or skin conversion that could hide the hierarchy contract.</returns>
    private static ModelDocument Document(IEnumerable<SceneNode> nodes, IEnumerable<SceneAnimation> clips)
    {
        return new ModelDocument("granny1", "hierarchy", [new SceneDefinition("scene", [0])], nodes, [],
            animations: clips,
            units: new SceneUnits(1, SceneValueProvenance.Authored));
    }
}
