// SPDX-License-Identifier: 0BSD

using System.Numerics;
using SharpGLTF.Schema2;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Models.Export;
using Slfx77.Multitool.Media.Models;
using Xunit;

namespace Slfx77.Multitool.Media.Tests.Models;

/// <summary>Checks ordinary hierarchy bounds against the actual Core pose and encoded SharpGLTF samplers.</summary>
public sealed class ModelGltfHierarchyOrdinaryTrsTests
{
    /// <summary>Held exact rotation and signed-unit scales do not accumulate nonexistent sparse-dot operations.</summary>
    [Fact]
    public void HeldCardinalLocalUsesProvedExactIntegerArithmetic()
    {
        var token = TestContext.Current.CancellationToken;
        var rest = new SceneTrs(new Vector3(100, 200, 300), Quaternion.Identity, new Vector3(1, -1, 1));
        var node = new SceneNode("held", rest);
        var translation = new SceneTransformTrack(0, SceneTransformProperty.Translation, [0, 1],
            [100, 200, 300, 101, 202, 303], SceneInterpolation.Step);
        var clip = new SceneAnimation("held", [], transformTracks: [translation], durationSeconds: 1);
        var written = ModelGltfTransformChannels.Lower(clip, token).ToArray();
        var proof = ModelGltfHierarchyTrsLocals.Enclose(node, [translation], written, null, 0, 1, token);
        Assert.Equal(0, proof.MaximumLocalComponentError);
        Check(rest.ToMatrix(), proof.SourceLocal);
        Check(rest.ToMatrix(), Assert.Single(proof.DestinationFactors));
    }

    /// <summary>Shared-coefficient Lerp keeps large translations bounded without charging eight unrelated full sums.</summary>
    [Fact]
    public void LargeMovingTranslationKeepsOriginalKeysAndTightNativeBounds()
    {
        var token = TestContext.Current.CancellationToken;
        var rest = new SceneTrs(new Vector3(100, 200, 300), Quaternion.Identity, Vector3.One);
        var node = new SceneNode("translation", rest);
        var track = new SceneTransformTrack(0, SceneTransformProperty.Translation, [.125f, .875f],
            [100, 200, 300, 100.125f, 199.75f, 300.0625f]);
        var clip = new SceneAnimation("translation", [], transformTracks: [track], durationSeconds: 1);
        var written = ModelGltfTransformChannels.Lower(clip, token).ToArray();
        var proof = ModelGltfHierarchyTrsLocals.Enclose(node, [track], written, null, 0, 1, token);
        Assert.InRange(proof.MaximumLocalComponentError, 0, .0001);
        var document = new ModelDocument("fixture", "translation", [new SceneDefinition("scene", [0])],
            [node], [], animations: [clip]);
        var bytes = GltfExporter.Encode(SceneGltfBuilder.Build(document, GltfExportIntent.Interchange, token), token);
        using var stream = new MemoryStream(bytes, false);
        var graph = ModelRoot.ReadGLB(stream);
        var animation = Assert.Single(graph.LogicalAnimations);
        var evaluator = new ScenePoseEvaluator(document, token);
        var pose = evaluator.CreateWorkspace(0, token);
        for (var sample = 0; sample <= 256; sample++)
        {
            var seconds = sample / 256f;
            evaluator.EvaluateClip(pose, 0, seconds, token);
            var actual = graph.LogicalNodes[0].GetLocalTransform(animation, seconds).Matrix;
            Check(pose.LocalMatrices.Span[0], proof.SourceLocal);
            Check(actual, Assert.Single(proof.DestinationFactors));
            for (var lane = 0; lane < 3; lane++)
            {
                Assert.InRange(Math.Abs((double)actual[3, lane] - pose.LocalMatrices.Span[0][3, lane]),
                    0, proof.MaximumLocalComponentError);
            }
        }

        Assert.Collection(track.Times, static value => Assert.Equal(.125f, value),
            static value => Assert.Equal(.875f, value));
        Assert.Equal(new[] { 100, 200, 300, 100.125f, 199.75f, 300.0625f }, track.Values);
    }

