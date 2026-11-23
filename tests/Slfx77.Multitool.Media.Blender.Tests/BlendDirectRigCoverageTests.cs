// SPDX-License-Identifier: 0BSD

using System.Numerics;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Models.Export;
using Xunit;

namespace Slfx77.Multitool.Media.Blender.Tests;

/// <summary>Tests the production coverage traversal with explicit complete-window acceptance and refusal callbacks.</summary>
public sealed class BlendDirectRigCoverageTests
{
    private static readonly (int?, float, float)[] OriginalExtents = [(null, 0, 0), (0, 0, 1), (1, 0, 0), (2, 0, 2)];
    private static readonly int?[] OriginalPhases = [null, 0, 1, 2];
    private static readonly (float, float)[] QuarterWindows = [(0, .25f), (.25f, .5f), (.5f, .75f), (.75f, 1)];

    /// <summary>True rest is queried and retained even when the source has no clips.</summary>
    [Fact]
    public void RestOnlyReturnsOneTrueRestPhase()
    {
        var calls = 0;
        var rest = Phase(null);
        var result = BlendDirectRigCoverage.Analyze(Source(), (clip, first, last, _) =>
        {
            calls++;
            Assert.Null(clip);
            Assert.Equal(0, first);
            Assert.Equal(0, last);
            return rest;
        }, TestContext.Current.CancellationToken);
        Assert.Same(rest, Assert.Single(result));
        Assert.Equal(1, calls);
    }

    /// <summary>Duplicate names never merge clip identities, and a zero-duration clip remains a separate phase.</summary>
    [Fact]
    public void EveryOriginalClipRetainsItsOwnCompleteExtent()
    {
        var seen = new List<(int? Clip, float First, float Last)>();
        var result = BlendDirectRigCoverage.Analyze(Source(1, 0, 2), (clip, first, last, _) =>
        {
            seen.Add((clip, first, last));
            return Phase(clip);
        }, TestContext.Current.CancellationToken);
        Assert.Equal(OriginalExtents, seen);
        Assert.Equal(OriginalPhases, result.Select(static phase => phase.AnimationIndex));
    }

    /// <summary>Successful children share exact endpoints and their maxima cover the complete clip without double-counting.</summary>
    [Fact]
    public void RefusedWindowsSplitIntoClosedCompleteCover()
    {
        var accepted = new List<(float First, float Last)>();
        var result = BlendDirectRigCoverage.Analyze(Source(1), (clip, first, last, _) =>
        {
            if (clip is null)
            {
                return Phase(null);
            }
            if (last - first > .25f)
            {
                return null;
            }
            accepted.Add((first, last));
            return new BlendNativeSceneGeometryPhase(clip, 3, first / 10000d, last / 100d, first,
                first < .5f ? 1 : 2);
        }, TestContext.Current.CancellationToken);
        Assert.Equal(QuarterWindows, accepted);
        Assert.Equal(.75 / 10000, result[1].MaximumPositionError);
        Assert.Equal(.01, result[1].MaximumNormalErrorDegrees);
        Assert.Equal(.75, result[1].MaximumRawNormalLengthChange);
        Assert.Equal(2, result[1].UndefinedZeroNormalCount);
        Assert.Equal(3, result[1].VertexCount);
    }

    /// <summary>A failed true rest has no animation time to refine and stops before any clip query.</summary>
    [Fact]
    public void RefusedRestFailsImmediately()
    {
        var calls = 0;
        var failure = Assert.Throws<NotSupportedException>(() => BlendDirectRigCoverage.Analyze(Source(1),
            (_, _, _, _) => { calls++; return null; }, TestContext.Current.CancellationToken));
        Assert.Equal(1, calls);
        Assert.Equal("rest", failure.Data[BlendDirectRigCoverage.RefusalDataPrefix + "Reason"]);
        Assert.False(SceneBoundResourceFailure.IsResourceFailure(failure));
    }

    /// <summary>A failed zero-duration clip is an unrefinable point, independently from successful true rest.</summary>
    [Fact]
    public void RefusedPointFailsWithoutRetry()
    {
        var calls = 0;
        var failure = Assert.Throws<NotSupportedException>(() => BlendDirectRigCoverage.Analyze(Source(0),
            (clip, _, _, _) => { calls++; return clip is null ? Phase(null) : null; },
            TestContext.Current.CancellationToken));
        Assert.Equal(2, calls);
        Assert.Equal("point", failure.Data[BlendDirectRigCoverage.RefusalDataPrefix + "Reason"]);
    }

