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

        var actualRoot = converted ? Matrix4x4.CreateScale(2) * Matrix4x4.CreateTranslation(.125f, 0, 0)
            : Matrix4x4.Identity;
        var idealOutput = converted ? Matrix4x4.CreateScale(2) : Matrix4x4.Identity;
        var sourcePoint = Vector3.Transform(new Vector3(1, 1, 0), Matrix4x4.CreateTranslation(-1, 0, 0) * idealOutput);
        foreach (var scale in ParentScales)
        {
            var actualParent = Matrix4x4.CreateScale(scale, 1, 1) * actualRoot;
            var actualChild = Shear() * (helperMatrix * actualParent);
            var actualPoint = Vector3.Transform(new Vector3(1, 1, 0), actualChild);
            for (var axis = 0; axis < 3; axis++)
                Assert.InRange(Math.Abs((double)actualPoint[axis] - sourcePoint[axis]), 0, errors[axis]);
        }
        if (helper)
        {
            var operand = converted ? 6f : 3f;
            var actualRoundoff = Math.Abs((double)(operand * h) - (double)operand * h);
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
        var withoutCut = Assert.IsType<SceneHierarchyPointComparison>(SceneHierarchyPointComparison.TryCreateDestination(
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
        var record = Assert.IsType<SceneHierarchyPointComparison>(CreateNodes(false, null)[1].DestinationPointComparison);
        var errors = Sentinels.ToArray();
        Assert.False(record.TryEnclose(Point(), Output(), errors, token));
        Assert.Equal(Sentinels, errors);
        using var canceled = new CancellationTokenSource();
        canceled.Cancel();
        Assert.Equal(canceled.Token, Assert.Throws<OperationCanceledException>(() =>
            record.TryEnclose(Point(), null, errors, canceled.Token)).CancellationToken);
        Assert.Equal(Sentinels, errors);

        // The complete exact identity image permits a finite direct comparison; original conservative row charges overflow.
        var identity = Envelope(Matrix4x4.Identity);
        var overflowing = Assert.IsType<SceneHierarchyPointComparison>(SceneHierarchyPointComparison.TryCreateDestination(
            identity, identity, null, null, Uniform(double.MaxValue)))
            .WithCompletedDestinationComparison(identity, identity, null, new double[16]);
        Assert.False(overflowing.TryEnclose(Point(), null, errors, token));
        Assert.Equal(Sentinels, errors);
    }

    /// <summary>Uses deliberately different source references while the actual destination point cancels at its parent.</summary>
    /// <param name="helper">Adds a stored 1.1 scale factor.</param><param name="output">The original shared output owner.</param>
    private static IReadOnlyList<SceneHierarchyNodeError> CreateNodes(bool helper, SceneHierarchyOutputTransform? output)
    {
        var root = Envelope(Matrix4x4.Identity).Components.ToArray();
        root[0] = Bound.FromBounds(2, 3);
        SceneAffineMatrixEnvelope[] factors = helper
            ? [Envelope(Shear()), Envelope(Matrix4x4.CreateScale(1.1f, 1, 1))] : [Envelope(Shear())];
        return SceneHierarchyArithmeticCertificate.EncloseSourceWorlds(
            [Envelope(Matrix4x4.CreateTranslation(5, 0, 0)), Envelope(Matrix4x4.CreateTranslation(-1, 0, 0))],
            [new SceneHierarchyDestinationNode(null, [new SceneAffineMatrixEnvelope(root)]),
                new SceneHierarchyDestinationNode(0, factors)], output, TestContext.Current.CancellationToken);
    }

    /// <summary>Builds conservative legacy local evidence, optionally retaining its independently completed runtime image.</summary>
    private static SceneHierarchyNodeError LegacyParent(SceneHierarchyNodeError original, bool retainImage)
    {
        var recurrence = Assert.IsType<SceneHierarchyPointComparison>(SceneHierarchyPointComparison.TryCreateDestination(
            original.ReferenceWorld, original.DestinationRuntimeWorld, null, null, Uniform(100)));
        if (retainImage) recurrence = recurrence.WithCompletedDestinationComparison(original.ReferenceWorld,
            original.DestinationRuntimeWorld, null, original.DestinationErrors.ToArray());
        return new SceneHierarchyNodeError(original.ReferenceWorld, new double[16], original.DestinationErrors.ToArray(),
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
            if ((lane & 3) != 3)
                result[lane] = SceneHierarchyArithmetic.Sum((ideal[lane].Value - reference.Components[lane]).Magnitude(), rounding[lane]);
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
        for (var lane = 0; lane < result.Length; lane++) if ((lane & 3) != 3) result[lane] = value;
        return result;
    }

    /// <summary>Selects both cancelling destination rows and the complete source translation.</summary>
    private static Bound[] Point() => [Bound.Exact(1), Bound.Exact(1), Bound.Exact(0), Bound.Exact(1)];

    /// <summary>Owns an exact stored matrix image.</summary>
    private static SceneAffineMatrixEnvelope Envelope(Matrix4x4 value) => SceneAffineMatrixEnvelope.FromMatrix(value);
}
