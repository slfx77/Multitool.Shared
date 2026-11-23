// SPDX-License-Identifier: 0BSD

using Slfx77.Multitool.Core.Models.Export;
using Slfx77.Multitool.Media.Models;
using Xunit;
using Bound = Slfx77.Multitool.Core.Models.Export.SceneClockInterval;

namespace Slfx77.Multitool.Media.Tests.Models;

/// <summary>Checks cancellation context without depending on timer races or changing proof admission.</summary>
public sealed class ModelGltfHierarchyProgressTests
{
    private static readonly int[] AttributedJoints = [40, -1, -1, -1];
    private static readonly double[] AttributedOriginal = [.3, .4, .5];
    private static readonly bool[] AttributedWins = [true, false, true];
    private static readonly int[] AttributedSources = [2, 1, 0];
    private static readonly double[] AttributedSignedCut = [.125, .25];
    private static readonly double[] AttributedCutUnitPoint = [1, 1];
    private static readonly double[] AttributedCutZeroPoint = [0, 0];
    private static readonly double[] AttributedCutRuntimeFirstRow = [2, 3];
    private static readonly double[] AttributedCutRuntimeTranslation = [.5, .75];
    private static readonly double[] AttributedCutReferenceTranslation = [.5, .5];
    private static readonly float[] RefusedWindow = [.25f, .5f];
    private static readonly float[] RetryWindow = [.5f, .75f];

    /// <summary>A terminal resource refusal retains its original identity and complete consumed source-work count.</summary>
    [Fact]
    public void TerminalRefusalRetainsOriginalMessageAndWorkSnapshot()
    {
        var work = new ModelGltfHierarchyWorkBudget(1, 1, 4, 0);
        var progress = new ModelGltfHierarchyProgress(work);
        progress.Begin(2, (.25f, .5f), 1);
        progress.SetStage("source");
        work.ChargeSourceWork(SceneSourcePoseBounds.MaximumWorkItems);
        var failure = Assert.Throws<NotSupportedException>(() => work.ChargeSourceWork(1));
        var message = failure.Message;
        failure.Data["retained"] = "original";
        progress.Attach(failure);
        var data = Assert.IsType<Dictionary<string, object?>>(failure.Data[ModelGltfHierarchyProgress.DataKey]);
        Assert.Equal(message, failure.Message);
        Assert.Equal("original", failure.Data["retained"]);
        Assert.Equal(SceneSourcePoseBounds.MaximumWorkItems, data["sourceWork"]);
        Assert.Equal(2, data["clip"]);
        var expectedWindow = new[] { .25f, .5f };
        Assert.Equal(expectedWindow, Assert.IsType<float[]>(data["window"]));
        Assert.Equal(0, data["acceptedWindows"]);
        var stages = Assert.IsType<Dictionary<string, int>>(data["sourceWorkByStage"]);
        Assert.Equal(SceneSourcePoseBounds.MaximumWorkItems, stages["source"]);
        Assert.Equal(SceneSourcePoseBounds.MaximumWorkItems, stages.Values.Sum());
        Assert.Equal(0, work.RemainingSourceWork);
        Assert.Equal(0, work.Attempts);
    }

    /// <summary>Stage attribution counts prior preparation, flushes the active phase once and owns every snapshot.</summary>
    [Fact]
    public void SourceWorkStagesSumToActualChargesWithoutChangingAdmission()
    {
        var work = new ModelGltfHierarchyWorkBudget(1, 1, 4, 0);
        work.ChargeSourceWork(7);
        var progress = new ModelGltfHierarchyProgress(work);
        work.ChargeSourceWork(3);
        (string Stage, int Charge)[] phases =
        [
            ("partition", 5), ("refinement", 11), ("locals", 13), ("geometry", 17),
            ("source", 19), ("destination", 23), ("palette", 29)
        ];
        foreach (var phase in phases)
        {
            progress.SetStage(phase.Stage);
            work.ChargeSourceWork(phase.Charge);
        }

        var failure = new OperationCanceledException();
        progress.Attach(failure);
        var data = Assert.IsType<Dictionary<string, object?>>(failure.Data[ModelGltfHierarchyProgress.DataKey]);
        var stages = Assert.IsType<Dictionary<string, int>>(data["sourceWorkByStage"]);
        Assert.Equal(8, stages.Count);
        foreach (var phase in phases)
        {
            Assert.Equal(phase.Charge, stages[phase.Stage]);
        }

        Assert.Equal(10, stages["other"]);
        Assert.Equal(127, data["sourceWork"]);
        Assert.Equal(127, stages.Values.Sum());
        Assert.Equal("palette", data["stage"]);

        // Snapshot flushing and repeated stage names must not count any charge twice.
        var repeated = new OperationCanceledException();
        progress.Attach(repeated);
        var repeatedData =
            Assert.IsType<Dictionary<string, object?>>(repeated.Data[ModelGltfHierarchyProgress.DataKey]);
        var repeatedStages = Assert.IsType<Dictionary<string, int>>(repeatedData["sourceWorkByStage"]);
        Assert.NotSame(stages, repeatedStages);
        Assert.Equal(stages, repeatedStages);
        progress.SetStage("unrecognized phase");
        work.ChargeSourceWork(31);
        progress.SetStage("another unrecognized phase");
        work.ChargeSourceWork(41);
        var later = new OperationCanceledException();
        progress.Attach(later);
        var laterData = Assert.IsType<Dictionary<string, object?>>(later.Data[ModelGltfHierarchyProgress.DataKey]);
        var laterStages = Assert.IsType<Dictionary<string, int>>(laterData["sourceWorkByStage"]);
        Assert.Equal(8, laterStages.Count);
        Assert.Equal(82, laterStages["other"]);
        Assert.Equal(199, laterData["sourceWork"]);
        Assert.Equal(199, laterStages.Values.Sum());
        Assert.Equal(127, stages.Values.Sum());
        Assert.Equal(SceneSourcePoseBounds.MaximumWorkItems - 199, work.RemainingSourceWork);
        Assert.Equal(0, work.Attempts);
        Assert.Equal(0, laterData["acceptedWindows"]);
        Assert.Equal(0, laterData["refinedAttempts"]);
        Assert.Equal(0L, laterData["visitedVertices"]);
    }

