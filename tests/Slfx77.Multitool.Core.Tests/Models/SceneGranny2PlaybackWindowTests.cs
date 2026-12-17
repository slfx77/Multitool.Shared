// SPDX-License-Identifier: 0BSD

using System.Numerics;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Models.Export;
using Xunit;

namespace Slfx77.Multitool.Core.Tests;

/// <summary>Separates raw Granny 2 source extents, declared playback clocks and actual source-domain admission.</summary>
public sealed class SceneGranny2PlaybackWindowTests
{
    /// <summary>Each independent source family can supply the largest terminal knot without fabricating ordinary metadata.</summary>
    /// <param name="positionStop">The last position knot.</param>
    /// <param name="rotationStop">The last raw quaternion knot.</param>
    /// <param name="scaleStop">The last shared scale-row knot.</param>
    [Theory]
    [InlineData(7f, 3f, 5f)]
    [InlineData(3f, 7f, 5f)]
    [InlineData(3f, 5f, 7f)]
    public void IndependentChannelsContributeTheirTerminalKnots(float positionStop, float rotationStop, float scaleStop)
    {
        var token = TestContext.Current.CancellationToken;
        var position = new SceneGrannyCurve(1, 3, [-2, positionStop], [-2, 0, 0, positionStop, 0, 0]);
        var rotation = new SceneGrannyCurve(2, 4, [0, rotationStop], [0, 0, 0, 1, 0, 0, 0, 1], 100);
        var rows = ScaleRows(0, scaleStop);
        var source = Source(position, rotation, rows);
        var track = new SceneMatrixTrack(0, source);
        var clip = new SceneAnimation("raw extent", [], matrixTracks: [track], durationSeconds: 123);

        Assert.Equal(7d, SceneClockConversion.MatrixSourceExtent(track, token));
        Assert.Equal((7d, false, true), SceneClockConversion.PlaybackWindow(clip, token));
        Assert.Equal(123f, clip.DurationSeconds);
        Assert.Same(source, track.Granny2Srt);
        Assert.Same(position, source.Translation);
        Assert.Same(rotation, source.Rotation);
        Assert.Same(rows[0], source.ScaleRows[0]);
        Assert.Empty(track.Times);
        Assert.Empty(track.Matrices);
        Assert.Equal(0, track.CurveDurationSeconds);
        Assert.Equal(100, rotation.CurveDurationSeconds);
        Assert.Equal(-2, position.Times[0]);
        Assert.Equal(positionStop, position.Times[^1]);
        Assert.Equal(rotationStop, rotation.Times[^1]);
        Assert.Equal(scaleStop, rows[0].Times[^1]);
    }

    /// <summary>
    ///     Singleton knots and absent channels add no playback extent, even when their retained times and durations are
    ///     large.
    /// </summary>
    [Fact]
    public void ConstantAndAbsentSourcesHaveZeroExtent()
    {
        var token = TestContext.Current.CancellationToken;
        var constant = Source(new SceneGrannyCurve(0, 3, [50], [1, 2, 3]),
            new SceneGrannyCurve(2, 4, [60], [0, 0, 0, 1], 100),
            [
                new SceneGrannyCurve(0, 3, [70], [1, 0, 0]),
                new SceneGrannyCurve(0, 3, [70], [0, 1, 0]),
                new SceneGrannyCurve(0, 3, [70], [0, 0, 1])
            ]);
        var constantTrack = new SceneMatrixTrack(0, constant);
        var absentTrack = new SceneMatrixTrack(1, Source());
        Assert.Equal(0d, SceneClockConversion.MatrixSourceExtent(constantTrack, token));
        Assert.Equal(0d, SceneClockConversion.MatrixSourceExtent(absentTrack, token));
        Assert.Equal((0d, false, true), SceneClockConversion.PlaybackWindow(
            new SceneAnimation("constants", [], matrixTracks: [constantTrack, absentTrack], durationSeconds: 120),
            token));
        Assert.Equal((0d, false, true), SceneClockConversion.PlaybackWindow(
            new SceneAnimation("empty", [], durationSeconds: 120), token));
        var window = Assert.Single(SceneGranny2SourceWindows.Partition(constant, null, null, 0, 10, 1, token));
        Assert.Equal(0, window.SourceStartSeconds);
        Assert.Equal(10, window.SourceStopSeconds);
        Assert.Empty(constantTrack.Times);
        Assert.Equal(0, constantTrack.CurveDurationSeconds);
    }

