// SPDX-License-Identifier: 0BSD

using System.Numerics;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Models.Export;
using Xunit;

namespace Slfx77.Multitool.Media.Blender.Tests;

/// <summary>
///     Checks original source ownership and complete mixed transform phases independently of actual Blender
///     execution.
/// </summary>
public sealed class BlendNativeHierarchyPhaseTests
{
    private static readonly int[] DirectNodes = [0, 2];
    private static readonly int[] RootNode = [0];
    private static readonly float[] UnitTimes = [0, 1];
    private static readonly float[] NativeTranslations = [0, 0, 0, 2, 4, 0];
    private static readonly float[] Granny1Translations = [4, 0, 0, 6, 0, 0];
    private static readonly float[] OrdinaryTranslations = [-1, 0, 2, 1, 2, 4];
    private static readonly float[] ConstantTranslation = [7, 8, 9];
    private static readonly float[] ConstantScale = [-1, 2, 1];
    private static readonly float[] AxisAngles = [.25f, .75f];
    private static readonly Matrix4x4[] GenericMatrices = [Matrix4x4.Identity, Matrix4x4.CreateTranslation(1, 2, 3)];

    /// <summary>Native Granny 2 parents, Granny 1 children and ordinary component children retain their actual source worlds.</summary>
    /// <param name="precision">The independent Granny 2 native matrix and curve precision.</param>
    /// <param name="interpolation">The ordinary child's authored source interpolation.</param>
    [Theory]
    [InlineData(SceneGranny2Precision.Pc24, SceneInterpolation.Linear)]
    [InlineData(SceneGranny2Precision.Pc53, SceneInterpolation.Linear)]
    [InlineData(SceneGranny2Precision.Pc24, SceneInterpolation.Step)]
    [InlineData(SceneGranny2Precision.Pc53, SceneInterpolation.Step)]
    public void MixedSourceWorldsEncloseActualSingletonAndIntervalPoses(SceneGranny2Precision precision,
        SceneInterpolation interpolation)
    {
        var token = TestContext.Current.CancellationToken;
        var source = MixedDocument(precision, interpolation);
        var evaluator = ScenePoseEvaluator.CreateSourceSpace(source, token);
        var layout = BlendNativeHierarchyLayout.Create(source, DirectNodes, token);
        var preparation = new BlendGrannySrtPreparation();
        var phase = BlendNativeHierarchyPhase.Prepare(evaluator, layout, 0, preparation, 1, token);

        Assert.Same(source, phase.Source);
        Assert.Equal(0, phase.AnimationIndex);
        Assert.Equal(1, phase.PlaybackDurationSeconds);
        Assert.True(phase.WorkItems > 0);
        Assert.InRange(phase.RetainedBytes, 1, SceneGranny2AnimationSampling.MaximumWorkingBytes);
        var point = phase.Enclose(.5f, .5f, token);
        var interval = phase.Enclose(.25f, .75f, token);
        var edge = phase.Enclose(MathF.BitDecrement(1), 1, token);
        Assert.Same(layout, point.Layout);
        Assert.Same(layout, interval.Layout);
        Assert.Equal(precision, point.SourcePose.NativeFrames[0]!.Precision);
        Assert.Null(point.SourcePose.NativeFrames[1]);
        Assert.Null(point.SourcePose.NativeFrames[2]);
        CheckSamples(evaluator, point);
        CheckSamples(evaluator, interval);
        CheckSamples(evaluator, edge);
    }