    /// <summary>Successful endpoint samples cannot substitute for a refused adjacent-time interval.</summary>
    [Fact]
    public void AdjacentStoredTimesDoNotBecomeFalsePointCoverage()
    {
        var calls = 0;
        var failure = Assert.Throws<NotSupportedException>(() => BlendDirectRigCoverage.Analyze(Source(float.Epsilon),
            (clip, first, last, _) => { calls++; return first == last ? Phase(clip) : null; },
            TestContext.Current.CancellationToken));
        Assert.Equal(2, calls);
        Assert.Equal("adjacent-window", failure.Data[BlendDirectRigCoverage.RefusalDataPrefix + "Reason"]);
    }

    /// <summary>All earlier accepted phases and refused attempts spend the same finite whole-run allowance.</summary>
    [Fact]
    public void QueryBudgetSurvivesClipChangesAndRefusals()
    {
        var calls = 0;
        var charges = 0;
        var failure = Assert.Throws<NotSupportedException>(() => BlendDirectRigCoverage.Analyze(Source(1, 1),
            (clip, _, _, _) => { calls++; return clip == 1 ? null : Phase(clip); },
            5, count => charges += count, TestContext.Current.CancellationToken));
        Assert.Equal(5, calls);
        Assert.Equal(5, charges);
        Assert.True(SceneBoundResourceFailure.IsResourceFailure(failure));
        Assert.Equal("query-budget", failure.Data[BlendDirectRigCoverage.RefusalDataPrefix + "Reason"]);
        Assert.Equal(1, failure.Data[BlendDirectRigCoverage.RefusalDataPrefix + "Phase"]);
        Assert.Equal(5, failure.Data[BlendDirectRigCoverage.RefusalDataPrefix + "Queries"]);
    }

    /// <summary>Already requested cancellation prevents even the first geometry query.</summary>
    [Fact]
    public void PreCanceledCoverageDoesNotQuery()
    {
        using var cancellation = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        cancellation.Cancel();
        var calls = 0;
        Assert.Throws<OperationCanceledException>(() => BlendDirectRigCoverage.Analyze(Source(1),
            (clip, _, _, _) => { calls++; return Phase(clip); }, cancellation.Token));
        Assert.Equal(0, calls);
    }

    /// <summary>Cancellation during the final successful query still prevents publishing the accumulated prefix.</summary>
    [Fact]
    public void CancellationAfterFinalQueryPreventsPublication()
    {
        using var cancellation = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        var calls = 0;
        var failure = Assert.Throws<OperationCanceledException>(() => BlendDirectRigCoverage.Analyze(Source(1),
            (clip, _, _, token) =>
            {
                calls++;
                Assert.Equal(cancellation.Token, token);
                if (clip is not null)
                {
                    cancellation.Cancel();
                }
                return Phase(clip);
            }, cancellation.Token));
        Assert.Equal(cancellation.Token, failure.CancellationToken);
        Assert.Equal(2, calls);
    }

    /// <summary>Native or resource failures from the query retain their identity and are never treated as null windows.</summary>
    [Fact]
    public void QueryExceptionPropagatesWithoutSubdivision()
    {
        var expected = SceneBoundResourceFailure.Create("Query exhausted its own geometry allowance.");
        var calls = 0;
        var actual = Assert.Throws<NotSupportedException>(() => BlendDirectRigCoverage.Analyze(Source(1),
            (clip, _, _, _) =>
            {
                calls++;
                return clip is null ? Phase(null) : throw expected;
            }, TestContext.Current.CancellationToken));
        Assert.Same(expected, actual);
        Assert.Equal(2, calls);
    }

    /// <summary>Malformed or foreign rows cannot become complete coverage just because the callback returned a value.</summary>
    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    [InlineData(4)]
    [InlineData(5)]
    public void InvalidPhaseRowsAreRejected(int kind)
    {
        var invalid = kind switch
        {
            0 => Phase(0),
            1 => Phase(null) with { VertexCount = -1 },
            2 => Phase(null) with { MaximumPositionError = double.NaN },
            3 => Phase(null) with { MaximumNormalErrorDegrees = double.PositiveInfinity },
            4 => Phase(null) with { MaximumRawNormalLengthChange = -1 },
            _ => Phase(null) with { UndefinedZeroNormalCount = 4 }
        };
        Assert.Throws<InvalidDataException>(() => BlendDirectRigCoverage.Analyze(Source(), (_, _, _, _) => invalid,
            TestContext.Current.CancellationToken));
    }

