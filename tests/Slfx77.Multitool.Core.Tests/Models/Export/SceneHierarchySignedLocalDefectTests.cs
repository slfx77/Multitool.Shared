// SPDX-License-Identifier: 0BSD

using System.Numerics;
using Slfx77.Multitool.Core.Models.Export;
using Xunit;
using Bound = Slfx77.Multitool.Core.Models.Export.SceneClockInterval;

namespace Slfx77.Multitool.Core.Tests;

/// <summary>
///     Checks signed local reference defects with separately retained execution rounding and original traversal
///     guards.
/// </summary>
public sealed class SceneHierarchySignedLocalDefectTests
{
    private static readonly double[] Sentinels = [7, 8, 9];
    private static readonly float[] ParentScales = [2, 2.5f, 3];

    /// <summary>The actual source-world entry point retains cancellation that independent completed world images lose.</summary>
    /// <param name="helper">Includes a helper product whose actual Float32 rounding is nonzero.</param>
    /// <param name="converted">Includes a nonunit ideal output and independently perturbed executed output root.</param>
    [Theory]
    [InlineData(false, false)]
    [InlineData(true, false)]
    [InlineData(false, true)]
    [InlineData(true, true)]
    public void ProductionHierarchyContractsLocalDefectsAndKeepsHelperAndRootLosses(bool helper, bool converted)
    {
        var token = TestContext.Current.CancellationToken;
        var identity = Envelope(Matrix4x4.Identity);
        var rootLanes = identity.Components.ToArray();
        rootLanes[0] = Bound.FromBounds(2, 3);
        var rootLocal = new SceneAffineMatrixEnvelope(rootLanes);
        var local = Matrix4x4.Identity;
        local.M21 = -1;
        var h = helper ? 1.1f : 1f;
        var helperMatrix = Matrix4x4.CreateScale(h, 1, 1);
        var sourceChild = Matrix4x4.Identity;
        sourceChild.M11 = 2 * h;
        sourceChild.M21 = -2 * h;
        var output = converted ? Output() : null;
        SceneAffineMatrixEnvelope[] factors = helper
            ? [Envelope(local), Envelope(helperMatrix)]
            : [Envelope(local)];
        var nodes = SceneHierarchyArithmeticCertificate.EncloseSourceWorlds([identity, Envelope(sourceChild)],
            [new SceneHierarchyDestinationNode(null, [rootLocal]), new SceneHierarchyDestinationNode(0, factors)],
            output, token);
        var child = nodes[1];
        var errors = new double[3];
        Assert.True(child.TryContractDestinationPoint(Point(), output, errors, token));
        var rootLoss = converted ? .125 : 0;
        Assert.InRange(errors[0], rootLoss, rootLoss + .00001);
        Assert.InRange(errors[1], 0, .00001);
        Assert.InRange(errors[2], 0, .00001);
        Assert.Equal(2, child.DestinationPointComparisonWork);

        // Keep the same complete signed matrix cut, but supply a conservative legacy local contribution.
        // Its completed differences contain independent opposing ranges, so that cut alone still costs at least one.
        var folded = Envelope(local * helperMatrix);
        var legacy = Assert.IsType<SceneHierarchyPointComparison>(SceneHierarchyPointComparison.TryCreateDestination(
                child.ReferenceWorld, folded, nodes[0], output, Uniform(100)))
            .WithCompletedDestinationComparison(child.ReferenceWorld, child.DestinationRuntimeWorld, output,
                child.DestinationErrors.ToArray());
        var previous = new double[3];
        Assert.True(legacy.TryEnclose(Point(), output, previous, token));
        Assert.True(previous[0] > .9);

        var actualRoot = converted
            ? Matrix4x4.CreateScale(2) * Matrix4x4.CreateTranslation(.125f, 0, 0)
            : Matrix4x4.Identity;
        foreach (var scale in ParentScales)
        {
            var parentWorld = Matrix4x4.CreateScale(scale, 1, 1) * actualRoot;
            var actualChild = local * helperMatrix * parentWorld;
            var actualPoint = Vector3.Transform(new Vector3(1, 1, 0), actualChild);
            var referencePoint = Vector3.Transform(new Vector3(1, 1, 0), sourceChild *
                                                                         (converted
                                                                             ? Matrix4x4.CreateScale(2)
                                                                             : Matrix4x4.Identity));
            for (var axis = 0; axis < 3; axis++)
            {
                Assert.InRange(Math.Abs((double)actualPoint[axis] - referencePoint[axis]), 0, errors[axis]);
            }
        }

        if (helper)
        {
            var operand = converted ? 6f : 3f;
            var actualRoundoff = Math.Abs(operand * h - (double)operand * h);
            Assert.True(actualRoundoff > 0);
            Assert.True(errors[0] >= rootLoss + 2 * actualRoundoff);
        }
    }

