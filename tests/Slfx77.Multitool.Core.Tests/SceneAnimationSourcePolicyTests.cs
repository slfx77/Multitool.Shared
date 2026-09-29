// SPDX-License-Identifier: 0BSD

using System.Numerics;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Models.Composition;
using Xunit;

namespace Slfx77.Multitool.Core.Tests;

/// <summary>Checks original animation policy retention without substituting game rules for runtime layer choices.</summary>
public sealed class SceneAnimationSourcePolicyTests
{
    /// <summary>
    ///     Source weights and priorities remain declarations while explicitly selected runtime weights control the
    ///     existing mixer.
    /// </summary>
    [Fact]
    public void AuthoredPolicyDoesNotReplaceRuntimeLayerWeights()
    {
        var root = new SceneAnimationAccumulationRoot(0, "same", SceneValueProvenance.Authored, "root declaration");
        var firstPolicy = new SceneAnimationSourcePolicy(9, root, SceneValueProvenance.Authored, "first source weight");
        var secondPolicy = new SceneAnimationSourcePolicy(-3, provenance: SceneValueProvenance.Authored);
        var first = new SceneAnimation("same", [], transformTracks:
        [
            new SceneTransformTrack(1, SceneTransformProperty.Translation, [0], [20, 0, 0],
                sourcePolicy: new SceneAnimationTrackSourcePolicy(-50))
        ], sourcePolicy: firstPolicy);
        var second = new SceneAnimation("same", [], transformTracks:
        [
            new SceneTransformTrack(1, SceneTransformProperty.Translation, [0], [40, 0, 0],
                sourcePolicy: new SceneAnimationTrackSourcePolicy(100))
        ], sourcePolicy: secondPolicy);
        var source = Document([first, second]);
        var evaluator = new ScenePoseEvaluator(source, TestContext.Current.CancellationToken);
        var pose = evaluator.CreateWorkspace(0, TestContext.Current.CancellationToken);
        evaluator.EvaluateLayers(pose, [new SceneAnimationLayer(0, 0, .25f), new SceneAnimationLayer(1, 0, .75f)], 0,
            TestContext.Current.CancellationToken);
        Assert.Equal(35, pose.LocalMatrices.Span[1].M41);
        evaluator.EvaluateLayers(pose, [new SceneAnimationLayer(0, 0, .75f), new SceneAnimationLayer(1, 0, .25f)], 0,
            TestContext.Current.CancellationToken);
        Assert.Equal(25, pose.LocalMatrices.Span[1].M41);
        evaluator.EvaluateClip(pose, 0, 0, TestContext.Current.CancellationToken);
        Assert.Equal(20, pose.LocalMatrices.Span[1].M41);
        Assert.Same(firstPolicy, source.Animations[0].SourcePolicy);
        Assert.Same(secondPolicy, source.Animations[1].SourcePolicy);
        Assert.Equal(9f, firstPolicy.Weight);
        Assert.Equal(-3f, secondPolicy.Weight);
    }

    /// <summary>
    ///     All track kinds share immutable priority declarations when retargeted, including values outside NIF's observed
    ///     range.
    /// </summary>
    [Fact]
    public void RetargetingPreservesEveryTrackPriorityAndPayload()
    {
        var clip = Clip(new SceneAnimationSourcePolicy());
        var morph = clip.MorphTracks[0].WithNodeIndex(20);
        var transform = clip.TransformTracks[0].WithNodeIndex(21);
        var matrix = clip.MatrixTracks[0].WithNodeIndex(22);
        Assert.Equal(20, morph.NodeIndex);
        Assert.Equal(21, transform.NodeIndex);
        Assert.Equal(22, matrix.NodeIndex);
        Assert.Same(clip.MorphTracks[0].SourcePolicy, morph.SourcePolicy);
        Assert.Same(clip.TransformTracks[0].SourcePolicy, transform.SourcePolicy);
        Assert.Same(clip.MatrixTracks[0].SourcePolicy, matrix.SourcePolicy);
        Assert.Equal(int.MinValue, morph.SourcePolicy!.Priority);
        Assert.Equal(141, transform.SourcePolicy!.Priority);
        Assert.Equal(int.MaxValue, matrix.SourcePolicy!.Priority);
        Assert.Same(clip.MorphTracks[0].Weights, morph.Weights);
        Assert.Same(clip.TransformTracks[0].Values, transform.Values);
        Assert.Same(clip.MatrixTracks[0].Matrices, matrix.Matrices);
        Assert.Equal(" priority\r\n", transform.SourcePolicy.Evidence);
        Assert.Equal(SceneValueProvenance.ReverseEngineered, transform.SourcePolicy.Provenance);
    }

