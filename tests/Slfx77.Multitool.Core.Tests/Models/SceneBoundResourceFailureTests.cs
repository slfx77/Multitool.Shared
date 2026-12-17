// SPDX-License-Identifier: 0BSD

using System.Numerics;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Models.Export;
using Xunit;

namespace Slfx77.Multitool.Core.Tests;

/// <summary>Checks resource-failure classification without changing existing exception types, messages or caller failures.</summary>
public sealed class SceneBoundResourceFailureTests
{
    private static readonly float[] SourceTimes = [0, 1, 2];
    private static readonly float[] SourceTranslations = [0, 0, 0, 1, 0, 0, 2, 0, 0];

    /// <summary>Explicit markers retain the exact public exception contract and never infer exhaustion from exception text.</summary>
    [Fact]
    public void MarkerPreservesTypeMessageAndInnerExceptionWithoutMatchingText()
    {
        const string message = "The clock window needs more output keys than the derived-key budget allows.";
        var inner = new ArithmeticException("Original detail.");
        var marked = SceneBoundResourceFailure.Create(message, inner);

        Assert.IsType<NotSupportedException>(marked);
        Assert.Equal(message, marked.Message);
        Assert.Same(inner, marked.InnerException);
        Assert.True(marked.Data[SceneBoundResourceFailure.DataKey] is true);
        Assert.True(SceneBoundResourceFailure.IsResourceFailure(marked));
        Assert.False(SceneBoundResourceFailure.IsResourceFailure(null));
        Assert.False(SceneBoundResourceFailure.IsResourceFailure(new NotSupportedException(message)));
        Assert.False(SceneBoundResourceFailure.IsResourceFailure(new ArithmeticException(message)));
        Assert.False(SceneBoundResourceFailure.IsResourceFailure(inner));
    }

    /// <summary>The real source-pose node and aggregate traversal guards publish marked exceptions with unchanged messages.</summary>
    [Fact]
    public void SourcePoseNodeAndAggregateWorkExhaustionAreMarked()
    {
        var token = TestContext.Current.CancellationToken;
        var oversized =
            ScenePoseEvaluator.CreateSourceSpace(RestDocument(SceneHierarchyArithmeticCertificate.MaximumNodes + 1),
                token);
        var nodeFailure = Assert.Throws<NotSupportedException>(() =>
            SceneSourcePoseBounds.Enclose(oversized, null, 0, 0, cancellationToken: token));
        Assert.Equal("Source pose bounds exceed the hierarchy node budget.", nodeFailure.Message);
        Assert.True(SceneBoundResourceFailure.IsResourceFailure(nodeFailure));

        var ordinary = ScenePoseEvaluator.CreateSourceSpace(RestDocument(2), token);
        var workFailure = Assert.Throws<NotSupportedException>(() =>
            SceneSourcePoseBounds.Enclose(ordinary, null, 0, 0, maximumWorkItems: 1, cancellationToken: token));
        Assert.Equal("Source pose bounds exceed the aggregate work budget.", workFailure.Message);
        Assert.True(SceneBoundResourceFailure.IsResourceFailure(workFailure));
    }

    /// <summary>Reached native source-cell exhaustion remains distinct from an ordinary finite-arithmetic refusal.</summary>
    [Fact]
    public void SourceCellAndSelectorPartitionLimitsAreMarked()
    {
        var token = TestContext.Current.CancellationToken;
        var source = NativeSource();
        var rest = new SceneGranny2Frame(SceneGrannySrt.Identity, SceneGranny2TransformComponents.None,
            SceneGranny2Precision.Pc53);
        var document = new ModelDocument("fixture", "source-cell budget", [new SceneDefinition("scene", [0])],
            [new SceneNode("native", rest)], [], animations:
            [new SceneAnimation("native", [], matrixTracks: [new SceneMatrixTrack(0, source)], durationSeconds: 2)]);
        var evaluator = ScenePoseEvaluator.CreateSourceSpace(document, token);
        var cellFailure = Assert.Throws<NotSupportedException>(() =>
            SceneSourcePoseBounds.Enclose(evaluator, 0, 0, 2, maximumWorkItems: 2, cancellationToken: token));
        Assert.Equal("Source pose bounds exhausted the source-cell budget.", cellFailure.Message);
        Assert.True(SceneBoundResourceFailure.IsResourceFailure(cellFailure));

        var partitionFailure = Assert.Throws<NotSupportedException>(() =>
            SceneGranny2SourceWindows.Partition(source, null, null, 0, 2, 1, token));
        Assert.Equal("The Granny 2 source clock partition exceeds the window budget.", partitionFailure.Message);
        Assert.True(SceneBoundResourceFailure.IsResourceFailure(partitionFailure));
    }

