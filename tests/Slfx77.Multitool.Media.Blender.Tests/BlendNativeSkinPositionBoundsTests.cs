// SPDX-License-Identifier: 0BSD

using System.Numerics;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Models.Export;
using Xunit;
using B = Slfx77.Multitool.Core.Models.Export.SceneClockInterval;

namespace Slfx77.Multitool.Media.Blender.Tests;

/// <summary>Checks source and Blender skin execution together without borrowing GLB deformation assumptions.</summary>
public sealed class BlendNativeSkinPositionBoundsTests
{
    private static readonly SceneAffineMatrixEnvelope Identity =
        SceneAffineMatrixEnvelope.FromMatrix(Matrix4x4.Identity);

    private static readonly int[] Joints = [0, 0, 0, 0];

    /// <summary>
    ///     Same-query diagnostic operands retain the dominant axis without changing the original displacement or
    ///     publication rules.
    /// </summary>
    [Fact]
    public void DiagnosticOperandsPreserveTheOriginalBoundAndCancellationAtomicity()
    {
        var token = TestContext.Current.CancellationToken;
        var weights = Weights([0, 0, 0, 0]);
        var palette = BlendArmatureDestinationPalette.FromRuntimeMatrices([Identity], Identity, Identity, token);
        var world = BlendMatrixEnvelope.FromAffine(Identity);
        var point = new Vector3(3, 4, 0);
        var originalDifferences = new B[3];
        var differences = new B[3];
        var original = BlendNativeSkinPositionBounds.Enclose(weights, 0, point, point,
            [Identity], palette, Identity, world, originalDifferences, token);

        var measured = BlendNativeSkinPositionBounds.Enclose(weights, 0, point, point,
            [Identity], palette, Identity, world, differences, out var diagnostic, token);

        Assert.Equal(BitConverter.DoubleToInt64Bits(original), BitConverter.DoubleToInt64Bits(measured));
        Assert.Equal(originalDifferences, differences);
        Assert.Equal(0, diagnostic.Vertex);
        Assert.Equal(1, diagnostic.Axis);
        Assert.False(diagnostic.ReferenceRelative);
        Contains(diagnostic.Source, 0);
        Contains(diagnostic.Destination, 4);
        Assert.Equal(differences[1].Magnitude(), diagnostic.AxisBound);
        var previous = diagnostic;
        var canceled = new CancellationToken(true);
        Assert.Equal(canceled, Assert.Throws<OperationCanceledException>(() =>
            BlendNativeSkinPositionBounds.Enclose(weights, 0, point, point,
                [Identity], palette, Identity, world, differences, out diagnostic, canceled)).CancellationToken);
        Assert.Equal(previous, diagnostic);
        Assert.Equal(originalDifferences, differences);
    }

    /// <summary>Blender preserves an unweighted point whereas the qualified original kernel produces zero.</summary>
    [Fact]
    public void ZeroWeightsExposeTheActualSourceDestinationDifference()
    {
        var token = TestContext.Current.CancellationToken;
        var weights = Weights([0, 0, 0, 0]);
        var palette = BlendArmatureDestinationPalette.FromRuntimeMatrices([Identity], Identity, Identity, token);
        B[] difference = [B.Exact(99), B.Exact(99), B.Exact(99), B.Exact(101)];

        var norm = BlendNativeSkinPositionBounds.Enclose(weights, 0, new Vector3(3, 4, 0), new Vector3(3, 4, 0),
            [Identity], palette, Identity, Identity, difference, token);

        Contains(difference[0], 3);
        Contains(difference[1], 4);
        Contains(difference[2], 0);
        Assert.InRange(norm, 5, 5.00001);
        Assert.Equal(101, difference[3].Low);
    }

    /// <summary>Partial source byte totals are retained while Blender divides weighted displacement by its group sum.</summary>
    [Fact]
    public void PartialSourceWeightsAreNotNormalizedBeforeComparison()
    {
        var token = TestContext.Current.CancellationToken;
        var weights = Weights([64, 0, 0, 0]);
        var translated = SceneAffineMatrixEnvelope.FromMatrix(Matrix4x4.CreateTranslation(8, 0, 0));
        var palette = BlendArmatureDestinationPalette.FromRuntimeMatrices([translated], Identity, Identity, token);
        Span<B> difference = stackalloc B[3];
        var norm = BlendNativeSkinPositionBounds.Enclose(weights, 0, new Vector3(4, 0, 0), new Vector3(4, 0, 0),
            [translated], palette, Identity, Identity, difference, token);

        // A 64-byte contribution stores (4 + 8) * weight; Blender applies the full displacement of 8.
        var sourceX = 12f * weights.Source.Weights[0];
        Contains(difference[0], 12d - sourceX);
        Assert.InRange(norm, 8.98, 9.0);
        Assert.Equal((byte)64, weights.Source.Granny2FourWeightBytes![0]);
    }