    /// <summary>Accepted windows remain distinct from charged and discarded attempts, with exact last-domain context.</summary>
    [Fact]
    public void CancellationKeepsOriginalTokenAndCountsOnlyAdmittedWindows()
    {
        var work = new ModelGltfHierarchyWorkBudget(1, 1, 4, 0);
        var progress = new ModelGltfHierarchyProgress(work);
        progress.Begin(-1, null, 0);
        work.Charge();
        progress.Accepted();
        progress.Begin(0, null, 0);
        work.Charge();
        progress.Refined(new NotSupportedException("broad interval"));
        progress.Begin(0, (0, .5f), 1);
        work.Charge();
        progress.SetStage("locals");
        progress.SetStage("geometry");
        progress.Accepted();
        progress.Begin(0, (.5f, 1), 0);
        work.Charge();
        progress.SetStage("geometry");
        using var cancellation = new CancellationTokenSource();
        cancellation.Cancel();
        var failure = new OperationCanceledException("requested stop", cancellation.Token);
        failure.Data["retained"] = "original";
        progress.Attach(failure);
        var data = Assert.IsType<Dictionary<string, object?>>(failure.Data[ModelGltfHierarchyProgress.DataKey]);
        Assert.Equal(cancellation.Token, failure.CancellationToken);
        Assert.Equal("requested stop", failure.Message);
        Assert.Equal("original", failure.Data["retained"]);
        Assert.Equal(4, data["attempts"]);
        Assert.Equal(2, data["acceptedWindows"]);
        Assert.Equal(1, data["refinedAttempts"]);
        Assert.Equal("geometry", data["stage"]);
        Assert.Equal(new[] { .5f, 1 }, Assert.IsType<float[]>(data["window"]));
        Assert.Equal(new[] { 0, .5f }, Assert.IsType<float[]>(data["lastAcceptedWindow"]));
        Assert.Null(data["lastRefusedWindow"]);
        Assert.Equal(0, data["lastRefusedClip"]);
        ReadOnlySpan<string> timingNames = ["localMilliseconds", "geometryMilliseconds", "otherMilliseconds"];
        foreach (var name in timingNames)
        {
            Assert.True(Assert.IsType<double>(data[name]) >= 0);
        }
    }

    /// <summary>Failure snapshots own bounded scalar context and remain stable when later work or source arrays change.</summary>
    [Fact]
    public void RefusalSnapshotDoesNotRetainScratchOrLaterProgress()
    {
        var work = new ModelGltfHierarchyWorkBudget(1, 1, 4, 0);
        var progress = new ModelGltfHierarchyProgress(work);
        progress.Begin(3, (.25f, .75f), 2);
        work.Charge();
        var weights = new[] { 1f, 0, 0, 0 };
        var point = new Dictionary<string, object>
        {
            ["node"] = 82, ["vertex"] = 155, ["vertexBound"] = .0006,
            ["sourceWeights"] = weights
        };
        var refusal = new NotSupportedException(new string('x', 1024));
        refusal.Data[ModelGltfSkinPositionFailure.DataKey] = point;
        progress.Refined(refusal);
        var failure = new OperationCanceledException();
        progress.Attach(failure);
        var data = Assert.IsType<Dictionary<string, object?>>(failure.Data[ModelGltfHierarchyProgress.DataKey]);
        point["node"] = 1;
        weights[0] = 0;
        progress.Begin(4, (0, 1), 0);
        progress.Accepted();
        Assert.Equal(512, Assert.IsType<string>(data["lastRefusal"]).Length);
        Assert.Equal(82, data["lastRefusedNode"]);
        Assert.Equal(155, data["lastRefusedVertex"]);
        Assert.Equal(.0006, data["lastRefusedBound"]);
        Assert.Equal(3, data["clip"]);
        Assert.Equal(2, data["pendingSiblings"]);
        Assert.Equal(0, data["acceptedWindows"]);
        Assert.DoesNotContain("sourceWeights", data.Keys);
        var expectedInterval = new[] { .25f, .75f };
        Assert.Equal(expectedInterval, Assert.IsType<float[]>(data["lastRefusedWindow"]));
    }

