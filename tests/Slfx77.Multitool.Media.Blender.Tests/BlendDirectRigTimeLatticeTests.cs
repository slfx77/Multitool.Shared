// SPDX-License-Identifier: 0BSD

using System.Numerics;
using Slfx77.Multitool.Core.Models;
using Xunit;

namespace Slfx77.Multitool.Media.Blender.Tests;

/// <summary>Checks bounded editable time conversion through the original direct-candidate and surface owners.</summary>
public sealed class BlendDirectRigTimeLatticeTests
{
    private static readonly float[] SourceTimes = [0, .0016666668234393f, .06414063274860382f, 4];

    /// <summary>The real initial Reporter knot pattern needs no native enumeration after exact-affine construction.</summary>
    [Fact]
    public void UnaffordableReporterClockBecomesAffineWithoutChangingValueControls()
    {
        var token = TestContext.Current.CancellationToken;
        var original = Prepare();
        Assert.False(BlendDirectRigClockBounds.HasAffordableClocks(original, token));
        var result = original.WithAffordableClocks(token);
        Assert.NotSame(original, result);
        Assert.Same(original.Source, result.Source);
        Assert.Same(original.Rests[0], result.Rests[0]);
        Assert.Same(original.Rigs[0].ActualRest, result.Rigs[0].ActualRest);
        Assert.NotEmpty(original.Rigs[0].ConversionTracks);
        Assert.Empty(result.Rigs[0].ConversionTracks);
        Assert.True(BlendDirectRigClockBounds.HasAffordableClocks(result, token));
        var oldAction = Assert.Single(original.Rigs[0].Actions);
        var action = Assert.Single(result.Rigs[0].Actions);
        Assert.Equal(oldAction.DurationSeconds, action.DurationSeconds);
        Assert.Equal(oldAction.SourceMatrixTracks, action.SourceMatrixTracks);
        Assert.InRange(action.FrameLatticeStep, double.Epsilon, Math.ScaleB(3, -17));
        Assert.InRange(action.MaximumKeyTimeShiftSeconds, double.Epsilon, 3.58e-7);
        var oldChannel = Assert.Single(oldAction.Channels);
        var channel = Assert.Single(action.Channels);
        Assert.Equal(SourceTimes, oldChannel.Times);
        Assert.Equal(oldChannel.Times.Count, channel.Times.Count);
        Assert.Same(oldChannel.Values, channel.Values);
        Assert.Same(oldChannel.HandleLeftValues, channel.HandleLeftValues);
        Assert.Same(oldChannel.HandleRightValues, channel.HandleRightValues);
        Assert.Equal(oldChannel.SegmentInterpolations, channel.SegmentInterpolations);
        Assert.Equal(0, channel.Times[0]);
        Assert.Equal(3.999999761581421f, channel.Times[^1]);
        var evaluator = new BlendDirectRigCurveEvaluator(channel, action.DurationSeconds, token);
        for (var segment = 0; segment < evaluator.Modes.Length; segment++)
        {
            Assert.True(BlendDirectRigAffineTime.TryEnclose(evaluator.Frames[segment], evaluator.RightFrames[segment],
                evaluator.LeftFrames[segment + 1], evaluator.Frames[segment + 1],
                evaluator.Frames[segment], evaluator.Frames[segment + 1], out _));
        }
    }

    /// <summary>The last key may move inward, but native constant extrapolation covers the unchanged authored end.</summary>
    [Fact]
    public void CompleteClipIncludesTheFinalHeldTailAndOriginalKnotWindows()
    {
        var token = TestContext.Current.CancellationToken;
        var result = Prepare().WithAffordableClocks(token);
        var action = result.Rigs[0].Actions[0];
        var channel = Assert.Single(action.Channels);
        var curve = new BlendDirectRigCurveEvaluator(channel, action.DurationSeconds, token);
        var tail = curve.Enclose(channel.Times[^1], 4, token);
        Assert.True(tail.IsBounded);
        Assert.False(tail.IncludesBezierFailureZero);
        for (var lane = 0; lane < channel.Width; lane++)
        {
            Assert.Equal(channel.Values[(channel.Times.Count - 1) * channel.Width + lane], tail.Components[lane].Low);
            Assert.Equal(tail.Components[lane].Low, tail.Components[lane].High);
        }
        foreach (var knot in SourceTimes)
        {
            var start = Math.Max(0, knot - .00001f);
            var stop = Math.Min(4, knot + .00001f);
            var range = curve.Enclose(start, stop, token);
            Assert.True(range.IsBounded);
            Assert.False(range.IncludesBezierFailureZero);
            Assert.False(range.UsesWholeBezierSegments);
        }
    }

    /// <summary>All original vertices and normals still pass the ordinary complete-clip gate for small curved motion.</summary>
    [Fact]
    public async Task RetimedCandidateIsCheckedAgainstTheUnchangedOriginalSource()
    {
        var token = TestContext.Current.CancellationToken;
        var original = Prepare();
        var result = original.WithAffordableClocks(token);
        var phases = await BlendDirectRigSurface.AnalyzeAsync(result, token);
        Assert.Equal(2, phases.Count);
        Assert.Null(phases[0].AnimationIndex);
        Assert.Equal(0, phases[1].AnimationIndex);
        Assert.All(phases, static phase =>
        {
            Assert.Equal(4, phase.VertexCount);
            Assert.InRange(phase.MaximumPositionError, 0, BlendFidelityBounds.PositionMaximumMeters);
            Assert.InRange(phase.MaximumNormalErrorDegrees, 0, BlendFidelityBounds.AngleMaximumDegrees);
        });
        Assert.Equal(SourceTimes, result.Source.Animations[0].MatrixTracks[0].Granny2Srt!.Translation!.Times);
    }