    /// <summary>
    ///     Local cancellation retains nonzero rounding, output-root losses and the qualified array mode through both copy
    ///     paths.
    /// </summary>
    /// <param name="converted">Selects the ideal-output multiplication instead of the direct no-output root.</param>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void RoundingAndRootLossSurviveLocalCancellationAndCopies(bool converted)
    {
        var output = converted ? Output() : null;
        var reference = output?.IdealSourceTransform ?? Envelope(Matrix4x4.Identity);
        var local = CancellationLocal();
        var rounding = new double[16];
        rounding[0] = .125;
        rounding[4] = .25;
        rounding[12] = .0625;
        var contributions = Contributions(local, reference, null, output, rounding);
        var original = Assert.IsType<SceneHierarchyPointComparison>(SceneHierarchyPointComparison.TryCreateDestination(
            reference, local, null, output, contributions, rounding));
        var unsignedCopy = original.WithCompletedMatrixComparison(Uniform(1000));
        var imageCopy = original.WithCompletedDestinationComparison(reference, BroadRuntime(), output, Uniform(1000));
        Array.Fill(rounding, double.NaN);
        Array.Fill(contributions, double.NaN);
        var expected = .4375 + (converted ? .125 : 0);
        foreach (var record in new[] { original, unsignedCopy, imageCopy })
        {
            var errors = new double[3];
            Assert.True(record.TryEnclose(Point(), output, errors, TestContext.Current.CancellationToken));
            Assert.InRange(errors[0], expected, expected + 1e-11);
            Assert.InRange(errors[1], 0, 1e-11);
            Assert.InRange(errors[2], 0, 1e-11);
        }
    }

    /// <summary>Independent coefficient and local-image uncertainty cannot be canceled by their centers.</summary>
    /// <param name="uncertainLocal">Selects interval local coefficients rather than interval point coefficients.</param>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void SignedLocalDefectsRetainIntervalUncertainty(bool uncertainLocal)
    {
        var reference = Envelope(Matrix4x4.Identity);
        var local = CancellationLocal();
        var point = Point();
        if (uncertainLocal)
        {
            var lanes = local.Components.ToArray();
            lanes[0] = Bound.FromBounds(2, 3);
            lanes[4] = Bound.FromBounds(-2, -1);
            local = new SceneAffineMatrixEnvelope(lanes);
        }
        else
        {
            point[0] = point[1] = Bound.FromBounds(1, 2);
        }

        var rounding = new double[16];
        rounding[0] = rounding[4] = .125;
        var record = Assert.IsType<SceneHierarchyPointComparison>(SceneHierarchyPointComparison.TryCreateDestination(
            reference, local, null, null, Contributions(local, reference, null, null, rounding), rounding));
        var errors = new double[3];
        Assert.True(record.TryEnclose(point, null, errors, TestContext.Current.CancellationToken));
        var expected = uncertainLocal ? 1.25 : 1.5;
        Assert.InRange(errors[0], expected, expected + 1e-11);
    }

