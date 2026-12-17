// SPDX-License-Identifier: 0BSD

using System.Numerics;
using Slfx77.Multitool.Core.Models.Export;
using Xunit;
using Bound = Slfx77.Multitool.Core.Models.Export.SceneClockInterval;

namespace Slfx77.Multitool.Core.Tests;

/// <summary>Checks complete destination paths across distinct source references without discarding executed losses.</summary>
public sealed class SceneHierarchyDestinationPathTests
{
    private static readonly double[] Sentinels = [7, 8, 9];
    private static readonly float[] ParentScales = [2, 2.5f, 3];

    private static readonly SceneHierarchyPointBoundKind[] DirectKinds =
        [SceneHierarchyPointBoundKind.DestinationPath, SceneHierarchyPointBoundKind.DestinationRoot];

    private static readonly SceneHierarchyPointAxisAttribution DiagnosticSentinel = new()
        { Kind = SceneHierarchyPointBoundKind.ComponentCut, CutDepth = 99, Prefix = 7, Tail = 8 };

    /// <summary>A completed ancestor image retains a cancellation lost by separate local defects and matrix components.</summary>
    /// <param name="helper">Includes independently executed nonzero Float32 helper rounding.</param>
    /// <param name="converted">Includes a nonunit ideal output and a distinct actual output-root translation.</param>
    [Theory]
    [InlineData(false, false)]
    [InlineData(true, false)]
    [InlineData(false, true)]
    [InlineData(true, true)]
    public void AncestorRuntimeCutCancelsAcrossDifferentReferences(bool helper, bool converted)
    {
        var token = TestContext.Current.CancellationToken;
        var output = converted ? Output() : null;
        var nodes = CreateNodes(helper, output);
        var child = nodes[1];
        var errors = new double[3];
        Assert.True(child.TryContractDestinationPoint(Point(), output, errors, token));
        var rootLoss = converted ? .125 : 0;
        Assert.InRange(errors[0], rootLoss, rootLoss + .00001);
        Assert.InRange(errors[1], 0, .00001);
        Assert.InRange(errors[2], 0, .00001);
        Assert.Equal(2, child.DestinationPointComparisonWork);

        var recurrence = Assert.IsType<SceneHierarchyPointComparison>(child.DestinationPointComparison);
        var diagnosticErrors = new double[3];
        var originalCuts = new int[3];
        var diagnosticCuts = new int[3];
        var diagnostics = new SceneHierarchyPointAxisAttribution[3];
        Assert.True(recurrence.TryEnclose(Point(), output, errors, originalCuts, token));
        Assert.True(recurrence.TryEnclose(Point(), output, diagnosticErrors, diagnosticCuts, diagnostics, token));
        Assert.Equal(errors, diagnosticErrors);
        Assert.Equal(originalCuts, diagnosticCuts);
        Assert.Contains(diagnostics[0].Kind, DirectKinds);
        Assert.Equal(diagnosticCuts[0], diagnostics[0].CutDepth);
        Assert.True(diagnostics[0].HasSignedDifference);
        Assert.InRange(diagnostics[0].LargestLocalRoundoff, 0, diagnostics[0].DescendantRoundoff);
        Assert.InRange(Math.Abs(diagnostics[0].Prefix + diagnostics[0].Tail - errors[0]), 0, 1e-11);
        Assert.InRange(diagnostics[0].SignedDifferenceLow, -errors[0], errors[0]);
        Assert.InRange(diagnostics[0].SignedDifferenceHigh, -errors[0], errors[0]);

        // This legacy child keeps the identical completed image but cannot advance a qualified path to its parent.
        var h = helper ? 1.1f : 1f;
        var helperMatrix = Matrix4x4.CreateScale(h, 1, 1);
        var legacy = Assert.IsType<SceneHierarchyPointComparison>(SceneHierarchyPointComparison.TryCreateDestination(
                child.ReferenceWorld, Envelope(Shear() * helperMatrix), nodes[0], output, Uniform(100)))
            .WithCompletedDestinationComparison(child.ReferenceWorld, child.DestinationRuntimeWorld, output,
                child.DestinationErrors.ToArray());
        var previous = new double[3];
        Assert.True(legacy.TryEnclose(Point(), output, previous, token));
        Assert.True(previous[0] > .9);

        var actualRoot = converted
            ? Matrix4x4.CreateScale(2) * Matrix4x4.CreateTranslation(.125f, 0, 0)
            : Matrix4x4.Identity;
        var idealOutput = converted ? Matrix4x4.CreateScale(2) : Matrix4x4.Identity;
        var sourcePoint = Vector3.Transform(new Vector3(1, 1, 0), Matrix4x4.CreateTranslation(-1, 0, 0) * idealOutput);
        foreach (var scale in ParentScales)
        {
            var actualParent = Matrix4x4.CreateScale(scale, 1, 1) * actualRoot;
            var actualChild = Shear() * helperMatrix * actualParent;
            var actualPoint = Vector3.Transform(new Vector3(1, 1, 0), actualChild);
            for (var axis = 0; axis < 3; axis++)
            {
                Assert.InRange(Math.Abs((double)actualPoint[axis] - sourcePoint[axis]), 0, errors[axis]);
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

    /// <summary>A legacy ancestor can supply its completed image but cannot extend a path through its unsplit local bounds.</summary>
    [Fact]
    public void CompletedLegacyAncestorMayEndButNotExtendQualifiedPath()
    {
        var nodes = CreateNodes(false, null);
        var root = nodes[0];
        var local = Envelope(Shear());
        var withImage = LegacyParent(root, true);
        var withoutImage = LegacyParent(root, false);
        var rounding = new double[16];
        var withCut = Assert.IsType<SceneHierarchyPointComparison>(SceneHierarchyPointComparison.TryCreateDestination(
            nodes[1].ReferenceWorld, local, withImage, null,
            Contributions(local, nodes[1].ReferenceWorld, withImage.ReferenceWorld, rounding), rounding));
        var withoutCut = Assert.IsType<SceneHierarchyPointComparison>(
            SceneHierarchyPointComparison.TryCreateDestination(
                nodes[1].ReferenceWorld, local, withoutImage, null,
                Contributions(local, nodes[1].ReferenceWorld, withoutImage.ReferenceWorld, rounding), rounding));
        var errors = new double[3];
        var previous = new double[3];
        Assert.True(withCut.TryEnclose(Point(), null, errors, TestContext.Current.CancellationToken));
        Assert.True(withoutCut.TryEnclose(Point(), null, previous, TestContext.Current.CancellationToken));
        Assert.InRange(errors[0], 0, 1e-10);
        Assert.True(previous[0] > .9);
        Assert.InRange(errors[1], 0, 1e-10);
        Assert.InRange(errors[2], 0, 1e-10);
    }

    /// <summary>Available complete paths cannot publish through foreign ownership, cancellation or original unsigned overflow.</summary>
    [Fact]
    public void AvailablePathCannotBypassOriginalAdmissionOrCancellation()
    {
        var token = TestContext.Current.CancellationToken;
        var record =
            Assert.IsType<SceneHierarchyPointComparison>(CreateNodes(false, null)[1].DestinationPointComparison);
        var errors = Sentinels.ToArray();
        var diagnostics = new[] { DiagnosticSentinel, DiagnosticSentinel, DiagnosticSentinel };
        Assert.False(record.TryEnclose(Point(), Output(), errors, [], diagnostics, token));
        Assert.Equal(Sentinels, errors);
        Assert.All(diagnostics, static value => Assert.Equal(DiagnosticSentinel, value));
        using var canceled = new CancellationTokenSource();
        canceled.Cancel();
        Assert.Equal(canceled.Token, Assert.Throws<OperationCanceledException>(() =>
            record.TryEnclose(Point(), null, errors, [], diagnostics, canceled.Token)).CancellationToken);
        Assert.Equal(Sentinels, errors);
        Assert.All(diagnostics, static value => Assert.Equal(DiagnosticSentinel, value));

        // The complete exact identity image permits a finite direct comparison; original conservative row charges overflow.
        var identity = Envelope(Matrix4x4.Identity);
        var overflowing = Assert.IsType<SceneHierarchyPointComparison>(
                SceneHierarchyPointComparison.TryCreateDestination(
                    identity, identity, null, null, Uniform(double.MaxValue)))
            .WithCompletedDestinationComparison(identity, identity, null, new double[16]);
        Assert.False(overflowing.TryEnclose(Point(), null, errors, [], diagnostics, token));
        Assert.Equal(Sentinels, errors);
        Assert.All(diagnostics, static value => Assert.Equal(DiagnosticSentinel, value));
    }

    /// <summary>An invalid diagnostic destination cannot partially overwrite caller results.</summary>
    [Fact]
    public void InvalidDiagnosticLengthPreservesCallerResults()
    {
        var record =
            Assert.IsType<SceneHierarchyPointComparison>(CreateNodes(false, null)[1].DestinationPointComparison);
        var errors = Sentinels.ToArray();
        var diagnostics = new[] { DiagnosticSentinel };
        Assert.Throws<ArgumentException>(() => record.TryEnclose(Point(), null, errors, [], diagnostics,
            TestContext.Current.CancellationToken));
        Assert.Equal(Sentinels, errors);
        Assert.Equal(DiagnosticSentinel, Assert.Single(diagnostics));
    }

    /// <summary>Uses deliberately different source references while the actual destination point cancels at its parent.</summary>
    /// <param name="helper">Adds a stored 1.1 scale factor.</param>
    /// <param name="output">The original shared output owner.</param>
    private static IReadOnlyList<SceneHierarchyNodeError> CreateNodes(bool helper,
        SceneHierarchyOutputTransform? output)
    {
        var root = Envelope(Matrix4x4.Identity).Components.ToArray();
        root[0] = Bound.FromBounds(2, 3);
        SceneAffineMatrixEnvelope[] factors = helper
            ? [Envelope(Shear()), Envelope(Matrix4x4.CreateScale(1.1f, 1, 1))]
            : [Envelope(Shear())];
        return SceneHierarchyArithmeticCertificate.EncloseSourceWorlds(
            [Envelope(Matrix4x4.CreateTranslation(5, 0, 0)), Envelope(Matrix4x4.CreateTranslation(-1, 0, 0))],
            [
                new SceneHierarchyDestinationNode(null, [new SceneAffineMatrixEnvelope(root)]),
                new SceneHierarchyDestinationNode(0, factors)
            ], output, TestContext.Current.CancellationToken);
    }

    /// <summary>Builds conservative legacy local evidence, optionally retaining its independently completed runtime image.</summary>
    private static SceneHierarchyNodeError LegacyParent(SceneHierarchyNodeError original, bool retainImage)
    {
        var recurrence = Assert.IsType<SceneHierarchyPointComparison>(
            SceneHierarchyPointComparison.TryCreateDestination(
                original.ReferenceWorld, original.DestinationRuntimeWorld, null, null, Uniform(100)));
        if (retainImage)
        {
            recurrence = recurrence.WithCompletedDestinationComparison(original.ReferenceWorld,
                original.DestinationRuntimeWorld, null, original.DestinationErrors.ToArray());
        }

        return new SceneHierarchyNodeError(original.ReferenceWorld, new double[16],
            original.DestinationErrors.ToArray(),
            original.ReferenceWorld, new double[16], original.ReferenceWorld, original.DestinationRuntimeWorld)
        {
            DestinationPointComparison = recurrence
        };
    }

    /// <summary>Supplies the original component-only admission calculation for a fixture with exact sign-change execution.</summary>
    private static double[] Contributions(SceneAffineMatrixEnvelope local, SceneAffineMatrixEnvelope reference,
        SceneAffineMatrixEnvelope parentReference, double[] rounding)
    {
        var ideal = SceneHierarchyArithmetic.ExactProduct(SceneHierarchyArithmetic.Nodes(local),
            SceneHierarchyArithmetic.Nodes(parentReference));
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

    /// <summary>Maps the queried point to zero X before the uncertain parent scale.</summary>
    private static Matrix4x4 Shear()
    {
        var matrix = Matrix4x4.Identity;
        matrix.M21 = -1;
        return matrix;
    }

    /// <summary>Separates an ideal nonunit output from an actual independently charged translation.</summary>
    private static SceneHierarchyOutputTransform Output()
    {
        var errors = new double[16];
        errors[12] = .125;
        return new SceneHierarchyOutputTransform(Envelope(Matrix4x4.CreateScale(2)),
            Envelope(Matrix4x4.CreateScale(2) * Matrix4x4.CreateTranslation(.125f, 0, 0)), errors);
    }

    /// <summary>Creates conservative finite local bounds with a structural zero affine border.</summary>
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

    /// <summary>Selects both cancelling destination rows and the complete source translation.</summary>
    private static Bound[] Point()
    {
        return [Bound.Exact(1), Bound.Exact(1), Bound.Exact(0), Bound.Exact(1)];
    }

    /// <summary>Owns an exact stored matrix image.</summary>
    private static SceneAffineMatrixEnvelope Envelope(Matrix4x4 value)
    {
        return SceneAffineMatrixEnvelope.FromMatrix(value);
    }
}
