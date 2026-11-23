// SPDX-License-Identifier: 0BSD

using System.Numerics;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Models.Export;
using Xunit;
using B = Slfx77.Multitool.Core.Models.Export.SceneClockInterval;

namespace Slfx77.Multitool.Core.Tests;

/// <summary>Checks selected ancestry against actual source evaluation, including clocks and inactive slots.</summary>
public sealed class SceneSourcePoseSelectionTests
{
    private static readonly int[] Slots = [0, 1, 0, 0];
    private static readonly byte[] Bytes = [255, 0, 0, 0];
    private static readonly int[] ExpectedNodes = [0, 1, 2, 3];

    [Theory]
    [InlineData(SceneGranny2Precision.Pc24)]
    [InlineData(SceneGranny2Precision.Pc53)]
    public void ClosedCellsRetainClocksEveryAncestorAndInactiveSlot(SceneGranny2Precision precision)
    {
        var token = TestContext.Current.CancellationToken;
        var evaluator = Create(precision);
        var callbacks = 0;
        var original = SceneSourcePoseBounds.Enclose(evaluator, 0, 0, 2, (_, _, _) =>
        {
            callbacks++;
            return TranslationRange(0, 2);
        }, cancellationToken: token);
        var work = 0;
        var selection = Assert.IsType<SceneSourcePoseSelection>(SceneSourcePoseSelection.TryCreate(evaluator,
            original, 0, Slots, [], count => work += count, token));
        Assert.Equal(ExpectedNodes, selection.NodeIndices);
        Assert.Same(original, selection.OriginalPose);
        Assert.Throws<KeyNotFoundException>(() => selection.GetWorld(4));
        var workspace = evaluator.CreateWorkspace(0, token);
        var point = new Vector3(2, -3, 5);
        var before = work;
        foreach (var (first, last) in new[] { (0f, .5f), (.5f, 1f), (1f, 1.5f), (1.5f, 2f) })
        {
            var cell = selection.Enclose(first, last, SceneSourcePoseBounds.MaximumWorkItems - work, token);
            var ranges = new B[4];
            ranges[3] = B.Exact(17);
            cell.EnclosePosition(point, Bytes, ranges, token);
            Assert.Equal(B.Exact(17), ranges[3]);
            for (var sample = 0; sample <= 16; sample++)
            {
                evaluator.EvaluateClip(workspace, 0, first + (last - first) * sample / 16, token);
                var actual = SceneGranny2SkinMath.TransformPosition(point, Slots, Bytes,
                    workspace.GetSkinMatrices(0).Span, token);
                Assert.InRange((double)actual.X, ranges[0].Low, ranges[0].High);
                Assert.InRange((double)actual.Y, ranges[1].Low, ranges[1].High);
                Assert.InRange((double)actual.Z, ranges[2].Low, ranges[2].High);
            }
        }

        Assert.True(work > before);
        Assert.Equal(1, callbacks); // No unselected ordinary source is reevaluated by any cell.
        Assert.Equal(0, original.StartSeconds);
        Assert.Equal(2, original.StopSeconds);
    }

    [Fact]
    public void AdditionalDestinationJointRetainsItsActualAncestryWithoutChangingSourceSlots()
    {
        var token = TestContext.Current.CancellationToken;
        var evaluator = Create(SceneGranny2Precision.Pc24);
        var original = SceneSourcePoseBounds.Enclose(evaluator, 0, 0, 2,
            static (_, _, _) => TranslationRange(0, 2), cancellationToken: token);
        var sourceOnly = Assert.IsType<SceneSourcePoseSelection>(SceneSourcePoseSelection.TryCreate(evaluator,
            original, 0, [0, 0, 0, 0], [], static _ => { }, token));
        var withDestination = Assert.IsType<SceneSourcePoseSelection>(SceneSourcePoseSelection.TryCreate(evaluator,
            original, 0, [0, 0, 0, 0], [1], static _ => { }, token));
        Assert.Throws<KeyNotFoundException>(() => sourceOnly.GetWorld(3));
        Assert.Equal(original.WorldMatrices[3].Components, withDestination.GetWorld(3).Components);
        var expected = new B[3];
        var actual = new B[3];
        sourceOnly.Enclose(.25f, .75f, 1000, token).EnclosePosition(Vector3.One, Bytes, expected, token);
        withDestination.Enclose(.25f, .75f, 1000, token).EnclosePosition(Vector3.One, Bytes, actual, token);
        Assert.Equal(expected, actual);
    }

