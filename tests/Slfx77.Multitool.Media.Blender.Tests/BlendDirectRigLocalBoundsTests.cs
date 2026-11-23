// SPDX-License-Identifier: 0BSD

using System.Numerics;
using Slfx77.Multitool.Core.Models;
using Xunit;

namespace Slfx77.Multitool.Media.Blender.Tests;

/// <summary>Checks local native TRS window ownership, nonstatic ranges and honest normalization refusal.</summary>
public sealed class BlendDirectRigLocalBoundsTests
{
    private static readonly BlendDirectRigPose Identity = new([0, 0, 0], [1, 0, 0, 0], [1, 1, 1]);

    /// <summary>Linear quaternion, location and signed-scale channels produce narrower local images on subwindows.</summary>
    [Fact]
    public void NonstaticLocalWindowRetainsAllThreePoseProperties()
    {
        var evaluator = Evaluator(Identity,
            Channel("location", [0, 1], [0, 2, 0, 10, -2, 4], ["LINEAR"]),
            Channel("rotation_quaternion", [0, 1], [2, 0, 0, 0, 2, 0, 0, 2], ["LINEAR"]),
            Channel("scale", [0, 1], [-2, 3, 1, -1, 4, 2], ["LINEAR"]));
        var token = TestContext.Current.CancellationToken;
        var local = BlendDirectRigLocalBounds.Enclose(evaluator, 0, .2f, .4f, token);
        var entire = BlendDirectRigLocalBounds.Enclose(evaluator, 0, 0, 1, token);
        Assert.Same(evaluator, local.Evaluator);
        Assert.Equal(0, local.SourceClip);
        Assert.Equal(.2f, local.StartSeconds);
        Assert.Equal(.4f, local.StopSeconds);
        Assert.Single(local.Matrices);
        Assert.True(Width(local.Matrices[0], 12) < Width(entire.Matrices[0], 12));
        Assert.True(Width(local.Matrices[0], 1) < Width(entire.Matrices[0], 1));
        foreach (var time in new[] { .2f, .3f, .4f })
        {
            float[] pose = [10 * time, 2 - 4 * time, 4 * time, 2, 0, 0, 2 * time, -2 + time, 3 + time, 1 + time];
            Contains(local.Matrices[0], BlendDirectRigPoseEvaluation.Compose(pose));
        }
        AssertAffine(local.Matrices[0]);
    }

    /// <summary>A held nonzero scalar keeps a varying Bezier quaternion normalizable even with uncertain vector roots.</summary>
    [Fact]
    public void SourceShapedBezierKeepsItsWholeSegmentAndFailureUncertainty()
    {
        var rotation = Channel("rotation_quaternion", [0, 1], [2, 0, 0, 0, 2, 0, 0, 1], ["BEZIER"]) with
        {
            HandleLeftTimes = [0, 2f / 3],
            HandleRightTimes = [1f / 3, 1],
            HandleLeftValues = [2, 0, 0, 0, 2, 0, 0, 2f / 3],
            HandleRightValues = [2, 0, 0, 1f / 3, 2, 0, 0, 1]
        };
        var evaluator = Evaluator(Identity, rotation);
        var local = BlendDirectRigLocalBounds.Enclose(evaluator, 0, .49f, .51f, TestContext.Current.CancellationToken);
        // The scalar component's exact flat branch has no root failure. The nonflat Z lane can
        // still select the native zero result, and its success range retains the entire segment.
        Contains(local.Matrices[0], Matrix4x4.Identity);
        Contains(local.Matrices[0], BlendDirectRigPoseEvaluation.Compose([0, 0, 0, 2, 0, 0, 1, 1, 1, 1]));
        Assert.True(Width(local.Matrices[0], 1) > .7);
    }

