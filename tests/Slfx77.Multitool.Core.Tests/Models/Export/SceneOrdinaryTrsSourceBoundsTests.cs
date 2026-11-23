// SPDX-License-Identifier: 0BSD

using System.Numerics;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Models.Export;
using Xunit;

namespace Slfx77.Multitool.Core.Tests;

/// <summary>Checks ordinary local source enclosures against actual source sampling without destination assumptions.</summary>
public sealed class SceneOrdinaryTrsSourceBoundsTests
{
    private static readonly HashSet<int> FirstNode = [0];
    private static readonly float[] KeyTimes = [1, 2];
    private static readonly float[] ExpectedBoundaries = [0, 1, 2, 3];

    private static readonly float[] TranslationValues =
        [4096.125f, -8192.5f, -float.Epsilon, -2048.25f, 4096.75f, float.Epsilon];

    private static readonly float[] ScaleValues = [-1.25f, .75f, 1.5f, -.5f, 1.125f, .25f];
    private static readonly float[] EulerValues = [.25f, .75f];
    private static readonly float[] ConstantEulerValue = [.25f];
    private static readonly float[] OtherEulerTimes = [.25f, 2.75f];

    /// <summary>Both Slerp branches retain source normalization, signed keys, vector interpolation and endpoint holds.</summary>
    /// <param name="weighted">Whether nearly coincident keys select the weighted quaternion branch.</param>
    /// <param name="oppositeSign">Whether the second authored quaternion retains the opposite sign.</param>
    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public void MovingComponentsEncloseActualSourceSamples(bool weighted, bool oppositeSign)
    {
        var token = TestContext.Current.CancellationToken;
        var axis = Vector3.Normalize(new Vector3(1, -2, 3));
        var firstRotation = Quaternion.CreateFromAxisAngle(axis, .3f) * 1.000025f;
        var lastRotation = Quaternion.CreateFromAxisAngle(axis, weighted ? .3001f : 1.1f) * 1.000025f;
        if (oppositeSign)
        {
            lastRotation = -lastRotation;
        }

        var rotation = new SceneTransformTrack(0, SceneTransformProperty.Rotation, KeyTimes,
        [
            firstRotation.X, firstRotation.Y, firstRotation.Z, firstRotation.W,
            lastRotation.X, lastRotation.Y, lastRotation.Z, lastRotation.W
        ]);
        var clip = new SceneAnimation("moving source", [], transformTracks:
        [
            new SceneTransformTrack(0, SceneTransformProperty.Translation, KeyTimes, TranslationValues),
            rotation,
            new SceneTransformTrack(0, SceneTransformProperty.Scale, KeyTimes, ScaleValues)
        ], durationSeconds: 3);
        var source = Document(clip);
        var bounds = SceneOrdinaryTrsSourceBounds.Prepare(source, clip, FirstNode, 3, token);
        var evaluator = ScenePoseEvaluator.CreateSourceSpace(source, token);

        Assert.True(bounds.HasTracks);
        Assert.Same(source, bounds.Source);
        Assert.Same(clip, bounds.Animation);
        Assert.Equal(ExpectedBoundaries, bounds.Boundaries);
        CheckSamples(evaluator, bounds, 0, 0, 3);
        CheckSamples(evaluator, bounds, 0, 1.25f, 1.75f);
        CheckSamples(evaluator, bounds, 0, 1.375f, MathF.BitIncrement(1.375f));
        CheckSamples(evaluator, bounds, 0, MathF.BitDecrement(2), MathF.BitIncrement(2));
        Assert.Equal(firstRotation.W, rotation.Values[3]);
        Assert.Equal(lastRotation.W, rotation.Values[7]);
    }

    /// <summary>STEP owns the exact next key while the immediately preceding Float32 instant still holds the prior value.</summary>
    [Fact]
    public void StepBoundariesAndEndpointHoldsRemainExact()
    {
        var token = TestContext.Current.CancellationToken;
        var track = new SceneTransformTrack(0, SceneTransformProperty.Translation, KeyTimes,
            [-7, 2, 3, 11, -5, 6], SceneInterpolation.Step);
        var clip = new SceneAnimation("step", [], transformTracks: [track], durationSeconds: 3);
        var source = Document(clip);
        var bounds = SceneOrdinaryTrsSourceBounds.Prepare(source, clip, FirstNode, 3, token);
        var evaluator = ScenePoseEvaluator.CreateSourceSpace(source, token);

        AssertTranslation(bounds.EncloseLocal(0, 0, MathF.BitDecrement(2), token), -7, 2, 3);
        AssertTranslation(bounds.EncloseLocal(0, 2, 3, token), 11, -5, 6);
        CheckSamples(evaluator, bounds, 0, 0, MathF.BitDecrement(1));
        CheckSamples(evaluator, bounds, 0, MathF.BitDecrement(2), 2);
        CheckSamples(evaluator, bounds, 0, 2, 3);
        var crossing = bounds.EncloseLocal(0, MathF.BitDecrement(2), 2, token);
        Assert.Equal(-7d, crossing.Components[12].Low);
        Assert.Equal(11d, crossing.Components[12].High);
    }