    /// <summary>A later non-position refusal clears unrelated point identity rather than misattributing the next failure.</summary>
    [Fact]
    public void NonPositionRefusalClearsPreviousPoint()
    {
        var progress = new ModelGltfHierarchyProgress(new ModelGltfHierarchyWorkBudget(1, 1, 4, 0));
        var refusal = new NotSupportedException("point");
        refusal.Data[ModelGltfSkinPositionFailure.DataKey] = new Dictionary<string, object>
        {
            ["node"] = 82, ["vertex"] = 155, ["vertexBound"] = .0006
        };
        progress.Refined(refusal);
        progress.Begin(2, (0, 1), 0);
        progress.Refined(new NotSupportedException("directions"));
        var failure = new OperationCanceledException();
        progress.Attach(failure);
        var data = Assert.IsType<Dictionary<string, object?>>(failure.Data[ModelGltfHierarchyProgress.DataKey]);
        Assert.Null(data["lastRefusedNode"]);
        Assert.Null(data["lastRefusedVertex"]);
        Assert.Null(data["lastRefusedBound"]);
        Assert.Equal("directions", data["lastRefusal"]);
        Assert.Equal(2, data["lastRefusedClip"]);
    }

    /// <summary>
    ///     A canceled follow-up retains the preceding refusal's maxima while clearing current-window geometry and keeping
    ///     work cumulative.
    /// </summary>
    [Fact]
    public void NativeStageSnapshotOwnsCurrentGeometryAndCumulativeWork()
    {
        var work = new ModelGltfHierarchyWorkBudget(1, 1, 4, 1);
        var progress = new ModelGltfHierarchyProgress(work);
        progress.Begin(2, (.25f, .5f), 3);
        work.Charge();
        work.ChargeSourceWork(17);
        progress.SetStage("source");
        progress.SetStage("destination");
        progress.SetStage("palette");
        progress.SetStage("geometry");
        progress.LocateNode(82);
        progress.LocatePrimitive(7);
        progress.VisitVertex(149);
        progress.NativeNormalCompleted(.01, .01, .02);
        progress.VisitVertex(155);
        progress.Declined(.0006, .02, .01);
        progress.Refined("Native geometry window exceeds its fixed allowance.");
        progress.RequestedKey();
        progress.RequestedKey();
        progress.RefinementCompleted();
        var failure = new OperationCanceledException();
        progress.Attach(failure);
        var data = Assert.IsType<Dictionary<string, object?>>(failure.Data[ModelGltfHierarchyProgress.DataKey]);

        progress.Begin(3, (.5f, .75f), 1);
        work.ChargeSourceWork(2);
        progress.RequestedKey();
        progress.RefinementCompleted();
        var later = new OperationCanceledException();
        progress.Attach(later);
        var next = Assert.IsType<Dictionary<string, object?>>(later.Data[ModelGltfHierarchyProgress.DataKey]);
        Assert.Equal(82, data["node"]);
        Assert.Equal(7, data["primitive"]);
        Assert.Equal(155, data["vertex"]);
        Assert.Equal(2L, data["visitedVertices"]);
        Assert.Equal(.0006, data["declinedPositionBound"]);
        Assert.Equal(.02, data["declinedNormalDegrees"]);
        Assert.Equal(.01, data["declinedRawNormalLengthChange"]);
        Assert.Equal(17, data["sourceWork"]);
        Assert.Equal(2, data["requestedKeys"]);
        Assert.Equal(1, data["refinementPasses"]);
        Assert.Equal("geometry", data["stage"]);
        Assert.Equal(19, next["sourceWork"]);
        Assert.Equal(3, next["requestedKeys"]);
        Assert.Equal(2, next["refinementPasses"]);
        Assert.Equal("admission", next["stage"]);
        Assert.Null(next["node"]);
        Assert.Null(next["primitive"]);
        Assert.Null(next["vertex"]);
        Assert.Null(next["declinedPositionBound"]);
        Assert.Null(next["declinedNormalDegrees"]);
        Assert.Null(next["declinedRawNormalLengthChange"]);
        Assert.Equal(.0006, next["lastRefusedPositionBound"]);
        Assert.Equal(.02, next["lastRefusedNormalDegrees"]);
        Assert.Equal(.01, next["lastRefusedRawNormalLengthChange"]);
        Assert.Equal(82, next["lastRefusedNode"]);
        Assert.Equal(155, next["lastRefusedVertex"]);
        var normal = Assert.IsType<Dictionary<string, object?>>(next["lastRefusedNativeNormal"]);
        Assert.Equal(149, normal["vertex"]);
        Assert.Equal(2, next["lastRefusedClip"]);
        Assert.Equal(RefusedWindow, Assert.IsType<float[]>(next["lastRefusedWindow"]));
        // A later structural refusal cannot inherit an earlier window's incomplete numeric maxima.
        progress.Refined(new NotSupportedException("unsupported source domain"));
        var refused = new NotSupportedException();
        progress.Attach(refused);
        var final = Assert.IsType<Dictionary<string, object?>>(refused.Data[ModelGltfHierarchyProgress.DataKey]);
        Assert.Null(final["lastRefusedPositionBound"]);
        Assert.Null(final["lastRefusedNormalDegrees"]);
        Assert.Null(final["lastRefusedRawNormalLengthChange"]);
        Assert.Null(final["lastRefusedNode"]);
        Assert.Null(final["lastRefusedVertex"]);
        Assert.Equal(.0006, next["lastRefusedPositionBound"]);
        ReadOnlySpan<string> timingNames = ["sourceMilliseconds", "destinationMilliseconds", "paletteMilliseconds"];
        foreach (var name in timingNames)
        {
            Assert.True(Assert.IsType<double>(data[name]) >= 0);
        }
    }

