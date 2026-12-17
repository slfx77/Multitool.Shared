// SPDX-License-Identifier: 0BSD

using System.Numerics;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Models.Export;
using Slfx77.Multitool.Media.Models;
using Xunit;

namespace Slfx77.Multitool.Media.Tests.Models;

/// <summary>Checks source-bound candidate planning without implying source qualification.</summary>
public sealed class ModelGltfGranny2CandidatePlanTests
{
    private static readonly float[] SourceTimes = [0, 1];
    private static readonly float[] SourceTranslations = [1, 2, 3, 3, 4, 5];
    private static readonly float[] PointTime = [0];
    private static readonly float[] RawRotation = [.25f, -.5f, .75f, 1.25f];
    private static readonly float[] ConstantTranslation = [1, 2, 3];
    private static readonly float[] AdditionalTimes = [.75f, .25f, .25f];
    private static readonly float[] MoreTimes = [.5f];

    private static readonly Matrix4x4[] SingletonMatrices = [Matrix4x4.CreateTranslation(0, 1, 0)];

    /// <summary>
    ///     Raw clips and ordinary singleton clips share helper planning while only the singleton retains local source
    ///     evidence.
    /// </summary>
    [Fact]
    public void PlanRetainsNativeOwnersWithoutPublishingQualifiedLocalEvidence()
    {
        var token = TestContext.Current.CancellationToken;
        var (original, candidate) = Documents(token);
        var limitations = new List<string>();
        var charged = 0;
        var plan = ModelGltfGrannySrtAnimation.Plan(candidate, new Dictionary<int, ModelGltfAffineNode>(),
            ModelGltfGranny2SpanFixture.Limit(), limitations, token, count => charged += count);
        Assert.Empty(limitations);
        Assert.InRange(charged, 1, 1000);
        Assert.Equal(3, plan.Tracks.Count);
        Assert.Equal(2, plan.Recipes.Count);
        Assert.Contains(0, plan.Targets);
        Assert.Contains(1, plan.Targets);
        var raw = plan.Tracks[0];
        Assert.Same(original.Animations[0].MatrixTracks[0], raw.Source);
        Assert.Same(raw.Source, raw.Factors.Input.CandidateSource);
        Assert.False(raw.HasSourceEvidence);
        Assert.Throws<NotSupportedException>(() => raw.Destination);
        var singleton = plan.Tracks[1];
        Assert.Equal(ModelGltfAnimatedAffineOrigin.SingletonMatrix, singleton.Factors.Input.Origin);
        Assert.True(singleton.HasSourceEvidence);
        Assert.Same(singleton.Factors, singleton.Destination.Factors);
        Assert.NotEmpty(plan.Fidelity);
        Assert.All(plan.Fidelity,
            static row => Assert.StartsWith("animation.singleton-matrix-", row.ReasonCode, StringComparison.Ordinal));
        var channels = ModelGltfGrannySrtAnimation.Channels(candidate, 0, plan, [], token).ToArray();
        Assert.Equal(8, channels.Length);
        var child = Assert.Single(channels, static channel => channel.NodeIndex == 0);
        Assert.Equal(SceneTransformProperty.Rotation, child.Property);
        Assert.Equal(raw.Factors.Times[0], Assert.Single(child.Times));
        Assert.Equal(new float[] { 0, 0, 0, 1 }.Select(BitConverter.SingleToInt32Bits),
            child.Values.Select(BitConverter.SingleToInt32Bits));
        var identity = new SceneTrs(Vector3.Zero, Quaternion.Identity, Vector3.One);
        Assert.All(raw.Factors.Children, factor => Assert.Equal(identity, factor));
        var parents = channels.Where(static channel => channel.NodeIndex == 2).ToArray();
        Assert.Equal(3, parents.Length);
        Assert.All(parents,
            channel => Assert.Equal(raw.Factors.Times, channel.Times));
        // The raw track moves, so the plan writes its exact knot spans; the singleton keeps its factor keys.
        Assert.NotNull(raw.Spans);
        Assert.Null(singleton.Spans);
        AssertFactorPlayback(raw.Factors, plan.Recipes[0], child, parents, token);
    }

