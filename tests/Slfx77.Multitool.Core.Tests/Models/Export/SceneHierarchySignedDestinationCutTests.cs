// SPDX-License-Identifier: 0BSD

using System.Numerics;
using Slfx77.Multitool.Core.Models.Export;
using Xunit;
using Bound = Slfx77.Multitool.Core.Models.Export.SceneClockInterval;

namespace Slfx77.Multitool.Core.Tests;

/// <summary>Checks signed completed destination cuts without removing uncertainty or separately charged descendant losses.</summary>
public sealed class SceneHierarchySignedDestinationCutTests
{
    private static readonly int[] IndependentCutDepths = [2, 1, 0];

    private static readonly SceneHierarchyPointBoundKind[] IndependentCutKinds =
    [
        SceneHierarchyPointBoundKind.SignedCut, SceneHierarchyPointBoundKind.SignedCut,
        SceneHierarchyPointBoundKind.DestinationPath
    ];

    /// <summary>
    ///     The production hierarchy attaches complete actual images whose opposing component deviations cancel for a
    ///     point.
    /// </summary>
    [Fact]
    public void SourceWorldCertificateAttachesSignedDestinationImages()
    {
        var token = TestContext.Current.CancellationToken;
        var reference = Identity();
        var actual = CancellationMatrix();
        var runtime = SceneAffineMatrixEnvelope.FromMatrix(actual);
        var node = Assert.Single(SceneHierarchyArithmeticCertificate.EncloseSourceWorlds([reference],
            [new SceneHierarchyDestinationNode(null, [runtime])], null, token));
        var signed = new double[3];
        Assert.True(node.TryContractDestinationPoint(Point(), null, signed, token));
        Assert.All(signed, static error => Assert.InRange(error, 0, 1e-12));
        Assert.IsType<SceneHierarchyPointComparison>(node.DestinationPointComparison);
        // Build the original component-only recurrence explicitly; copies preserve qualified local evidence.
        var unsigned = Assert.IsType<SceneHierarchyPointComparison>(SceneHierarchyPointComparison.TryCreateDestination(
                reference, runtime, null, null, node.DestinationErrors.ToArray()))
            .WithCompletedMatrixComparison(node.DestinationErrors.ToArray());
        var previous = new double[3];
        Assert.True(unsigned.TryEnclose(Point(), null, previous, token));
        Assert.All(previous, static error => Assert.InRange(error, 2, 2.000000000001));
        Assert.Equal(new Vector3(1, 1, 0), Vector3.Transform(new Vector3(1, 1, 0), actual));
        Assert.Equal(runtime.Components, node.DestinationRuntimeWorld.Components);
        Assert.Same(reference, node.ReferenceWorld);
        Assert.Equal(1, node.DestinationPointComparisonWork);
        Assert.Null(node.PointComparison);
    }

    /// <summary>Same-sign deviations and uncertain points or images retain their full independent ranges.</summary>
    /// <param name="scenario">
    ///     Same-sign constants, opposing uncertain image lanes, or opposing constants with uncertain point
    ///     coefficients.
    /// </param>
    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    public void SignedCutsRetainUncertainty(int scenario)
    {
        var reference = Identity();
        var lanes = reference.Components.ToArray();
        lanes[0] = Bound.Exact(2);
        lanes[4] = Bound.Exact(scenario == 0 ? 1 : -1);
        if (scenario == 1)
        {
            lanes[0] = Bound.FromBounds(2, 3);
            lanes[4] = Bound.FromBounds(-2, -1);
        }

        var runtime = new SceneAffineMatrixEnvelope(lanes);
        var node = Assert.Single(SceneHierarchyArithmeticCertificate.EncloseSourceWorlds([reference],
            [new SceneHierarchyDestinationNode(null, [runtime])], null, TestContext.Current.CancellationToken));
        var point = Point();
        if (scenario == 2)
        {
            point[0] = point[1] = Bound.FromBounds(1, 2);
        }

        var errors = new double[3];
        Assert.True(node.TryContractDestinationPoint(point, null, errors, TestContext.Current.CancellationToken));
        var expected = scenario == 0 ? 2d : 1d;
        Assert.InRange(errors[0], expected, expected + 1e-12);
        Assert.InRange(errors[1], 0, 1e-12);
        Assert.InRange(errors[2], 0, 1e-12);
    }