    /// <summary>Duplicate labels cannot merge clips, and absent native or ordinary channels restore their own true rest.</summary>
    [Fact]
    public void OriginalClipIndicesAndAbsentTracksRemainIndependentAcrossPreparationReuse()
    {
        var token = TestContext.Current.CancellationToken;
        var source = MixedDocument(SceneGranny2Precision.Pc53, SceneInterpolation.Linear);
        var evaluator = ScenePoseEvaluator.CreateSourceSpace(source, token);
        var layout = BlendNativeHierarchyLayout.Create(source, DirectNodes, token);
        var preparation = new BlendGrannySrtPreparation();
        var active = BlendNativeHierarchyPhase.Prepare(evaluator, layout, 0, preparation, 1, token);
        var partial = BlendNativeHierarchyPhase.Prepare(evaluator, layout, 1, preparation, 1, token);
        var absent = BlendNativeHierarchyPhase.Prepare(evaluator, layout, 2, preparation, 1, token);
        var activeAgain = BlendNativeHierarchyPhase.Prepare(evaluator, layout, 0, preparation, 1, token);
        var first = active.Enclose(.5f, .5f, token);
        var second = partial.Enclose(.5f, .5f, token);
        var third = absent.Enclose(.5f, .5f, token);
        var restored = activeAgain.Enclose(.5f, .5f, token);

        Assert.All(source.Animations, static clip => Assert.Equal("same", clip.Name));
        Assert.Equal(0, first.SourcePose.AnimationIndex);
        Assert.Equal(1, second.SourcePose.AnimationIndex);
        Assert.Equal(2, third.SourcePose.AnimationIndex);
        Assert.True(first.SourcePose.LocalMatrices[0].Components[12].High <
                    second.SourcePose.LocalMatrices[0].Components[12].Low);
        Assert.True(first.SourcePose.LocalMatrices[2].Components[12].Low >
                    second.SourcePose.LocalMatrices[2].Components[12].High);
        Contains(second.SourcePose.LocalMatrices[0], source.Nodes[0].LocalTransform);
        Contains(second.SourcePose.LocalMatrices[2], source.Nodes[2].LocalTransform);
        Contains(second.SourcePose.LocalMatrices[1], Matrix4x4.CreateTranslation(7, 8, 9));
        Contains(third.SourcePose.LocalMatrices[1], source.Nodes[1].LocalTransform);
        for (var node = 0; node < source.Nodes.Count; node++)
        {
            Assert.Equal(first.SourcePose.LocalMatrices[node].Components,
                restored.SourcePose.LocalMatrices[node].Components);
            Assert.Equal(first.SourcePose.WorldMatrices[node].Components,
                restored.SourcePose.WorldMatrices[node].Components);
        }

        CheckSamples(evaluator, first);
        CheckSamples(evaluator, second);
        CheckSamples(evaluator, third);
        CheckSamples(evaluator, restored);
    }

    /// <summary>
    ///     Output conversion changes the comparison reference while the independently retained source pose stays in
    ///     document space.
    /// </summary>
    [Fact]
    public void OutputScaleDoesNotReplaceSourceDocumentWorlds()
    {
        var token = TestContext.Current.CancellationToken;
        var source = MixedDocument(SceneGranny2Precision.Pc53, SceneInterpolation.Linear);
        var evaluator = ScenePoseEvaluator.CreateSourceSpace(source, token);
        var layout = BlendNativeHierarchyLayout.Create(source, DirectNodes, token);
        var preparation = new BlendGrannySrtPreparation();
        var ordinary = BlendNativeHierarchyPhase.Prepare(evaluator, layout, 0, preparation, 1, token)
            .Enclose(.5f, .5f, token);
        var scaled = BlendNativeHierarchyPhase.Prepare(evaluator, layout, 0, preparation, 2, token)
            .Enclose(.5f, .5f, token);

        for (var node = 0; node < source.Nodes.Count; node++)
        {
            Assert.Equal(ordinary.SourcePose.WorldMatrices[node].Components,
                scaled.SourcePose.WorldMatrices[node].Components);
            Assert.Equal(ordinary.Hierarchy[node].SourceDocumentWorld.Components,
                scaled.Hierarchy[node].SourceDocumentWorld.Components);
        }

        CheckSamples(evaluator, scaled, 2);
    }

    /// <summary>Repeated queries retain cumulative charges without resetting or mutating earlier phase results.</summary>
    [Fact]
    public void RepeatedQueriesAccumulateWorkAndKeepPublishedWindowsImmutable()
    {
        var token = TestContext.Current.CancellationToken;
        var source = MixedDocument(SceneGranny2Precision.Pc24, SceneInterpolation.Linear);
        var evaluator = ScenePoseEvaluator.CreateSourceSpace(source, token);
        var layout = BlendNativeHierarchyLayout.Create(source, DirectNodes, token);
        var phase = BlendNativeHierarchyPhase.Prepare(evaluator, layout, 0, new BlendGrannySrtPreparation(), 1, token);
        var preparedWork = phase.WorkItems;
        var retainedBytes = phase.RetainedBytes;
        var prior = phase.Enclose(.25f, .5f, token);
        var original = prior.SourcePose.WorldMatrices[1].Components.ToArray();
        var firstWork = phase.WorkItems;
        _ = phase.Enclose(.5f, .75f, token);
        var secondWork = phase.WorkItems;
        _ = phase.Enclose(.25f, .5f, token);

        Assert.True(firstWork > preparedWork);
        Assert.True(secondWork > firstWork);
        Assert.True(phase.WorkItems > secondWork);
        Assert.Equal(retainedBytes, phase.RetainedBytes);
        Assert.Equal(original, prior.SourcePose.WorldMatrices[1].Components);
        Assert.Throws<NotSupportedException>(() =>
            Assert.IsAssignableFrom<IList<SceneHierarchyNodeError>>(prior.Hierarchy).Clear());
        CheckSamples(evaluator, prior);
    }