    /// <summary>
    ///     Compares the compact child reset with the independently expanded child factor keys under the emitted helper
    ///     channels at endpoints and interior times, and the emitted helper with the factor keys at the keys.
    /// </summary>
    /// <remarks>
    ///     The raw track is written as exact knot spans, so between its keys the helper follows the source rather than
    ///     the chord of the factor keys. At the keys the factors are the native samples, and both agree to Float32
    ///     storage.
    /// </remarks>
    /// <param name="factors">The unchanged unqualified factors; their playback does not establish native source fidelity.</param>
    /// <param name="recipe">The retained child and helper rest transforms.</param>
    /// <param name="child">The emitted identity reset on the original node.</param>
    /// <param name="parents">The emitted complete helper channels.</param>
    /// <param name="token">Cancels scene preparation and pose sampling.</param>
    private static void AssertFactorPlayback(ModelGltfAnimatedAffineResult factors, ModelGltfAffineNode recipe,
        SceneTransformTrack child, IReadOnlyList<SceneTransformTrack> parents, CancellationToken token)
    {
        SceneTransformTrack expandedChild = new(0, SceneTransformProperty.Rotation, factors.Times,
            factors.Children.SelectMany(static factor => new[]
                { factor.Rotation.X, factor.Rotation.Y, factor.Rotation.Z, factor.Rotation.W }));
        SceneTransformTrack[] factorHelper =
        [
            new(1, SceneTransformProperty.Rotation, factors.Times,
                factors.Parents.SelectMany(static factor => new[]
                    { factor.Rotation.X, factor.Rotation.Y, factor.Rotation.Z, factor.Rotation.W })),
            new(1, SceneTransformProperty.Scale, factors.Times,
                factors.Parents.SelectMany(static factor => new[] { factor.Scale.X, factor.Scale.Y, factor.Scale.Z })),
            new(1, SceneTransformProperty.Translation, factors.Times,
                factors.Parents.SelectMany(static factor => new[]
                    { factor.Translation.X, factor.Translation.Y, factor.Translation.Z }))
        ];
        var helper = parents.Select(static channel => new SceneTransformTrack(1, channel.Property, channel.Times,
            channel.Values, channel.Interpolation)).ToArray();
        var compactChild = new SceneTransformTrack(0, child.Property, child.Times, child.Values, child.Interpolation);
        SceneNode[] nodes = [new("child", recipe.Child), new("helper", recipe.Parent, [0])];
        var expectedEvaluator = Evaluator(nodes, new[] { expandedChild }.Concat(helper), "expanded child", token);
        var actualEvaluator = Evaluator(nodes, new[] { compactChild }.Concat(helper), "compact child", token);
        var keyedEvaluator = Evaluator(nodes, new[] { expandedChild }.Concat(factorHelper), "factor keys", token);
        var expectedPose = expectedEvaluator.CreateWorkspace(0, token);
        var actualPose = actualEvaluator.CreateWorkspace(0, token);
        var keyedPose = keyedEvaluator.CreateWorkspace(0, token);
        foreach (var seconds in factors.Times.Concat(AdditionalTimes).Concat(MoreTimes).Append(float.Epsilon).Distinct()
                     .Order())
        {
            expectedEvaluator.EvaluateClip(expectedPose, 0, seconds, token);
            actualEvaluator.EvaluateClip(actualPose, 0, seconds, token);
            Assert.Equal(Matrix4x4.Identity, actualPose.LocalMatrices.Span[0]);
            Assert.Equal(expectedPose.LocalMatrices.Span[1], actualPose.LocalMatrices.Span[1]);
            Assert.Equal(expectedPose.WorldMatrices.Span[0], actualPose.WorldMatrices.Span[0]);
        }

        foreach (var seconds in factors.Times)
        {
            keyedEvaluator.EvaluateClip(keyedPose, 0, seconds, token);
            actualEvaluator.EvaluateClip(actualPose, 0, seconds, token);
            var keyed = keyedPose.WorldMatrices.Span[0];
            var written = actualPose.WorldMatrices.Span[0];
            for (var row = 0; row < 4; row++)
            {
                for (var column = 0; column < 4; column++)
                {
                    Assert.InRange(Math.Abs(keyed[row, column] - written[row, column]), 0, 1e-5f);
                }
            }
        }
    }

