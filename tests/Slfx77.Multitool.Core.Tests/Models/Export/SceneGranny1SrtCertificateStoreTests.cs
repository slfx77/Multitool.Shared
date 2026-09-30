// SPDX-License-Identifier: 0BSD

using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Models.Export;
using Xunit;
using Arithmetic = Slfx77.Multitool.Core.Models.Export.SceneGranny1SrtCertificateArithmetic;
using Bound = Slfx77.Multitool.Core.Models.Export.SceneClockInterval;
using Node = Slfx77.Multitool.Core.Models.Export.SceneScalarTaylorNode;

namespace Slfx77.Multitool.Core.Tests;

/// <summary>Checks complete numeric-sampler store images without replacing their reference or derivative graph.</summary>
public sealed class SceneGranny1SrtCertificateStoreTests
{
    /// <summary>All admitted upstream errors round identically, including signed gradual-underflow inputs.</summary>
    /// <param name="reference">The exact binary64 reference within one Float32 rounding cell.</param>
    /// <param name="upstreamError">The complete preceding runtime uncertainty.</param>
    [Theory]
    [InlineData(1.0000000009313226, 1e-10)]
    [InlineData(-1.0000000009313226, 1e-10)]
    [InlineData(1e-46, 1e-47)]
    [InlineData(-1e-46, 1e-47)]
    public void UniqueImageEnclosesActualStoresAndPreservesTaylorData(double reference, double upstreamError)
    {
        var input = new Node(Bound.Exact(reference), Bound.Exact(2), Bound.Exact(-3), upstreamError);
        var generic = input.StoreFloat32();
        var stored = Arithmetic.Store(input);
        Assert.Equal(input.Value, stored.Value);
        Assert.Equal(input.First, stored.First);
        Assert.Equal(input.Second, stored.Second);
        Assert.InRange(stored.Error, double.Epsilon, generic.Error / 2);
        var expected = (float)reference;
        for (var sample = 0; sample <= 16; sample++)
        {
            var actual = (float)(reference + upstreamError * (sample / 8d - 1));
            Assert.Equal(expected, actual);
            Assert.InRange(Math.Abs((double)actual - reference), 0, stored.Error);
            Assert.InRange(actual, stored.LowInclusive, stored.HighInclusive);
        }
    }

    /// <summary>A point reference cannot hide a runtime interval crossing a normal or subnormal rounding boundary.</summary>
    /// <param name="subnormal">Whether the upstream uncertainty reaches the minimum signed subnormal values.</param>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void DistinctRuntimeImagesRetainCompleteAbsoluteAllowance(bool subnormal)
    {
        var reference = subnormal ? 0 : 1d;
        var upstreamError = subnormal ? (double)float.Epsilon : 1e-6;
        var input = new Node(Bound.Exact(reference), Bound.Exact(3), Bound.Exact(4), upstreamError);
        var generic = input.StoreFloat32();
        var stored = Arithmetic.Store(input);
        Assert.Equal(generic.Value, stored.Value);
        Assert.Equal(generic.First, stored.First);
        Assert.Equal(generic.Second, stored.Second);
        Assert.True(stored.Error < generic.Error);
        Assert.True(stored.Error >= upstreamError);
        var first = (float)(reference - upstreamError);
        var last = (float)(reference + upstreamError);
        Assert.NotEqual(first, last);
        Assert.InRange(Math.Abs((double)first - reference), 0, stored.Error);
        Assert.InRange(Math.Abs((double)last - reference), 0, stored.Error);
        for (var sample = 0; sample <= 64; sample++)
        {
            var actual = (float)(reference + upstreamError * (sample / 32d - 1));
            Assert.InRange(Math.Abs((double)actual - reference), 0, stored.Error);
            Assert.InRange(actual, stored.LowInclusive, stored.HighInclusive);
        }
    }

    /// <summary>Outward enclosure around a ties-to-even boundary must not assert a unique image.</summary>
    [Fact]
    public void ExactMidpointKeepsBothOutwardRoundingOutcomes()
    {
        var midpoint = (1d + MathF.BitIncrement(1)) / 2;
        var input = Node.Constant(midpoint);
        Assert.NotEqual((float)input.LowInclusive, (float)input.HighInclusive);
        var generic = input.StoreFloat32();
        var stored = Arithmetic.Store(input);
        Assert.True(stored.Error < generic.Error);
        foreach (var actual in new[] { (float)input.LowInclusive, (float)input.HighInclusive })
            Assert.InRange(Math.Abs((double)actual - midpoint), 0, stored.Error);
        Assert.InRange(Math.Abs((double)(float)midpoint - midpoint), 0, stored.Error);
    }

    /// <summary>Finite extreme stores can contract, but a possible overflow or nonfinite derivative still refuses.</summary>
    [Fact]
    public void FiniteMaximumDoesNotAdmitOverflowOrUnboundedDerivative()
    {
        var input = Node.Constant(float.MaxValue);
        var stored = Arithmetic.Store(input);
        Assert.Equal(input.Value, stored.Value);
        Assert.True(stored.Error < input.StoreFloat32().Error);
        Assert.InRange((double)float.MaxValue, stored.LowInclusive, stored.HighInclusive);

        var possibleOverflow = new Node(Bound.Exact(float.MaxValue), Bound.Exact(0), Bound.Exact(0), 1e32);
        Assert.Throws<NotSupportedException>(() => Arithmetic.Store(possibleOverflow));
        var unboundedDerivative = new Node(Bound.Exact(0), Bound.Exact(double.PositiveInfinity), Bound.Exact(0), 0);
        Assert.Throws<NotSupportedException>(() => Arithmetic.Store(unboundedDerivative));
    }

    /// <summary>The actual quadratic padded prefix stores raw signed controls without independent coefficient-store noise.</summary>
    [Fact]
    public void QuadraticPrefixEndpointRetainsRawControlsWithBoundedStoredError()
    {
        var token = TestContext.Current.CancellationToken;
        float[] times = [0, 1];
        float[] controls = [-.375f, .5f, 0, -.875f, .25f, -.75f, .125f, .625f];
        var source = new SceneGrannyCurve(2, 4, times, controls, 1);
        Span<Node> proof = stackalloc Node[4];
        SceneGranny1SrtCertificateCurve.Enclose(source, 0, 0,
            SceneGranny1SrtCertificateTime.Enclose(0, 0), proof);
        Span<float> actual = stackalloc float[4];
        SceneGranny1CurveSampler.Sample(source, 0, actual, token);
        for (var lane = 0; lane < actual.Length; lane++)
        {
            Assert.Equal(controls[lane], actual[lane]);
            Assert.InRange(proof[lane].Error, 0, 1e-12);
            Assert.InRange(actual[lane], proof[lane].LowInclusive, proof[lane].HighInclusive);
        }
        Assert.Equal(times, source.Times);
        Assert.Equal(controls, source.ControlPoints);
    }
}
