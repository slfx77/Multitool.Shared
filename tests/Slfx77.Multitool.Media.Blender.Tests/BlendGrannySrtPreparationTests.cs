// SPDX-License-Identifier: 0BSD

using System.Numerics;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Media.Blender.Package;
using Xunit;

namespace Slfx77.Multitool.Media.Blender.Tests;

/// <summary>Exercises bounded reuse of actual immutable SRT conversion results across plan and package preparation.</summary>
public sealed class BlendGrannySrtPreparationTests
{
    /// <summary>Presentation metadata can change without recomputing or copying the same source certificate.</summary>
    [Fact]
    public void MetadataAliasesReuseTheSameImmutableResult()
    {
        var token = TestContext.Current.CancellationToken;
        var owner = new BlendGrannySrtPreparation();
        var curve = Constant(1);
        var result = owner.Get(curve, token);
        var alias = curve with { SourceDomain = "hierarchy", SourceTrack = 7, Node = 9, Property = "proof" };
        Assert.Same(result, owner.Get(alias, token));
        Assert.Same(curve.MatrixTrack!.GrannySrt, result.Source.Source);
        Assert.Equal(1, owner.Count);
        Assert.Equal(BlendGrannySrtPreparation.RetainedSize(result), owner.RetainedBytes);
        Assert.Throws<NotSupportedException>(() => Assert.IsAssignableFrom<IList<float>>(result.Values)[12] = 99);
        Assert.Equal(1f, result.Values[12]);
    }

    /// <summary>Reference identities and exact duration bits isolate otherwise similar preparation requests.</summary>
    [Fact]
    public void SourceWindowsAndClockReferencesRemainDistinct()
    {
        var token = TestContext.Current.CancellationToken;
        var owner = new BlendGrannySrtPreparation();
        var curve = Constant(1);
        var result = owner.Get(curve, token);
        var window = owner.Get(curve with { PlaybackDurationSeconds = .5f }, token);
        var newTrack = owner.Get(curve with { MatrixTrack = new SceneMatrixTrack(0, curve.MatrixTrack!.GrannySrt!) },
            token);
        Assert.NotSame(result, window);
        Assert.NotSame(result, newTrack);
        Assert.Equal(.5f, window.Times[^1]);
        Assert.Equal(1f, result.Times[^1]);

        var clock = new SceneAnimationClock(1, 0, 0, 1, SceneAnimationCycle.Clamp);
        var equalClock = new SceneAnimationClock(1, 0, 0, 1, SceneAnimationCycle.Clamp);
        var clipView = curve with { ClipClock = clock };
        var clip = owner.Get(clipView, token);
        Assert.Same(clip, owner.Get(clipView with { SourceTrack = 2 }, token));
        Assert.NotSame(clip, owner.Get(curve with { ClipClock = equalClock }, token));
        var track = owner.Get(curve with { TrackClock = clock }, token);
        Assert.NotSame(clip, track);
        Assert.NotSame(track, owner.Get(curve with { TrackClock = equalClock }, token));

        var zero = owner.Get(curve with { PlaybackDurationSeconds = 0f }, token);
        var negativeZero =
            owner.Get(curve with { PlaybackDurationSeconds = BitConverter.Int32BitsToSingle(int.MinValue) }, token);
        Assert.NotSame(zero, negativeZero);
        Assert.Equal(zero.Values, negativeZero.Values);
        Assert.Equal(9, owner.Count);
    }

