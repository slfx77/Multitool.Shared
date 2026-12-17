// SPDX-License-Identifier: 0BSD

using System.Numerics;
using Slfx77.Multitool.Core.Models.Export;
using Xunit;
using Bound = Slfx77.Multitool.Core.Models.Export.SceneClockInterval;

namespace Slfx77.Multitool.Core.Tests;

/// <summary>Checks complete intermediate bounds without shortening the original hierarchy admission or traversal.</summary>
public sealed class SceneHierarchyPointCutTests
{
    private static readonly int[] IndependentWinners = [2, 1, 0];
    private static readonly int[] RootCuts = [0, 0, 0];
    private static readonly int[] FullTraversal = [-1, -1, -1];

    /// <summary>Three independently valid cuts win different axes while all strict-descendant losses remain charged.</summary>
    [Fact]
    public void IntermediateCutsRetainDescendantLossesAndIndependentAxisWinners()
    {
        var token = TestContext.Current.CancellationToken;
        var identity = SceneAffineMatrixEnvelope.FromMatrix(Matrix4x4.Identity);
        // Each real local destination adds exactly .25 on all axes; every bound below is conservative.
        // Candidate costs at leaf/middle/root are (9,9,1), (8,3,8), (3,11,11).
        var root = Assert.IsType<SceneHierarchyPointComparison>(
            SceneHierarchyPointComparison.TryCreate(identity, null, null, TranslationBounds(10, 10, 10)));
        var rootNode = Complete(root, TranslationBounds(1, 9, 9), .25f);
        var middle = Assert.IsType<SceneHierarchyPointComparison>(
            SceneHierarchyPointComparison.TryCreate(identity, rootNode, null, TranslationBounds(1, 1, 1)));
        var middleNode = Complete(middle, TranslationBounds(7, 2, 7), .5f);
        var leaf = Assert.IsType<SceneHierarchyPointComparison>(
            SceneHierarchyPointComparison.TryCreate(identity, middleNode, null, TranslationBounds(1, 1, 1)));
        var leafNode = Complete(leaf, TranslationBounds(9, 9, 1), .75f);
        var evidence = Assert.IsType<SceneHierarchyPointComparison>(leafNode.PointComparison);
        var errors = new double[3];
        Assert.True(evidence.TryEnclose(Origin(), null, errors, token));
        var cuts = new int[3];
        Assert.True(evidence.TryEnclose(Origin(), null, errors, cuts, token));
        Assert.Equal(IndependentWinners, cuts);
        Assert.Throws<ArgumentException>(() => evidence.TryEnclose(Origin(), null, errors, new int[2], token));
        Assert.InRange(errors[0], 3, 3.00000000000001);
        Assert.InRange(errors[1], 3, 3.00000000000001);
        Assert.InRange(errors[2], 1, 1.00000000000001);
        var actualDestination = Matrix4x4.CreateTranslation(.25f, .25f, .25f);
        actualDestination = actualDestination * actualDestination * Matrix4x4.CreateTranslation(.25f, .25f, .25f);
        var actualPoint = Vector3.Transform(Vector3.Zero, actualDestination);
        for (var axis = 0; axis < 3; axis++)
        {
            Assert.InRange(Math.Abs((double)actualPoint[axis]), 0, errors[axis]);
        }

        Assert.Equal(16, leafNode.MaximumAbsoluteComponentError);
        Assert.Equal(TranslationBounds(16, 16, 16), leafNode.DestinationErrors);
    }

