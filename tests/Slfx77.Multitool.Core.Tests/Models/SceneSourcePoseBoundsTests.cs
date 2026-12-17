// SPDX-License-Identifier: 0BSD

using System.Numerics;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Models.Export;
using Xunit;
using Bound = Slfx77.Multitool.Core.Models.Export.SceneClockInterval;

namespace Slfx77.Multitool.Core.Tests;

/// <summary>Checks complete source-pose ranges against the actual evaluator's mixed hierarchy and palette schedule.</summary>
public sealed class SceneSourcePoseBoundsTests
{
    /// <summary>Nested clocks, multiple native selector cells and ordinary callbacks feed both rigid bind interpretations.</summary>
    /// <param name="precision">The retained source arithmetic precision.</param>
    [Theory]
    [InlineData(SceneGranny2Precision.Pc24)]
    [InlineData(SceneGranny2Precision.Pc53)]
    public void AnimatedMixedForestEnclosesActualLocalsWorldsAndPalettes(SceneGranny2Precision precision)
    {
        var token = TestContext.Current.CancellationToken;
        var document = MixedDocument(precision);
        var evaluator = ScenePoseEvaluator.CreateSourceSpace(document, token);
        var calls = 0;
        var ordinary = TranslationRange(1, 5);
        var result = SceneSourcePoseBounds.Enclose(evaluator, 0, .25f, 1.25f, (node, start, stop) =>
        {
            calls++;
            Assert.Equal(6, node);
            Assert.Equal(.25f, start);
            Assert.Equal(1.25f, stop);
            return ordinary;
        }, cancellationToken: token);

        Assert.Equal(1, calls);
        Assert.Same(document, result.Document);
        Assert.Equal(0, result.AnimationIndex);
        Assert.Equal(.25f, result.StartSeconds);
        Assert.Equal(1.25f, result.StopSeconds);
        Assert.Equal(7, result.LocalMatrices.Count);
        Assert.Equal(7, result.WorldMatrices.Count);
        Assert.Equal(7, result.NativeFrames.Count);
        Assert.Null(result.NativeFrames[0]);
        Assert.Null(result.NativeFrames[6]);
        Assert.Equal(SceneGranny2TransformComponents.None, result.NativeFrames[1]!.Components);
        Assert.Equal((SceneGranny2TransformComponents)7, result.NativeFrames[2]!.Components);
        Assert.Equal(precision, result.NativeFrames[2]!.Precision);
        Assert.True(result.NativeFrames[2]!.Translation[0].Low < result.NativeFrames[2]!.Translation[0].High);
        Assert.Equal(ordinary.Components, result.LocalMatrices[6].Components);
        Assert.Equal(result.SkinMatrices[0][0].Components, result.WorldMatrices[3].Components);
        Assert.Equal(result.SkinMatrices[1][0].Components, result.WorldMatrices[5].Components);
        Assert.Equal(result.WorldMatrices[2].Components, result.SkinMatrices[1][0].Components);
        Assert.Empty(document.Skins[1].InverseBindMatrices);
        CheckSamples(evaluator, result);

        Assert.Throws<NotSupportedException>(() =>
            Assert.IsAssignableFrom<IList<SceneAffineMatrixEnvelope>>(result.WorldMatrices).Clear());
        Assert.Throws<NotSupportedException>(() =>
            Assert.IsAssignableFrom<IList<SceneAffineMatrixEnvelope>>(result.SkinMatrices[0]).Clear());
        Assert.Throws<NotSupportedException>(() =>
            Assert.IsAssignableFrom<IList<SceneGranny2FrameBounds?>>(result.NativeFrames).Clear());
    }