    /// <summary>Normal diagnostics retain the largest visited bound and its own components and identity across traversal.</summary>
    [Fact]
    public void NativeNormalSnapshotRetainsLargestWindowBoundAndFirstEqualIdentity()
    {
        var work = new ModelGltfHierarchyWorkBudget(1, 1, 4, 1);
        var progress = new ModelGltfHierarchyProgress(work);
        progress.Begin(2, (.25f, .5f), 1);
        progress.SetStage("geometry");
        progress.LocateNode(82);
        progress.LocatePrimitive(7);
        progress.VisitVertex(155);
        progress.NativeNormalCompleted(.01, .02, .03);
        progress.VisitVertex(156);
        progress.NativeNormalCompleted(.001, .002, .003);
        progress.LocatePrimitive(8);
        progress.VisitVertex(0);
        progress.NativeNormalCompleted(.02, .01, .03);
        progress.SetStage("palette");
        var failure = new OperationCanceledException();
        progress.Attach(failure);
        var data = Assert.IsType<Dictionary<string, object?>>(failure.Data[ModelGltfHierarchyProgress.DataKey]);
        var first = Assert.IsType<Dictionary<string, object?>>(data["nativeNormal"]);
        Assert.Equal(.01, first["idealDirectionErrorDegrees"]);
        Assert.Equal(.02, first["destinationArithmeticErrorDegrees"]);
        Assert.Equal(.03, first["maximumErrorDegrees"]);
        Assert.Equal(82, first["node"]);
        Assert.Equal(7, first["primitive"]);
        Assert.Equal(155, first["vertex"]);

        progress.SetStage("geometry");
        progress.LocateNode(83);
        progress.LocatePrimitive(2);
        progress.VisitVertex(4);
        progress.NativeNormalCompleted(.06, .04, .1);
        progress.Declined(.0001, .1, .02);
        progress.Refined("Native geometry window exceeds its fixed allowance.");
        progress.Begin(3, (.5f, .75f), 0);
        progress.Attach(failure);
        data = Assert.IsType<Dictionary<string, object?>>(failure.Data[ModelGltfHierarchyProgress.DataKey]);
        Assert.Null(data["nativeNormal"]);
        var refused = Assert.IsType<Dictionary<string, object?>>(data["lastRefusedNativeNormal"]);
        Assert.Equal(.06, refused["idealDirectionErrorDegrees"]);
        Assert.Equal(.04, refused["destinationArithmeticErrorDegrees"]);
        Assert.Equal(.1, refused["maximumErrorDegrees"]);
        Assert.Equal(83, refused["node"]);
        Assert.Equal(2, refused["primitive"]);
        Assert.Equal(4, refused["vertex"]);
        Assert.Equal(6, refused.Count);
        Assert.All(refused.Values, static value => Assert.True(value is double or int));
        Assert.Equal(.03, first["maximumErrorDegrees"]);
        Assert.Equal(155, first["vertex"]);
        Assert.Equal(0, data["attempts"]);
        Assert.Equal(0, data["sourceWork"]);
        Assert.Equal(0, data["acceptedWindows"]);
        Assert.Equal(1, data["refinedAttempts"]);
    }

    /// <summary>Structural or unattributed refusals clear normal attribution without altering prior exception snapshots.</summary>
    [Fact]
    public void NativeNormalSnapshotDoesNotAttributeStructuralOrUnmeasuredRefusal()
    {
        var progress = new ModelGltfHierarchyProgress(new ModelGltfHierarchyWorkBudget(1, 1, 4, 1));
        progress.Begin(2, (.25f, .5f), 1);
        progress.SetStage("geometry");
        progress.LocateNode(82);
        progress.LocatePrimitive(7);
        progress.VisitVertex(155);
        progress.NativeNormalCompleted(.06, .04, .1);
        progress.Declined(.0001, .1, .02);
        progress.Refined("Native geometry window exceeds its fixed allowance.");
        var original = new OperationCanceledException();
        progress.Attach(original);
        var retained = Assert.IsType<Dictionary<string, object?>>(original.Data[ModelGltfHierarchyProgress.DataKey]);

        // Even a structural refusal in the same attempt cannot borrow the preceding numeric attribution.
        progress.Refined(new NotSupportedException("unsupported source domain"));
        var later = new OperationCanceledException();
        progress.Attach(later);
        var cleared = Assert.IsType<Dictionary<string, object?>>(later.Data[ModelGltfHierarchyProgress.DataKey]);
        Assert.Null(cleared["nativeNormal"]);
        Assert.Null(cleared["lastRefusedNativeNormal"]);

        progress.Begin(3, (.5f, .75f), 0);
        progress.LocateNode(90);
        progress.LocatePrimitive(1);
        progress.VisitVertex(3);
        progress.NativeNormalCompleted(.02, .03, .05);
        progress.Refined("Unmeasured window rejection.");
        progress.Attach(later);
        cleared = Assert.IsType<Dictionary<string, object?>>(later.Data[ModelGltfHierarchyProgress.DataKey]);
        Assert.Null(cleared["lastRefusedNativeNormal"]);
        Assert.Equal(.1, Assert.IsType<Dictionary<string, object?>>(retained["nativeNormal"])["maximumErrorDegrees"]);
        Assert.Equal(.1,
            Assert.IsType<Dictionary<string, object?>>(retained["lastRefusedNativeNormal"])["maximumErrorDegrees"]);
    }