    /// <summary>Each accepted clip window must retain the original placement/vertex domain seen at true rest.</summary>
    [Fact]
    public void DifferentVertexDomainCannotBePublished()
    {
        Assert.Throws<InvalidDataException>(() => BlendDirectRigCoverage.Analyze(Source(1),
            (clip, _, _, _) => Phase(clip) with { VertexCount = clip is null ? 3 : 2 },
            TestContext.Current.CancellationToken));
    }

    /// <summary>Invalid extents fail before source geometry work begins.</summary>
    [Theory]
    [InlineData(float.NaN)]
    [InlineData(float.PositiveInfinity)]
    [InlineData(-1f)]
    [InlineData(32768f)]
    public void InvalidClipExtentDoesNotQuery(float duration)
    {
        var calls = 0;
        Assert.Throws<NotSupportedException>(() => BlendDirectRigCoverage.Analyze(Source(duration),
            (clip, _, _, _) => { calls++; return Phase(clip); }, TestContext.Current.CancellationToken));
        Assert.Equal(0, calls);
    }

    /// <summary>Refinement reads original clip extents but never resamples or replaces source controls.</summary>
    [Fact]
    public void SubdivisionPreservesOriginalKeysAndValues()
    {
        var track = new SceneTransformTrack(0, SceneTransformProperty.Translation, [0, .3f, 1],
            [0, 0, 0, 1, 2, 3, 4, 5, 6]);
        var clip = new SceneAnimation("original", [], transformTracks: [track]);
        var source = new ModelDocument("coverage", "source", [new SceneDefinition("scene", [0])],
            [new SceneNode("node", Matrix4x4.Identity)], [], animations: [clip]);
        var times = track.Times.ToArray();
        var values = track.Values.ToArray();
        var result = BlendDirectRigCoverage.Analyze(source,
            (index, first, last, _) => last - first > .25f ? null : Phase(index), TestContext.Current.CancellationToken);
        Assert.Equal(2, result.Count);
        Assert.Same(clip, source.Animations[0]);
        Assert.Same(track, source.Animations[0].TransformTracks[0]);
        Assert.Equal(times, track.Times);
        Assert.Equal(values, track.Values);
    }

    /// <summary>Small real scheduler grants preserve one worker and all coverage results without replaying queries.</summary>
    [Fact]
    public async Task BoundedBatchRunnerPreservesOneCompleteTraversal()
    {
        var threads = new HashSet<int>();
        var calls = 0;
        var result = await BlendDirectRigCoverage.AnalyzeAsync(Source(1), (clip, first, last, _) =>
        {
            threads.Add(Environment.CurrentManagedThreadId);
            calls++;
            return last - first > .25f ? null : Phase(clip);
        }, TestContext.Current.CancellationToken, maximumQueries: 8, sliceWork: 2);
        Assert.Equal(2, result.Count);
        Assert.Equal(8, calls);
        Assert.Single(threads);
    }

    /// <summary>The real batch runner retires a canceled query instead of publishing its successful prefix.</summary>
    [Fact]
    public async Task BatchedCancellationRetiresWithoutPartialPublication()
    {
        using var cancellation = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        var calls = 0;
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => BlendDirectRigCoverage.AnalyzeAsync(Source(1),
            (clip, _, _, _) =>
            {
                calls++;
                if (clip is not null)
                {
                    cancellation.Cancel();
                }
                return Phase(clip);
            }, cancellation.Token, sliceWork: 1));
        Assert.Equal(2, calls);
    }

    /// <summary>Creates small source clips with identical display names and independently authored durations.</summary>
    private static ModelDocument Source(params float[] durations)
    {
        return new ModelDocument("coverage", "source", [new SceneDefinition("scene", [0])],
            [new SceneNode("node", Matrix4x4.Identity)], [], animations: durations.Select(static duration =>
                new SceneAnimation("same", [], durationSeconds: duration, events: [new SceneAnimationEvent(0, "marker")])));
    }

    /// <summary>A complete admitted three-vertex fixture result for the requested phase.</summary>
    private static BlendNativeSceneGeometryPhase Phase(int? clip)
    {
        return new BlendNativeSceneGeometryPhase(clip, 3, 0, 0, 0, 0);
    }
}