    /// <summary>Constant sampled rotations use source normalization while absent components retain the authored rest values.</summary>
    [Fact]
    public void ConstantRotationEnclosesNormalizedSourceWithoutRewritingAuthoredValues()
    {
        var token = TestContext.Current.CancellationToken;
        var rotation = Quaternion.CreateFromAxisAngle(Vector3.Normalize(new Vector3(1, -2, 3)), 1.1f) * 1.000025f;
        var track = new SceneTransformTrack(0, SceneTransformProperty.Rotation, [], [],
            state: SceneAnimationChannelState.Constant, staticValue: [rotation.X, rotation.Y, rotation.Z, rotation.W]);
        var clip = new SceneAnimation("constant", [], transformTracks: [track], durationSeconds: 3);
        var rest = new SceneTrs(new Vector3(8, -16, 32), Quaternion.Identity, new Vector3(-1.25f, .75f, 1.5f));
        var source = Document(clip, new SceneNode("node", rest));
        var bounds = SceneOrdinaryTrsSourceBounds.Prepare(source, clip, FirstNode, 3, token);
        var evaluator = ScenePoseEvaluator.CreateSourceSpace(source, token);
        var pose = evaluator.CreateWorkspace(0, token);
        evaluator.EvaluateClip(pose, 0, .5f, token);

        Assert.NotEqual(new SceneTrs(rest.Translation, rotation, rest.Scale).ToMatrix(), pose.LocalMatrices.Span[0]);
        CheckSamples(evaluator, bounds, 0, 0, 3);
        AssertTranslation(bounds.EncloseLocal(0, .5f, .5f, token), 8, -16, 32);
        Assert.Equal(rotation.W, track.StaticValue![3]);
    }

    /// <summary>Selection uses original indices even for duplicate labels and is unaffected by later caller-set mutation.</summary>
    [Fact]
    public void SelectionRetainsOriginalNodeAndAnimationIdentity()
    {
        var token = TestContext.Current.CancellationToken;
        var firstTrack = new SceneTransformTrack(0, SceneTransformProperty.Translation, KeyTimes, new float[18],
            SceneInterpolation.CubicSpline);
        var secondTrack = new SceneTransformTrack(1, SceneTransformProperty.Translation, [], [],
            state: SceneAnimationChannelState.Constant, staticValue: [23, -11, 5]);
        var clip = new SceneAnimation("same label", [], transformTracks: [firstTrack, secondTrack], durationSeconds: 3);
        var source = new ModelDocument("fixture", "ordinary identity", [new SceneDefinition("scene", [0, 1])],
            [
                new SceneNode("same label", new SceneTrs(Vector3.Zero, Quaternion.Identity, Vector3.One)),
                new SceneNode("same label", new SceneTrs(Vector3.One, Quaternion.Identity, Vector3.One))
            ], [],
            animations: [clip]);
        var selected = new HashSet<int> { 1 };
        var bounds = SceneOrdinaryTrsSourceBounds.Prepare(source, clip, selected, 3, token);
        selected.Clear();
        selected.Add(0);

        Assert.Same(source, bounds.Source);
        Assert.Same(clip, bounds.Animation);
        AssertTranslation(bounds.EncloseLocal(1, 0, 3, token), 23, -11, 5);
        Assert.Throws<NotSupportedException>(() => bounds.EncloseLocal(0, 0, 3, token));
        Assert.Throws<ArgumentOutOfRangeException>(() => bounds.EncloseLocal(-1, 0, 3, token));
        Assert.Throws<ArgumentOutOfRangeException>(() => bounds.EncloseLocal(2, 0, 3, token));
        var foreign = new SceneAnimation(clip.Name, [], transformTracks: clip.TransformTracks, durationSeconds: 3);
        Assert.Throws<ArgumentException>(() =>
            SceneOrdinaryTrsSourceBounds.Prepare(source, foreign, selected, 3, token));
    }

