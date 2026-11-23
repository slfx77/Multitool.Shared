// SPDX-License-Identifier: 0BSD

using System.Numerics;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Models.Export;
using Xunit;
using B = Slfx77.Multitool.Core.Models.Export.SceneClockInterval;

namespace Slfx77.Multitool.Media.Blender.Tests;

/// <summary>Exercises the authored-control to native hierarchy bridge without substituting sampled local matrices.</summary>
public sealed class BlendDirectRigHierarchyTests
{
    /// <summary>One original linear span reaches both original-order joints through the measured native parent graph.</summary>
    [Fact]
    public void AuthoredTranslationCoversWholeWindowAndNarrowsWithTime()
    {
        var token = TestContext.Current.CancellationToken;
        var set = BlendDirectRigDestinationFixture.Prepare();
        var evaluator = new BlendDirectRigEvaluator(set.Rigs[0], token);
        var binding = new BlendDirectRigDestinationBinding(set, 0, token);
        var whole = binding.Enclose(evaluator, 0, 0, 1, token);
        var narrow = binding.Enclose(evaluator, 0, .25f, .5f, token);
        Assert.Same(binding, whole.Binding);
        Assert.Same(evaluator, whole.Local.Evaluator);
        Assert.Equal(0, whole.Local.SourceClip);
        Assert.Equal(0, whole.Local.StartSeconds);
        Assert.Equal(1, whole.Local.StopSeconds);
        for (var joint = 0; joint < 2; joint++)
        {
            Contains(whole.Poses[joint].Components[12], 0);
            Contains(whole.Poses[joint].Components[12], 2);
            Assert.InRange(Width(whole.Poses[joint].Components[12]), 2, 2.001);
            Contains(narrow.Poses[joint].Components[12], .5);
            Contains(narrow.Poses[joint].Components[12], 1);
            Assert.InRange(Width(narrow.Poses[joint].Components[12]), .5, .501);
            Contains(whole.Palette.Channels[joint].Components[13], 0);
            Assert.InRange(Width(whole.Palette.Channels[joint].Components[13]), 0, .001);
        }
        Contains(whole.Poses[0].Components[13], 2);
        Assert.InRange(binding.RetainedBytes, 1, 32768);
    }

    /// <summary>Unanimated defaults retain their own identity even when the first authored key moves the root.</summary>
    [Fact]
    public void TrueRestDoesNotSampleFirstClipKey()
    {
        var token = TestContext.Current.CancellationToken;
        var set = BlendDirectRigDestinationFixture.Prepare(startX: 3, stopX: 7);
        var evaluator = new BlendDirectRigEvaluator(set.Rigs[0], token);
        var binding = new BlendDirectRigDestinationBinding(set, 0, token);
        var rest = binding.EncloseRest(evaluator, token);
        var start = binding.Enclose(evaluator, 0, 0, 0, token);
        Assert.Null(rest.Local.SourceClip);
        Assert.Equal(0, rest.Local.StartSeconds);
        Assert.Equal(0, rest.Local.StopSeconds);
        for (var joint = 0; joint < 2; joint++)
        {
            Contains(rest.Poses[joint].Components[12], 0);
            Assert.InRange(Width(rest.Poses[joint].Components[12]), 0, .001);
            Contains(start.Poses[joint].Components[12], 3);
            Assert.True(rest.Poses[joint].Components[12].High < start.Poses[joint].Components[12].Low);
        }
    }