    /// <summary>Placement rebasing follows the exact bound root even when two nodes and clips have identical labels.</summary>
    [Fact]
    public void CompositionRebasesExactRootAndRetainsSourcePolicies()
    {
        const string evidence = " source policy\r\n";
        var root = new SceneAnimationAccumulationRoot(2, "same", SceneValueProvenance.Authored, "root evidence");
        var policy = new SceneAnimationSourcePolicy(-0f, root, SceneValueProvenance.ReverseEngineered, evidence);
        var clip = Clip(policy);
        var source = Document([clip]);
        var composed = ModelSceneComposer.Compose("placements",
            [
                new ModelScenePlacement("first", source, Matrix4x4.Identity),
                new ModelScenePlacement("second", source, Matrix4x4.CreateTranslation(10, 0, 0))
            ],
            SceneUnits.Unknown, cancellationToken: TestContext.Current.CancellationToken);
        foreach (var placement in composed.Placements)
        {
            var actual = composed.Document.Animations[placement.AnimationOffset];
            Assert.Equal(placement.NodeOffset + 2, actual.SourcePolicy!.AccumulationRoot!.NodeIndex);
            Assert.Equal("same", actual.SourcePolicy.AccumulationRoot.SourceName);
            Assert.Equal("same", composed.Document.Nodes[placement.NodeOffset + 1].Name);
            Assert.Equal("same", composed.Document.Nodes[placement.NodeOffset + 2].Name);
            Assert.Equal("root evidence", actual.SourcePolicy.AccumulationRoot.Evidence);
            Assert.Equal(SceneValueProvenance.Authored, actual.SourcePolicy.AccumulationRoot.Provenance);
            Assert.Equal(0x80000000u, BitConverter.SingleToUInt32Bits(actual.SourcePolicy.Weight!.Value));
            Assert.Equal(evidence, actual.SourcePolicy.Evidence);
            Assert.Equal(policy.Provenance, actual.SourcePolicy.Provenance);
            Assert.Equal(placement.NodeOffset, actual.MorphTracks[0].NodeIndex);
            Assert.Equal(placement.NodeOffset + 1, actual.TransformTracks[0].NodeIndex);
            Assert.Equal(placement.NodeOffset + 2, actual.MatrixTracks[0].NodeIndex);
            Assert.Same(clip.MorphTracks[0].SourcePolicy, actual.MorphTracks[0].SourcePolicy);
            Assert.Same(clip.TransformTracks[0].SourcePolicy, actual.TransformTracks[0].SourcePolicy);
            Assert.Same(clip.MatrixTracks[0].SourcePolicy, actual.MatrixTracks[0].SourcePolicy);
        }

        Assert.Equal(2, root.NodeIndex);
        Assert.Equal(0, clip.MorphTracks[0].NodeIndex);
        Assert.Equal(1, clip.TransformTracks[0].NodeIndex);
        Assert.Equal(2, clip.MatrixTracks[0].NodeIndex);
    }

    /// <summary>Unresolved source names survive without binding even when matching duplicate labels exist in the output.</summary>
    /// <param name="sourceName">The exact original declaration, including empty or non-normalized text.</param>
    [Theory]
    [InlineData("same")]
    [InlineData("")]
    [InlineData(" same\r\n ")]
    public void UnresolvedRootNamesAreNeverBoundByDisplayLabel(string sourceName)
    {
        var root = new SceneAnimationAccumulationRoot(sourceName: sourceName,
            provenance: SceneValueProvenance.Unknown, evidence: "unresolved");
        var policy = new SceneAnimationSourcePolicy(accumulationRoot: root);
        var source = Document([Clip(policy)]);
        SceneValidation.ValidateStructure(source, TestContext.Current.CancellationToken);
        var composed = ModelSceneComposer.Compose("placements",
            [
                new ModelScenePlacement("first", source, Matrix4x4.Identity),
                new ModelScenePlacement("second", source, Matrix4x4.Identity)
            ],
            SceneUnits.Unknown, cancellationToken: TestContext.Current.CancellationToken);
        foreach (var clip in composed.Document.Animations)
        {
            Assert.Same(policy, clip.SourcePolicy);
            Assert.Null(clip.SourcePolicy!.AccumulationRoot!.NodeIndex);
            Assert.Equal(sourceName, clip.SourcePolicy.AccumulationRoot.SourceName);
        }
    }

