// SPDX-License-Identifier: 0BSD

using Slfx77.Multitool.Core.Models.Export;
using Xunit;
using Bound = Slfx77.Multitool.Core.Models.Export.SceneClockInterval;
using Node = Slfx77.Multitool.Core.Models.Export.SceneScalarTaylorNode;
using Term = Slfx77.Multitool.Core.Models.Export.SceneGranny1SrtCertificateTerm;
using Arithmetic = Slfx77.Multitool.Core.Models.Export.SceneGranny1SrtCertificateArithmetic;

namespace Slfx77.Multitool.Core.Tests;

/// <summary>Protects exact-zero pruning while retaining every nonzero source-error sensitivity.</summary>
public sealed class SceneGranny1SrtTraceTests
{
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
}