    /// <summary>Point diagnostics copy scalar values and cannot survive a new vertex, partial witness or phase.</summary>
    [Fact]
    public void NativePositionSnapshotCannotRetainEarlierVertexOrPartialWitness()
    {
        var progress = new ModelGltfHierarchyProgress(new ModelGltfHierarchyWorkBudget(1, 1, 4, 1));
        progress.Begin(0, (.5f, .5f), 0);
        progress.SetStage("geometry");
        progress.LocateNode(42);
        progress.LocatePrimitive(0);
        progress.VisitVertex(149);
        var source = new[] { Bound.FromBounds(.75, .875), Bound.Exact(0), Bound.Exact(0) };
        progress.NativePositionOriginal(source, .8);
        for (var axis = 0; axis < source.Length; axis++)
        {
            progress.NativePositionAxis(axis, Bound.Exact(.5), .5, .125);
        }

        progress.NativePositionCompleted(.6, .6);
        var failure = new NotSupportedException("current point");
        progress.Attach(failure);
        var data = Assert.IsType<Dictionary<string, object?>>(failure.Data[ModelGltfHierarchyProgress.DataKey]);
        var point = Assert.IsType<Dictionary<string, object?>>(data["nativePosition"]);
        source[0] = Bound.Exact(9);
        Assert.Equal(149, data["vertex"]);
        Assert.Equal(.75, Assert.IsType<double[][]>(point["sourceReference"])[0][0]);
        Assert.Equal(.6, point["refinedBound"]);
        Assert.True(Assert.IsType<bool>(point["optionalProofUsed"]));
        Assert.Null(point["destinationAttribution"]);

        progress.VisitVertex(150);
        var next = new NotSupportedException("next point");
        progress.Attach(next);
        var nextData = Assert.IsType<Dictionary<string, object?>>(next.Data[ModelGltfHierarchyProgress.DataKey]);
        Assert.Equal(150, nextData["vertex"]);
        Assert.Null(nextData["nativePosition"]);
        progress.NativePositionOriginal(source, .9);
        progress.NativePositionAxis(0, Bound.Exact(8), 1, .1);
        progress.Attach(next);
        nextData = Assert.IsType<Dictionary<string, object?>>(next.Data[ModelGltfHierarchyProgress.DataKey]);
        var partial = Assert.IsType<Dictionary<string, object?>>(nextData["nativePosition"]);
        Assert.False(Assert.IsType<bool>(partial["optionalProofCompleted"]));
        Assert.False(Assert.IsType<bool>(partial["optionalProofUsed"]));
        Assert.Null(partial["optionalBound"]);
        Assert.Null(partial["witnessReference"]);
        Assert.Null(partial["referenceDifference"]);
        Assert.Null(partial["destinationResidual"]);
        Assert.Null(partial["destinationAttribution"]);
        Assert.Equal(.9, partial["refinedBound"]);

        progress.Begin(1, (0, 1), 0);
        progress.Attach(next);
        nextData = Assert.IsType<Dictionary<string, object?>>(next.Data[ModelGltfHierarchyProgress.DataKey]);
        Assert.Null(nextData["nativePosition"]);
        Assert.Equal(.75, Assert.IsType<double[][]>(point["sourceReference"])[0][0]);
    }