    /// <summary>Actual rounded-clock traversal and affine-clock piece limits retain their separate original refusal messages.</summary>
    [Fact]
    public void ClockSamplingAndPieceBudgetsAreMarkedButInvalidDomainsAreNot()
    {
        var token = TestContext.Current.CancellationToken;
        var loop = new SceneAnimationClock(1, 0, 0, 1, SceneAnimationCycle.Loop);
        var samplingFailure = Assert.Throws<NotSupportedException>(() =>
            SceneClockSampling.MonotoneRanges(loop, null, 0, 3, 1, token).ToArray());
        Assert.Equal(SceneClockMap.RoundingBudgetMessage, samplingFailure.Message);
        Assert.True(SceneBoundResourceFailure.IsResourceFailure(samplingFailure));
        var pieceFailure = Assert.Throws<NotSupportedException>(() => SceneClockMap.Enumerate(loop, null, 3, 1, token));
        Assert.Equal(SceneClockMap.BudgetMessage, pieceFailure.Message);
        Assert.True(SceneBoundResourceFailure.IsResourceFailure(pieceFailure));
        var domainFailure =
            Assert.Throws<NotSupportedException>(() => SceneClockMap.Enumerate(loop, null, double.NaN, 1, token));
        Assert.Equal("The clock output window is not a finite nonnegative time.", domainFailure.Message);
        Assert.False(SceneBoundResourceFailure.IsResourceFailure(domainFailure));
    }

    /// <summary>
    ///     Caller-owned exceptions pass through both source callbacks without acquiring a resource marker from their
    ///     text.
    /// </summary>
    [Fact]
    public void CallbackOwnedFailuresPropagateUnchangedAndUntagged()
    {
        var token = TestContext.Current.CancellationToken;
        var failure = new NotSupportedException("Source pose bounds exceed the aggregate work budget.");
        var evaluator = ScenePoseEvaluator.CreateSourceSpace(RestDocument(2), token);
        Assert.Same(failure, Assert.Throws<NotSupportedException>(() =>
            SceneSourcePoseBounds.Enclose(evaluator, null, 0, 0, null, 16, _ => throw failure, token)));
        Assert.False(SceneBoundResourceFailure.IsResourceFailure(failure));

        var source = NativeSource();
        Assert.Same(failure, Assert.Throws<NotSupportedException>(() =>
            SceneGranny2SourceWindows.Partition(source, null, null, 0, 2, 16, _ => throw failure, token)));
        Assert.False(SceneBoundResourceFailure.IsResourceFailure(failure));
        Assert.Empty(failure.Data);
    }

    /// <summary>Creates a bounded native translation whose real selector changes require more than one source window.</summary>
    /// <returns>The exact original native curve with three controls.</returns>
    private static SceneGranny2SrtCurve NativeSource()
    {
        return new SceneGranny2SrtCurve(SceneGrannySrt.Identity,
            new SceneGrannyCurve(1, 3, SourceTimes, SourceTranslations), null, null,
            SceneGranny2Precision.Pc53, SceneGranny2Precision.Pc53, TestContext.Current.CancellationToken);
    }

    /// <summary>Builds repeated immutable rest-node references to exercise a node-count guard without heavy source payloads.</summary>
    /// <param name="count">The complete original node count.</param>
    /// <returns>A source-only forest with one visible scene root and no animation or geometry.</returns>
    private static ModelDocument RestDocument(int count)
    {
        var node = new SceneNode("same", Matrix4x4.Identity);
        return new ModelDocument("fixture", "resource domain", [new SceneDefinition("scene", [0])],
            Enumerable.Repeat(node, count), []);
    }
}