    /// <summary>Undriven and unselected source channels do not claim ordinary coverage or contribute key boundaries.</summary>
    [Fact]
    public void UndrivenAndUnselectedChannelsDoNotCreateGroups()
    {
        var token = TestContext.Current.CancellationToken;
        var undriven = new SceneTransformTrack(0, SceneTransformProperty.Translation, [], [],
            state: SceneAnimationChannelState.NotDriven);
        var track = new SceneTransformTrack(1, SceneTransformProperty.Translation, KeyTimes, TranslationValues);
        var clip = new SceneAnimation("selected empty", [], transformTracks: [undriven, track], durationSeconds: 3);
        var source = new ModelDocument("fixture", "empty ordinary selection", [new SceneDefinition("scene", [0, 1])],
            [
                new SceneNode("undriven", new SceneTrs(Vector3.Zero, Quaternion.Identity, Vector3.One)),
                new SceneNode("unselected", new SceneTrs(Vector3.Zero, Quaternion.Identity, Vector3.One))
            ], [],
            animations: [clip]);
        var bounds = SceneOrdinaryTrsSourceBounds.Prepare(source, clip, FirstNode, 3, token);

        Assert.False(bounds.HasTracks);
        Assert.DoesNotContain(1f, bounds.Boundaries);
        Assert.DoesNotContain(2f, bounds.Boundaries);
        Assert.Throws<NotSupportedException>(() => bounds.EncloseLocal(0, 0, 3, token));
        Assert.Throws<NotSupportedException>(() => bounds.EncloseLocal(1, 0, 3, token));
    }

    /// <summary>
    ///     Clocks, unsupported keyed interpolation, matrix-only rest and simultaneous matrix channels need separate
    ///     policies.
    /// </summary>
    /// <param name="policy">The unsupported source feature introduced into the fixture.</param>
    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    [InlineData(4)]
    [InlineData(5)]
    [InlineData(6)]
    public void UnsupportedSourcePoliciesAreRejected(int policy)
    {
        var token = TestContext.Current.CancellationToken;
        var clock = new SceneAnimationClock(1, 0, 0, 3, SceneAnimationCycle.Clamp);
        var track = new SceneTransformTrack(0, SceneTransformProperty.Translation, KeyTimes,
            policy == 2 ? new float[18] : TranslationValues,
            policy == 2 ? SceneInterpolation.CubicSpline : SceneInterpolation.Linear,
            policy == 1 ? clock : null);
        if (policy == 5)
        {
            track = new SceneTransformTrack(0, SceneTransformProperty.Translation, [], [], SceneInterpolation.BSpline,
                spline: new SceneBSplineCurve(1, 3, 1, 2, TranslationValues));
        }

        if (policy == 6)
        {
            track = new SceneTransformTrack(0, SceneTransformProperty.Translation, [], [], SceneInterpolation.Granny,
                grannyCurve: new SceneGrannyCurve(1, 3, KeyTimes, TranslationValues));
        }

        var matrix = new SceneMatrixTrack(0, KeyTimes, [Matrix4x4.Identity, Matrix4x4.Identity],
            SceneMatrixInterpolation.LinearClamped);
        var clip = new SceneAnimation("unsupported", [], transformTracks: [track], durationSeconds: 3,
            matrixTracks: policy == 4 ? [matrix] : [], clock: policy == 0 ? clock : null);
        var node = policy == 3 ? new SceneNode("matrix-only rest", Matrix4x4.Identity) : null;
        var source = Document(clip, node);

        Assert.Throws<NotSupportedException>(() =>
            SceneOrdinaryTrsSourceBounds.Prepare(source, clip, FirstNode, 3, token));
    }

