// SPDX-License-Identifier: 0BSD

using Slfx77.Multitool.Core.Models.Export;
using Slfx77.Multitool.Core.Models;
using Xunit;
using Bound = Slfx77.Multitool.Core.Models.Export.SceneClockInterval;
using Node = Slfx77.Multitool.Core.Models.Export.SceneScalarTaylorNode;
using Term = Slfx77.Multitool.Core.Models.Export.SceneGranny1SrtCertificateTerm;
using Arithmetic = Slfx77.Multitool.Core.Models.Export.SceneGranny1SrtCertificateArithmetic;

namespace Slfx77.Multitool.Core.Tests;

/// <summary>Protects exact-zero pruning while retaining every nonzero source-error sensitivity.</summary>
public sealed class SceneGranny1SrtTraceTests
{
    /// <summary>A complete single-cell runtime interval stores identically while preserving its nonzero reference error.</summary>
    /// <param name="reference">An exact binary64 reference strictly inside a Float32 rounding cell.</param>
    /// <param name="inputError">The already certified uncertainty from preceding runtime arithmetic.</param>
    [Theory]
    [InlineData(1.0000000009313226, 1e-10)]
    [InlineData(-1.0000000009313226, 1e-10)]
    [InlineData(1e-46, 1e-47)]
    [InlineData(-1e-46, 1e-47)]
    public void SingleStoreImageRetainsReferenceErrorAndDerivatives(double reference, double inputError)
    {
        var input = new Node(Bound.Exact(reference), Bound.Exact(2), Bound.Exact(-3), inputError);
        var original = Arithmetic.Store(input);
        var proof = Stored(input);
        Assert.Equal(original.Value, proof.Value);
        Assert.Equal(original.First, proof.First);
        Assert.Equal(original.Second, proof.Second);
        Assert.InRange(proof.Error, double.Epsilon, original.Error / 2);
        var expected = (float)reference;
        Assert.InRange(Math.Abs((double)expected - reference), 0, proof.Error);
        for (var sample = 0; sample <= 16; sample++)
        {
            var actual = (float)(reference + inputError * (sample / 8d - 1));
            Assert.Equal(expected, actual);
            Assert.InRange(actual, proof.LowInclusive, proof.HighInclusive);
        }
    }

    /// <summary>Intervals crossing a normal or subnormal quantizer boundary retain both distinct runtime outputs.</summary>
    /// <param name="subnormal">Whether the interval spans negative and positive minimum subnormal values.</param>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void MultipleStoreImagesRetainEveryRoundingOutcome(bool subnormal)
    {
        var reference = subnormal ? 0 : (1d + MathF.BitIncrement(1)) / 2;
        var inputError = subnormal ? (double)float.Epsilon : 1e-10;
        var input = new Node(Bound.Exact(reference), Bound.Exact(1), Bound.Exact(0), inputError);
        var original = Arithmetic.Store(input);
        var proof = Stored(input);
        var first = (float)(reference - inputError);
        var last = (float)(reference + inputError);
        Assert.NotEqual(first, last);
        Assert.Equal(original.Value, proof.Value);
        Assert.Equal(original.First, proof.First);
        Assert.Equal(original.Second, proof.Second);
        foreach (var actual in new[] { first, last })
        {
            Assert.InRange(Math.Abs((double)actual - reference), 0, proof.Error);
            Assert.InRange(actual, proof.LowInclusive, proof.HighInclusive);
        }
    }

    /// <summary>The unchanged held half-turn source passes the fixed budget without erasing its selector discontinuity.</summary>
    [Fact]
    public void HeldCardinalRotationMeetsUnchangedBudgetAndPreservesReferenceGraph()
    {
        var token = TestContext.Current.CancellationToken;
        float[] controls = [0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 1, 0];
        var rotation = new SceneGrannyCurve(0, 4, [0, 1, 2], controls,
            knotSelection: SceneGrannyKnotSelection.FirstAtOrAfter);
        var source = new SceneGranny1SrtCurve(SceneGrannySrt.Identity, null, rotation, cancellationToken: token);
        var result = SceneGranny1SrtComponentConversion.LowerWindow(source, 0, 2, token);
        Assert.Same(source, result.Source);
        Assert.Equal(controls, source.Rotation!.ControlPoints);
        Assert.InRange(result.MaximumNormalizedComponentError, 0, 1e-6);
        Assert.Contains(result.Segments, static segment => segment.IsSelectorBridge);
        Assert.True(result.MaximumAbsoluteBridgeError >= 2);
        Assert.True(result.MaximumBoundaryShiftSeconds > 0);
        float[] expected = [-1, 0, 0, 0, 0, -1, 0, 0, 0, 0, 1, 0, 0, 0, 0, 1];
        Assert.Equal(expected, result.Values.Skip(result.Values.Count - 16));

        Span<Node> scalar = stackalloc Node[16];
        Span<Node> traced = stackalloc Node[16];
        var firstHeld = MathF.BitIncrement(1);
        SceneGranny1SrtCertificateMath.EncloseScalar(source, firstHeld, 2, scalar, token);
        SceneGranny1SrtCertificateMath.Enclose(source, firstHeld, 2, traced, token);
        for (var lane = 0; lane < 16; lane++)
        {
            Assert.Equal(scalar[lane].Value, traced[lane].Value);
            Assert.Equal(scalar[lane].First, traced[lane].First);
            Assert.Equal(scalar[lane].Second, traced[lane].Second);
            Assert.InRange(traced[lane].Error, 0, 1e-6);
            Assert.InRange(expected[lane], traced[lane].LowInclusive, traced[lane].HighInclusive);
        }
    }