    /// <summary>
    ///     Omitted raw tracks retain rest frames, while a present all-absent source publishes identity and no native
    ///     component bits.
    /// </summary>
    [Fact]
    public void RestMissingAndPresentEmptyTracksRemainDistinct()
    {
        var token = TestContext.Current.CancellationToken;
        var document = MixedDocument(SceneGranny2Precision.Pc24);
        var evaluator = ScenePoseEvaluator.CreateSourceSpace(document, token);
        var rest = SceneSourcePoseBounds.Enclose(evaluator, null, 0, 2, cancellationToken: token);
        var missing = SceneSourcePoseBounds.Enclose(evaluator, 2, 0, 2, cancellationToken: token);
        var empty = SceneSourcePoseBounds.Enclose(evaluator, 1, 0, 2, cancellationToken: token);
        Assert.Null(rest.AnimationIndex);
        Assert.Equal(SceneGranny2TransformComponents.Translation, rest.NativeFrames[2]!.Components);
        Assert.Equal(SceneGranny2TransformComponents.Translation, missing.NativeFrames[2]!.Components);
        Assert.Equal(SceneGranny2TransformComponents.None, empty.NativeFrames[2]!.Components);
        AssertExact(document.Nodes[2].LocalTransform, rest.LocalMatrices[2]);
        AssertExact(Matrix4x4.Identity, empty.LocalMatrices[2]);
        Assert.NotEqual(rest.WorldMatrices[2].Components[12], empty.WorldMatrices[2].Components[12]);
        for (var node = 0; node < document.Nodes.Count; node++)
        {
            Assert.Equal(rest.LocalMatrices[node].Components, missing.LocalMatrices[node].Components);
            Assert.Equal(rest.WorldMatrices[node].Components, missing.WorldMatrices[node].Components);
        }

        CheckSamples(evaluator, rest);
        CheckSamples(evaluator, missing);
        CheckSamples(evaluator, empty);
    }

    /// <summary>A Granny 1 callback supplies local values but the track still selects native world composition.</summary>
    [Fact]
    public void Granny1TrackAndStaticPolicyRetainNativeWorldOrder()
    {
        var token = TestContext.Current.CancellationToken;
        var parent = new Matrix4x4(16777216, 0, 0, 0, 1, 1, 0, 0, -16777216, 0, 1, 0, 0, 0, 0, 1);
        var local = Matrix4x4.CreateTranslation(Vector3.One);
        var source = new SceneGranny1SrtCurve(SceneGrannySrt.Identity,
            new SceneGrannyCurve(0, 3, [0], [1, 1, 1]), null, cancellationToken: token);
        var document = new ModelDocument("fixture", "mixed world arithmetic", [new SceneDefinition("scene", [0])],
            [
                new SceneNode("parent", parent, [1, 2, 3]), new SceneNode("animated native", local),
                new SceneNode("static native", local) { WorldComposition = SceneWorldComposition.Granny1Pc53 },
                new SceneNode("ordinary", local)
            ], [],
            animations: [new SceneAnimation("granny1", [], matrixTracks: [new SceneMatrixTrack(1, source)])]);
        var evaluator = new ScenePoseEvaluator(document, token);
        Assert.Throws<NotSupportedException>(() =>
            SceneSourcePoseBounds.Enclose(evaluator, 0, 0, 1, cancellationToken: token));
        var calls = 0;
        var result = SceneSourcePoseBounds.Enclose(evaluator, 0, 0, 1, (node, start, stop) =>
        {
            calls++;
            Assert.Equal(1, node);
            Assert.Equal(0, start);
            Assert.Equal(1, stop);
            return SceneAffineMatrixEnvelope.FromMatrix(source.Sample(0, token));
        }, cancellationToken: token);
        Assert.Equal(1, calls);
        var pose = evaluator.CreateWorkspace(0, token);
        evaluator.EvaluateClip(pose, 0, .5f, token);
        Assert.Equal(1f, pose.WorldMatrices.Span[1].M41);
        Assert.Equal(1f, pose.WorldMatrices.Span[2].M41);
        Assert.Equal(0f, pose.WorldMatrices.Span[3].M41);
        Assert.True(result.WorldMatrices[1].Components[12].Low > 0);
        Assert.True(result.WorldMatrices[2].Components[12].Low > 0);
        Assert.Null(result.NativeFrames[1]);
        CheckSamples(evaluator, result);
    }