    /// <summary>
    ///     A qualified child preserves a legacy parent's complete contribution rather than reinterpreting that array as
    ///     rounding.
    /// </summary>
    [Fact]
    public void MixedDestinationRecordsKeepTheLegacyParentLoss()
    {
        var reference = Envelope(Matrix4x4.Identity);
        var parentLocal = Envelope(Matrix4x4.CreateTranslation(.5f, 0, 0));
        var parentLoss = new double[16];
        parentLoss[12] = .5;
        var parentRecord = Assert.IsType<SceneHierarchyPointComparison>(
            SceneHierarchyPointComparison.TryCreateDestination(
                reference, parentLocal, null, null, parentLoss));
        var parent = new SceneHierarchyNodeError(reference, new double[16], parentLoss, reference,
            new double[16], reference, parentLocal) { DestinationPointComparison = parentRecord };
        var local = CancellationLocal();
        var rounding = new double[16];
        rounding[0] = .125;
        rounding[4] = .25;
        var child = Assert.IsType<SceneHierarchyPointComparison>(SceneHierarchyPointComparison.TryCreateDestination(
            reference, local, parent, null, Contributions(local, reference, parent, null, rounding), rounding));
        var errors = new double[3];
        Assert.True(child.TryEnclose(Point(), null, errors, TestContext.Current.CancellationToken));
        Assert.InRange(errors[0], .875, .87500000001);
        Assert.Equal(2, child.Depth);
    }

    /// <summary>A mismatched decomposition retains the exact original unsigned contribution interpretation.</summary>
    [Fact]
    public void MismatchedRoundingFallsBackToOriginalContributions()
    {
        var reference = Envelope(Matrix4x4.Identity);
        var local = CancellationLocal();
        var rounding = new double[16];
        rounding[0] = .125;
        rounding[4] = .25;
        var contributions = Contributions(local, reference, null, null, rounding);
        contributions[0] += 1;
        var legacy = Assert.IsType<SceneHierarchyPointComparison>(SceneHierarchyPointComparison.TryCreateDestination(
            reference, local, null, null, contributions));
        var mismatch = Assert.IsType<SceneHierarchyPointComparison>(SceneHierarchyPointComparison.TryCreateDestination(
            reference, local, null, null, contributions, rounding));
        var invalid = Assert.IsType<SceneHierarchyPointComparison>(SceneHierarchyPointComparison.TryCreateDestination(
            reference, local, null, null, contributions, new double[15]));
        rounding[0] = double.NaN;
        var nonfinite = Assert.IsType<SceneHierarchyPointComparison>(SceneHierarchyPointComparison.TryCreateDestination(
            reference, local, null, null, contributions, rounding));
        var expected = new double[3];
        Assert.True(legacy.TryEnclose(Point(), null, expected, TestContext.Current.CancellationToken));
        Assert.InRange(expected[0], 3.375, 3.37500000001);
        foreach (var record in new[] { mismatch, invalid, nonfinite })
        {
            var errors = new double[3];
            Assert.True(record.TryEnclose(Point(), null, errors, TestContext.Current.CancellationToken));
            Assert.Equal(expected, errors);
        }

        contributions[0] = double.PositiveInfinity;
        Assert.Null(SceneHierarchyPointComparison.TryCreateDestination(reference, local, null, null, contributions,
            new double[16]));
    }