    /// <summary>
    ///     Attaching completed bounds owns their values and leaves the original recurrence available without those
    ///     bounds.
    /// </summary>
    [Fact]
    public void CompletedBoundsAreCopiedWithoutChangingTheOriginalRecord()
    {
        var token = TestContext.Current.CancellationToken;
        var identity = SceneAffineMatrixEnvelope.FromMatrix(Matrix4x4.Identity);
        var original = Assert.IsType<SceneHierarchyPointComparison>(
            SceneHierarchyPointComparison.TryCreate(identity, null, null, TranslationBounds(10, 10, 10)));
        var bounds = TranslationBounds(1, 2, 3);
        var completed = original.WithCompletedMatrixComparison(bounds);
        Assert.NotSame(original, completed);
        Array.Fill(bounds, double.NaN);
        var errors = new double[3];
        var cuts = new int[3];
        Assert.True(completed.TryEnclose(Origin(), null, errors, cuts, token));
        AssertNearAxes(errors, 1, 2, 3);
        Assert.Equal(RootCuts, cuts);
        Assert.True(original.TryEnclose(Origin(), null, errors, cuts, token));
        AssertNearAxes(errors, 10, 10, 10);
        Assert.Equal(FullTraversal, cuts);
    }

    /// <summary>Invalid optional snapshots retain the original valid record instead of weakening or rejecting its evidence.</summary>
    /// <param name="kind">Wrong shape, negative, NaN or infinite component selection.</param>
    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    public void InvalidSnapshotsRetainOriginalEvidence(int kind)
    {
        var identity = SceneAffineMatrixEnvelope.FromMatrix(Matrix4x4.Identity);
        var original = Assert.IsType<SceneHierarchyPointComparison>(
            SceneHierarchyPointComparison.TryCreate(identity, null, null, TranslationBounds(1, 2, 3)));
        var invalid = new double[kind == 0 ? 15 : 16];
        if (kind > 0)
        {
            invalid[0] = kind switch { 1 => -1, 2 => double.NaN, _ => double.PositiveInfinity };
        }

        Assert.Same(original, original.WithCompletedMatrixComparison(invalid));
        var errors = new double[3];
        Assert.True(original.TryEnclose(Origin(), null, errors, TestContext.Current.CancellationToken));
        AssertNearAxes(errors, 1, 2, 3);
    }

    /// <summary>An overflowing optional cut is discarded while the complete finite contraction remains available.</summary>
    [Fact]
    public void NonfiniteCutKeepsTheFiniteFullContraction()
    {
        var identity = SceneAffineMatrixEnvelope.FromMatrix(Matrix4x4.Identity);
        var original = Assert.IsType<SceneHierarchyPointComparison>(
            SceneHierarchyPointComparison.TryCreate(identity, null, null, TranslationBounds(1, 2, 3)));
        var matrixBounds = new double[16];
        matrixBounds[0] = matrixBounds[1] = matrixBounds[2] = double.MaxValue;
        var completed = original.WithCompletedMatrixComparison(matrixBounds);
        Bound[] point = [Bound.Exact(2), Bound.Exact(0), Bound.Exact(0), Bound.Exact(1)];
        var errors = new double[3];
        Assert.True(completed.TryEnclose(point, null, errors, TestContext.Current.CancellationToken));
        AssertNearAxes(errors, 1, 2, 3);
    }

    /// <summary>
    ///     A cheap complete cut never publishes when the retained full query overflows, is canceled or has a different
    ///     output context.
    /// </summary>
    [Fact]
    public void EarlyCutDoesNotBypassFullTraversalOrPublicationGuards()
    {
        var token = TestContext.Current.CancellationToken;
        var identity = SceneAffineMatrixEnvelope.FromMatrix(Matrix4x4.Identity);
        var root = Assert.IsType<SceneHierarchyPointComparison>(
            SceneHierarchyPointComparison.TryCreate(identity, null, null, new double[16]));
        var rootNode = Complete(root, new double[16], 0);
        var scale = SceneAffineMatrixEnvelope.FromMatrix(Matrix4x4.CreateScale(2));
        var child = Assert.IsType<SceneHierarchyPointComparison>(
                SceneHierarchyPointComparison.TryCreate(scale, rootNode, null, new double[16]))
            .WithCompletedMatrixComparison(new double[16]);
        Bound[] point = [Bound.Exact(double.MaxValue), Bound.Exact(0), Bound.Exact(0), Bound.Exact(1)];
        double[] retained = [7, 8, 9];
        Assert.False(child.TryEnclose(point, null, retained, token));
        AssertRetained(retained);
        var otherOutput = new SceneHierarchyOutputTransform(identity, identity, new double[16]);
        Assert.False(child.TryEnclose(Origin(), otherOutput, retained, token));
        AssertRetained(retained);
        using var canceled = new CancellationTokenSource();
        canceled.Cancel();
        Assert.Equal(canceled.Token, Assert.Throws<OperationCanceledException>(() =>
            child.TryEnclose(Origin(), null, retained, canceled.Token)).CancellationToken);
        AssertRetained(retained);
    }