    /// <summary>
    ///     Signed and direct destination-path cuts retain independent axis winners and all strict-descendant
    ///     contributions.
    /// </summary>
    [Fact]
    public void SignedCutsKeepDescendantPrefixAndIndependentAxisWinners()
    {
        var reference = Identity();
        var root = Complete(reference, null, Contributions(10), CutRuntime(1, 9, 9));
        var middle = Complete(reference, root, Translation(1), CutRuntime(7, 2, 7));
        var leaf = Complete(reference, middle, Translation(1), CutRuntime(9, 9, 1));
        var recurrence = Assert.IsType<SceneHierarchyPointComparison>(leaf.DestinationPointComparison);
        var errors = new double[3];
        var cuts = new int[3];
        var diagnostics = new SceneHierarchyPointAxisAttribution[3];
        Assert.True(recurrence.TryEnclose(Point(), null, errors, cuts, diagnostics,
            TestContext.Current.CancellationToken));
        var withoutDiagnostics = new double[3];
        var withoutDiagnosticCuts = new int[3];
        Assert.True(recurrence.TryEnclose(Point(), null, withoutDiagnostics, withoutDiagnosticCuts,
            TestContext.Current.CancellationToken));
        Assert.Equal(withoutDiagnostics, errors);
        Assert.Equal(withoutDiagnosticCuts, cuts);
        Assert.InRange(errors[0], 3, 3.000000000001);
        Assert.InRange(errors[1], 3, 3.000000000001);
        Assert.InRange(errors[2], 1, 1.000000000001);
        Assert.Equal(IndependentCutDepths, cuts);
        Assert.Equal(2, diagnostics[0].CutDepth);
        Assert.InRange(diagnostics[0].Prefix, 2, 2.000000000001);
        Assert.InRange(diagnostics[0].Tail, 1, 1.000000000001);
        Assert.Equal(0d, diagnostics[0].DescendantRoundoff);
        Assert.Equal(-1, diagnostics[0].LargestLocalRoundoffDepth);
        Assert.Equal(3, leaf.DestinationPointComparisonWork);
        SceneHierarchyNodeError[] winners = [root, middle, leaf];
        var middlePoint = new Bound[4];
        var rootPoint = new Bound[4];
        Assert.True(SceneHierarchyPointComparison.TransformPoint(Point(), reference, middlePoint));
        Assert.True(SceneHierarchyPointComparison.TransformPoint(middlePoint, reference, rootPoint));
        Bound[][] winningPoints = [rootPoint, middlePoint, Point()];
        for (var axis = 0; axis < 3; axis++)
        {
            var expectedKind = IndependentCutKinds[axis];
            var actualKind = diagnostics[axis].Kind;
            Assert.True(actualKind == expectedKind, $"Axis {axis}: expected {expectedKind}, got {actualKind}.");
            var operands = diagnostics[axis].CutOperands;
            if (expectedKind == SceneHierarchyPointBoundKind.DestinationPath)
            {
                // The leaf path wins Z before unqualified local rounding disables later path candidates.
                Assert.False(operands.Available, $"Axis {axis}: {actualKind} must not retain signed-cut operands.");
                continue;
            }

            Assert.True(operands.Available, $"Axis {axis}: {actualKind} must retain all signed-cut operand rows.");
            Assert.Equal(0d, operands.SignedPrefix.Low);
            Assert.Equal(0d, operands.SignedPrefix.High);
            Assert.Equal(diagnostics[axis].SignedDifferenceLow, operands.SignedCut.Low);
            Assert.Equal(diagnostics[axis].SignedDifferenceHigh, operands.SignedCut.High);
            SceneHierarchyPointCutRow[] rows = [operands.Row0, operands.Row1, operands.Row2, operands.Row3];
            for (var row = 0; row < rows.Length; row++)
            {
                var lane = row * 4 + axis;
                Assert.Equal(winningPoints[axis][row], rows[row].Point);
                Assert.Equal(winners[axis].DestinationRuntimeWorld.Components[lane], rows[row].Runtime);
                Assert.Equal(reference.Components[lane], rows[row].Reference);
                Assert.Equal(winners[axis].DestinationErrors[lane], rows[row].ComponentError);
            }
        }

        // All three admitted world boxes include this same stored execution; descendants may be identity copies.
        var actual = CancellationMatrix() * Matrix4x4.Identity * Matrix4x4.Identity;
        Assert.Equal(new Vector3(1, 1, 0), Vector3.Transform(new Vector3(1, 1, 0), actual));
    }