    /// <summary>A selected component group cannot omit a same-node Euler rotation, whether held or sampled from keys.</summary>
    /// <param name="constant">Whether the Euler axes hold constant angles instead of sampling keyed curves.</param>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void SameNodeEulerRotationRequiresASeparateSourcePolicy(bool constant)
    {
        var token = TestContext.Current.CancellationToken;
        var axis = constant
            ? new SceneCurve(1, [], [], state: SceneAnimationChannelState.Constant, staticValue: ConstantEulerValue)
            : new SceneCurve(1, KeyTimes, EulerValues);
        var track = new SceneTransformTrack(0, SceneTransformProperty.Translation, KeyTimes, TranslationValues);
        var clip = new SceneAnimation("ordinary and Euler", [], transformTracks: [track], durationSeconds: 3,
            eulerRotationTracks: [new SceneEulerRotationTrack(0, SceneEulerOrder.Xyz, axis, axis, axis)]);
        var source = Document(clip);

        Assert.Throws<NotSupportedException>(() =>
            SceneOrdinaryTrsSourceBounds.Prepare(source, clip, FirstNode, 3, token));
    }

    /// <summary>Any same-node post-transform declaration needs its own source composition policy, including identity.</summary>
    /// <param name="identity">Whether the authored basis happens to equal the identity matrix.</param>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void SameNodeTransformBasisRequiresASeparateSourcePolicy(bool identity)
    {
        var token = TestContext.Current.CancellationToken;
        var track = new SceneTransformTrack(0, SceneTransformProperty.Translation, KeyTimes, TranslationValues);
        var postTransform = identity ? Matrix4x4.Identity : Matrix4x4.CreateTranslation(7, -3, 5);
        var clip = new SceneAnimation("ordinary and basis", [], transformTracks: [track], durationSeconds: 3,
            transformBases: [new SceneTransformBasis(0, postTransform)]);
        var source = Document(clip);

        Assert.Throws<NotSupportedException>(() =>
            SceneOrdinaryTrsSourceBounds.Prepare(source, clip, FirstNode, 3, token));
    }

    /// <summary>
    ///     Other original nodes may retain Euler and post-transform declarations without changing ordinary local
    ///     coverage.
    /// </summary>
    [Fact]
    public void OtherNodeEulerAndBasisDeclarationsDoNotRejectSelectedOrdinaryChannels()
    {
        var token = TestContext.Current.CancellationToken;
        var track = new SceneTransformTrack(0, SceneTransformProperty.Translation, KeyTimes, TranslationValues);
        var axis = new SceneCurve(1, OtherEulerTimes, EulerValues);
        var clip = new SceneAnimation("separate node policies", [], transformTracks: [track], durationSeconds: 3,
            transformBases: [new SceneTransformBasis(1, Matrix4x4.CreateTranslation(7, -3, 5))],
            eulerRotationTracks: [new SceneEulerRotationTrack(1, SceneEulerOrder.Xyz, axis, axis, axis)]);
        var source = new ModelDocument("fixture", "separate source policies", [new SceneDefinition("scene", [0, 1])],
            [
                new SceneNode("same label", new SceneTrs(Vector3.Zero, Quaternion.Identity, Vector3.One)),
                new SceneNode("same label", new SceneTrs(Vector3.One, Quaternion.Identity, Vector3.One))
            ], [],
            animations: [clip]);
        var bounds = SceneOrdinaryTrsSourceBounds.Prepare(source, clip, FirstNode, 3, token);

        Assert.True(bounds.HasTracks);
        Assert.Equal(ExpectedBoundaries, bounds.Boundaries);
        CheckSamples(ScenePoseEvaluator.CreateSourceSpace(source, token), bounds, 0, 0, 3);
        Assert.Throws<NotSupportedException>(() => bounds.EncloseLocal(1, 0, 3, token));
    }

    /// <summary>Out-of-window keys and oversized original key buffers cannot publish an apparently complete owner.</summary>
    [Fact]
    public void KeyDomainAndPerChannelBudgetAreEnforced()
    {
        var token = TestContext.Current.CancellationToken;
        var track = new SceneTransformTrack(0, SceneTransformProperty.Translation, KeyTimes, TranslationValues);
        var clip = new SceneAnimation("extent", [], transformTracks: [track], durationSeconds: 3);
        var source = Document(clip);
        Assert.Throws<NotSupportedException>(() =>
            SceneOrdinaryTrsSourceBounds.Prepare(source, clip, FirstNode, 1.5f, token));

        var times = Enumerable.Range(0, 65_537).Select(static index => (float)index).ToArray();
        var oversized =
            new SceneTransformTrack(0, SceneTransformProperty.Translation, times, new float[times.Length * 3]);
        var oversizedClip =
            new SceneAnimation("oversized", [], transformTracks: [oversized], durationSeconds: times[^1]);
        var oversizedSource = Document(oversizedClip);
        Assert.Throws<NotSupportedException>(() =>
            SceneOrdinaryTrsSourceBounds.Prepare(oversizedSource, oversizedClip, FirstNode, times[^1], token));
    }