    /// <summary>A local query of a densely refined native track charges visited keys rather than the entire clip again.</summary>
    [Fact]
    public void DenseNativeTrackChargesOnlyLocalDestinationQueries()
    {
        var token = TestContext.Current.CancellationToken;
        var source = MixedDocument(SceneGranny2Precision.Pc24, SceneInterpolation.Linear);
        var evaluator = ScenePoseEvaluator.CreateSourceSpace(source, token);
        var layout = BlendNativeHierarchyLayout.Create(source, DirectNodes, token);
        var preparation = new BlendGrannySrtPreparation();
        var curve = BlendAnimationCurves.Enumerate(source.Animations[0])
            .Single(static item => item.MatrixTrack?.Granny2Srt is not null);
        var extra = Enumerable.Range(0, 1025).Select(static index => index / 1024f).ToArray();
        var candidate = preparation.RefineGranny2(curve, extra, token);
        Assert.True(candidate.Samples.Times.Count >= 1025);
        var charged = 0;
        var phase = BlendNativeHierarchyPhase.Prepare(evaluator, layout, 0, preparation, 1,
            count => charged += count, 0, token);
        var before = phase.WorkItems;

        var point = phase.Enclose(.5f, .5f, token);

        Assert.InRange(phase.WorkItems - before, 1, 256);
        Assert.Equal(phase.WorkItems, charged);
        CheckSamples(evaluator, point);
    }

    /// <summary>An independent rest phase is a zero-duration snapshot and cannot inherit a previously evaluated clip.</summary>
    [Fact]
    public void RestPhaseAcceptsOnlyTheSingletonZeroWindow()
    {
        var token = TestContext.Current.CancellationToken;
        var source = MixedDocument(SceneGranny2Precision.Pc53, SceneInterpolation.Linear);
        var evaluator = ScenePoseEvaluator.CreateSourceSpace(source, token);
        var pose = evaluator.CreateWorkspace(0, token);
        evaluator.EvaluateClip(pose, 0, .75f, token);
        var layout = BlendNativeHierarchyLayout.Create(source, DirectNodes, token);
        var phase = BlendNativeHierarchyPhase.Prepare(evaluator, layout, null, new BlendGrannySrtPreparation(), 1,
            token);
        var rest = phase.Enclose(0, 0, token);

        Assert.Null(phase.AnimationIndex);
        Assert.Equal(0, phase.PlaybackDurationSeconds);
        Assert.Null(rest.SourcePose.AnimationIndex);
        for (var node = 0; node < source.Nodes.Count; node++)
        {
            Contains(rest.SourcePose.LocalMatrices[node], source.Nodes[node].LocalTransform);
        }

        CheckSamples(evaluator, rest);
        Assert.Throws<ArgumentOutOfRangeException>(() => phase.Enclose(0, float.Epsilon, token));
        Assert.Throws<ArgumentOutOfRangeException>(() => phase.Enclose(float.Epsilon, float.Epsilon, token));
    }