    /// <summary>Accumulation roots must refer to the same document's node domain before sampling or composition.</summary>
    [Fact]
    public void InvalidResolvedRootRefusesDocumentAdmission()
    {
        var source = Document([
            Clip(new SceneAnimationSourcePolicy(accumulationRoot: new SceneAnimationAccumulationRoot(3, "same")))
        ]);
        Assert.Throws<InvalidDataException>(() =>
            SceneValidation.ValidateStructure(source, TestContext.Current.CancellationToken));
        Assert.Throws<InvalidDataException>(() =>
            SceneValidation.Validate(source, TestContext.Current.CancellationToken));
        Assert.Throws<InvalidDataException>(() => ModelSceneComposer.Compose("invalid",
            [new ModelScenePlacement("first", source, Matrix4x4.Identity)], SceneUnits.Unknown,
            cancellationToken: TestContext.Current.CancellationToken));
        Assert.Throws<ArgumentOutOfRangeException>(() => new SceneAnimationAccumulationRoot(-1, "same"));
        Assert.Throws<ArgumentException>(() => new SceneAnimationAccumulationRoot());
    }

    /// <summary>Nonfinite weights cannot enter a typed source declaration.</summary>
    /// <param name="weight">A nonfinite source value.</param>
    [Theory]
    [InlineData(float.NaN)]
    [InlineData(float.PositiveInfinity)]
    [InlineData(float.NegativeInfinity)]
    public void NonfiniteSourceWeightsRefuse(float weight)
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new SceneAnimationSourcePolicy(weight));
    }

    /// <summary>Absent declarations remain absent and undefined evidence categories cannot masquerade as source facts.</summary>
    [Fact]
    public void OptionalDeclarationsAndEvidenceRemainExplicit()
    {
        var clip = new SceneAnimation("plain", [], transformTracks:
            [new SceneTransformTrack(1, SceneTransformProperty.Translation, [0], [0, 0, 0])]);
        Assert.Null(clip.SourcePolicy);
        Assert.Null(clip.TransformTracks[0].SourcePolicy);
        Assert.Null(new SceneAnimationSourcePolicy().Weight);
        Assert.Null(new SceneAnimationTrackSourcePolicy().Priority);
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            new SceneAnimationSourcePolicy(provenance: (SceneValueProvenance)99));
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            new SceneAnimationTrackSourcePolicy(provenance: (SceneValueProvenance)99));
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            new SceneAnimationAccumulationRoot(0, provenance: (SceneValueProvenance)99));
    }

    /// <summary>Creates one valid clip spanning the three existing channel families with distinct authored priorities.</summary>
    /// <param name="policy">The clip declaration being preserved or validated.</param>
    /// <returns>A clip whose exact nodes are morph zero, component one and matrix two.</returns>
    private static SceneAnimation Clip(SceneAnimationSourcePolicy policy)
    {
        return new SceneAnimation("same",
            [
                new SceneMorphTrack(0, 1, [0, 1], [0, 1],
                    sourcePolicy: new SceneAnimationTrackSourcePolicy(int.MinValue))
            ],
            transformTracks:
            [
                new SceneTransformTrack(1, SceneTransformProperty.Translation, [0, 1], [0, 0, 0, 1, 2, 3],
                    sourcePolicy: new SceneAnimationTrackSourcePolicy(141, SceneValueProvenance.ReverseEngineered,
                        " priority\r\n"))
            ],
            matrixTracks:
            [
                new SceneMatrixTrack(2, [0, 1], [Matrix4x4.Identity, Matrix4x4.CreateTranslation(4, 0, 0)],
                    SceneMatrixInterpolation.LinearClamped,
                    sourcePolicy: new SceneAnimationTrackSourcePolicy(int.MaxValue))
            ],
            sourcePolicy: policy);
    }

    /// <summary>Creates exact indexed domains with duplicate root labels and one ordinary morph-capable triangle.</summary>
    /// <param name="clips">The independently constructed source clips.</param>
    /// <returns>A document with three distinct scene roots and no inferred name bindings.</returns>
    private static ModelDocument Document(IEnumerable<SceneAnimation> clips)
    {
        SceneVertex[] vertices =
        [
            new(Vector3.Zero, Vector3.UnitZ, Vector4.One, Vector2.Zero),
            new(Vector3.UnitX, Vector3.UnitZ, Vector4.One, Vector2.UnitX),
            new(Vector3.UnitY, Vector3.UnitZ, Vector4.One, Vector2.UnitY)
        ];
        var mesh = new SceneMesh("morph", [
            new ScenePrimitive("triangle", vertices, [0, 1, 2],
                morphTargets: [new SceneMorphTarget("target", [Vector3.UnitZ, Vector3.UnitZ, Vector3.UnitZ])])
        ]);
        return new ModelDocument("policy.fixture", "source", [new SceneDefinition("scene", [0, 1, 2])],
        [
            new SceneNode("morph", Matrix4x4.Identity, meshIndex: 0),
            new SceneNode("same", new SceneTrs(new Vector3(10, 0, 0), Quaternion.Identity, Vector3.One)),
            new SceneNode("same", Matrix4x4.Identity)
        ], [mesh], animations: clips);
    }
}