    /// <summary>Every driven ordinary node needs one caller enclosure, including constant keys and multiple component tracks.</summary>
    /// <param name="components">Whether two component channels replace the single ordinary matrix channel.</param>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void OrdinaryCallbacksAreRequiredAndProjectOnlyStoredFloatValues(bool components)
    {
        var token = TestContext.Current.CancellationToken;
        var evaluator = new ScenePoseEvaluator(OrdinaryDocument(components), token);
        Assert.Throws<NotSupportedException>(() =>
            SceneSourcePoseBounds.Enclose(evaluator, 0, .25f, .75f, cancellationToken: token));
        var calls = 0;
        var result = SceneSourcePoseBounds.Enclose(evaluator, 0, .25f, .75f, (node, start, stop) =>
        {
            calls++;
            Assert.Equal(0, node);
            Assert.Equal(.25f, start);
            Assert.Equal(.75f, stop);
            return TranslationRange(1 - 1e-8, 1 + 1e-8);
        }, cancellationToken: token);
        Assert.Equal(1, calls);
        AssertExact(Matrix4x4.CreateTranslation(1, 0, 0), result.LocalMatrices[0]);
        CheckSamples(evaluator, result);
        Assert.Throws<ArgumentException>(() => SceneSourcePoseBounds.Enclose(evaluator, 0, 0, 1,
            (_, _, _) => null!, cancellationToken: token));
        Assert.Throws<ArgumentException>(() => SceneSourcePoseBounds.Enclose(evaluator, 0, 0, 1,
            (_, _, _) => TranslationRange(1 + 1e-9, 1 + 2e-9), cancellationToken: token));
        Assert.Throws<NotSupportedException>(() => SceneSourcePoseBounds.Enclose(evaluator, 0, 0, 1,
            (_, _, _) => TranslationRange((double)float.MaxValue * 2, (double)float.MaxValue * 2),
            cancellationToken: token));
        var failure = new InvalidOperationException("caller enclosure failed");
        Assert.Same(failure, Assert.Throws<InvalidOperationException>(() => SceneSourcePoseBounds.Enclose(evaluator, 0,
            0, 1,
            (_, _, _) => throw failure, cancellationToken: token)));
    }