    /// <summary>Canceled hits, canceled misses and genuinely invalid native curves never evict a completed result.</summary>
    [Fact]
    public void CancellationAndFailedSourceDoNotPublishOrEvict()
    {
        var token = TestContext.Current.CancellationToken;
        var owner = new BlendGrannySrtPreparation(maximumEntries: 1);
        var curve = Constant(1);
        var retained = owner.Get(curve, token);
        var bytes = owner.RetainedBytes;
        using var canceled = new CancellationTokenSource();
        canceled.Cancel();
        Assert.Throws<OperationCanceledException>(() => owner.Get(curve, canceled.Token));
        Assert.Throws<OperationCanceledException>(() => owner.Get(Constant(2), canceled.Token));

        var invalid = Curve(new SceneGrannyCurve(1, 3, [0, 0], [1, 2, 3, 4, 5, 6]));
        Assert.Throws<NotSupportedException>(() => owner.Get(invalid, token));
        Assert.Throws<NotSupportedException>(() => owner.Get(invalid, token));
        Assert.Equal(1, owner.Count);
        Assert.Equal(bytes, owner.RetainedBytes);
        Assert.Same(retained, owner.Get(curve, token));
        Assert.Equal(6, invalid.MatrixTrack!.GrannySrt!.Translation!.ControlPoints.Count);
    }

    /// <summary>Hits leave FIFO order intact; eviction releases cache ownership without invalidating a caller's result.</summary>
    [Fact]
    public void EntryLimitEvictsOldestInsertionEvenAfterAHit()
    {
        var token = TestContext.Current.CancellationToken;
        var owner = new BlendGrannySrtPreparation(long.MaxValue, 2);
        var firstCurve = Constant(1);
        var secondCurve = Constant(2);
        var thirdCurve = Constant(3);
        var first = owner.Get(firstCurve, token);
        var second = owner.Get(secondCurve, token);
        Assert.Same(first, owner.Get(firstCurve, token));
        var third = owner.Get(thirdCurve, token);
        Assert.Equal(2, owner.Count);
        Assert.Equal(BlendGrannySrtPreparation.RetainedSize(second) + BlendGrannySrtPreparation.RetainedSize(third),
            owner.RetainedBytes);
        Assert.Same(second, owner.Get(secondCurve, token));
        Assert.NotSame(first, owner.Get(firstCurve, token));
        Assert.Same(third, owner.Get(thirdCurve, token));
        Assert.Equal(1f, first.Values[12]);
        Assert.Equal(2f, second.Values[12]);
    }

    /// <summary>The byte limit independently evicts complete entries and accurately tracks their retained buffer charge.</summary>
    [Fact]
    public void ByteLimitBoundsRetainedResultsIndependentlyOfEntryCount()
    {
        var token = TestContext.Current.CancellationToken;
        var measuring = new BlendGrannySrtPreparation(0);
        var firstCurve = Constant(1);
        var secondCurve = Constant(2);
        var firstSize = BlendGrannySrtPreparation.RetainedSize(measuring.Get(firstCurve, token));
        var secondSize = BlendGrannySrtPreparation.RetainedSize(measuring.Get(secondCurve, token));
        var maximum = Math.Max(firstSize, secondSize);
        var owner = new BlendGrannySrtPreparation(maximum);
        var first = owner.Get(firstCurve, token);
        var second = owner.Get(secondCurve, token);
        Assert.Equal(1, owner.Count);
        Assert.Equal(secondSize, owner.RetainedBytes);
        Assert.InRange(owner.RetainedBytes, 1, maximum);
        var minimumPayload = (long)(second.Times.Count + second.Values.Count) * sizeof(float) +
                             (long)second.SegmentInterpolations.Count * sizeof(int);
        Assert.True(secondSize >= minimumPayload);
        Assert.Same(second, owner.Get(secondCurve, token));
        Assert.NotSame(first, owner.Get(firstCurve, token));
        Assert.Equal(firstSize, owner.RetainedBytes);
    }

    /// <summary>An oversized successful conversion is returned uncached while previously admitted entries survive.</summary>
    [Fact]
    public void OversizedSuccessDoesNotEvictSmallerResult()
    {
        var token = TestContext.Current.CancellationToken;
        var point = Constant(1) with { PlaybackDurationSeconds = 0 };
        var changing = Curve(new SceneGrannyCurve(1, 3, [0, 1], [0, 0, 0, 2, 0, 0]));
        var measuring = new BlendGrannySrtPreparation(0);
        var smallSize = BlendGrannySrtPreparation.RetainedSize(measuring.Get(point, token));
        var largeSize = BlendGrannySrtPreparation.RetainedSize(measuring.Get(changing, token));
        Assert.True(largeSize > smallSize);
        var owner = new BlendGrannySrtPreparation(smallSize);
        var small = owner.Get(point, token);
        var large = owner.Get(changing, token);
        Assert.NotSame(large, owner.Get(changing, token));
        Assert.Same(small, owner.Get(point, token));
        Assert.Equal(1, owner.Count);
        Assert.Equal(smallSize, owner.RetainedBytes);
        Assert.Equal(2f, large.Values[^4]);
    }