    [Fact]
    public void ForeignOwnersUnsupportedSelectedNodesAndEscapingWindowsAreRefused()
    {
        var token = TestContext.Current.CancellationToken;
        var evaluator = Create(SceneGranny2Precision.Pc24);
        var original = SceneSourcePoseBounds.Enclose(evaluator, 0, 0, 2,
            static (_, _, _) => TranslationRange(0, 2), cancellationToken: token);
        Assert.Throws<ArgumentException>(() => SceneSourcePoseSelection.TryCreate(Create(SceneGranny2Precision.Pc24),
            original, 0, Slots, [], static _ => { }, token));
        Assert.Null(
            SceneSourcePoseSelection.TryCreate(evaluator, original, 1, [0, 0, 0, 0], [], static _ => { }, token));
        var selection = Assert.IsType<SceneSourcePoseSelection>(SceneSourcePoseSelection.TryCreate(evaluator,
            original, 0, Slots, [], static _ => { }, token));
        Assert.Throws<ArgumentOutOfRangeException>(() => selection.Enclose(-0f, 1, 1000, token));
        Assert.Throws<ArgumentOutOfRangeException>(() => selection.Enclose(0, MathF.BitIncrement(2), 1000, token));
        Assert.Throws<ArgumentOutOfRangeException>(() => selection.Enclose(float.NaN, 1, 1000, token));
        var cell = selection.Enclose(.5f, 1, 1000, token);
        Assert.Throws<ArgumentOutOfRangeException>(() => cell.Enclose(0, 1, 1000, token));
    }

    [Fact]
    public void BudgetFailureCannotPublishOrRefundASelectedCell()
    {
        var token = TestContext.Current.CancellationToken;
        var evaluator = Create(SceneGranny2Precision.Pc53);
        var original = SceneSourcePoseBounds.Enclose(evaluator, 0, 0, 2,
            static (_, _, _) => TranslationRange(0, 2), cancellationToken: token);
        var charged = 0;
        var limit = 1000;
        var failure = new ArithmeticException("Persistent owner refused work.");
        var selection = Assert.IsType<SceneSourcePoseSelection>(SceneSourcePoseSelection.TryCreate(evaluator,
            original, 0, Slots, [], count =>
            {
                if (charged + count > limit)
                {
                    throw failure;
                }

                charged += count;
            }, token));
        limit = charged + 1 + selection.NodeIndices.Count * 3 + 4;
        SceneSourcePoseSelection? result = null;
        Assert.Same(failure, Record.Exception(() => result = selection.Enclose(.25f, 1.25f, 1000, token)));
        Assert.Null(result);
        Assert.Equal(limit, charged);
        Assert.Same(failure, Record.Exception(() => result = selection.Enclose(.25f, 1.25f, 1000, token)));
        Assert.Null(result);
        Assert.Equal(limit, charged);
        Assert.Equal(original.WorldMatrices[2].Components, selection.GetWorld(2).Components);
    }

    [Fact]
    public void CancellationDuringPointWorkPreservesAllOutputLanes()
    {
        var token = TestContext.Current.CancellationToken;
        var evaluator = Create(SceneGranny2Precision.Pc24);
        var original = SceneSourcePoseBounds.Enclose(evaluator, 0, 0, 2,
            static (_, _, _) => TranslationRange(0, 2), cancellationToken: token);
        using var stop = CancellationTokenSource.CreateLinkedTokenSource(token);
        var cancel = false;
        var selection = Assert.IsType<SceneSourcePoseSelection>(SceneSourcePoseSelection.TryCreate(evaluator,
            original, 0, Slots, [], _ =>
            {
                if (cancel)
                {
                    stop.Cancel();
                }
            }, token));
        var cell = selection.Enclose(.25f, .75f, 1000, token);
        B[] result = [B.Exact(11), B.Exact(13), B.Exact(17), B.Exact(19)];
        var expected = result.ToArray();
        cancel = true;
        Assert.Throws<OperationCanceledException>(() => cell.EnclosePosition(Vector3.One, Bytes, result, stop.Token));
        Assert.Equal(expected, result);
    }

