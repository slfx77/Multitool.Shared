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
        var generic = FrozenStoreFloat32(input);
        var stored = Arithmetic.Store(input);
        Assert.Equal(input.Value, stored.Value);
        Assert.Equal(input.First, stored.First);
        Assert.Equal(input.Second, stored.Second);
        // The old generic store already reaches the unique-image radius; another strict gain is impossible.
        var attained = Math.Abs(reference) > 1 ? Math.ScaleB(1d, -30) : Math.Abs(reference);
        Assert.InRange(stored.Error, attained, Math.BitIncrement(attained));
        Assert.InRange(stored.Error, 0, generic.Error);
        var expected = (float)reference;
        for (var sample = 0; sample <= 16; sample++)
        {
            var actual = (float)(reference + upstreamError * (sample / 8d - 1));
            Assert.Equal(expected, actual);
            Assert.InRange(Math.Abs(actual - reference), 0, stored.Error);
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
        var upstreamError = subnormal ? float.Epsilon : 1e-6;
        var input = new Node(Bound.Exact(reference), Bound.Exact(3), Bound.Exact(4), upstreamError);
        var generic = FrozenStoreFloat32(input);
        var stored = Arithmetic.Store(input);
        Assert.Equal(generic.Value, stored.Value);
        Assert.Equal(generic.First, stored.First);
        Assert.Equal(generic.Second, stored.Second);
        // These endpoint images attain the complete reference error, independently of the store-bound recipe.
        var attained = subnormal ? Math.ScaleB(1d, -149) : 17 * Math.ScaleB(1d, -24);
        Assert.InRange(stored.Error, attained, Math.BitIncrement(attained));
        Assert.InRange(stored.Error, 0, generic.Error);
        Assert.True(stored.Error >= upstreamError);
        var first = (float)(reference - upstreamError);
        var last = (float)(reference + upstreamError);
        Assert.NotEqual(first, last);
        Assert.InRange(Math.Abs(first - reference), 0, stored.Error);
        Assert.InRange(Math.Abs(last - reference), 0, stored.Error);
        for (var sample = 0; sample <= 64; sample++)
        {
            var actual = (float)(reference + upstreamError * (sample / 32d - 1));
            Assert.InRange(Math.Abs(actual - reference), 0, stored.Error);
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
        var generic = FrozenStoreFloat32(input);
        var stored = Arithmetic.Store(input);
        var attained = Math.ScaleB(1d, -24);
        Assert.InRange(stored.Error, attained, Math.BitIncrement(attained));
        Assert.InRange(stored.Error, 0, generic.Error);
        foreach (var actual in new[] { (float)input.LowInclusive, (float)input.HighInclusive })
        {
            Assert.InRange(Math.Abs(actual - midpoint), 0, stored.Error);
        }

        Assert.InRange(Math.Abs((float)midpoint - midpoint), 0, stored.Error);
    }

    /// <summary>
    ///     An exact finite maximum has zero store discrepancy, but possible overflow or a nonfinite derivative still
    ///     refuses.
    /// </summary>
    [Fact]
    public void FiniteMaximumDoesNotAdmitOverflowOrUnboundedDerivative()
    {
        var input = Node.Constant(float.MaxValue);
        var stored = Arithmetic.Store(input);
        Assert.Equal(input.Value, stored.Value);
        // Subtracting equal interval endpoints contributes only the outward binary64 step around exact zero.
        Assert.Equal(double.Epsilon, stored.Error);
        Assert.InRange(stored.Error, 0, FrozenStoreFloat32(input).Error);
        Assert.InRange(float.MaxValue, stored.LowInclusive, stored.HighInclusive);

        var possibleOverflow = new Node(Bound.Exact(float.MaxValue), Bound.Exact(0), Bound.Exact(0), 1e32);
        Assert.Throws<NotSupportedException>(() => Arithmetic.Store(possibleOverflow));
        var unboundedDerivative = new Node(Bound.Exact(0), Bound.Exact(double.PositiveInfinity), Bound.Exact(0), 0);
        Assert.Throws<NotSupportedException>(() => Arithmetic.Store(unboundedDerivative));
    }

    /// <summary>A partial cell above a binade boundary no longer charges the unattained larger half-spacing.</summary>
    [Fact]
    public void PartialBinadeIntervalAttainsSmallerStoreRadius()
    {
        var unit = Math.ScaleB(1d, -26);
        var low = 1 - 3 * unit;
        var high = 1 + unit;
        var input = new Node(Bound.FromBounds(low, high), Bound.Exact(2), Bound.Exact(-3), 0);
        var legacy = FrozenStoreFloat32(input);
        var generic = input.StoreFloat32();
        var stored = Arithmetic.Store(input);
        var attained = Math.ScaleB(1d, -25);
        Assert.Equal(Math.BitIncrement(Math.ScaleB(1d, -24)), legacy.Error);
        Assert.InRange(generic.Error, attained, Math.BitIncrement(attained));
        Assert.Equal(generic.Error, stored.Error);
        Assert.True(stored.Error < legacy.Error);
        Assert.Equal(input.Value, stored.Value);
        Assert.Equal(input.First, stored.First);
        Assert.Equal(input.Second, stored.Second);

        // The midpoint immediately below one is an exact witness, rather than a sampled near-maximum.
        var midpoint = 1 - 2 * unit;
        Assert.Equal(attained, Math.Abs((float)midpoint - midpoint));
        for (var sample = 0; sample <= 16; sample++)
        {
            var reference = low + (high - low) * (sample / 16d);
            var actual = (float)reference;
            Assert.InRange(Math.Abs(actual - reference), 0, stored.Error);
            Assert.InRange(actual, stored.LowInclusive, stored.HighInclusive);
        }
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

    /// <summary>
    ///     Reproduces the complete generic Float32 store from frozen commit 2ab113f2, including its stored-image
    ///     contraction.
    /// </summary>
    /// <param name="value">The original reference, derivative and complete incoming-error node.</param>
    /// <returns>The historical enclosure using the unchanged coarse half-spacing API.</returns>
    private static Node FrozenStoreFloat32(Node value)
    {
        if (!value.IsFinite || !float.IsFinite((float)value.LowInclusive) ||
            !float.IsFinite((float)value.HighInclusive))
        {
            return new Node(Bound.Around(0, double.PositiveInfinity), Bound.Around(0, double.PositiveInfinity),
                Bound.Around(0, double.PositiveInfinity), double.PositiveInfinity);
        }

        var original = value.Round(Node.Float32RoundingUnit, Node.Float32SubnormalUnit);
        var stored = Bound.FromBounds((float)value.LowInclusive, (float)value.HighInclusive);
        var error = (stored - value.Value).Magnitude();
        var spacingError = (Bound.Exact(value.Error) +
                            Bound.Exact(Float32RoundingBound.MaximumRoundoff(value.LowInclusive, value.HighInclusive)))
            .High;
        return new Node(value.Value, value.First, value.Second,
            Math.Min(original.Error, Math.Min(error, spacingError)));
    }
}