    /// <summary>Independent failure-zero component ranges cannot establish a whole-window quaternion divisor.</summary>
    [Fact]
    public void UncertainZeroQuaternionDomainIsExplicitlyRefused()
    {
        var rotation = Channel("rotation_quaternion", [0, 1], [1, 0, 0, 0, 2, 0, 0, 1], ["BEZIER"]);
        var evaluator = Evaluator(Identity, rotation);
        var error = Assert.Throws<NotSupportedException>(() =>
            BlendDirectRigLocalBounds.Enclose(evaluator, 0, .25f, .75f, TestContext.Current.CancellationToken));
        Assert.Contains("joint 0", error.Message, StringComparison.Ordinal);
        Assert.Contains("squared-length floor", error.Message, StringComparison.Ordinal);
        Assert.NotNull(error.InnerException);
    }

    /// <summary>An exactly zero raw quaternion follows the native half-turn branch and keeps signed scale and location.</summary>
    [Fact]
    public void ExactZeroRestQuaternionUsesNativeHalfTurn()
    {
        var evaluator = Evaluator(new BlendDirectRigPose([3, -2, 1], [0, 0, 0, 0], [-2, 3, 4]));
        var local = BlendDirectRigLocalBounds.EncloseRest(evaluator, TestContext.Current.CancellationToken);
        var expected = Matrix4x4.CreateScale(-2, -3, -4) * Matrix4x4.CreateTranslation(3, -2, 1);
        Contains(local.Matrices[0], expected);
        Assert.InRange(Width(local.Matrices[0], 0), 0, .00001);
        AssertAffine(local.Matrices[0]);
    }

    /// <summary>True rest is copied at preparation and remains distinct from an action's first key and previous samples.</summary>
    [Fact]
    public void TrueRestAndMissingClipPropertiesRetainCopiedSeed()
    {
        float[] location = [3, -2, 1];
        var pose = new BlendDirectRigPose(location, [2, 0, 0, 0], [-2, 3, 1]);
        var moving = new BlendDirectRigAction(0, "moving", 1, [],
            [Channel("location", [0, 1], [100, 0, 0, 200, 0, 0], ["LINEAR"])]);
        var candidate = Candidate(pose, [moving, new(1, "rest", 1, [], [])]);
        var evaluator = new BlendDirectRigEvaluator(candidate, TestContext.Current.CancellationToken);
        location[0] = 900;
        var token = TestContext.Current.CancellationToken;
        var first = BlendDirectRigLocalBounds.Enclose(evaluator, 0, 0, 0, token);
        var rest = BlendDirectRigLocalBounds.EncloseRest(evaluator, token);
        var missing = BlendDirectRigLocalBounds.Enclose(evaluator, 1, .2f, .8f, token);
        Assert.Equal(100d, first.Matrices[0].Components[12].Low);
        Assert.Null(rest.SourceClip);
        Assert.Equal(0f, rest.StartSeconds);
        Assert.Equal(0f, rest.StopSeconds);
        Assert.Same(evaluator, rest.Evaluator);
        Assert.Equal(3d, rest.Matrices[0].Components[12].Low);
        Assert.Equal(3d, rest.Matrices[0].Components[12].High);
        Contains(missing.Matrices[0], Matrix4x4.CreateScale(-2, 3, 1) * Matrix4x4.CreateTranslation(3, -2, 1));
        var property = evaluator.EncloseRestProperty(0, "location", token);
        Assert.Null(property.SourceClip);
        Assert.Same(evaluator, property.Owner);
        Assert.Equal(3d, property.Range.Components[0].Low);
    }

    /// <summary>An original skin without any clips still has a native unanimated pose domain.</summary>
    [Fact]
    public void RestDoesNotRequireAnAnimationClip()
    {
        var evaluator = new BlendDirectRigEvaluator(Candidate(Identity, []), TestContext.Current.CancellationToken);
        var rest = BlendDirectRigLocalBounds.EncloseRest(evaluator, TestContext.Current.CancellationToken);
        Assert.Null(rest.SourceClip);
        Contains(rest.Matrices[0], Matrix4x4.Identity);
    }

