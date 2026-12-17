// SPDX-License-Identifier: 0BSD

using System.Numerics;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Models.Composition;
using Xunit;

namespace Slfx77.Multitool.Core.Tests.Models;

/// <summary>Checks explicit node arithmetic without inferring policy from an animated neighbor or source name.</summary>
public sealed class SceneWorldCompositionTests
{
    /// <summary>Static nodes retain native cancellation-sensitive sums without adding dynamic workspace storage.</summary>
    [Fact]
    public void StaticRestUsesDeclaredArithmeticWithoutAllocatingDynamicFlags()
    {
        var source = Scene(false);
        var evaluator = new ScenePoseEvaluator(source, TestContext.Current.CancellationToken);
        var pose = evaluator.CreateWorkspace(0, TestContext.Current.CancellationToken);
        evaluator.EvaluateRest(pose, TestContext.Current.CancellationToken);
        var expected = SceneGrannySrtMath.ComposeWorld(Local(), Parent());
        Assert.Equal(1f, expected.M11);
        Assert.Equal(expected, pose.WorldMatrices.Span[1]);
        Assert.Equal(Local() * Parent(), pose.WorldMatrices.Span[2]);
        Assert.NotEqual(pose.WorldMatrices.Span[1], pose.WorldMatrices.Span[2]);
        var ordinary = new ScenePoseEvaluator(Scene(false, SceneWorldComposition.Standard),
                TestContext.Current.CancellationToken)
            .CreateWorkspace(0, TestContext.Current.CancellationToken);
        Assert.Equal(ordinary.BufferByteCount, pose.BufferByteCount);
    }

    /// <summary>Ordinary animation on another node neither clears an undriven native policy nor tags its sibling.</summary>
    [Fact]
    public void OrdinaryClipsAndRestReplayPreserveOnlyExplicitNodePolicy()
    {
        var evaluator = new ScenePoseEvaluator(Scene(true), TestContext.Current.CancellationToken);
        var pose = evaluator.CreateWorkspace(0, TestContext.Current.CancellationToken);
        foreach (var seconds in new[] { 0f, .5f, 1f, 0f })
        {
            evaluator.EvaluateClip(pose, 0, seconds, TestContext.Current.CancellationToken);
            Assert.Equal(SceneGrannySrtMath.ComposeWorld(Local(), Parent()), pose.WorldMatrices.Span[1]);
            var local = Local();
            local.M41 = seconds;
            Assert.Equal(local * Parent(), pose.WorldMatrices.Span[2]);
        }

        evaluator.EvaluateRest(pose, TestContext.Current.CancellationToken);
        Assert.Equal(SceneGrannySrtMath.ComposeWorld(Local(), Parent()), pose.WorldMatrices.Span[1]);
        Assert.Equal(Local() * Parent(), pose.WorldMatrices.Span[2]);
    }

    /// <summary>Repeated composition preserves exact policy identity and keeps newly introduced placement nodes ordinary.</summary>
    [Fact]
    public void CompositionRetainsPoliciesWithoutTaggingPlacementParents()
    {
        var source = Scene(false);
        var result = ModelSceneComposer.Compose("composed",
            [
                new ModelScenePlacement("first", source, Matrix4x4.Identity),
                new ModelScenePlacement("second", source, Matrix4x4.CreateTranslation(2, 3, 4))
            ],
            SceneUnits.Unknown, cancellationToken: TestContext.Current.CancellationToken);
        foreach (var placement in result.Placements)
        {
            Assert.Equal(SceneWorldComposition.Standard, result.Document.Nodes[placement.NodeOffset].WorldComposition);
            Assert.Equal(SceneWorldComposition.Granny1Pc53,
                result.Document.Nodes[placement.NodeOffset + 1].WorldComposition);
            Assert.Equal(SceneWorldComposition.Standard,
                result.Document.Nodes[placement.NodeOffset + 2].WorldComposition);
        }

        foreach (var root in result.Document.Scenes[0].RootNodeIndices)
        {
            Assert.Equal(SceneWorldComposition.Standard, result.Document.Nodes[root].WorldComposition);
        }
    }

    /// <summary>Default policies preserve existing machine output while explicit source behavior remains discoverable.</summary>
    [Fact]
    public void StructuredDumpOmitsDefaultPolicyAndRetainsQualifiedPolicyName()
    {
        using var json = ModelDumpJsonTestHelper.Dump(Scene(false));
        var nodes = json.RootElement.GetProperty("document").GetProperty("nodes");
        Assert.False(nodes[0].TryGetProperty("worldComposition", out _));
        Assert.Equal("Granny1Pc53", nodes[1].GetProperty("worldComposition").GetString());
        Assert.False(nodes[2].TryGetProperty("worldComposition", out _));
    }

    /// <summary>Unknown policies are invalid before pose evaluation.</summary>
    [Fact]
    public void UndefinedPolicyCannotReachPoseEvaluation()
    {
        Assert.Throws<InvalidDataException>(() => SceneValidation.ValidateStructure(
            Scene(false, (SceneWorldComposition)99),
            TestContext.Current.CancellationToken));
    }

    /// <summary>Creates equal-name siblings with deliberately different declared parent arithmetic.</summary>
    /// <param name="animated">Whether an ordinary matrix channel drives only the standard sibling.</param>
    /// <param name="policy">The first sibling's explicit policy.</param>
    /// <returns>An owned scene with a cancellation-sensitive matrix product.</returns>
    private static ModelDocument Scene(bool animated, SceneWorldComposition policy = SceneWorldComposition.Granny1Pc53)
    {
        var last = Local();
        last.M41 = 1;
        return new ModelDocument("same", "same", [new SceneDefinition("same", [0])],
            [
                new SceneNode("same", Parent(), [1, 2]),
                new SceneNode("same", Local()) { WorldComposition = policy }, new SceneNode("same", Local())
            ], [],
            animations: animated
                ?
                [
                    new SceneAnimation("same", [], matrixTracks:
                        [new SceneMatrixTrack(2, [0, 1], [Local(), last], SceneMatrixInterpolation.LinearClamped)])
                ]
                : []);
    }

    /// <summary>Provides source terms whose tiny residual is lost by ordinary Float32 matrix reduction.</summary>
    /// <returns>The exact finite parent matrix.</returns>
    private static Matrix4x4 Parent()
    {
        return new Matrix4x4(100_000_000, 0, 0, 0, 1, 1, 0, 0, -100_000_000, 0, 1, 0, 0, 0, 0, 1);
    }

    /// <summary>Combines all three parent terms without changing their input values.</summary>
    /// <returns>The exact finite child matrix.</returns>
    private static Matrix4x4 Local()
    {
        return new Matrix4x4(1, 1, 1, 0, 0, 1, 0, 0, 0, 0, 1, 0, 0, 0, 0, 1);
    }
}