    /// <summary>
    ///     Track and then clip clocks own playback windows while the raw source candidate and authored duration stay
    ///     independent.
    /// </summary>
    [Fact]
    public void ExplicitClocksOverrideRawExtentsAndAuthoredDuration()
    {
        var token = TestContext.Current.CancellationToken;
        var source = Source(new SceneGrannyCurve(1, 3, [0, 7], [0, 0, 0, 7, 0, 0]));
        var trackClock = new SceneAnimationClock(2, 0, 0, 4, SceneAnimationCycle.Loop);
        var track = new SceneMatrixTrack(0, source, trackClock);
        Assert.Equal(7d, SceneClockConversion.MatrixSourceExtent(track, token));
        Assert.Equal((2d, true, true), SceneClockConversion.PlaybackWindow(
            new SceneAnimation("track clock", [], matrixTracks: [track], durationSeconds: 90), token));
        var clipClock = new SceneAnimationClock(2, 0, 0, 3, SceneAnimationCycle.Clamp);
        var clip = new SceneAnimation("clip clock", [], matrixTracks: [track], durationSeconds: 90, clock: clipClock);
        Assert.Equal((1.5d, false, true), SceneClockConversion.PlaybackWindow(clip, token));
        var windows = SceneGranny2SourceWindows.Partition(source, clipClock, trackClock, 0, 1.5f, 8, token);
        Assert.Equal(0, windows[0].OutputStartSeconds);
        Assert.Equal(1.5f, windows[^1].OutputStopSeconds);
        Assert.Equal(trackClock.Map(clipClock.Map(1.5f)), windows[^1].SourceStopSeconds);
        Assert.Same(trackClock, track.Clock);
        Assert.Same(clipClock, clip.Clock);
        Assert.Equal(90f, clip.DurationSeconds);
        Assert.Empty(track.Times);
        Assert.Equal(0, track.CurveDurationSeconds);
    }