    /// <summary>The original finite source-plus-destination check remains mandatory before any snapshot can be attached.</summary>
    [Fact]
    public void CompletedBoundsDoNotBypassOriginalFiniteAdmission()
    {
        var identity = SceneAffineMatrixEnvelope.FromMatrix(Matrix4x4.Identity);
        var recurrence = Assert.IsType<SceneHierarchyPointComparison>(
                SceneHierarchyPointComparison.TryCreate(identity, null, null, new double[16]))
            .WithCompletedMatrixComparison(new double[16]);
        var source = TranslationBounds(double.MaxValue, 0, 0);
        var destination = TranslationBounds(double.MaxValue, 0, 0);
        Assert.Throws<NotSupportedException>(() => new SceneHierarchyNodeError(identity, source, destination,
            identity, source, identity, identity, new double[16], recurrence));
    }

    /// <summary>Checks independently expected integer bounds with room only for outward interval arithmetic.</summary>
    /// <param name="actual">Three proved result lanes.</param>
    /// <param name="x">Expected X bound.</param>
    /// <param name="y">Expected Y bound.</param>
    /// <param name="z">Expected Z bound.</param>
    private static void AssertNearAxes(double[] actual, double x, double y, double z)
    {
        Assert.InRange(actual[0], x, x + 1e-12);
        Assert.InRange(actual[1], y, y + 1e-12);
        Assert.InRange(actual[2], z, z + 1e-12);
    }

    /// <summary>Requires the exact caller sentinels after a failed or canceled optional query.</summary>
    /// <param name="actual">Caller-owned output that must not have been partially published.</param>
    private static void AssertRetained(double[] actual)
    {
        Assert.Equal(7, actual[0]);
        Assert.Equal(8, actual[1]);
        Assert.Equal(9, actual[2]);
    }

    /// <summary>Builds conservative completed evidence for an exactly representable translated destination.</summary>
    /// <param name="recurrence">Complete optional local chain.</param>
    /// <param name="bounds">Valid tighter whole-world bounds.</param>
    /// <param name="translation">Actual equal destination translation on every axis.</param>
    /// <returns>A node whose final bounds must be attached only after its original finite evidence is complete.</returns>
    private static SceneHierarchyNodeError Complete(SceneHierarchyPointComparison recurrence, double[] bounds,
        float translation)
    {
        var identity = SceneAffineMatrixEnvelope.FromMatrix(Matrix4x4.Identity);
        var actual =
            SceneAffineMatrixEnvelope.FromMatrix(Matrix4x4.CreateTranslation(translation, translation, translation));
        return new SceneHierarchyNodeError(identity, new double[16], TranslationBounds(16, 16, 16), identity,
            new double[16], identity, actual, bounds, recurrence);
    }

    /// <summary>Creates sixteen matrix-error lanes with only the three translation components populated.</summary>
    /// <param name="x">X bound.</param>
    /// <param name="y">Y bound.</param>
    /// <param name="z">Z bound.</param>
    /// <returns>Privately owned non-affine error coefficients.</returns>
    private static double[] TranslationBounds(double x, double y, double z)
    {
        var result = new double[16];
        result[12] = x;
        result[13] = y;
        result[14] = z;
        return result;
    }

    /// <summary>Creates the exact homogeneous origin without sharing mutable test storage.</summary>
    /// <returns>Three zero coordinates and exact homogeneous one.</returns>
    private static Bound[] Origin()
    {
        return [Bound.Exact(0), Bound.Exact(0), Bound.Exact(0), Bound.Exact(1)];
    }
}