    /// <summary>Raw selectors cannot be held outside their domains and an unsafe interior must fail complete pose admission.</summary>
    [Fact]
    public void NativeDomainAndInteriorArithmeticFailuresAreNotHidden()
    {
        var token = TestContext.Current.CancellationToken;
        var bounded = new SceneGranny2SrtCurve(SceneGrannySrt.Identity,
            new SceneGrannyCurve(1, 3, [1, 2], [1, 0, 0, 2, 0, 0]), null, null,
            SceneGranny2Precision.Pc24, SceneGranny2Precision.Pc24, token);
        var evaluator = SingleNative(bounded);
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            SceneSourcePoseBounds.Enclose(evaluator, 0, 0, 2, cancellationToken: token));
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            SceneSourcePoseBounds.Enclose(evaluator, 0, 1, 3, cancellationToken: token));
        CheckSamples(evaluator, SceneSourcePoseBounds.Enclose(evaluator, 0, 1, 2, cancellationToken: token));
        var duration = MathF.ScaleB(1, 73);
        var unsafeRotation = new SceneGrannyCurve(2, 4, [0, 1, duration],
            [1, 0, 0, 0, 1, 0, 0, float.Epsilon, 1, 0, 0, 0], duration);
        var unsafeSource = new SceneGranny2SrtCurve(SceneGrannySrt.Identity, null, unsafeRotation, null,
            SceneGranny2Precision.Pc24, SceneGranny2Precision.Pc24, token);
        var unsafeEvaluator = SingleNative(unsafeSource);
        var error = Record.Exception(() => SceneSourcePoseBounds.Enclose(unsafeEvaluator, 0, 0,
            MathF.ScaleB(1, -100), cancellationToken: token));
        Assert.NotNull(error);
        Assert.True(error is NotSupportedException or ArithmeticException, error.ToString());
    }

    /// <summary>Invalid requests, finite work limits and cancellation cannot replace an earlier immutable enclosure.</summary>
    [Fact]
    public void ValidationBudgetAndCancellationPreservePublishedEnclosures()
    {
        var token = TestContext.Current.CancellationToken;
        var evaluator = ScenePoseEvaluator.CreateSourceSpace(MixedDocument(SceneGranny2Precision.Pc53), token);
        var prior = SceneSourcePoseBounds.Enclose(evaluator, null, 0, 1, cancellationToken: token);
        var world = prior.WorldMatrices[2].Components.ToArray();
        Assert.Throws<ArgumentNullException>(() =>
            SceneSourcePoseBounds.Enclose(null!, null, 0, 1, cancellationToken: token));
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            SceneSourcePoseBounds.Enclose(evaluator, -1, 0, 1, cancellationToken: token));
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            SceneSourcePoseBounds.Enclose(evaluator, 3, 0, 1, cancellationToken: token));
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            SceneSourcePoseBounds.Enclose(evaluator, null, float.NaN, 1, cancellationToken: token));
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            SceneSourcePoseBounds.Enclose(evaluator, null, 0, float.PositiveInfinity, cancellationToken: token));
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            SceneSourcePoseBounds.Enclose(evaluator, null, -1, 1, cancellationToken: token));
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            SceneSourcePoseBounds.Enclose(evaluator, null, 1, 0, cancellationToken: token));
        Assert.Throws<ArgumentOutOfRangeException>(() => SceneSourcePoseBounds.Enclose(evaluator, null, 0, 1,
            maximumWorkItems: 0, cancellationToken: token));
        Assert.Throws<NotSupportedException>(() => SceneSourcePoseBounds.Enclose(evaluator, null, 0, 1,
            maximumWorkItems: 1, cancellationToken: token));
        var canceled = new CancellationToken(true);
        Assert.Equal(canceled, Assert.Throws<OperationCanceledException>(() =>
            SceneSourcePoseBounds.Enclose(evaluator, null, 0, 1, cancellationToken: canceled)).CancellationToken);
        using var duringCallback = new CancellationTokenSource();
        var ordinary = new ScenePoseEvaluator(OrdinaryDocument(false), token);
        Assert.Equal(duringCallback.Token, Assert.Throws<OperationCanceledException>(() =>
            SceneSourcePoseBounds.Enclose(ordinary, 0, 0, 1, (_, _, _) =>
            {
                duringCallback.Cancel();
                return TranslationRange(1, 1);
            }, cancellationToken: duringCallback.Token)).CancellationToken);
        Assert.Equal(world, prior.WorldMatrices[2].Components);
        CheckSamples(evaluator, prior);
    }

    /// <summary>
    ///     Failed ordinary attempts and cancellation retain charges in the same caller-owned budget without publishing
    ///     output.
    /// </summary>
    [Fact]
    public void PersistentWorkAccountingSurvivesFailedAndCanceledAttempts()
    {
        var token = TestContext.Current.CancellationToken;
        var evaluator = new ScenePoseEvaluator(OrdinaryDocument(false), token);
        var charged = 0;
        Action<int> charge = count => charged += count;
        SceneSourcePoseEnclosure? published = null;
        Assert.Throws<NotSupportedException>(() => published = SceneSourcePoseBounds.Enclose(
            evaluator, 0, 0, 1, null, 10 - charged, charge, token));
        Assert.Equal(2, charged);
        var failure = new InvalidOperationException("ordinary provider refused");
        Assert.Same(failure, Assert.Throws<InvalidOperationException>(() => published = SceneSourcePoseBounds.Enclose(
            evaluator, 0, 0, 1, (_, _, _) => throw failure, 10 - charged, charge, token)));
        Assert.Equal(4, charged);
        using var canceled = CancellationTokenSource.CreateLinkedTokenSource(token);
        Assert.Equal(canceled.Token, Assert.Throws<OperationCanceledException>(() => published =
            SceneSourcePoseBounds.Enclose(
                evaluator, 0, 0, 1, null, 10 - charged, count =>
                {
                    charge(count);
                    canceled.Cancel();
                }, canceled.Token)).CancellationToken);
        Assert.Equal(5, charged);
        Assert.Null(published);
        Assert.Throws<ArgumentNullException>(() => SceneSourcePoseBounds.Enclose(evaluator, null, 0, 1,
            null, 10, null!, token));
    }

    /// <summary>
    ///     Native cells are charged once on success and remain charged when a later cell exceeds the next attempt's
    ///     limit.
    /// </summary>
    [Fact]
    public void NativeWindowChargesSurvivePartialPartitionFailureWithoutDoubleCounting()
    {
        var token = TestContext.Current.CancellationToken;
        var source = new SceneGranny2SrtCurve(SceneGrannySrt.Identity,
            new SceneGrannyCurve(1, 3, [0, 1, 2, 3], [0, 0, 0, 1, 0, 0, 2, 0, 0, 3, 0, 0]),
            null, null, SceneGranny2Precision.Pc53, SceneGranny2Precision.Pc53, token);
        var evaluator = SingleNative(source);
        var charged = 0;
        Action<int> charge = count => charged += count;
        var prior = SceneSourcePoseBounds.Enclose(evaluator, 0, 0, 3, null, 5, charge, token);
        Assert.Equal(5, charged);
        SceneSourcePoseEnclosure? published = null;
        Assert.Throws<NotSupportedException>(() => published = SceneSourcePoseBounds.Enclose(evaluator,
            0, 0, 3, null, 4, charge, token));
        Assert.Equal(9, charged);
        Assert.Null(published);
        CheckSamples(evaluator, prior);
    }

    /// <summary>
    ///     An unreferenced skin and off-scene joint are charged before allocation, and caller refusal preserves prior
    ///     results.
    /// </summary>
    [Fact]
    public void PersistentBudgetChargesUnselectedSkinOwnersAndJoints()
    {
        var token = TestContext.Current.CancellationToken;
        var document = new ModelDocument("fixture", "unused skin accounting", [new SceneDefinition("selected", [0])],
            [new SceneNode("selected", Matrix4x4.Identity), new SceneNode("off-scene joint", Matrix4x4.Identity)], [],
            skins: [new SceneSkin("unreferenced skin", [1], [Matrix4x4.Identity])]);
        var evaluator = new ScenePoseEvaluator(document, token);
        var charged = 0;
        var prior = SceneSourcePoseBounds.Enclose(evaluator, null, 0, 1, null, 4, count => charged += count, token);
        Assert.Equal(4, charged);
        Assert.Single(Assert.Single(prior.SkinMatrices));
        var failure = new InvalidOperationException("persistent joint allowance exhausted");
        SceneSourcePoseEnclosure? published = null;
        Assert.Same(failure, Assert.Throws<InvalidOperationException>(() => published = SceneSourcePoseBounds.Enclose(
            evaluator, null, 0, 1, null, 4, count =>
            {
                charged += count;
                if (charged == 8)
                {
                    throw failure;
                }
            }, token)));
        Assert.Equal(8, charged);
        Assert.Null(published);
        Assert.Single(Assert.Single(prior.SkinMatrices));
    }

    /// <summary>Checks every stored matrix lane against a fixed set of actual source evaluator samples.</summary>
    /// <param name="evaluator">The original validated source evaluator.</param>
    /// <param name="bounds">The complete result under test.</param>
    private static void CheckSamples(ScenePoseEvaluator evaluator, SceneSourcePoseEnclosure bounds)
    {
        var token = TestContext.Current.CancellationToken;
        var pose = evaluator.CreateWorkspace(0, token);
        for (var sample = 0; sample <= 16; sample++)
        {
            var seconds =
                (float)(bounds.StartSeconds + ((double)bounds.StopSeconds - bounds.StartSeconds) * sample / 16);
            if (bounds.AnimationIndex is { } animation)
            {
                evaluator.EvaluateClip(pose, animation, seconds, token);
            }
            else
            {
                evaluator.EvaluateRest(pose, token);
            }

            for (var node = 0; node < bounds.Document.Nodes.Count; node++)
            {
                AssertContains(pose.LocalMatrices.Span[node], bounds.LocalMatrices[node]);
                AssertContains(pose.WorldMatrices.Span[node], bounds.WorldMatrices[node]);
            }

            Assert.Equal(bounds.Document.Skins.Count, bounds.SkinMatrices.Count);
            for (var skin = 0; skin < bounds.SkinMatrices.Count; skin++)
            {
                var palette = pose.GetSkinMatrices(skin).Span;
                Assert.Equal(palette.Length, bounds.SkinMatrices[skin].Count);
                for (var joint = 0; joint < palette.Length; joint++)
                {
                    AssertContains(palette[joint], bounds.SkinMatrices[skin][joint]);
                }
            }
        }
    }

    /// <summary>Checks containment of actual stored Float32 matrix components without reproducing composition arithmetic.</summary>
    /// <param name="actual">The evaluator's matrix.</param>
    /// <param name="bounds">Its declared enclosure.</param>
    private static void AssertContains(Matrix4x4 actual, SceneAffineMatrixEnvelope bounds)
    {
        var point = SceneAffineMatrixEnvelope.FromMatrix(actual);
        for (var lane = 0; lane < point.Components.Count; lane++)
        {
            Assert.InRange(point.Components[lane].Low, bounds.Components[lane].Low, bounds.Components[lane].High);
        }
    }

    /// <summary>Checks singleton matrices exactly, retaining signed-zero endpoints.</summary>
    /// <param name="expected">The independently known stored matrix.</param>
    /// <param name="actual">The returned point enclosure.</param>
    private static void AssertExact(Matrix4x4 expected, SceneAffineMatrixEnvelope actual)
    {
        var point = SceneAffineMatrixEnvelope.FromMatrix(expected);
        for (var lane = 0; lane < point.Components.Count; lane++)
        {
            var bits = BitConverter.DoubleToInt64Bits(point.Components[lane].Low);
            Assert.Equal(bits, BitConverter.DoubleToInt64Bits(actual.Components[lane].Low));
            Assert.Equal(bits, BitConverter.DoubleToInt64Bits(actual.Components[lane].High));
        }
    }

    /// <summary>Supplies a caller-declared ordinary local range without inferring any source interpolation.</summary>
    /// <param name="low">The lower x translation.</param>
    /// <param name="high">The upper x translation.</param>
    /// <returns>An affine translation envelope with all other entries fixed.</returns>
    private static SceneAffineMatrixEnvelope TranslationRange(double low, double high)
    {
        var components = SceneAffineMatrixEnvelope.FromMatrix(Matrix4x4.Identity).Components.ToArray();
        components[12] = Bound.FromBounds(low, high);
        return new SceneAffineMatrixEnvelope(components);
    }

    /// <summary>Creates one animated typed root for independent raw-domain admission tests.</summary>
    /// <param name="source">The original source whose domains must be honored.</param>
    /// <returns>A validated source evaluator retaining the same source object.</returns>
    private static ScenePoseEvaluator SingleNative(SceneGranny2SrtCurve source)
    {
        var rest = new SceneGranny2Frame(SceneGrannySrt.Identity, SceneGranny2TransformComponents.None,
            source.SamplingPrecision);
        var document = new ModelDocument("fixture", "raw domain", [new SceneDefinition("scene", [0])],
            [new SceneNode("raw", rest)], [],
            animations: [new SceneAnimation("raw", [], matrixTracks: [new SceneMatrixTrack(0, source)])]);
        return new ScenePoseEvaluator(document, TestContext.Current.CancellationToken);
    }

    /// <summary>Creates constant ordinary animation that still requires an explicit caller enclosure.</summary>
    /// <param name="components">Whether to author two component channels instead of one matrix channel.</param>
    /// <returns>A validated-shape single-node document with one clip.</returns>
    private static ModelDocument OrdinaryDocument(bool components)
    {
        var clip = components
            ? new SceneAnimation("components", [], transformTracks:
            [
                new SceneTransformTrack(0, SceneTransformProperty.Translation, [0, 1], [1, 0, 0, 1, 0, 0]),
                new SceneTransformTrack(0, SceneTransformProperty.Scale, [0, 1], [1, 1, 1, 1, 1, 1])
            ])
            : new SceneAnimation("matrix", [], matrixTracks:
            [
                new SceneMatrixTrack(0, [0], [Matrix4x4.CreateTranslation(1, 0, 0)],
                    SceneMatrixInterpolation.PreviousKey)
            ]);
        return new ModelDocument("fixture", "ordinary callback", [new SceneDefinition("scene", [0])],
            [new SceneNode("ordinary", new SceneTrs(Vector3.Zero, Quaternion.Identity, Vector3.One))], [],
            animations: [clip]);
    }

    /// <summary>
    ///     Creates seven nodes with a native static ancestor, animated joint, two rigid attachments and an ordinary
    ///     driven sibling.
    /// </summary>
    /// <param name="precision">The explicit arithmetic retained by both native nodes and the source.</param>
    /// <returns>A source-space document with inverse-bind and joint-local palettes and three distinct clips.</returns>
    private static ModelDocument MixedDocument(SceneGranny2Precision precision)
    {
        var token = TestContext.Current.CancellationToken;
        var restTransform =
            new SceneGrannySrt(new Vector3(2, 3, 5), new Quaternion(0, 0, .5f, .75f), Matrix4x4.Identity);
        var ancestor = new SceneGranny2Frame(restTransform, SceneGranny2TransformComponents.None, precision);
        var rest = new SceneGranny2Frame(restTransform, SceneGranny2TransformComponents.Translation, precision);
        var source = new SceneGranny2SrtCurve(restTransform,
            new SceneGrannyCurve(1, 3, [0, 1, 2], [0, 0, 0, 2, 1, 0, -1, 2, 1]),
            new SceneGrannyCurve(0, 4, [0, 1, 2], [0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0, 1]),
            [
                new SceneGrannyCurve(1, 3, [0, 1, 2], [1, 0, 0, 1.125f, 0, 0, 1.25f, 0, 0]),
                new SceneGrannyCurve(1, 3, [0, 1, 2], [0, 1, 0, 0, 1, 0, 0, 1, 0]),
                new SceneGrannyCurve(1, 3, [0, 1, 2], [0, 0, 1, 0, 0, 1, 0, 0, 1])
            ], precision, precision, token);
        var empty = new SceneGranny2SrtCurve(restTransform, null, null, null, precision, precision, token);
        var trackClock = new SceneAnimationClock(-1, 2, 0, 2, SceneAnimationCycle.Clamp);
        var clipClock = new SceneAnimationClock(1, .25f, 0, 2, SceneAnimationCycle.Clamp);
        var primitive = new ScenePrimitive("triangle",
        [
            new SceneVertex(Vector3.Zero, Vector3.UnitZ, Vector4.One, Vector2.Zero),
            new SceneVertex(Vector3.UnitX, Vector3.UnitZ, Vector4.One, Vector2.UnitX),
            new SceneVertex(Vector3.UnitY, Vector3.UnitZ, Vector4.One, Vector2.UnitY)
        ], [0, 1, 2]);
        return new ModelDocument("fixture", "source pose range", [new SceneDefinition("scene", [0])],
            [
                new SceneNode("ordinary parent", Matrix4x4.CreateTranslation(10, 20, 30), [1, 6]),
                new SceneNode("native static ancestor", ancestor, [2]), new SceneNode("native joint", rest, [3, 5]),
                new SceneNode("inverse-bind rigid", Matrix4x4.Identity, [4], 0)
                    { RigidSkinBinding = new SceneRigidSkinBinding(0, 0) },
                new SceneNode("ordinary rigid child", Matrix4x4.CreateTranslation(0, 1, 0)),
                new SceneNode("joint-local rigid", Matrix4x4.Identity, meshIndex: 0)
                    { RigidSkinBinding = new SceneRigidSkinBinding(1, 0) },
                new SceneNode("ordinary animated sibling", Matrix4x4.Identity)
            ], [new SceneMesh("rigid mesh", [primitive])],
            animations:
            [
                new SceneAnimation("animated", [], matrixTracks:
                [
                    new SceneMatrixTrack(2, source, trackClock),
                    new SceneMatrixTrack(6, [0, 2],
                        [Matrix4x4.CreateTranslation(1, 0, 0), Matrix4x4.CreateTranslation(5, 0, 0)],
                        SceneMatrixInterpolation.LinearClamped)
                ], clock: clipClock),
                new SceneAnimation("present empty", [], matrixTracks: [new SceneMatrixTrack(2, empty)]),
                new SceneAnimation("omitted", [], events: [new SceneAnimationEvent(0, "marker")])
            ],
            skins:
            [
                new SceneSkin("inverse bind", [2], [Matrix4x4.CreateTranslation(-1, -.5f, .25f)], 2),
                new SceneSkin("joint local", [2], [], 2) { BindMode = SceneSkinBindMode.JointLocalIdentity }
            ]);
    }
}