    /// <summary>
    ///     A candidate terminal extent supplies neither a held prefix nor a held suffix for another raw channel's shorter
    ///     domain.
    /// </summary>
    [Fact]
    public void CandidateExtentDoesNotAdmitOutsideChannelDomains()
    {
        var token = TestContext.Current.CancellationToken;
        var source = Source(new SceneGrannyCurve(1, 3, [2, 7], [2, 0, 0, 7, 0, 0]),
            new SceneGrannyCurve(0, 4, [0, 5], [0, 0, 0, 1, 0, 0, 0, 1]));
        var track = new SceneMatrixTrack(0, source);
        var candidate =
            SceneClockConversion.PlaybackWindow(new SceneAnimation("candidate", [], matrixTracks: [track]), token);
        Assert.Equal((7d, false, true), candidate);
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            SceneGranny2SourceWindows.Partition(source, null, null, 0, (float)candidate.Seconds, 8, token));
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            SceneGranny2SourceWindows.Partition(source, null, null, 2, (float)candidate.Seconds, 8, token));
        var admitted = Assert.Single(SceneGranny2SourceWindows.Partition(source, null, null, 2, 5, 1, token));
        Assert.Equal(2, admitted.SourceMinimumSeconds);
        Assert.Equal(5, admitted.SourceMaximumSeconds);
        Assert.Equal(2, source.SampleFrame(2, token).Transform.Translation.X);
        Assert.Equal(5, source.SampleFrame(5, token).Transform.Translation.X);

        var clock = new SceneAnimationClock(1, 2, 2, 5, SceneAnimationCycle.Clamp);
        var clocked = new SceneMatrixTrack(0, source, clock);
        Assert.Equal((3d, false, true), SceneClockConversion.PlaybackWindow(
            new SceneAnimation("authored domain", [], matrixTracks: [clocked]), token));
        var mapped = Assert.Single(SceneGranny2SourceWindows.Partition(source, null, clock, 0, 3, 1, token));
        Assert.Equal(2, mapped.SourceStartSeconds);
        Assert.Equal(5, mapped.SourceStopSeconds);
        Assert.Equal(7d, SceneClockConversion.MatrixSourceExtent(clocked, token));
    }

    /// <summary>
    ///     Ordinary keys, ordinary quadratic duration and the earlier typed source retain their existing contributions
    ///     beside raw Granny 2.
    /// </summary>
    [Fact]
    public void MixedMatrixPoliciesRetainExistingExtents()
    {
        var token = TestContext.Current.CancellationToken;
        var raw = new SceneMatrixTrack(0, Source(new SceneGrannyCurve(0, 3, [0, 7], [0, 0, 0, 0, 0, 0])));
        var ordinary = new SceneMatrixTrack(1, [0, 9], [Matrix4x4.Identity, Matrix4x4.Identity],
            SceneMatrixInterpolation.LinearClamped);
        var quadratic = new SceneMatrixTrack(2, [0, 1, 2], [Matrix4x4.Identity, Matrix4x4.Identity, Matrix4x4.Identity],
            SceneMatrixInterpolation.QuadraticGranny2, 12);
        var priorSource = new SceneGranny1SrtCurve(SceneGrannySrt.Identity,
            new SceneGrannyCurve(1, 3, [-2, 4], [-2, 0, 0, 4, 0, 0]), null, cancellationToken: token);
        var prior = new SceneMatrixTrack(3, priorSource);
        Assert.Equal(7d, SceneClockConversion.MatrixSourceExtent(raw, token));
        Assert.Equal(9d, SceneClockConversion.MatrixSourceExtent(ordinary, token));
        Assert.Equal(12d, SceneClockConversion.MatrixSourceExtent(quadratic, token));
        Assert.Equal(4d, SceneClockConversion.MatrixSourceExtent(prior, token));
        Assert.Equal((9d, false, true), SceneClockConversion.PlaybackWindow(
            new SceneAnimation("mixed", [], matrixTracks: [raw, ordinary, prior], durationSeconds: 1), token));
        Assert.Equal((12d, false, true), SceneClockConversion.PlaybackWindow(
            new SceneAnimation("quadratic", [], matrixTracks: [raw, ordinary, quadratic, prior], durationSeconds: 1),
            token));
        Assert.Equal(3, quadratic.Times.Count);
        Assert.Equal(12, quadratic.CurveDurationSeconds);
        Assert.Empty(raw.Times);
        Assert.Equal(0, raw.CurveDurationSeconds);
    }

    /// <summary>A newly recognized unclocked raw extent participates in the existing common-period search.</summary>
    [Fact]
    public void RawExtentExtendsTheExistingRepeatingWindow()
    {
        var token = TestContext.Current.CancellationToken;
        var raw = new SceneMatrixTrack(0, Source(new SceneGrannyCurve(1, 3, [0, 2.5f], [0, 0, 0, 2.5f, 0, 0])));
        var loop = new SceneAnimationClock(1, 0, 0, .75f, SceneAnimationCycle.Loop);
        var ordinary = new SceneTransformTrack(1, SceneTransformProperty.Translation, [0, .75f], [0, 0, 0, 1, 0, 0],
            clock: loop);
        Assert.Equal((.75d, true, true), SceneClockConversion.PlaybackWindow(
            new SceneAnimation("loop", [], transformTracks: [ordinary]), token));
        Assert.Equal((3d, true, true), SceneClockConversion.PlaybackWindow(
            new SceneAnimation("raw plus loop", [], transformTracks: [ordinary], matrixTracks: [raw]), token));
        Assert.Equal(2.5d, SceneClockConversion.MatrixSourceExtent(raw, token));
    }

    /// <summary>Null and canceled extent requests fail before publication and leave the immutable raw source reusable.</summary>
    [Fact]
    public void NullAndCanceledRequestsRemainExplicit()
    {
        var token = TestContext.Current.CancellationToken;
        var source = Source(new SceneGrannyCurve(1, 3, [0, 2], [0, 0, 0, 2, 0, 0]));
        var track = new SceneMatrixTrack(0, source);
        var clip = new SceneAnimation("cancellation", [], matrixTracks: [track]);
        Assert.Throws<ArgumentNullException>(() => SceneClockConversion.MatrixSourceExtent(null!, token));
        Assert.Throws<ArgumentNullException>(() => SceneClockConversion.PlaybackWindow(null!, token));
        var canceled = new CancellationToken(true);
        Assert.Equal(canceled, Assert.Throws<OperationCanceledException>(() =>
            SceneClockConversion.MatrixSourceExtent(track, canceled)).CancellationToken);
        Assert.Equal(canceled, Assert.Throws<OperationCanceledException>(() =>
            SceneClockConversion.PlaybackWindow(clip, canceled)).CancellationToken);
        Assert.Equal(2d, SceneClockConversion.MatrixSourceExtent(track, token));
        Assert.Equal((2d, false, true), SceneClockConversion.PlaybackWindow(clip, token));
        Assert.Same(source, track.Granny2Srt);
        Assert.Empty(track.Times);
        Assert.Equal(0, track.CurveDurationSeconds);
    }

    /// <summary>Creates an immutable native source with explicit arithmetic and independently authored channel domains.</summary>
    /// <param name="position">Optional raw position controls.</param>
    /// <param name="rotation">Optional raw quaternion controls.</param>
    /// <param name="rows">Optional three shared-domain scale rows.</param>
    /// <returns>A source suitable for clock-domain checks without fabricated matrix keys.</returns>
    private static SceneGranny2SrtCurve Source(SceneGrannyCurve? position = null, SceneGrannyCurve? rotation = null,
        SceneGrannyCurve[]? rows = null)
    {
        return new SceneGranny2SrtCurve(SceneGrannySrt.Identity, position, rotation, rows, SceneGranny2Precision.Pc24,
            SceneGranny2Precision.Pc24,
            TestContext.Current.CancellationToken);
    }

    /// <summary>Creates constant-valued but multicontrol scale rows whose original domain still contributes an extent.</summary>
    /// <param name="start">The common first knot.</param>
    /// <param name="stop">The common final knot.</param>
    /// <returns>Three original identity scale rows with shared knots and degree.</returns>
    private static SceneGrannyCurve[] ScaleRows(float start, float stop)
    {
        return
        [
            new(0, 3, [start, stop], [1, 0, 0, 1, 0, 0]),
            new(0, 3, [start, stop], [0, 1, 0, 0, 1, 0]),
            new(0, 3, [start, stop], [0, 0, 1, 0, 0, 1])
        ];
    }
}