    /// <summary>Time eligibility never licenses physically large source error or substitutes shifted source sampling.</summary>
    [Fact]
    public void FastMotionStillRefusesTheOriginalPhysicalLimit()
    {
        var token = TestContext.Current.CancellationToken;
        var result = Prepare(amplitude: 1000000).WithAffordableClocks(token);
        Assert.True(result.Rigs[0].Actions[0].FrameLatticeStep > 0);
        var surface = new BlendDirectRigSurface(result, static _ => { }, null, token);
        var error = Assert.Throws<NotSupportedException>(() => surface.TryMeasure(0, SourceTimes[1], SourceTimes[1], token));
        Assert.Contains("position bound", error.Message, StringComparison.Ordinal);
    }

    /// <summary>Existing affordable curves and event-linked source timing retain their unchanged candidate.</summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void AffordableOrEventBearingClipsStayUnchanged(bool events)
    {
        var token = TestContext.Current.CancellationToken;
        var original = events ? Prepare(events: true) : BlendDirectRigDestinationFixture.Prepare();
        Assert.Same(original, original.WithAffordableClocks(token));
    }

    /// <summary>Collisions, native minimum-handle changes and discontinuous key ownership retain the old route.</summary>
    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    public void UnrepresentableOrDiscontinuousTimingIsNotRewritten(int failure)
    {
        var token = TestContext.Current.CancellationToken;
        var rig = Prepare().Rigs[0];
        var action = rig.Actions[0];
        var channel = action.Channels[0];
        var changed = failure switch
        {
            0 => channel with { Times = [0, float.Epsilon, .06414063274860382f, 4] },
            1 => channel with { Times = [0, .00001f, .06414063274860382f, 4] },
            _ => channel with { SegmentInterpolations = ["CONSTANT", "BEZIER", "BEZIER"] }
        };
        Assert.False(BlendDirectRigTimeLattice.TryCreate([rig with
        {
            Actions = [action with { Channels = [changed] }]
        }], token, out var result));
        Assert.Empty(result);
    }

    /// <summary>Cancellation cannot publish an alternate candidate or mutate the original key times.</summary>
    [Fact]
    public void CancellationLeavesTheOriginalCandidateIntact()
    {
        var original = Prepare();
        var canceled = new CancellationToken(true);
        Assert.Equal(canceled, Assert.Throws<OperationCanceledException>(() =>
            original.WithAffordableClocks(canceled)).CancellationToken);
        Assert.Equal(SourceTimes, original.Rigs[0].Actions[0].Channels[0].Times);
    }

    private static BlendDirectRigSet Prepare(float amplitude = .0001f, bool events = false)
    {
        var token = TestContext.Current.CancellationToken;
        var joint = new SceneNode("joint", new SceneGranny2Frame(SceneGrannySrt.Identity,
            SceneGranny2TransformComponents.None, SceneGranny2Precision.Pc24));
        var lanes = SceneSkinInfluences.FromGranny2FourWeightSse(new int[16],
            [255, 0, 0, 0, 255, 0, 0, 0, 255, 0, 0, 0, 255, 0, 0, 0]);
        var motion = new SceneGrannyCurve(2, 3, SourceTimes,
            [0, 0, 0, amplitude, 0, 0, -amplitude, 0, 0, 0, 0, 0], curveDurationSeconds: 4);
        var track = new SceneGranny2SrtCurve(SceneGrannySrt.Identity, motion, null, null,
            SceneGranny2Precision.Pc24, SceneGranny2Precision.Pc24);
        var source = new ModelDocument("granny2", "bounded time conversion", [new SceneDefinition("scene", [0, 1])],
            [joint, new SceneNode("mesh", Matrix4x4.Identity, meshIndex: 0, skinIndex: 0)],
            [new SceneMesh("quad", [BlendTestScenes.Quad(faces: false, skinInfluences: lanes)])],
            skins: [new SceneSkin("skin", [0], [Matrix4x4.Identity], 0)],
            animations: [new SceneAnimation("curved", [], matrixTracks: [new SceneMatrixTrack(0, track)],
                durationSeconds: 4, events: events ? [new SceneAnimationEvent(SourceTimes[1], "marker")] : [])],
            sourceBasis: BlendTestScenes.ZUp, units: new SceneUnits(1, SceneValueProvenance.Authored));
        var rest = new BlendDirectRigRest([null], [1], [Matrix4x4.Identity], [Matrix4x4.Identity], Matrix4x4.Identity)
        {
            NativeParenting = new BlendDirectRigNativeRest([Matrix4x4.Identity], [1])
        };
        return Assert.IsType<BlendDirectRigSet>(BlendDirectRigSet.TryCreate(source, 1, [rest], token));
    }
}