    /// <summary>A same-window geometry retry clears the preceding prefix while retaining history, context and cumulative work.</summary>
    [Fact]
    public void GeometryRetryClearsCurrentEvidenceWithoutResettingHistoryOrCounters()
    {
        var work = new ModelGltfHierarchyWorkBudget(1, 1, 4, 1);
        var progress = new ModelGltfHierarchyProgress(work);
        progress.Begin(0, (0, .25f), 0);
        work.Charge();
        progress.Accepted();
        progress.Begin(2, (.25f, .5f), 1);
        work.Charge();
        progress.SetStage("geometry");
        progress.LocateNode(82);
        progress.LocatePrimitive(7);
        progress.VisitVertex(149);
        progress.NativeNormalCompleted(.01, .01, .02);
        progress.VisitVertex(155);
        progress.Declined(.0006, .02, .01);
        progress.Refined("Earlier window declined.");
        progress.RequestedKey();
        progress.RequestedKey();
        progress.RefinementCompleted();

        progress.Begin(3, (.5f, .75f), 2);
        work.Charge();
        progress.SetStage("geometry");
        work.ChargeSourceWork(17);
        progress.LocateNode(84);
        progress.LocatePrimitive(3);
        progress.VisitVertex(160);
        progress.NativePositionOriginal([Bound.Exact(1), Bound.Exact(2), Bound.Exact(3)], .0012);
        progress.NativeNormalCompleted(.06, .02, .08);
        progress.Declined(.0012, .08, .04);
        var before = Snapshot(progress);
        Assert.NotNull(before["nativePosition"]);
        Assert.NotNull(before["nativeNormal"]);

        work.Charge();
        progress.BeginGeometryPass();
        var retry = Snapshot(progress);

        ReadOnlySpan<string> current =
        [
            "declinedPositionBound", "declinedNormalDegrees", "declinedRawNormalLengthChange",
            "node", "primitive", "vertex", "nativePosition", "nativeNormal"
        ];
        foreach (var key in current)
        {
            Assert.Null(retry[key]);
        }

        Assert.Equal(3, retry["clip"]);
        Assert.Equal(RetryWindow, Assert.IsType<float[]>(retry["window"]));
        Assert.Equal(2, retry["pendingSiblings"]);
        Assert.Equal("geometry", retry["stage"]);
        Assert.Equal(3, before["attempts"]);
        Assert.Equal(4, retry["attempts"]);
        Assert.Equal(3L, retry["visitedVertices"]);
        Assert.Equal(1, retry["acceptedWindows"]);
        Assert.Equal(1, retry["refinedAttempts"]);
        Assert.Equal(2, retry["requestedKeys"]);
        Assert.Equal(1, retry["refinementPasses"]);
        Assert.Equal(0, retry["lastAcceptedClip"]);
        Assert.Equal(new[] { 0, .25f }, Assert.IsType<float[]>(retry["lastAcceptedWindow"]));
        Assert.Equal("Earlier window declined.", retry["lastRefusal"]);
        Assert.Equal(2, retry["lastRefusedClip"]);
        Assert.Equal(RefusedWindow, Assert.IsType<float[]>(retry["lastRefusedWindow"]));
        Assert.Equal(82, retry["lastRefusedNode"]);
        Assert.Equal(155, retry["lastRefusedVertex"]);
        Assert.Equal(.0006, retry["lastRefusedPositionBound"]);
        Assert.Equal(.02, retry["lastRefusedNormalDegrees"]);
        Assert.Equal(.01, retry["lastRefusedRawNormalLengthChange"]);
        var historicalNormal = Assert.IsType<Dictionary<string, object?>>(retry["lastRefusedNativeNormal"]);
        Assert.Equal(149, historicalNormal["vertex"]);
        Assert.Equal(.02, historicalNormal["maximumErrorDegrees"]);
        Assert.Equal(17, retry["sourceWork"]);
        Assert.Equal(Assert.IsType<Dictionary<string, int>>(before["sourceWorkByStage"]),
            Assert.IsType<Dictionary<string, int>>(retry["sourceWorkByStage"]));

        progress.SetStage("source");
        work.ChargeSourceWork(5);
        var later = Snapshot(progress);
        Assert.Equal(22, later["sourceWork"]);
        var stages = Assert.IsType<Dictionary<string, int>>(later["sourceWorkByStage"]);
        Assert.Equal(17, stages["geometry"]);
        Assert.Equal(5, stages["source"]);
        Assert.Equal(22, stages.Values.Sum());
        Assert.Equal(SceneSourcePoseBounds.MaximumWorkItems - 22, work.RemainingSourceWork);
        ReadOnlySpan<string> timings =
        [
            "localMilliseconds", "geometryMilliseconds", "sourceMilliseconds",
            "destinationMilliseconds", "paletteMilliseconds", "otherMilliseconds"
        ];
        foreach (var key in timings)
        {
            Assert.True(Assert.IsType<double>(later[key]) >= Assert.IsType<double>(before[key]));
        }

        Assert.Equal(.0012, before["declinedPositionBound"]);
        Assert.Equal(160, before["vertex"]);
        Assert.Equal(17, before["sourceWork"]);
    }

