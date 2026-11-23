// SPDX-License-Identifier: 0BSD

using System.Numerics;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Models.Export;
using Xunit;

namespace Slfx77.Multitool.Media.Blender.Tests;

/// <summary>Checks source-knot chord construction and the same fallback selector used by the public writer.</summary>
public sealed class BlendDirectRigLinearChordsTests
{
    private static readonly float[] Times = [0, .0016666668234393f, .06414063274860382f, 4];

    /// <summary>Original source knots and values survive; additional linear keys approximate the complete quadratic.</summary>
    [Fact]
    public void QuadraticsRetainOriginalKnotsAndNativeSourceSamples()
    {
        var token = TestContext.Current.CancellationToken;
        var source = new SceneGrannyCurve(2, 3, [0, .5f, 1], [0, 0, 0, 1, 0, 0, 0, 0, 0], curveDurationSeconds: 1);
        var original = BlendDirectRigChannelCurves.Create(0, "location", source, 1, SceneGranny2Precision.Pc24,
            false, static values => values.ToArray(), token);
        var chord = BlendDirectRigChannelCurves.Create(0, "location", source, 1, SceneGranny2Precision.Pc24,
            false, static values => values.ToArray(), true, token);
        Assert.True(chord.UsesLinearChords);
        Assert.True(chord.Times.Count > original.Times.Count);
        Assert.All(chord.SegmentInterpolations, static mode => Assert.Equal("LINEAR", mode));
        Assert.InRange(chord.MaximumLinearChordDeviation, double.Epsilon, 1e-6);
        for (var key = 0; key < original.Times.Count; key++)
        {
            var index = chord.Times.ToList().IndexOf(original.Times[key]);
            Assert.True(index >= 0);
            Assert.Equal(original.Values.Skip(key * 3).Take(3), chord.Values.Skip(index * 3).Take(3));
        }
        var evaluator = new BlendDirectRigCurveEvaluator(chord, 1, token);
        Span<float> expected = stackalloc float[3];
        Span<float> actual = stackalloc float[3];
        for (var sample = 0; sample <= 128; sample++)
        {
            var time = sample / 128f;
            SceneGranny2NumericSampler.Sample(source, time, SceneGranny2Precision.Pc24, expected, token);
            evaluator.Evaluate(time * BlendDirectRigCurveEvaluator.FramesPerSecond, actual);
            Assert.InRange(Math.Abs(actual[0] - expected[0]), 0, 2e-6f);
        }
    }

    /// <summary>Scalar construction keeps the source quaternion amplitude instead of normalizing editable controls.</summary>
    [Fact]
    public void RawQuaternionAmplitudeIsRetained()
    {
        var source = new SceneGrannyCurve(2, 4, [0, .5f, 1], [0, 0, 0, 2, .2f, 0, 0, 2, 0, 0, 0, 2], curveDurationSeconds: 1);
        var result = BlendDirectRigChannelCurves.Create(0, "rotation_quaternion", source, 1,
            SceneGranny2Precision.Pc24, true, static values => [values[3], values[0], values[1], values[2]],
            true, TestContext.Current.CancellationToken);
        Assert.All(Enumerable.Range(0, result.Times.Count), key => Assert.Equal(2f, result.Values[key * 4]));
    }

    /// <summary>A small explicit test budget refuses atomically, without altering original controls.</summary>
    [Fact]
    public void BoundedConstructionAndCancellationLeaveSourceUntouched()
    {
        var source = new SceneGrannyCurve(2, 3, [0, .5f, 1], [0, 0, 0, 1, 0, 0, 0, 0, 0], curveDurationSeconds: 1);
        var before = source.ControlPoints.ToArray();
        Assert.Throws<BlendDirectRigRefusalException>(() => BlendDirectRigLinearChords.Create(0, "location",
            source, 1, SceneGranny2Precision.Pc24, false, static values => values.ToArray(), 3,
            TestContext.Current.CancellationToken));
        var canceled = new CancellationToken(true);
        Assert.Equal(canceled, Assert.Throws<OperationCanceledException>(() =>
            BlendDirectRigLinearChords.Create(0, "location", source, 1, SceneGranny2Precision.Pc24,
                false, static values => values.ToArray(), canceled)).CancellationToken);
        Assert.Equal(before, source.ControlPoints);
    }

