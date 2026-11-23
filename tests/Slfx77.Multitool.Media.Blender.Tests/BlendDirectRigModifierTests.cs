// SPDX-License-Identifier: 0BSD

using System.Numerics;
using Xunit;
using B = Slfx77.Multitool.Core.Models.Export.SceneClockInterval;

namespace Slfx77.Multitool.Media.Blender.Tests;

/// <summary>Exercises shared modifier contraction on palettes produced by the direct native hierarchy.</summary>
public sealed class BlendDirectRigModifierTests
{
    private static readonly Vector3 Point = new(261.25f, -26.75f, 40.5f);
    private static readonly BlendNativeSkinGroup[] Groups = [new(0, .3f), new(1, .7f)];

    /// <summary>Rest and animated windows retain every original bound while counting the uncertain input only once.</summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void DirectPaletteContractsTheSameModifierOperands(bool animated)
    {
        var token = TestContext.Current.CancellationToken;
        var set = BlendDirectRigDestinationFixture.Prepare(optionScale: 1.7f);
        var evaluator = new BlendDirectRigEvaluator(set.Rigs[0], token);
        var charged = 0;
        var binding = new BlendDirectRigDestinationBinding(set, 0, BlendInverseProfile.Admitted,
            count => charged += count, token);
        var window = animated
            ? binding.Enclose(evaluator, 0, .25f, .5f, token)
            : binding.EncloseRest(evaluator, token);
        var palette = window.Palette;
        var uncontracted = BlendArmatureDestinationPalette.FromRuntimeMatrices(palette.Channels,
            palette.TargetToArmature, palette.ArmatureToTarget, token);
        var before = new B[3];
        var after = new B[3];

        BlendArmatureDestinationBounds.EnclosePosition(Point, Groups, uncontracted, before, token);
        BlendArmatureDestinationBounds.EnclosePosition(Point, Groups, palette, after, out var diagnostic, token);

        Assert.True(palette.HasPositionContractions);
        Assert.False(uncontracted.HasPositionContractions);
        Assert.Equal(1, charged);
        var detail = Assert.IsType<BlendArmatureInputPointDiagnostic>(diagnostic?.InputContraction);
        Assert.True(detail.Completed);
        Assert.False(detail.InputWitness);
        var tightened = false;
        for (var axis = 0; axis < 3; axis++)
        {
            Assert.InRange(after[axis].Low, before[axis].Low, before[axis].High);
            Assert.InRange(after[axis].High, before[axis].Low, before[axis].High);
            tightened |= after[axis].High - after[axis].Low < before[axis].High - before[axis].Low;
        }
        Assert.True(tightened);
        Assert.InRange(Point.X + (animated ? .5f : 0), after[0].Low, after[0].High);
        Assert.InRange(Point.X + (animated ? 1 : 0), after[0].Low, after[0].High);
        Assert.InRange(Point.Y, after[1].Low, after[1].High);
        Assert.InRange(Point.Z, after[2].Low, after[2].High);
    }

    /// <summary>The direct palette preserves cancellation raised by its persistent charge before publishing output.</summary>
    [Fact]
    public void DirectModifierChargeCancellationLeavesOutputUntouched()
    {
        var token = TestContext.Current.CancellationToken;
        using var cancellation = CancellationTokenSource.CreateLinkedTokenSource(token);
        var set = BlendDirectRigDestinationFixture.Prepare(optionScale: 1.7f);
        var binding = new BlendDirectRigDestinationBinding(set, 0, BlendInverseProfile.Admitted,
            _ => cancellation.Cancel(), token);
        var palette = binding.EncloseRest(new BlendDirectRigEvaluator(set.Rigs[0], token), token).Palette;
        B[] destination = [B.Exact(19), B.Exact(19), B.Exact(19)];

        var error = Assert.Throws<OperationCanceledException>(() => BlendArmatureDestinationBounds.EnclosePosition(
            Point, Groups, palette, destination, cancellation.Token));

        Assert.Equal(cancellation.Token, error.CancellationToken);
        Assert.All(destination, static value => Assert.Equal(19, value.Low));
    }

    /// <summary>A persistent work failure is outside the optional numeric fallback and retains its exact identity.</summary>
    [Fact]
    public void DirectModifierChargeFailurePropagatesWithoutPublication()
    {
        var token = TestContext.Current.CancellationToken;
        var failure = new NotSupportedException("persistent work exhausted");
        var set = BlendDirectRigDestinationFixture.Prepare(optionScale: 1.7f);
        var binding = new BlendDirectRigDestinationBinding(set, 0, BlendInverseProfile.Admitted,
            _ => throw failure, token);
        var palette = binding.EncloseRest(new BlendDirectRigEvaluator(set.Rigs[0], token), token).Palette;
        B[] destination = [B.Exact(23), B.Exact(23), B.Exact(23)];

        Assert.Same(failure, Assert.Throws<NotSupportedException>(() =>
            BlendArmatureDestinationBounds.EnclosePosition(Point, Groups, palette, destination, token)));
        Assert.All(destination, static value => Assert.Equal(23, value.Low));
    }
}