    /// <summary>A later retry decline reports only its own maxima and identities, even when its normal maximum is smaller.</summary>
    [Fact]
    public void GeometryRetryDeclineReplacesCurrentPrefixAndNormalAttribution()
    {
        var work = new ModelGltfHierarchyWorkBudget(1, 1, 4, 1);
        var progress = new ModelGltfHierarchyProgress(work);
        progress.Begin(0, (.25f, .5f), 1);
        work.Charge();
        progress.SetStage("geometry");
        progress.LocateNode(82);
        progress.LocatePrimitive(7);
        progress.VisitVertex(155);
        progress.NativeNormalCompleted(.06, .04, .1);
        progress.Declined(.002, .1, .03);
        var first = Snapshot(progress);

        work.Charge();
        progress.BeginGeometryPass();
        progress.SetStage("source");
        progress.SetStage("geometry");
        progress.LocateNode(85);
        progress.LocatePrimitive(2);
        progress.VisitVertex(9);
        progress.NativeNormalCompleted(.015, .005, .02);
        progress.Declined(.0007, .02, .002);
        progress.Refined("Retry declined.");
        var retry = Snapshot(progress);

        Assert.Equal(.0007, retry["declinedPositionBound"]);
        Assert.Equal(.02, retry["declinedNormalDegrees"]);
        Assert.Equal(.002, retry["declinedRawNormalLengthChange"]);
        Assert.Equal(85, retry["node"]);
        Assert.Equal(2, retry["primitive"]);
        Assert.Equal(9, retry["vertex"]);
        Assert.Equal(85, retry["lastRefusedNode"]);
        Assert.Equal(9, retry["lastRefusedVertex"]);
        Assert.Equal(.0007, retry["lastRefusedPositionBound"]);
        Assert.Equal(.02, retry["lastRefusedNormalDegrees"]);
        Assert.Equal(.002, retry["lastRefusedRawNormalLengthChange"]);
        foreach (var key in new[] { "nativeNormal", "lastRefusedNativeNormal" })
        {
            var normal = Assert.IsType<Dictionary<string, object?>>(retry[key]);
            Assert.Equal(.015, normal["idealDirectionErrorDegrees"]);
            Assert.Equal(.005, normal["destinationArithmeticErrorDegrees"]);
            Assert.Equal(.02, normal["maximumErrorDegrees"]);
            Assert.Equal(85, normal["node"]);
            Assert.Equal(2, normal["primitive"]);
            Assert.Equal(9, normal["vertex"]);
        }

        Assert.Equal(2, retry["attempts"]);
        Assert.Equal(2L, retry["visitedVertices"]);
        Assert.Equal(0, retry["acceptedWindows"]);
        Assert.Equal(1, retry["refinedAttempts"]);
        Assert.Equal(.002, first["declinedPositionBound"]);
        Assert.Equal(.1, Assert.IsType<Dictionary<string, object?>>(first["nativeNormal"])["maximumErrorDegrees"]);
    }

    /// <summary>Captures the public diagnostic payload without inspecting or modifying private progress fields.</summary>
    /// <param name="progress">The progress owner at the current admission boundary.</param>
    /// <returns>An owned snapshot attached to an otherwise unchanged diagnostic exception.</returns>
    private static Dictionary<string, object?> Snapshot(ModelGltfHierarchyProgress progress)
    {
        var failure = new NotSupportedException("Progress snapshot.");
        progress.Attach(failure);
        return Assert.IsType<Dictionary<string, object?>>(failure.Data[ModelGltfHierarchyProgress.DataKey]);
    }