    /// <summary>
    ///     Different key domains, endpoint holds and quaternion signs retain complete local bounds without refitting
    ///     keys.
    /// </summary>
    /// <param name="step">Uses held STEP values instead of moving LINEAR interpolation.</param>
    /// <param name="negativeLast">Stores the equivalent antipodal final quaternion without rewriting the source.</param>
    /// <param name="lastAngle">Selects the genuine sine branch or a near-collinear weighted branch.</param>
    [Theory]
    [InlineData(false, false, 1.2f)]
    [InlineData(false, true, 1.2f)]
    [InlineData(true, false, 1.2f)]
    [InlineData(true, true, 1.2f)]
    [InlineData(false, false, .3001f)]
    [InlineData(false, true, .3001f)]
    public void EncodedSamplersStayInsideOrdinaryLocalProof(bool step, bool negativeLast, float lastAngle)
    {
        var token = TestContext.Current.CancellationToken;
        var interpolation = step ? SceneInterpolation.Step : SceneInterpolation.Linear;
        var axis = Vector3.Normalize(new Vector3(1, 2, 3));
        var firstRotation = Quaternion.CreateFromAxisAngle(axis, .3f) * 1.000001f;
        var lastRotation = Quaternion.CreateFromAxisAngle(axis, lastAngle) * (negativeLast ? -.999999f : .999999f);
        var rest = new SceneTrs(new Vector3(2, 3, 4), Quaternion.Identity, new Vector3(-1, 1.5f, .5f));
        var node = new SceneNode("ordinary", rest);
        SceneTransformTrack[] tracks =
        [
            new(0, SceneTransformProperty.Translation, [.125f, .75f], [2, 3, 4, 2.25f, 2.75f, 4.125f], interpolation),
            new(0, SceneTransformProperty.Rotation, [.125f, .75f],
            [
                firstRotation.X, firstRotation.Y, firstRotation.Z, firstRotation.W,
                lastRotation.X, lastRotation.Y, lastRotation.Z, lastRotation.W
            ], interpolation),
            new(0, SceneTransformProperty.Scale, [0, .5f, 1], [-1, 1.5f, .5f, -.75f, 1.25f, .625f, -1, 1.5f, .5f],
                interpolation)
        ];
        var clip = new SceneAnimation("ordinary", [], transformTracks: tracks, durationSeconds: 1);
        var written = ModelGltfTransformChannels.Lower(clip, token).ToArray();
        var proof = ModelGltfHierarchyTrsLocals.Enclose(node, tracks, written, null, 0, 1, token);
        Assert.Equal(SceneWorldComposition.Standard, proof.SourceWorldComposition);
        Assert.Single(proof.DestinationFactors);
        var document = new ModelDocument("fixture", "ordinary", [new SceneDefinition("scene", [0])],
            [node], [], animations: [clip]);
        var encoded = new ModelDocument("fixture", "written", document.Scenes, document.Nodes, [],
            animations: [new SceneAnimation(clip.Name, [], transformTracks: written, durationSeconds: 1)]);
        var bytes = GltfExporter.Encode(SceneGltfBuilder.Build(encoded, GltfExportIntent.Interchange, token), token);
        using var stream = new MemoryStream(bytes, false);
        var graph = ModelRoot.ReadGLB(stream);
        var animation = Assert.Single(graph.LogicalAnimations);
        var evaluator = new ScenePoseEvaluator(document, token);
        var pose = evaluator.CreateWorkspace(0, token);
        for (var sample = 0; sample <= 128; sample++)
        {
            var seconds = sample / 128f;
            evaluator.EvaluateClip(pose, 0, seconds, token);
            var original = pose.LocalMatrices.Span[0];
            var actual = graph.LogicalNodes[0].GetLocalTransform(animation, seconds).Matrix;
            Check(original, proof.SourceLocal);
            Check(actual, proof.DestinationFactors[0]);
            for (var row = 0; row < 4; row++)
            {
                for (var column = 0; column < 4; column++)
                {
                    Assert.InRange(Math.Abs((double)actual[row, column] - original[row, column]),
                        0, proof.MaximumLocalComponentError);
                }
            }
        }

        Assert.Same(tracks[1], clip.TransformTracks[1]);
        Assert.Equal(firstRotation.X, tracks[1].Values[0]);
        Assert.Equal(lastRotation.W, tracks[1].Values[7]);
        Assert.Equal(rest, node.LocalTrs);
    }

    /// <summary>
    ///     Constant rotation compares its actual normalized output keys while keeping source values and authored
    ///     duration.
    /// </summary>
    [Fact]
    public void ConstantRotationKeepsOriginalPayloadAndNormalizedWrittenKeys()
    {
        var token = TestContext.Current.CancellationToken;
        var rest = new SceneTrs(Vector3.Zero, Quaternion.Identity, Vector3.One);
        var node = new SceneNode("constant", rest);
        var raw = Quaternion.CreateFromAxisAngle(Vector3.UnitY, .6f) * .8f;
        var track = new SceneTransformTrack(0, SceneTransformProperty.Rotation, [], [],
            state: SceneAnimationChannelState.Constant, staticValue: [raw.X, raw.Y, raw.Z, raw.W]);
        var clip = new SceneAnimation("constant", [], transformTracks: [track], durationSeconds: 3);
        var written = ModelGltfTransformChannels.Lower(clip, token).ToArray();
        var output = Assert.Single(written);
        Assert.Equal(new float[] { 0, 3 }, output.Times);
        Assert.NotEqual(raw.W, output.Values[3]);
        var proof = ModelGltfHierarchyTrsLocals.Enclose(node, [track], written, null, 0, 3, token);
        var document = new ModelDocument("fixture", "constant", [new SceneDefinition("scene", [0])],
            [node], [], animations: [clip]);
        var evaluator = new ScenePoseEvaluator(document, token);
        var pose = evaluator.CreateWorkspace(0, token);
        evaluator.EvaluateClip(pose, 0, 2, token);
        Check(pose.LocalMatrices.Span[0], proof.SourceLocal);
        var encoded = new ModelDocument("fixture", "written", document.Scenes, document.Nodes, [],
            animations: [new SceneAnimation(clip.Name, [], transformTracks: written, durationSeconds: 3)]);
        var bytes = GltfExporter.Encode(SceneGltfBuilder.Build(encoded, GltfExportIntent.Interchange, token), token);
        using var stream = new MemoryStream(bytes, false);
        var graph = ModelRoot.ReadGLB(stream);
        var actual = graph.LogicalNodes[0].GetLocalTransform(Assert.Single(graph.LogicalAnimations), 2).Matrix;
        Check(actual, Assert.Single(proof.DestinationFactors));
        Assert.Equal(raw.W, track.StaticValue![3]);
        Assert.Empty(track.Times);
    }

    /// <summary>Every affine component must contain the independently executed sampler output.</summary>
    /// <param name="actual">The actual source or encoded destination matrix.</param>
    /// <param name="envelope">The complete bound for that same runtime.</param>
    private static void Check(Matrix4x4 actual, SceneAffineMatrixEnvelope envelope)
    {
        for (var row = 0; row < 4; row++)
        {
            for (var column = 0; column < 4; column++)
            {
                var bound = envelope.Components[row * 4 + column];
                Assert.InRange(actual[row, column], bound.Low, bound.High);
            }
        }
    }
}