    /// <summary>
    ///     Foreign layouts, invalid clip indices, invalid windows and canceled work cannot publish substituted source
    ///     evidence.
    /// </summary>
    [Fact]
    public void OwnershipValidationAndCancellationPreserveEarlierResults()
    {
        var token = TestContext.Current.CancellationToken;
        var source = MixedDocument(SceneGranny2Precision.Pc53, SceneInterpolation.Linear);
        var evaluator = ScenePoseEvaluator.CreateSourceSpace(source, token);
        var layout = BlendNativeHierarchyLayout.Create(source, DirectNodes, token);
        var foreignSource = MixedDocument(SceneGranny2Precision.Pc53, SceneInterpolation.Linear);
        var foreignLayout = BlendNativeHierarchyLayout.Create(foreignSource, DirectNodes, token);
        var preparation = new BlendGrannySrtPreparation();
        Assert.Throws<ArgumentException>(() =>
            BlendNativeHierarchyPhase.Prepare(evaluator, foreignLayout, 0, preparation, 1, token));
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            BlendNativeHierarchyPhase.Prepare(evaluator, layout, -1, preparation, 1, token));
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            BlendNativeHierarchyPhase.Prepare(evaluator, layout, 3, preparation, 1, token));
        var phase = BlendNativeHierarchyPhase.Prepare(evaluator, layout, 0, preparation, 1, token);
        var prior = phase.Enclose(.5f, .5f, token);
        var original = prior.SourcePose.WorldMatrices[1].Components.ToArray();
        var canceled = new CancellationToken(true);

        Assert.Throws<ArgumentOutOfRangeException>(() => phase.Enclose(-1, 1, token));
        Assert.Throws<ArgumentOutOfRangeException>(() => phase.Enclose(float.NaN, 1, token));
        Assert.Throws<ArgumentOutOfRangeException>(() => phase.Enclose(0, float.PositiveInfinity, token));
        Assert.Throws<ArgumentOutOfRangeException>(() => phase.Enclose(0, 2, token));
        Assert.Throws<ArgumentOutOfRangeException>(() => phase.Enclose(.75f, .25f, token));
        Assert.Equal(canceled, Assert.Throws<OperationCanceledException>(() =>
            BlendNativeHierarchyPhase.Prepare(evaluator, layout, 0, preparation, 1, canceled)).CancellationToken);
        Assert.Equal(canceled,
            Assert.Throws<OperationCanceledException>(() => phase.Enclose(.5f, .5f, canceled)).CancellationToken);
        Assert.Equal(original, prior.SourcePose.WorldMatrices[1].Components);
        CheckSamples(evaluator, prior);
    }

    /// <summary>General matrix, Euler and transform-basis source channels cannot acquire evidence from a native-only phase.</summary>
    /// <param name="policy">The source channel family requiring a separate complete policy.</param>
    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    public void UnsupportedSourceChannelsRefuseTheCompletePhase(int policy)
    {
        var token = TestContext.Current.CancellationToken;
        var axis = new SceneCurve(1, UnitTimes, AxisAngles);
        var clip = policy switch
        {
            0 => new SceneAnimation("general matrix", [], matrixTracks:
                [new SceneMatrixTrack(0, UnitTimes, GenericMatrices, SceneMatrixInterpolation.LinearClamped)],
                durationSeconds: 1),
            1 => new SceneAnimation("Euler", [], eulerRotationTracks:
                [new SceneEulerRotationTrack(1, SceneEulerOrder.Xyz, axis, axis, axis)], durationSeconds: 1),
            _ => new SceneAnimation("basis", [],
                transformBases: [new SceneTransformBasis(1, Matrix4x4.CreateTranslation(7, 0, 0))],
                durationSeconds: 1)
        };
        var source = new ModelDocument("fixture", "unsupported phase", [new SceneDefinition("scene", [0])],
        [
            new SceneNode("matrix root", Matrix4x4.Identity, [1]),
            new SceneNode("ordinary", new SceneTrs(Vector3.Zero, Quaternion.Identity, Vector3.One))
        ], [], animations: [clip]);
        var evaluator = ScenePoseEvaluator.CreateSourceSpace(source, token);
        var layout = BlendNativeHierarchyLayout.Create(source, RootNode, token);

        Assert.Throws<NotSupportedException>(() =>
            BlendNativeHierarchyPhase.Prepare(evaluator, layout, 0, new BlendGrannySrtPreparation(), 1, token));
    }

    /// <summary>Builds a native root with ordinary and Granny 1 children and three duplicate-named original clips.</summary>
    /// <param name="precision">The Granny 2 curve and frame precision.</param>
    /// <param name="interpolation">The ordinary child translation policy.</param>
    /// <returns>A source-only mixed document with independently observable absent-track resets.</returns>
    private static ModelDocument MixedDocument(SceneGranny2Precision precision, SceneInterpolation interpolation)
    {
        var token = TestContext.Current.CancellationToken;
        var restTransform = new SceneGrannySrt(new Vector3(10, 20, 30), Quaternion.Identity, Matrix4x4.Identity);
        var restFrame = new SceneGranny2Frame(restTransform, SceneGranny2TransformComponents.Translation, precision);
        var native = new SceneGranny2SrtCurve(restTransform,
            new SceneGrannyCurve(1, 3, UnitTimes, NativeTranslations), null, null, precision, precision, token);
        var granny1 = new SceneGranny1SrtCurve(SceneGrannySrt.Identity,
            new SceneGrannyCurve(1, 3, UnitTimes, Granny1Translations), null, cancellationToken: token);
        var active = new SceneAnimation("same", [], transformTracks:
            [
                new SceneTransformTrack(1, SceneTransformProperty.Translation, UnitTimes, OrdinaryTranslations,
                    interpolation),
                new SceneTransformTrack(1, SceneTransformProperty.Scale, [], [],
                    state: SceneAnimationChannelState.Constant,
                    staticValue: ConstantScale)
            ],
            matrixTracks: [new SceneMatrixTrack(0, native), new SceneMatrixTrack(2, granny1)], durationSeconds: 1);
        var partial = new SceneAnimation("same", [], transformTracks:
        [
            new SceneTransformTrack(1, SceneTransformProperty.Translation, [], [],
                state: SceneAnimationChannelState.Constant,
                staticValue: ConstantTranslation)
        ], durationSeconds: 1);
        var absent = new SceneAnimation("same", [], durationSeconds: 1, events: [new SceneAnimationEvent(0, "marker")]);
        return new ModelDocument("fixture", "mixed native hierarchy", [new SceneDefinition("scene", [0])],
            [
                new SceneNode("same", restFrame, [1, 2]),
                new SceneNode("same", new SceneTrs(new Vector3(3, 5, 7), Quaternion.Identity, Vector3.One)),
                new SceneNode("same", Matrix4x4.CreateTranslation(-2, 0, 1))
                    { WorldComposition = SceneWorldComposition.Granny1Pc53 }
            ], [],
            animations: [active, partial, absent]);
    }

    /// <summary>
    ///     Checks source locals and worlds against actual evaluation and the comparison reference against the explicit
    ///     ideal output scale.
    /// </summary>
    /// <param name="evaluator">The unchanged original source evaluator.</param>
    /// <param name="window">The completed mixed hierarchy result.</param>
    /// <param name="outputScale">The exactly representable output scale used by this test phase.</param>
    private static void CheckSamples(ScenePoseEvaluator evaluator, BlendNativeHierarchyWindow window,
        float outputScale = 1)
    {
        var token = TestContext.Current.CancellationToken;
        var source = window.SourcePose;
        Assert.Same(evaluator.Document, source.Document);
        Assert.Equal(evaluator.Document.Nodes.Count, window.Hierarchy.Count);
        var pose = evaluator.CreateWorkspace(0, token);
        var output = Matrix4x4.CreateScale(outputScale);
        for (var node = 0; node < window.Hierarchy.Count; node++)
        {
            var comparison = window.Hierarchy[node];
            Assert.Equal(source.WorldMatrices[node].Components, comparison.SourceDocumentWorld.Components);
            Assert.All(comparison.SourceArithmeticErrors, static error => Assert.Equal(0d, error));
            Assert.InRange(comparison.MaximumAbsoluteComponentError, 0, double.MaxValue);
        }

        for (var sample = 0; sample <= 16; sample++)
        {
            var seconds =
                (float)(source.StartSeconds + ((double)source.StopSeconds - source.StartSeconds) * sample / 16);
            if (source.AnimationIndex is { } clip)
            {
                evaluator.EvaluateClip(pose, clip, seconds, token);
            }
            else
            {
                evaluator.EvaluateRest(pose, token);
            }

            for (var node = 0; node < evaluator.Document.Nodes.Count; node++)
            {
                Contains(source.LocalMatrices[node], pose.LocalMatrices.Span[node]);
                Contains(source.WorldMatrices[node], pose.WorldMatrices.Span[node]);
                Contains(window.Hierarchy[node].ReferenceWorld, pose.WorldMatrices.Span[node] * output);
            }
        }
    }

    /// <summary>Checks all independently sampled stored matrix components against their inclusive envelope.</summary>
    /// <param name="bounds">The immutable complete matrix enclosure.</param>
    /// <param name="actual">An independently sampled source matrix.</param>
    private static void Contains(SceneAffineMatrixEnvelope bounds, Matrix4x4 actual)
    {
        for (var row = 0; row < 4; row++)
        for (var column = 0; column < 4; column++)
        {
            var component = bounds.Components[row * 4 + column];
            Assert.InRange(actual[row, column], component.Low, component.High);
        }
    }
}