    /// <summary>A budget-limited clock retains clip/track/rest/source identity, sparse defaults and exact authored times.</summary>
    [Fact]
    public void CandidateRetainsIdentityAndSparseDefaults()
    {
        var token = TestContext.Current.CancellationToken;
        var source = Prepare();
        Assert.False(BlendDirectRigClockBounds.HasAffordableClocks(source, token));
        var result = source.WithLinearChords(token);
        Assert.NotSame(source, result);
        Assert.Same(source.Source, result.Source);
        Assert.Same(source.Rests[0], result.Rests[0]);
        Assert.Equal(source.Rigs[0].RestLocal[0].Location, result.Rigs[0].RestLocal[0].Location);
        Assert.Equal(source.Rigs[0].RestLocal[0].RotationQuaternion, result.Rigs[0].RestLocal[0].RotationQuaternion);
        Assert.Equal(source.Rigs[0].RestLocal[0].Scale, result.Rigs[0].RestLocal[0].Scale);
        var action = Assert.Single(result.Rigs[0].Actions);
        Assert.Equal(source.Rigs[0].Actions[0].Name, action.Name);
        Assert.Equal(4, action.DurationSeconds);
        Assert.Equal(source.Rigs[0].Actions[0].SourceMatrixTracks, action.SourceMatrixTracks);
        var channel = Assert.Single(action.Channels);
        Assert.Equal("location", channel.Property);
        Assert.All(Times, time => Assert.Contains(time, channel.Times));
        Assert.Empty(result.Rigs[0].ConversionTracks);
        Assert.True(BlendDirectRigClockBounds.HasAffordableClocks(result, token));
    }

    /// <summary>An already affordable editable candidate is never replaced by approximation.</summary>
    [Fact]
    public async Task AffordableCandidateUsesExistingRouteOnce()
    {
        var original = BlendDirectRigDestinationFixture.Prepare();
        var calls = 0;
        var selected = await BlendDirectRigPreparation.PrepareCandidatesAsync(original, true, (candidate, _) =>
        {
            calls++;
            return Task.FromResult(candidate);
        }, TestContext.Current.CancellationToken);
        Assert.Same(original, selected);
        Assert.Equal(1, calls);
    }

    /// <summary>The constructed channels pass the ordinary complete source/runtime surface check on a real skinned quad.</summary>
    [Fact]
    public async Task ChordsUseTheExistingCompleteGeometryComparison()
    {
        var token = TestContext.Current.CancellationToken;
        var result = Prepare().WithLinearChords(token);
        var phases = await BlendDirectRigSurface.AnalyzeAsync(result, token);
        Assert.Equal(2, phases.Count);
        Assert.All(phases, static phase =>
        {
            Assert.Equal(4, phase.VertexCount);
            Assert.InRange(phase.MaximumPositionError, 0, BlendFidelityBounds.PositionMaximumMeters);
            Assert.InRange(phase.MaximumNormalErrorDegrees, 0, BlendFidelityBounds.AngleMaximumDegrees);
        });
    }

    /// <summary>Separate candidate proofs charge the caller's same cumulative query allowance.</summary>
    [Fact]
    public async Task CandidateAttemptsDoNotResetTheSharedQueryAllowance()
    {
        var token = TestContext.Current.CancellationToken;
        var candidate = Prepare().WithLinearChords(token);
        var remaining = 3;
        void Charge(int count)
        {
            if (count > remaining)
            {
                throw SceneBoundResourceFailure.Create("shared test query allowance");
            }
            remaining -= count;
        }
        Assert.Equal(2, (await BlendDirectRigSurface.AnalyzeAsync(candidate, null, null, Charge, token)).Count);
        var failure = await Assert.ThrowsAsync<NotSupportedException>(() =>
            BlendDirectRigSurface.AnalyzeAsync(candidate, null, null, Charge, token));
        Assert.True(SceneBoundResourceFailure.IsResourceFailure(failure));
        Assert.Equal(0, remaining);
    }

