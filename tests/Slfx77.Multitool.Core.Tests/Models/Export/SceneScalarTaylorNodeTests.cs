// SPDX-License-Identifier: 0BSD

using Xunit;
using Bound = Slfx77.Multitool.Core.Models.Export.SceneClockInterval;
using Node = Slfx77.Multitool.Core.Models.Export.SceneScalarTaylorNode;

namespace Slfx77.Multitool.Core.Tests;

/// <summary>Checks polynomial enclosures and explicit storage schedules independently of a game's transform policy.</summary>
public sealed class SceneScalarTaylorNodeTests
{
    /// <summary>Product rules enclose a cubic and both analytic derivatives without inventing Float32 operation charges.</summary>
    [Fact]
    public void PolynomialOperationsRetainAnalyticDerivativeEnclosures()
    {
        var parameter = Node.Parameter(Node.Enclose(-0.25, 0.5), 0);
        var left = parameter.Multiply(parameter).Add(Node.Constant(3).Multiply(parameter)).Add(Node.Constant(2));
        var right = Node.Constant(2).Multiply(parameter).Subtract(Node.Constant(1));
        var polynomial = left.Multiply(right);
        polynomial.RequireFinite();
        for (var index = 0; index <= 12; index++)
        {
            var time = -0.25 + index / 16d;
            // Expanded independently: (t² + 3t + 2)(2t - 1) = 2t³ + 5t² + t - 2.
            Assert.InRange(2 * time * time * time + 5 * time * time + time - 2,
                polynomial.Value.Low, polynomial.Value.High);
            Assert.InRange(6 * time * time + 10 * time + 1, polynomial.First.Low, polynomial.First.High);
            Assert.InRange(12 * time + 10, polynomial.Second.Low, polynomial.Second.High);
        }

        Assert.InRange(polynomial.Value.Magnitude(), 0, 10);
        Assert.InRange(polynomial.Error, 0, 1e-300);
    }

    /// <summary>Deferring a Float32 store preserves cancellation that a prior Float32 product irreversibly loses.</summary>
    [Fact]
    public void ExplicitStoresDistinguishArithmeticSchedules()
    {
        const float operand = 4097;
        const float cancellation = -16785408;
        const double binary53Unit = 1d / 9007199254740992;
        var exact = (double)operand * operand + cancellation;
        var storedProduct = (float)((double)operand * operand);
        var separatelyStored = storedProduct + cancellation;
        var onceStored = (float)exact;
        Assert.Equal(1d, exact);
        Assert.Equal(0f, separatelyStored);
        Assert.Equal(1f, onceStored);

        // This example selects binary53 arithmetic explicitly; it does not qualify an x87 runtime or spill schedule.
        var first = Node.Constant(operand);
        var deferred = first.Multiply(first).Round(binary53Unit, double.Epsilon)
            .Add(Node.Constant(cancellation)).Round(binary53Unit, double.Epsilon).StoreFloat32();
        var immediate = first.Multiply(first, Node.Float32RoundingUnit)
            .Add(Node.Constant(cancellation), Node.Float32RoundingUnit);
        deferred.RequireFinite();
        immediate.RequireFinite();
        Assert.InRange(Math.Abs(onceStored - exact), 0, deferred.Error);
        Assert.InRange(Math.Abs(separatelyStored - exact), 0, immediate.Error);
        Assert.True(Math.Abs(separatelyStored - exact) > deferred.Error);
        Assert.InRange(deferred.Error, 0, 0.0001);
    }

    /// <summary>Float32 underflow has an absolute allowance and storage preserves the reference's derivative meaning.</summary>
    [Fact]
    public void SubnormalStoreBoundsUnderflowWithoutRoundingReferenceDerivatives()
    {
        var exact = (double)float.Epsilon / 2;
        var source = new Node(Bound.Exact(exact), Bound.Exact(3), Bound.Exact(-2), 0);
        var stored = source.StoreFloat32();
        stored.RequireFinite();
        Assert.Equal(0f, (float)exact);
        Assert.InRange(Math.Abs((float)exact - exact), 0, stored.Error);
        Assert.InRange(stored.Error, 0, 2d * float.Epsilon);
        Assert.Equal(source.Value.Low, stored.Value.Low);
        Assert.Equal(source.Value.High, stored.Value.High);
        Assert.Equal(source.First.Low, stored.First.Low);
        Assert.Equal(source.First.High, stored.First.High);
        Assert.Equal(source.Second.Low, stored.Second.Low);
        Assert.Equal(source.Second.High, stored.Second.High);
    }

    /// <summary>
    ///     Finite Float32 endpoints remain usable while overflowing stores and reference products cannot authorize
    ///     output.
    /// </summary>
    [Fact]
    public void NonfiniteOperationsRemainInadmissible()
    {
        Node.Constant(float.MaxValue).StoreFloat32().RequireFinite();
        var overflow = Node.Constant(2d * float.MaxValue).StoreFloat32();
        Assert.False(overflow.IsFinite);
        Assert.Throws<NotSupportedException>(() => overflow.RequireFinite());
        var referenceOverflow = Node.Constant(double.MaxValue).Multiply(Node.Constant(2));
        Assert.False(referenceOverflow.IsFinite);
        Assert.Throws<NotSupportedException>(() => referenceOverflow.RequireFinite());
        var unknown = new Node(Bound.Exact(1), Bound.Exact(0), Bound.Exact(0), double.NaN);
        Assert.False(unknown.IsFinite);
        Assert.Throws<NotSupportedException>(() => unknown.RequireFinite());
    }

    /// <summary>Invalid explicit allowances cannot accidentally weaken a runtime error certificate.</summary>
    [Fact]
    public void InvalidRoundingAllowancesAreRejected()
    {
        var value = Node.Constant(1);
        Assert.Throws<ArgumentOutOfRangeException>(() => value.Round(-1, 0));
        Assert.Throws<ArgumentOutOfRangeException>(() => value.Round(double.NaN, 0));
        Assert.Throws<ArgumentOutOfRangeException>(() => value.Round(0, -1));
        Assert.Throws<ArgumentOutOfRangeException>(() => value.Round(0, double.PositiveInfinity));
    }
}