    /// <summary>A supplied witness attribution is copied into the snapshot as scalars and arrays, then cleared with its point.</summary>
    [Fact]
    public void NativePositionAttributionFollowsItsPoint()
    {
        var progress = new ModelGltfHierarchyProgress(new ModelGltfHierarchyWorkBudget(1, 1, 4, 1));
        progress.Begin(0, (.5f, .5f), 0);
        progress.SetStage("geometry");
        progress.LocateNode(42);
        progress.LocatePrimitive(0);
        progress.VisitVertex(155);
        var source = new[] { Bound.Exact(1), Bound.Exact(2), Bound.Exact(3) };
        progress.NativePositionOriginal(source, .8);
        for (var axis = 0; axis < source.Length; axis++)
        {
            progress.NativePositionAxis(axis, Bound.Exact(.5), .5, .125);
        }

        var cutOperands = new SceneHierarchyPointCutOperands
        {
            Available = true, SignedPrefix = Bound.FromBounds(-.25, .125), SignedCut = Bound.FromBounds(.125, .25),
            Row0 = new SceneHierarchyPointCutRow(Bound.Exact(1), Bound.FromBounds(2, 3), Bound.Exact(2), 1),
            Row1 = new SceneHierarchyPointCutRow(Bound.Exact(-1), Bound.FromBounds(1, 2), Bound.Exact(1), 1),
            Row2 = new SceneHierarchyPointCutRow(Bound.Exact(0), Bound.Exact(0), Bound.Exact(0), 0),
            Row3 = new SceneHierarchyPointCutRow(Bound.Exact(1), Bound.FromBounds(.5, .75), Bound.Exact(.5), .25)
        };
        var attribution = new SceneSkinDestinationAttribution
        {
            RefinementRan = true, InfluenceCount = 4, ActiveCount = 1, HasSingleUnitInfluence = true,
            Slot0 = new SceneSkinSlotIdentity(40, 1), Slot1 = SceneSkinSlotIdentity.None,
            Slot2 = SceneSkinSlotIdentity.None, Slot3 = SceneSkinSlotIdentity.None,
            OriginalBound = new SceneAxisTriple(.3, .4, .5), RefinedBound = new SceneAxisTriple(.125, .4, .25),
            RefinedWins = new SceneAxisFlags(true, false, true), PointRoundingSource = new SceneAxisIndices(2, 1, 0),
            SingleUnitCutDepth = new SceneAxisIndices(3, -1, 0),
            SingleUnitHierarchyAttribution = new SceneHierarchyPointAttribution(
                new SceneHierarchyPointAxisAttribution
                {
                    Kind = SceneHierarchyPointBoundKind.DestinationPath, CutDepth = 3,
                    Prefix = .125, Tail = .25, DescendantRoundoff = .125,
                    HasSignedDifference = true, SignedDifferenceLow = -.125, SignedDifferenceHigh = .25,
                    LargestLocalRoundoff = .0625, LargestLocalRoundoffDepth = 1
                }, new SceneHierarchyPointAxisAttribution
                {
                    Kind = SceneHierarchyPointBoundKind.NativeSignedPrefixCut, CutDepth = 2,
                    CutOperands = cutOperands
                }, default)
        };
        progress.NativePositionCompleted(.6, .6, attribution);
        var failure = new NotSupportedException("attributed point");
        progress.Attach(failure);
        var data = Assert.IsType<Dictionary<string, object?>>(failure.Data[ModelGltfHierarchyProgress.DataKey]);
        var point = Assert.IsType<Dictionary<string, object?>>(data["nativePosition"]);
        var copied = Assert.IsType<Dictionary<string, object?>>(point["destinationAttribution"]);
        Assert.True(Assert.IsType<bool>(copied["refinementRan"]));
        Assert.True(Assert.IsType<bool>(copied["hasSingleUnitInfluence"]));
        Assert.Equal(1, copied["activeCount"]);
        Assert.Equal(AttributedJoints, Assert.IsType<int[]>(copied["slotJoints"]));
        Assert.Equal(AttributedOriginal, Assert.IsType<double[]>(copied["witnessOriginal"]));
        Assert.Equal(AttributedWins, Assert.IsType<bool[]>(copied["witnessRefinedWins"]));
        Assert.Equal(AttributedSources, Assert.IsType<int[]>(copied["pointRoundingSource"]));
        Assert.Equal(3, Assert.IsType<int[]>(copied["singleUnitCutDepth"])[0]);
        var hierarchy = Assert.IsType<Dictionary<string, object?>[]>(copied["singleUnitHierarchyAttribution"]);
        Assert.Equal(3, hierarchy.Length);
        Assert.Equal("DestinationPath", hierarchy[0]["kind"]);
        Assert.Equal(3, hierarchy[0]["cutDepth"]);
        Assert.Equal(.125, hierarchy[0]["prefix"]);
        Assert.Equal(.25, hierarchy[0]["tail"]);
        Assert.Equal(.125, hierarchy[0]["descendantRoundoff"]);
        Assert.Equal(.0625, hierarchy[0]["largestLocalRoundoff"]);
        Assert.Equal(1, hierarchy[0]["largestLocalRoundoffDepth"]);
        var signed = Assert.IsType<double[]>(hierarchy[0]["signedDifference"]);
        Assert.Equal(-.125, signed[0]);
        Assert.Equal(.25, signed[1]);
        Assert.Null(hierarchy[0]["cutOperands"]);
        Assert.Equal("NativeSignedPrefixCut", hierarchy[1]["kind"]);
        var cut = Assert.IsType<Dictionary<string, object?>>(hierarchy[1]["cutOperands"]);
        Assert.Equal(new[] { -.25, .125 }, Assert.IsType<double[]>(cut["signedPrefix"]));
        Assert.Equal(AttributedSignedCut, Assert.IsType<double[]>(cut["signedCut"]));
        var cutPoint = Assert.IsType<double[][]>(cut["point"]);
        var cutRuntime = Assert.IsType<double[][]>(cut["runtime"]);
        var cutReference = Assert.IsType<double[][]>(cut["reference"]);
        Assert.Equal(4, cutPoint.Length);
        Assert.Equal(4, cutRuntime.Length);
        Assert.Equal(4, cutReference.Length);
        Assert.Equal(AttributedCutUnitPoint, cutPoint[0]);
        Assert.Equal(new[] { -1d, -1d }, cutPoint[1]);
        Assert.Equal(AttributedCutZeroPoint, cutPoint[2]);
        Assert.Equal(AttributedCutUnitPoint, cutPoint[3]);
        Assert.Equal(AttributedCutRuntimeFirstRow, cutRuntime[0]);
        Assert.Equal(AttributedCutRuntimeTranslation, cutRuntime[3]);
        Assert.Equal(AttributedCutReferenceTranslation, cutReference[3]);
        Assert.Equal(new[] { 1, 1, 0, .25 }, Assert.IsType<double[]>(cut["componentError"]));
        Assert.Equal("None", hierarchy[2]["kind"]);
        Assert.Null(hierarchy[2]["prefix"]);
        Assert.Null(hierarchy[2]["cutDepth"]);
        Assert.Null(hierarchy[2]["signedDifference"]);
        Assert.Null(hierarchy[2]["cutOperands"]);

        progress.VisitVertex(156);
        progress.NativePositionOriginal(source, .9);
        progress.NativePositionCompleted(.7, .7);
        progress.Attach(failure);
        data = Assert.IsType<Dictionary<string, object?>>(failure.Data[ModelGltfHierarchyProgress.DataKey]);
        point = Assert.IsType<Dictionary<string, object?>>(data["nativePosition"]);
        Assert.Null(point["destinationAttribution"]);
        Assert.True(Assert.IsType<bool>(point["optionalProofCompleted"]));
    }
}