    /// <summary>Zero limits disable retention but preserve real conversion; negative limits are invalid.</summary>
    [Fact]
    public void ZeroBudgetsDisableRetentionAndNegativeBudgetsReject()
    {
        var token = TestContext.Current.CancellationToken;
        var curve = Constant(1);
        foreach (var owner in new[]
                     { new BlendGrannySrtPreparation(0), new BlendGrannySrtPreparation(maximumEntries: 0) })
        {
            var first = owner.Get(curve, token);
            var second = owner.Get(curve, token);
            Assert.NotSame(first, second);
            Assert.Equal(first.Values, second.Values);
            Assert.Equal(0, owner.Count);
            Assert.Equal(0, owner.RetainedBytes);
        }

        Assert.Throws<ArgumentOutOfRangeException>(() => new BlendGrannySrtPreparation(-1));
        Assert.Throws<ArgumentOutOfRangeException>(() => new BlendGrannySrtPreparation(maximumEntries: -1));
    }

    /// <summary>The actual writer plan, request and package traversal retain one preparation owner and its certificate.</summary>
    [Fact]
    public async Task PackageRequestKeepsThePlansPreparedResult()
    {
        var token = TestContext.Current.CancellationToken;
        var view = Constant(1);
        var clip = new SceneAnimation("constant", [], matrixTracks: [view.MatrixTrack!], durationSeconds: 1);
        var document = new ModelDocument("granny1", "preparation", [new SceneDefinition("scene", [0])],
            [new SceneNode("node", Matrix4x4.Identity)], [], animations: [clip],
            units: new SceneUnits(1, SceneValueProvenance.Authored), sourceBasis: BlendTestScenes.ZUp);
        using var tree = new BlendTestTree();
        var plan = Assert.IsType<BlendWritePlan>(await BlendTestWriter.PlanAsync(tree, document));
        var owner = plan.Recipe.GrannySrtPreparation;
        Assert.Equal(1, owner.Count);
        var prepared = owner.Get(Assert.Single(BlendAnimationCurves.Enumerate(clip)), token);
        var bytes = owner.RetainedBytes;
        var request = BlenderPackageRequest.FromPlan(plan, plan.Recipe.ImagePacking);
        Assert.Same(owner, request.GrannySrtPreparation);
        var manifest = BlenderPackageWriter.BuildManifest(request, token);
        Assert.Equal(1, manifest.AnimationCount);
        Assert.Same(prepared, request.GrannySrtPreparation.Get(view, token));
        Assert.Equal(bytes, owner.RetainedBytes);
        Assert.Equal(1, owner.Count);
    }

    /// <summary>Creates a cheap native constant whose source identity remains distinct between calls.</summary>
    /// <param name="translation">Authored X translation.</param>
    /// <returns>The actual enumerated typed source channel.</returns>
    private static BlendAnimationCurve Constant(float translation)
    {
        return Curve(new SceneGrannyCurve(0, 3, [0], [translation, 0, 0]));
    }

    /// <summary>Builds real source ownership and a complete one-second playback context.</summary>
    /// <param name="position">Unchanged source translation controls.</param>
    /// <returns>The production enumerator's channel.</returns>
    private static BlendAnimationCurve Curve(SceneGrannyCurve position)
    {
        var source = new SceneGranny1SrtCurve(SceneGrannySrt.Identity, position, null,
            cancellationToken: TestContext.Current.CancellationToken);
        var clip = new SceneAnimation("source", [], matrixTracks: [new SceneMatrixTrack(0, source)],
            durationSeconds: 1);
        return Assert.Single(BlendAnimationCurves.Enumerate(clip));
    }
}