    /// <summary>
    ///     Finite signed cancellation cannot authorize an overflowing original sum, a foreign output or canceled
    ///     publication.
    /// </summary>
    [Fact]
    public void OriginalTraversalAndCancellationRemainMandatory()
    {
        var reference = Envelope(Matrix4x4.Identity);
        var local = CancellationLocal();
        var rounding = new double[16];
        var record = Assert.IsType<SceneHierarchyPointComparison>(SceneHierarchyPointComparison.TryCreateDestination(
            reference, local, null, null, Contributions(local, reference, null, null, rounding), rounding));
        var errors = Sentinels.ToArray();
        Assert.False(record.TryEnclose(Point(), Output(), errors, TestContext.Current.CancellationToken));
        Assert.Equal(Sentinels, errors);
        using var canceled = new CancellationTokenSource();
        canceled.Cancel();
        Assert.Equal(canceled.Token, Assert.Throws<OperationCanceledException>(() =>
            record.TryEnclose(Point(), null, errors, canceled.Token)).CancellationToken);
        Assert.Equal(Sentinels, errors);
        var point = Point();
        point[0] = point[1] = Bound.Exact(double.MaxValue / 2);
        Assert.False(record.TryEnclose(point, null, errors, TestContext.Current.CancellationToken));
        Assert.Equal(Sentinels, errors);
    }

    /// <summary>Supplies the unchanged original preparation calculation as input premises for focused internal-record tests.</summary>
    private static double[] Contributions(SceneAffineMatrixEnvelope local, SceneAffineMatrixEnvelope reference,
        SceneHierarchyNodeError? parent, SceneHierarchyOutputTransform? output, double[] rounding)
    {
        var parentReference = parent?.ReferenceWorld ?? output?.IdealSourceTransform;
        var ideal = SceneHierarchyArithmetic.Nodes(local);
        if (parentReference is not null)
        {
            ideal = SceneHierarchyArithmetic.ExactProduct(ideal, SceneHierarchyArithmetic.Nodes(parentReference));
        }

        var result = new double[16];
        for (var lane = 0; lane < result.Length; lane++)
        {
            if ((lane & 3) != 3)
            {
                result[lane] =
                    SceneHierarchyArithmetic.Sum((ideal[lane].Value - reference.Components[lane]).Magnitude(),
                        rounding[lane]);
            }
        }

        return result;
    }

    /// <summary>Creates opposite unit local defects in the first two rows of the X column.</summary>
    private static SceneAffineMatrixEnvelope CancellationLocal()
    {
        var matrix = Matrix4x4.Identity;
        matrix.M11 = 2;
        matrix.M21 = -1;
        return Envelope(matrix);
    }

    /// <summary>Retains a nonunit ideal root and one independently charged exact translation error.</summary>
    private static SceneHierarchyOutputTransform Output()
    {
        var errors = new double[16];
        errors[12] = .125;
        return new SceneHierarchyOutputTransform(Envelope(Matrix4x4.CreateScale(2)),
            Envelope(Matrix4x4.CreateScale(2) * Matrix4x4.CreateTranslation(.125f, 0, 0)), errors);
    }

    /// <summary>Produces a deliberately loose complete image so copy tests exercise the full local traversal.</summary>
    private static SceneAffineMatrixEnvelope BroadRuntime()
    {
        var lanes = new Bound[16];
        for (var lane = 0; lane < lanes.Length; lane++)
        {
            if ((lane & 3) != 3)
            {
                lanes[lane] = Bound.FromBounds(-100, 100);
            }
        }

        lanes[15] = Bound.Exact(1);
        return new SceneAffineMatrixEnvelope(lanes);
    }

    /// <summary>Creates uniform nonnegative bounds with the structural zero affine border.</summary>
    private static double[] Uniform(double value)
    {
        var result = new double[16];
        for (var lane = 0; lane < result.Length; lane++)
        {
            if ((lane & 3) != 3)
            {
                result[lane] = value;
            }
        }

        return result;
    }

    /// <summary>Creates the exact point selecting both opposing local-defect rows.</summary>
    private static Bound[] Point()
    {
        return [Bound.Exact(1), Bound.Exact(1), Bound.Exact(0), Bound.Exact(1)];
    }

    /// <summary>Owns one exact stored matrix image.</summary>
    private static SceneAffineMatrixEnvelope Envelope(Matrix4x4 value)
    {
        return SceneAffineMatrixEnvelope.FromMatrix(value);
    }
}