    /// <summary>Certified symmetric bounds narrow a broad signed image; a disjoint unused lane disables that image atomically.</summary>
    [Fact]
    public void SymmetricIntersectionNarrowsOrDeclinesTheSignedCandidate()
    {
        var reference = Identity();
        var original = Destination(reference, null, Contributions(10));
        var runtime = reference.Components.ToArray();
        runtime[0] = Bound.FromBounds(1, 11);
        runtime[4] = Bound.Exact(-1);
        var comparison = new double[16];
        comparison[0] = comparison[4] = 1;
        var completed = original.WithCompletedDestinationComparison(reference,
            new SceneAffineMatrixEnvelope(runtime), null, comparison);
        Array.Fill(comparison, double.NaN);
        var errors = new double[3];
        Assert.True(completed.TryEnclose(Point(), null, errors, TestContext.Current.CancellationToken));
        Assert.InRange(errors[0], 1, 1.000000000001);

        comparison = new double[16];
        comparison[0] = comparison[4] = 1;
        runtime[0] = Bound.Exact(2);
        runtime[8] = Bound.Exact(1); // q.Z is zero, but its incompatible component must still reject attachment.
        var declined = original.WithCompletedDestinationComparison(reference,
            new SceneAffineMatrixEnvelope(runtime), null, comparison);
        Assert.True(declined.TryEnclose(Point(), null, errors, TestContext.Current.CancellationToken));
        Assert.InRange(errors[0], 2, 2.000000000001);
        Assert.InRange(errors[1], 0, 1e-12);
        Assert.InRange(errors[2], 0, 1e-12);
    }

    /// <summary>
    ///     Numeric equality cannot substitute for exact destination reference/output ownership, nor qualify a source
    ///     recurrence.
    /// </summary>
    [Fact]
    public void SignedAttachmentRequiresDestinationAndExactOwners()
    {
        var reference = Identity();
        var runtime = SceneAffineMatrixEnvelope.FromMatrix(CancellationMatrix());
        var output = new SceneHierarchyOutputTransform(reference, reference, new double[16]);
        var otherOutput = new SceneHierarchyOutputTransform(reference, reference, new double[16]);
        var original = Assert.IsType<SceneHierarchyPointComparison>(SceneHierarchyPointComparison.TryCreateDestination(
            reference, runtime, null, output, Contributions(10)));
        var comparison = Contributions(2);
        Assert.Same(original, original.WithCompletedDestinationComparison(
            new SceneAffineMatrixEnvelope(reference.Components),
            runtime, output, comparison));
        Assert.Same(original, original.WithCompletedDestinationComparison(reference, runtime, otherOutput, comparison));
        Assert.Same(original, original.WithCompletedDestinationComparison(reference, null!, output, comparison));
        Assert.Same(original, original.WithCompletedDestinationComparison(reference, runtime, output, new double[15]));
        comparison[15] = double.NaN;
        Assert.Same(original, original.WithCompletedDestinationComparison(reference, runtime, output, comparison));
        var source = Assert.IsType<SceneHierarchyPointComparison>(SceneHierarchyPointComparison.TryCreate(reference,
            null, null, Contributions(10)));
        Assert.Same(source, source.WithCompletedDestinationComparison(reference, runtime, null, Contributions(2)));
        Assert.Same(source, source.WithCompletedDestinationComparison(null!, runtime, null, Contributions(2)));
    }