    /// <summary>Plays the given child and helper channels back over the two-node factor topology.</summary>
    /// <param name="nodes">The child and its helper parent.</param>
    /// <param name="tracks">The channels, with the child on node 0 and the helper on node 1.</param>
    /// <param name="name">The document name.</param>
    /// <param name="token">Cancels scene preparation.</param>
    /// <returns>A source-space evaluator of the one clip.</returns>
    private static ScenePoseEvaluator Evaluator(SceneNode[] nodes, IEnumerable<SceneTransformTrack> tracks,
        string name, CancellationToken token)
    {
        var document = new ModelDocument("fixture", name, [new SceneDefinition("scene", [1])], nodes, [],
            animations:
            [
                new SceneAnimation("factors", [], transformTracks: tracks, durationSeconds: SourceTimes[^1])
            ]);
        return ScenePoseEvaluator.CreateSourceSpace(document, token);
    }

    /// <summary>Exhausted storage and a negative reservation refuse preparation and leave the plan unchanged.</summary>
    [Fact]
    public void PreparationRejectsUnboundedStorage()
    {
        var token = TestContext.Current.CancellationToken;
        var (original, candidate) = Documents(token);
        var plan = Plan(candidate, token);
        var input = plan.Tracks[0].Factors.Input;
        Assert.Throws<NotSupportedException>(() => ModelGltfAnimatedAffineConversion.Lower(input,
            ModelGltfAnimatedAffineConversion.MaximumWorkingBytes, token));
        Assert.Throws<NotSupportedException>(() => ModelGltfGranny2AnimationInput.Prepare(original.Animations[0],
            plan.Tracks[0].Source, null, ModelGltfAnimatedAffineConversion.MaximumWorkingBytes, null, token));
        Assert.Throws<ArgumentOutOfRangeException>(() => ModelGltfAnimatedAffineConversion.Lower(input, -1, token));
        Assert.Same(input, plan.Tracks[0].Factors.Input);
    }

    /// <summary>Persistent callbacks keep completed work on failure and their own errors propagate unchanged.</summary>
    [Fact]
    public void FailedPreparationKeepsWorkChargesWithoutPartialPublication()
    {
        var token = TestContext.Current.CancellationToken;
        var (original, candidate) = Documents(token);
        var plan = Plan(candidate, token);
        var originalTrack = plan.Tracks[0];
        var refused = new NotSupportedException("Persistent fixture allowance exhausted.");
        var charges = 0;
        Assert.Same(refused, Assert.Throws<NotSupportedException>(() => ModelGltfGrannySrtAnimation.Plan(candidate,
            new Dictionary<int, ModelGltfAffineNode>(), ModelGltfGranny2SpanFixture.Limit(), new List<string>(),
            token, count =>
            {
                charges += count;
                throw refused;
            })));
        Assert.True(charges > 0);
        var visits = 0;
        var partitionFailure =
            new ArgumentOutOfRangeException("Fixture partition allowance exhausted.", innerException: null);
        Assert.Same(partitionFailure, Assert.Throws<ArgumentOutOfRangeException>(() =>
            ModelGltfGranny2AnimationInput.Prepare(
                original.Animations[0], originalTrack.Source, null, 0, count =>
                {
                    charges += count;
                    if (++visits == 2)
                    {
                        throw partitionFailure;
                    }
                }, token)));
        Assert.Equal(2, visits);
        Assert.Same(originalTrack, plan.Tracks[0]);
        Assert.DoesNotContain(.5f, originalTrack.Factors.Input.Times);
    }