    /// <summary>Unrelated error sources cannot affect any part of the selected output's certificate.</summary>
    [Fact]
    public void UnreachableBranchesDoNotChangeTheCertifiedOutput()
    {
        var baseline = SharedDifference(0);
        var prefixed = SharedDifference(64);
        Assert.Equal(baseline.Value, prefixed.Value);
        Assert.Equal(baseline.First, prefixed.First);
        Assert.Equal(baseline.Second, prefixed.Second);
        Assert.Equal(baseline.Error, prefixed.Error);
        Assert.InRange(0d, prefixed.LowInclusive, prefixed.HighInclusive);
        Assert.InRange(prefixed.Error, double.Epsilon, 1e-12);
    }

    /// <summary>A very small but nonzero adjoint still carries the complete reachable input error.</summary>
    [Fact]
    public void SmallNonzeroAdjointsRetainTheirInputError()
    {
        Span<SceneGranny1SrtCertificateTraceStep> steps = stackalloc SceneGranny1SrtCertificateTraceStep[4];
        Span<Bound> adjoints = stackalloc Bound[4];
        var trace = new SceneGranny1SrtCertificateTrace(steps);
        var source = trace.Source(new Node(Bound.Exact(1), Bound.Exact(1), Bound.Exact(0), .125));
        var scale = Term.Constant(Math.ScaleB(1, -100));
        var product = trace.Product(source, scale, Arithmetic.Multiply(source.Taylor, scale.Taylor));
        var proof = trace.Refine(product, adjoints);
        Assert.Equal(product.Taylor.Value, proof.Value);
        Assert.Equal(product.Taylor.First, proof.First);
        Assert.Equal(product.Taylor.Second, proof.Second);
        Assert.InRange(Math.ScaleB(.125, -100), 0, proof.Error);
        foreach (var perturbed in new[] { .875, 1.125 })
        {
            var actual = Math.ScaleB(perturbed, -100);
            Assert.InRange(actual, proof.LowInclusive, proof.HighInclusive);
        }
    }

    /// <summary>Certifies one correlated repeated product after a bounded number of independent unused sources.</summary>
    /// <param name="unreachableCount">The number of earlier source nodes having no path to the selected output.</param>
    /// <returns>The same output certificate regardless of unrelated source count.</returns>
    private static Node SharedDifference(int unreachableCount)
    {
        Span<SceneGranny1SrtCertificateTraceStep> steps = stackalloc SceneGranny1SrtCertificateTraceStep[80];
        Span<Bound> adjoints = stackalloc Bound[80];
        var trace = new SceneGranny1SrtCertificateTrace(steps);
        for (var index = 0; index < unreachableCount; index++)
            trace.Source(new Node(Bound.Exact(index), Bound.Exact(0), Bound.Exact(0), .25));
        var source = trace.Source(Node.Parameter(Node.Enclose(.25, .5), .0001));
        var product = trace.Product(source, source, Arithmetic.Multiply(source.Taylor, source.Taylor));
        var difference = trace.Sum(product, product, Arithmetic.Subtract(product.Taylor, product.Taylor), true);
        return trace.Refine(difference, adjoints);
    }

    /// <summary>Refines one actual Float32 store using the complete independently perturbed input envelope.</summary>
    /// <param name="input">The reference, derivatives and nonzero runtime uncertainty before the store.</param>
    /// <returns>The original reference graph with the independently certified store error.</returns>
    private static Node Stored(Node input)
    {
        Span<SceneGranny1SrtCertificateTraceStep> steps = stackalloc SceneGranny1SrtCertificateTraceStep[2];
        Span<Bound> adjoints = stackalloc Bound[2];
        var trace = new SceneGranny1SrtCertificateTrace(steps);
        var source = trace.Source(input);
        var stored = trace.Store(source, Arithmetic.Store(input));
        return trace.Refine(stored, adjoints);
    }
}