    /// <summary>The true-rest skin bridge includes the configured output scale once and rejects clip/rest substitution.</summary>
    [Fact]
    public void RestSkinUsesRootAndExactSourceOwnership()
    {
        var token = TestContext.Current.CancellationToken;
        var set = BlendDirectRigDestinationFixture.Prepare(startX: 3, stopX: 7, optionScale: 2);
        var evaluator = new BlendDirectRigEvaluator(set.Rigs[0], token);
        var binding = new BlendDirectRigDestinationBinding(set, 0, token);
        var destination = binding.EncloseRest(evaluator, token);
        var sourceEvaluator = ScenePoseEvaluator.CreateSourceSpace(set.Source, token);
        var rest = SceneSourcePoseBounds.Enclose(sourceEvaluator, null, 0, 0, cancellationToken: token);
        var sourceWeights = SceneSkinInfluences.FromGranny2FourWeightSse([0, 0, 0, 0], [255, 0, 0, 0]);
        var weights = BlendNativeSkinWeights.Prepare(sourceWeights, sourceWeights, 1, 2, token);
        B[] differences = [B.Exact(77), B.Exact(77), B.Exact(77), B.Exact(99)];
        Contains(binding.MeshWorld.Components[0], 2);
        var bound = destination.EnclosePosition(rest, weights, 0, Vector3.UnitX, Vector3.UnitX, differences, token);
        Assert.InRange(bound, 0, .001);
        Assert.Equal(99, differences[3].Low);
        var saved = differences.ToArray();
        var animatedStart = SceneSourcePoseBounds.Enclose(sourceEvaluator, 0, 0, 0, cancellationToken: token);
        Assert.Throws<ArgumentException>(() => destination.EnclosePosition(animatedStart, weights, 0,
            Vector3.UnitX, Vector3.UnitX, differences, token));
        Assert.Equal(saved, differences);
        B[] raw = new B[3];
        B[] normalized = new B[3];
        destination.EncloseNormal(Vector3.UnitX, [0], [1], raw, normalized, token);
        Contains(raw[0], 1);
        Contains(normalized[0], 1);
    }

    /// <summary>Native local head storage remains authoritative when consuming genuine authored controls.</summary>
    [Fact]
    public void AuthoredControlsRetainMeasuredParentLengthAddition()
    {
        var token = TestContext.Current.CancellationToken;
        var head = MathF.BitIncrement(MathF.BitIncrement(1));
        var set = BlendDirectRigDestinationFixture.Prepare(localHeadY: head);
        var evaluator = new BlendDirectRigEvaluator(set.Rigs[0], token);
        var output = new BlendDirectRigDestinationBinding(set, 0, token).Enclose(evaluator, 0, 0, 1, token);
        Contains(output.Poses[0].Components[13], (float)(head + 1));
        Contains(output.Palette.Channels[0].Components[13], (float)(head + 1) - 2);
    }

    /// <summary>Foreign candidates, invalid windows and caller cancellation cannot publish a destination image.</summary>
    [Fact]
    public void AuthoredHierarchyRequiresExactCandidateAndValidWindow()
    {
        var token = TestContext.Current.CancellationToken;
        var set = BlendDirectRigDestinationFixture.Prepare();
        var evaluator = new BlendDirectRigEvaluator(set.Rigs[0], token);
        var other = new BlendDirectRigEvaluator(BlendDirectRigDestinationFixture.Prepare().Rigs[0], token);
        var binding = new BlendDirectRigDestinationBinding(set, 0, token);
        Assert.Throws<ArgumentException>(() => binding.Enclose(other, 0, 0, 1, token));
        Assert.Throws<ArgumentException>(() => binding.EncloseRest(other, token));
        Assert.Throws<ArgumentOutOfRangeException>(() => binding.Enclose(evaluator, 0, 0, 2, token));
        var canceled = new CancellationToken(true);
        Assert.Equal(canceled, Assert.Throws<OperationCanceledException>(() =>
            binding.Enclose(evaluator, 0, 0, 1, canceled)).CancellationToken);
        Assert.Equal(canceled, Assert.Throws<OperationCanceledException>(() =>
            binding.EncloseRest(evaluator, canceled)).CancellationToken);
    }

    private static double Width(B interval) => interval.High - interval.Low;
    private static void Contains(B interval, double value) => Assert.InRange(value, interval.Low, interval.High);
}