    /// <summary>Published boundaries remain immutable and cancellation cannot replace an earlier completed enclosure.</summary>
    [Fact]
    public void CancellationPreservesPublishedBoundsAndReadOnlyBoundaries()
    {
        var token = TestContext.Current.CancellationToken;
        var track = new SceneTransformTrack(0, SceneTransformProperty.Translation, KeyTimes, TranslationValues);
        var clip = new SceneAnimation("cancellation", [], transformTracks: [track], durationSeconds: 3);
        var source = Document(clip);
        var bounds = SceneOrdinaryTrsSourceBounds.Prepare(source, clip, FirstNode, 3, token);
        var prior = bounds.EncloseLocal(0, 1.25f, 1.75f, token);
        var original = prior.Components.ToArray();
        var canceled = new CancellationToken(true);

        Assert.Throws<NotSupportedException>(() => Assert.IsAssignableFrom<IList<float>>(bounds.Boundaries).Clear());
        Assert.Equal(canceled, Assert.Throws<OperationCanceledException>(() =>
            SceneOrdinaryTrsSourceBounds.Prepare(source, clip, FirstNode, 3, canceled)).CancellationToken);
        Assert.Equal(canceled, Assert.Throws<OperationCanceledException>(() =>
            bounds.EncloseLocal(0, 1.25f, 1.75f, canceled)).CancellationToken);
        Assert.Equal(original, prior.Components);
        Assert.Equal(ExpectedBoundaries, bounds.Boundaries);
        CheckSamples(ScenePoseEvaluator.CreateSourceSpace(source, token), bounds, 0, 1.25f, 1.75f);
    }

    /// <summary>Builds one original scene owner with an authored identity rest pose unless a fixture supplies another node.</summary>
    /// <param name="clip">The exact animation owner retained by the document.</param>
    /// <param name="node">An optional original node with the rest policy under test.</param>
    /// <returns>The immutable single-node source document.</returns>
    private static ModelDocument Document(SceneAnimation clip, SceneNode? node = null)
    {
        return new ModelDocument("fixture", "ordinary source bounds", [new SceneDefinition("scene", [0])],
            [node ?? new SceneNode("node", new SceneTrs(Vector3.Zero, Quaternion.Identity, Vector3.One))], [],
            animations: [clip]);
    }

    /// <summary>Checks independently sampled stored matrices across a closed interval, including its exact endpoints.</summary>
    /// <param name="evaluator">The actual original source evaluator.</param>
    /// <param name="bounds">The immutable source owner under test.</param>
    /// <param name="node">The exact original node index.</param>
    /// <param name="first">The inclusive first source time.</param>
    /// <param name="last">The inclusive last source time.</param>
    private static void CheckSamples(ScenePoseEvaluator evaluator, SceneOrdinaryTrsSourceBounds bounds, int node,
        float first, float last)
    {
        var token = TestContext.Current.CancellationToken;
        var enclosure = bounds.EncloseLocal(node, first, last, token);
        var pose = evaluator.CreateWorkspace(0, token);
        for (var sample = 0; sample <= 64; sample++)
        {
            var seconds = (float)(first + ((double)last - first) * sample / 64);
            evaluator.EvaluateClip(pose, 0, seconds, token);
            var actual = pose.LocalMatrices.Span[node];
            for (var row = 0; row < 4; row++)
            {
                for (var column = 0; column < 4; column++)
                {
                    var component = enclosure.Components[row * 4 + column];
                    Assert.InRange(actual[row, column], component.Low, component.High);
                }
            }
        }
    }

    /// <summary>Checks held translation components exactly without imposing singleton rotation arithmetic.</summary>
    /// <param name="bounds">The complete local matrix enclosure.</param>
    /// <param name="x">The expected stored x translation.</param>
    /// <param name="y">The expected stored y translation.</param>
    /// <param name="z">The expected stored z translation.</param>
    private static void AssertTranslation(SceneAffineMatrixEnvelope bounds, float x, float y, float z)
    {
        var expected = new Vector3(x, y, z);
        for (var axis = 0; axis < 3; axis++)
        {
            Assert.Equal(expected[axis], bounds.Components[12 + axis].Low);
            Assert.Equal(expected[axis], bounds.Components[12 + axis].High);
        }
    }
}