    /// <summary>Stored emitted points and actual mesh worlds are independent of ideal post-source conversion.</summary>
    [Fact]
    public void PointAndOutputDifferencesAreIncludedWithoutASecondSourceStore()
    {
        var token = TestContext.Current.CancellationToken;
        var weights = Weights([255, 0, 0, 0]);
        var palette = BlendArmatureDestinationPalette.FromRuntimeMatrices([Identity], Identity, Identity, token);
        var idealLanes = Identity.Components.ToArray();
        idealLanes[0] = B.Exact(1.00000001);
        var ideal = new SceneAffineMatrixEnvelope(idealLanes);
        var world = SceneAffineMatrixEnvelope.FromMatrix(Matrix4x4.CreateTranslation(7, 0, 0));
        Span<B> difference = stackalloc B[3];

        var norm = BlendNativeSkinPositionBounds.Enclose(weights, 0, Vector3.UnitX, new Vector3(2, 0, 0),
            [Identity], palette, ideal, world, difference, token);

        Contains(difference[0], 9d - 1.00000001);
        Assert.InRange(norm, 7.99999, 8.00001);
    }

    /// <summary>Palette count, original zero-slot arithmetic and cancellation failures cannot publish partial differences.</summary>
    [Fact]
    public void CorrespondenceAndExecutionFailuresLeaveCallerOutputUntouched()
    {
        var token = TestContext.Current.CancellationToken;
        var weights = Weights([0, 0, 0, 0]);
        var palette = BlendArmatureDestinationPalette.FromRuntimeMatrices([Identity], Identity, Identity, token);
        B[] difference = [B.Exact(19), B.Exact(19), B.Exact(19)];
        var huge = SceneAffineMatrixEnvelope.FromMatrix(Matrix4x4.CreateScale(float.MaxValue));
        using var canceled = CancellationTokenSource.CreateLinkedTokenSource(token);
        canceled.Cancel();

        Assert.Throws<ArgumentException>(() => BlendNativeSkinPositionBounds.Enclose(weights, 0, Vector3.One,
            Vector3.One, [Identity, Identity], palette, Identity, Identity, difference, token));
        Assert.Throws<ArithmeticException>(() => BlendNativeSkinPositionBounds.Enclose(weights, 0, new Vector3(2),
            Vector3.One, [huge], palette, Identity, Identity, difference, token));
        Assert.Throws<OperationCanceledException>(() => BlendNativeSkinPositionBounds.Enclose(weights, 0, Vector3.One,
            Vector3.One, [Identity], palette, Identity, Identity, difference, canceled.Token));
        Assert.All(difference, value => Assert.Equal(19, value.Low));
        Assert.All(difference, value => Assert.Equal(19, value.High));
    }

    /// <summary>Overflow and cancellation between ideal output terms must not become a zero displacement claim.</summary>
    [Fact]
    public void NonfiniteIdealOutputComparisonIsRejectedBeforePublication()
    {
        var token = TestContext.Current.CancellationToken;
        var weights = Weights([255, 0, 0, 0]);
        var palette = BlendArmatureDestinationPalette.FromRuntimeMatrices([Identity], Identity, Identity, token);
        var lanes = Identity.Components.ToArray();
        lanes[0] = B.Exact(double.MaxValue);
        lanes[4] = B.Exact(double.MaxValue);
        var ideal = new SceneAffineMatrixEnvelope(lanes);
        B[] difference = [B.Exact(19), B.Exact(19), B.Exact(19)];

        Assert.Throws<NotSupportedException>(() => BlendNativeSkinPositionBounds.Enclose(weights, 0,
            new Vector3(2, -2, 0), Vector3.Zero, [Identity], palette, ideal, Identity, difference, token));

        Assert.All(difference, value => Assert.Equal(19, value.Low));
        Assert.All(difference, value => Assert.Equal(19, value.High));
    }

    /// <summary>Retains raw four-byte source weights and the exact package projection used by these fixtures.</summary>
    private static BlendNativeSkinWeights Weights(byte[] bytes)
    {
        var raw = SceneSkinInfluences.FromGranny2FourWeightSse(Joints, bytes);
        return BlendNativeSkinWeights.Prepare(raw, raw, 1, 1, TestContext.Current.CancellationToken);
    }

    /// <summary>Checks an independent scalar result against the inclusive supplied window bound.</summary>
    private static void Contains(B bound, double value)
    {
        Assert.InRange(value, bound.Low, bound.High);
    }
}