    /// <summary>Creates exact native source owners and a same-index ordinary rest candidate sharing those original clips.</summary>
    /// <param name="token">Cancels native source preparation and source structural validation.</param>
    /// <returns>The native source document and its ordinary rest candidate.</returns>
    private static (ModelDocument Original, ModelDocument Candidate) Documents(CancellationToken token)
    {
        return Documents(false, false, token);
    }

    /// <summary>Varies original native constancy while retaining exact clips in the ordinary rest candidate.</summary>
    /// <param name="invariantSource">Uses a singleton source on the first native target.</param>
    /// <param name="invariantExtra">Replaces the ordinary singleton track with a constant native track.</param>
    /// <param name="token">Cancels native source preparation and source structural validation.</param>
    /// <returns>The native source document and its ordinary rest candidate.</returns>
    private static (ModelDocument Original, ModelDocument Candidate) Documents(bool invariantSource,
        bool invariantExtra, CancellationToken token)
    {
        var raw = new SceneGranny2SrtCurve(SceneGrannySrt.Identity,
            invariantSource
                ? new SceneGrannyCurve(0, 3, PointTime, ConstantTranslation)
                : new SceneGrannyCurve(1, 3, SourceTimes, SourceTranslations),
            invariantSource ? null : new SceneGrannyCurve(0, 4, PointTime, RawRotation), null,
            SceneGranny2Precision.Pc53, SceneGranny2Precision.Pc24, token);
        var track = new SceneMatrixTrack(0, raw);
        var singleton = invariantExtra
            ? new SceneMatrixTrack(1, new SceneGranny2SrtCurve(SceneGrannySrt.Identity,
                null, null, null, SceneGranny2Precision.Pc53, SceneGranny2Precision.Pc24, token))
            : new SceneMatrixTrack(1, PointTime, SingletonMatrices, SceneMatrixInterpolation.LinearClamped);
        var rest = new SceneGranny2Frame(SceneGrannySrt.Identity, raw.Components, SceneGranny2Precision.Pc24);
        var ordinary = new SceneNode("ordinary", new SceneTrs(Vector3.Zero, Quaternion.Identity, Vector3.One));
        var extra = invariantExtra
            ? new SceneNode("constant raw", new SceneGranny2Frame(SceneGrannySrt.Identity,
                SceneGranny2TransformComponents.None, SceneGranny2Precision.Pc24))
            : ordinary;
        var original = new ModelDocument("granny2", "candidate planning", [new SceneDefinition("scene", [0, 1])],
            [new SceneNode("raw", rest), extra], [], animations:
            [
                new SceneAnimation("duplicate", [], matrixTracks: [track, singleton], durationSeconds: 1),
                new SceneAnimation("duplicate", [], matrixTracks: [track], durationSeconds: 1)
            ]);
        SceneValidation.ValidateStructure(original, token);
        var candidate = new ModelDocument(original.SourceFormat, original.Name, original.Scenes,
            [new SceneNode("raw", original.Nodes[0].LocalTransform), ordinary], original.Meshes,
            animations: original.Animations);
        return (original, candidate);
    }

    /// <summary>Prepares a successful small candidate plan using the same entry point as GLB admission.</summary>
    /// <param name="candidate">Ordinary rest nodes with exact original clips.</param>
    /// <param name="token">Cancels factor preparation.</param>
    /// <returns>The complete candidate plan without local source claims for native tracks.</returns>
    private static ModelGltfGrannySrtPlan Plan(ModelDocument candidate, CancellationToken token)
    {
        var limitations = new List<string>();
        var result = ModelGltfGrannySrtAnimation.Plan(candidate, new Dictionary<int, ModelGltfAffineNode>(),
            ModelGltfGranny2SpanFixture.Limit(), limitations, token);
        Assert.Empty(limitations);
        return result;
    }
}