    /// <summary>Finite raw values are not sufficient when the native norm overflows or its square underflows.</summary>
    /// <param name="component">A finite nonzero raw scalar outside the qualified normalization domain.</param>
    [Theory]
    [InlineData(1e30f)]
    [InlineData(1e-30f)]
    public void UnqualifiedNativeNormDoesNotPublishMatrices(float component)
    {
        var evaluator = Evaluator(new BlendDirectRigPose([0, 0, 0], [component, 0, 0, 0], [1, 1, 1]));
        Assert.Throws<NotSupportedException>(() =>
            BlendDirectRigLocalBounds.EncloseRest(evaluator, TestContext.Current.CancellationToken));
    }

    /// <summary>A scalar overflow refusal retains its property context and cannot become a matrix certificate.</summary>
    [Fact]
    public void ScalarRefusalStopsTheCompleteLocalWindow()
    {
        var evaluator = Evaluator(Identity,
            Channel("location", [0, 1], [float.MaxValue, 0, 0, -float.MaxValue, 0, 0], ["LINEAR"]));
        var error = Assert.Throws<NotSupportedException>(() =>
            BlendDirectRigLocalBounds.Enclose(evaluator, 0, .2f, .8f, TestContext.Current.CancellationToken));
        Assert.Contains("location", error.Message, StringComparison.Ordinal);
        Assert.Contains("overflow", error.Message, StringComparison.Ordinal);
    }

    /// <summary>Both entrypoints preserve original caller cancellation and reject an invalid animated window.</summary>
    [Fact]
    public void CancellationAndWindowAdmissionRemainAuthoritative()
    {
        var evaluator = Evaluator(Identity);
        using var cancelled = new CancellationTokenSource();
        cancelled.Cancel();
        var rest = Assert.Throws<OperationCanceledException>(() => BlendDirectRigLocalBounds.EncloseRest(evaluator, cancelled.Token));
        var animated = Assert.Throws<OperationCanceledException>(() => BlendDirectRigLocalBounds.Enclose(evaluator, 0, 0, 1, cancelled.Token));
        Assert.Equal(cancelled.Token, rest.CancellationToken);
        Assert.Equal(cancelled.Token, animated.CancellationToken);
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            BlendDirectRigLocalBounds.Enclose(evaluator, 0, 0, 2, TestContext.Current.CancellationToken));
    }

    private static BlendDirectRigEvaluator Evaluator(BlendDirectRigPose rest, params BlendDirectRigChannel[] channels) =>
        new(Candidate(rest, [new(0, "clip", 1, [], channels)]), TestContext.Current.CancellationToken);

    private static BlendDirectRigActions Candidate(BlendDirectRigPose rest, IReadOnlyList<BlendDirectRigAction> clips)
    {
        var source = new ModelDocument("local windows", "direct", [new SceneDefinition("scene", [0])],
            [new SceneNode("bone", Matrix4x4.Identity)], [],
            skins: [new SceneSkin("skin", [0], [Matrix4x4.Identity], 0)]);
        return new(source, 0, [Matrix4x4.Identity], [Matrix4x4.Identity], [-1], [rest], clips, 0, 0, 0);
    }

    private static BlendDirectRigChannel Channel(string property, float[] times, float[] values, string[] modes) =>
        new(0, property, property == "rotation_quaternion" ? 4 : 3, times, values, modes, times, times, values, values);

    private static double Width(BlendMatrixEnvelope matrix, int lane) => matrix.Components[lane].High - matrix.Components[lane].Low;

    private static void Contains(BlendMatrixEnvelope envelope, Matrix4x4 value)
    {
        for (var row = 0; row < 4; row++)
        {
            for (var column = 0; column < 4; column++)
            {
                var lane = envelope.Components[row * 4 + column];
                Assert.InRange((double)value[row, column], lane.Low, lane.High);
            }
        }
    }

    private static void AssertAffine(BlendMatrixEnvelope matrix)
    {
        for (var row = 0; row < 4; row++)
        {
            var expected = row == 3 ? 1d : 0d;
            Assert.Equal(expected, matrix.Components[row * 4 + 3].Low);
            Assert.Equal(expected, matrix.Components[row * 4 + 3].High);
        }
    }
}