    [Fact]
    public void ImmutableWorkRebindingCannotMutateOrInvokeTheEarlierObserver()
    {
        var token = TestContext.Current.CancellationToken;
        var evaluator = Create(SceneGranny2Precision.Pc24);
        var original = SceneSourcePoseBounds.Enclose(evaluator, 0, 0, 2,
            static (_, _, _) => TranslationRange(0, 2), cancellationToken: token);
        var retired = false;
        var failure = new ArithmeticException("Earlier query has retired.");
        var selection = Assert.IsType<SceneSourcePoseSelection>(SceneSourcePoseSelection.TryCreate(evaluator,
            original, 0, Slots, [], _ =>
            {
                if (retired)
                {
                    throw failure;
                }
            }, token));
        var cell = selection.Enclose(.25f, .75f, 1000, token);
        var expected = new B[3];
        cell.EnclosePosition(Vector3.One, Bytes, expected, token);
        retired = true;
        var charged = 0;
        var rebound = cell.WithWorkOwner(count => charged += count, token);
        Assert.NotSame(cell, rebound);
        Assert.Same(cell.OriginalPose, rebound.OriginalPose);
        Assert.Same(cell.GetWorld(2), rebound.GetWorld(2));
        var actual = new B[3];
        rebound.EnclosePosition(Vector3.One, Bytes, actual, token);
        Assert.Equal(expected, actual);
        Assert.True(charged > 0);
        Assert.Same(failure, Record.Exception(() => cell.EnclosePosition(Vector3.One, Bytes, new B[3], token)));
        var nested = rebound.Enclose(.3f, .7f, 1000, token);
        Assert.Same(original, nested.OriginalPose);
        using var stop = CancellationTokenSource.CreateLinkedTokenSource(token);
        stop.Cancel();
        Assert.Throws<OperationCanceledException>(() => cell.WithWorkOwner(static _ => { }, stop.Token));
    }

    private static ScenePoseEvaluator Create(SceneGranny2Precision precision)
    {
        var token = TestContext.Current.CancellationToken;
        var native = new SceneGranny2Frame(SceneGrannySrt.Identity, SceneGranny2TransformComponents.None, precision);
        var curve = new SceneGranny2SrtCurve(SceneGrannySrt.Identity,
            new SceneGrannyCurve(1, 3, [0, 1, 2], [0, 0, 0, 2, 4, 6, -1, 1, 2]), null, null, precision, precision,
            token);
        var source = new ModelDocument("fixture", "selected source chains", [new SceneDefinition("scene", [0, 4])],
            [
                new SceneNode("root", Matrix4x4.CreateTranslation(5, 7, 11), [1, 3]),
                new SceneNode("moving ancestor", native, [2]), new SceneNode("joint", native),
                new SceneNode("inactive joint", native), new SceneNode("unrelated", Matrix4x4.Identity)
            ], [],
            skins:
            [
                new SceneSkin("skin", [2, 3], [Matrix4x4.Identity, Matrix4x4.Identity]),
                new SceneSkin("unsupported", [4], [Matrix4x4.Identity])
            ],
            animations:
            [
                new SceneAnimation("clocked", [], matrixTracks:
                    [
                        new SceneMatrixTrack(1, curve,
                            new SceneAnimationClock(-1, 2, 0, 2, SceneAnimationCycle.Reverse)),
                        new SceneMatrixTrack(4, [0, 2], [Matrix4x4.Identity, Matrix4x4.CreateTranslation(2, 0, 0)],
                            SceneMatrixInterpolation.LinearClamped)
                    ],
                    clock: new SceneAnimationClock(2, .25f, 0, 2, SceneAnimationCycle.Loop))
            ]);
        return ScenePoseEvaluator.CreateSourceSpace(source, token);
    }

    private static SceneAffineMatrixEnvelope TranslationRange(double first, double last)
    {
        var lanes = SceneAffineMatrixEnvelope.FromMatrix(Matrix4x4.Identity).Components.ToArray();
        lanes[12] = B.FromBounds(first, last);
        return new SceneAffineMatrixEnvelope(lanes);
    }
}