    /// <summary>Tries the original key count first; an ordinary refusal can still use subdivided curves.</summary>
    [Fact]
    public async Task OriginalKeyCountPrecedesSubdividedFallback()
    {
        var original = Prepare();
        var token = TestContext.Current.CancellationToken;
        var calls = 0;
        var selected = await BlendDirectRigPreparation.PrepareCandidatesAsync(original, true, (candidate, received) =>
        {
            Assert.Equal(token, received);
            if (++calls == 1)
            {
                Assert.True(candidate.Rigs[0].Actions[0].FrameLatticeStep > 0);
                Assert.Equal(original.Rigs[0].Actions[0].Channels[0].Times.Count,
                    candidate.Rigs[0].Actions[0].Channels[0].Times.Count);
                throw new NotSupportedException("ordinary geometry refusal");
            }
            return Task.FromResult(candidate);
        }, token);
        Assert.Equal(2, calls);
        Assert.True(selected.Rigs[0].Actions[0].Channels[0].UsesLinearChords);
        Assert.Same(original.Source, selected.Source);
    }

    /// <summary>Resource failure, invalid output and caller cancellation never restart proof on a second candidate.</summary>
    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    public async Task TerminalFailuresAreNotRetried(int failure)
    {
        var calls = 0;
        using var cancellation = new CancellationTokenSource();
        Exception expected = failure switch
        {
            0 => SceneBoundResourceFailure.Create("aggregate work"),
            1 => new InvalidDataException("native output"),
            _ => new OperationCanceledException(cancellation.Token)
        };
        var actual = await Record.ExceptionAsync(() => BlendDirectRigPreparation.PrepareCandidatesAsync<int>(
            Prepare(), true, (_, _) =>
            {
                calls++;
                throw expected;
            }, cancellation.Token));
        Assert.Same(expected, actual);
        Assert.Equal(1, calls);
    }

    private static BlendDirectRigSet Prepare()
    {
        var position = new SceneGrannyCurve(2, 3, Times,
            [0, 0, 0, .0001f, 0, 0, -.0001f, 0, 0, 0, 0, 0], curveDurationSeconds: 4);
        var motion = new SceneGranny2SrtCurve(SceneGrannySrt.Identity, position, null, null,
            SceneGranny2Precision.Pc24, SceneGranny2Precision.Pc24);
        var lanes = SceneSkinInfluences.FromGranny2FourWeightSse(new int[16],
            [255, 0, 0, 0, 255, 0, 0, 0, 255, 0, 0, 0, 255, 0, 0, 0]);
        var source = new ModelDocument("granny2", "source chords", [new SceneDefinition("scene", [0, 1])],
            [new SceneNode("joint", new SceneGranny2Frame(SceneGrannySrt.Identity,
                SceneGranny2TransformComponents.None, SceneGranny2Precision.Pc24)),
                new SceneNode("mesh", Matrix4x4.Identity, meshIndex: 0, skinIndex: 0)],
            [new SceneMesh("quad", [BlendTestScenes.Quad(faces: false, skinInfluences: lanes)])],
            skins: [new SceneSkin("skin", [0], [Matrix4x4.Identity], 0)],
            animations: [new SceneAnimation("original name", [], matrixTracks: [new SceneMatrixTrack(0, motion)],
                durationSeconds: 4)], sourceBasis: BlendTestScenes.ZUp,
            units: new SceneUnits(1, SceneValueProvenance.Authored));
        var rest = new BlendDirectRigRest([null], [1], [Matrix4x4.Identity], [Matrix4x4.Identity], Matrix4x4.Identity)
        {
            NativeParenting = new BlendDirectRigNativeRest([Matrix4x4.Identity], [1])
        };
        return Assert.IsType<BlendDirectRigSet>(BlendDirectRigSet.TryCreate(source, 1, [rest], TestContext.Current.CancellationToken));
    }
}