    /// <summary>A zero signed cut cannot publish across a canceled, mismatched or overflowing complete original traversal.</summary>
    [Fact]
    public void SignedCutDoesNotBypassPublicationGuards()
    {
        var token = TestContext.Current.CancellationToken;
        var reference = Identity();
        var root = Complete(reference, null, Contributions(10), CutRuntime(0, 0, 0));
        var original = Assert.IsType<SceneHierarchyPointComparison>(root.DestinationPointComparison);
        double[] errors = [7, 8, 9];
        var output = new SceneHierarchyOutputTransform(reference, reference, new double[16]);
        Assert.False(original.TryEnclose(Point(), output, errors, token));
        Assert.Equal(new double[] { 7, 8, 9 }, errors);
        using var canceled = new CancellationTokenSource();
        canceled.Cancel();
        Assert.Equal(canceled.Token, Assert.Throws<OperationCanceledException>(() =>
            original.TryEnclose(Point(), null, errors, canceled.Token)).CancellationToken);
        Assert.Equal(new double[] { 7, 8, 9 }, errors);

        var scale = SceneAffineMatrixEnvelope.FromMatrix(Matrix4x4.CreateScale(2));
        var child = Assert.IsType<SceneHierarchyPointComparison>(SceneHierarchyPointComparison.TryCreateDestination(
                reference, scale, root, null, Contributions(double.MaxValue)))
            .WithCompletedDestinationComparison(reference, reference, null, new double[16]);
        Bound[] overflow = [Bound.Exact(double.MaxValue), Bound.Exact(0), Bound.Exact(0), Bound.Exact(1)];
        Assert.False(child.TryEnclose(overflow, null, errors, token));
        Assert.Equal(new double[] { 7, 8, 9 }, errors);
    }

    /// <summary>
    ///     Builds a destination-only root or identity-child recurrence with independently conservative local
    ///     contributions.
    /// </summary>
    private static SceneHierarchyPointComparison Destination(SceneAffineMatrixEnvelope reference,
        SceneHierarchyNodeError? parent, double[] contributions)
    {
        return Assert.IsType<SceneHierarchyPointComparison>(
            SceneHierarchyPointComparison.TryCreateDestination(reference, parent is null
                ? SceneAffineMatrixEnvelope.FromMatrix(CancellationMatrix())
                : Identity(), parent, null, contributions));
    }

    /// <summary>Retains a conservative complete world image and its exact matching destination reference.</summary>
    private static SceneHierarchyNodeError Complete(SceneAffineMatrixEnvelope reference,
        SceneHierarchyNodeError? parent,
        double[] contributions, SceneAffineMatrixEnvelope runtime)
    {
        var comparison = new double[16];
        for (var lane = 0; lane < comparison.Length; lane++)
        {
            if ((lane & 3) != 3)
            {
                comparison[lane] = (runtime.Components[lane] - reference.Components[lane]).Magnitude();
            }
        }

        var recurrence = Destination(reference, parent, contributions)
            .WithCompletedDestinationComparison(reference, runtime, null, comparison);
        return new SceneHierarchyNodeError(reference, new double[16], comparison, reference, new double[16], reference,
            runtime)
        {
            DestinationPointComparison = recurrence
        };
    }

    /// <summary>Provides independent positive uncertainty around an actual cancelling matrix, with known point-tail radii.</summary>
    private static SceneAffineMatrixEnvelope CutRuntime(double x, double y, double z)
    {
        var lanes = SceneAffineMatrixEnvelope.FromMatrix(CancellationMatrix()).Components.ToArray();
        lanes[0] = Bound.FromBounds(2, 2 + x);
        lanes[1] = Bound.FromBounds(1, 1 + y);
        lanes[2] = Bound.FromBounds(1, 1 + z);
        return new SceneAffineMatrixEnvelope(lanes);
    }

    /// <summary>Stores opposite unit deviations in the first two rows of each output column.</summary>
    private static Matrix4x4 CancellationMatrix()
    {
        return new Matrix4x4(2, 1, 1, 0, -1, 0, -1, 0, 0, 0, 1, 0, 0, 0, 0, 1);
    }

    /// <summary>Creates a privately owned exact identity reference.</summary>
    private static SceneAffineMatrixEnvelope Identity()
    {
        return SceneAffineMatrixEnvelope.FromMatrix(Matrix4x4.Identity);
    }

    /// <summary>Creates the point whose first two component deviations cancel.</summary>
    private static Bound[] Point()
    {
        return [Bound.Exact(1), Bound.Exact(1), Bound.Exact(0), Bound.Exact(1)];
    }

    /// <summary>Creates a finite local contribution on every nonborder component.</summary>
    private static double[] Contributions(double value)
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

    /// <summary>Creates a separate descendant loss on the three translation components.</summary>
    private static double[] Translation(double value)
    {
        var result = new double[16];
        result[12] = result[13] = result[14] = value;
        return result;
    }
}
