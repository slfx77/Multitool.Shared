// SPDX-License-Identifier: 0BSD
using Bound = Slfx77.Multitool.Core.Models.Export.SceneClockInterval;

namespace Slfx77.Multitool.Core.Models.Export;

/// <summary>One intermediate scalar of the Gamebryo Squad sampler over a parameter interval, as interval Taylor data with a rounding bound.</summary>
/// <remarks>The value, first and second parameter derivatives are outward enclosures of the exact-real quantity for every
/// parameter in the interval; the error bounds the distance between the sampler's Float32 value and that exact-real value.
/// Every rule charges one Float32 round-to-nearest, <c>r * (|value| + carried error) + eta</c> with <c>r = 2^-24</c> and
/// <c>eta = 2^-149</c>, because .NET does not contract the sampler's operations into fused multiply-adds. The rounding unit
/// is a parameter so a test control can prove the bound fails under a weaker unit; production always passes
/// <see cref="Float32RoundingUnit"/>.</remarks>
internal readonly struct SceneGamebryoSquadNode
{
    /// <summary>The Float32 round-to-nearest unit roundoff, 2^-24.</summary>
    internal const double Float32RoundingUnit = 1d / 16777216;

    /// <summary>The absolute rounding of a Float32 result in the subnormal range, 2^-149.</summary>
    internal static readonly double Float32SubnormalUnit = float.Epsilon;

    /// <summary>Retains already enclosed Taylor data and a nonnegative rounding bound.</summary>
    /// <param name="value">The outward value enclosure over the parameter interval.</param>
    /// <param name="first">The outward first-derivative enclosure with respect to the parameter.</param>
    /// <param name="second">The outward second-derivative enclosure with respect to the parameter.</param>
    /// <param name="error">The Float32-versus-exact bound; nonfinite or negative bounds are refused.</param>
    /// <exception cref="NotSupportedException">The rounding bound is not a finite nonnegative number.</exception>
    internal SceneGamebryoSquadNode(Bound value, Bound first, Bound second, double error)
    {
        if (error < 0)
            throw new NotSupportedException("A Gamebryo Squad rounding bound is negative.");
        Value = value;
        First = first;
        Second = second;
        // A bound that overflows (or is undefined after an overflow) is unbounded: it is kept as positive infinity so
        // the certificate cannot accept the sub-interval and subdivides it, as it does for any non-finite total.
        Error = error <= double.MaxValue ? error : double.PositiveInfinity;
    }

    /// <summary>The outward enclosure of the exact-real value for every parameter in the interval.</summary>
    internal Bound Value { get; }
    /// <summary>The outward enclosure of the first derivative with respect to the parameter.</summary>
    internal Bound First { get; }
    /// <summary>The outward enclosure of the second derivative with respect to the parameter.</summary>
    internal Bound Second { get; }
    /// <summary>A bound on the distance between the sampler's Float32 value and the exact-real value.</summary>
    internal double Error { get; }

    /// <summary>The lower end of the enclosure that also contains the sampler's Float32 value.</summary>
    internal double LowInclusive => Math.BitDecrement(Value.Low - Error);
    /// <summary>The upper end of the enclosure that also contains the sampler's Float32 value.</summary>
    internal double HighInclusive => Math.BitIncrement(Value.High + Error);

    /// <summary>Represents an exact Float32 constant, including the sampler's literals cast to their exact double value.</summary>
    /// <param name="value">The exact constant.</param>
    /// <returns>A node with zero derivatives and zero error.</returns>
    internal static SceneGamebryoSquadNode Constant(double value) =>
        new(Bound.Exact(value), Bound.Exact(0), Bound.Exact(0), 0);

    /// <summary>Represents the segment parameter itself over its interval.</summary>
    /// <param name="domain">The parameter interval.</param>
    /// <param name="error">The bound on the sampler's Float32 parameter against the exact parameter.</param>
    /// <returns>A node with unit first derivative and zero second derivative.</returns>
    internal static SceneGamebryoSquadNode Parameter(Bound domain, double error) =>
        new(domain, Bound.Exact(1), Bound.Exact(0), error);

    /// <summary>Encloses one Float32 addition of two nodes.</summary>
    /// <param name="other">The right operand.</param>
    /// <param name="roundingUnit">The unit roundoff charged for the operation.</param>
    /// <returns>The sum node.</returns>
    internal SceneGamebryoSquadNode Add(SceneGamebryoSquadNode other, double roundingUnit)
    {
        var value = Value + other.Value;
        var carried = Sum(Error, other.Error);
        return new(value, First + other.First, Second + other.Second, Sum(carried, Rounding(value, carried, roundingUnit)));
    }

    /// <summary>Encloses one Float32 subtraction of two nodes.</summary>
    /// <param name="other">The subtrahend.</param>
    /// <param name="roundingUnit">The unit roundoff charged for the operation.</param>
    /// <returns>The difference node.</returns>
    internal SceneGamebryoSquadNode Subtract(SceneGamebryoSquadNode other, double roundingUnit)
    {
        var value = Value - other.Value;
        var carried = Sum(Error, other.Error);
        return new(value, First - other.First, Second - other.Second, Sum(carried, Rounding(value, carried, roundingUnit)));
    }

    /// <summary>Encloses one Float32 multiplication of two nodes, treating both operands as independent enclosures.</summary>
    /// <param name="other">The right operand; a square of one node passes the node itself and only loosens the enclosure.</param>
    /// <param name="roundingUnit">The unit roundoff charged for the operation.</param>
    /// <returns>The product node.</returns>
    internal SceneGamebryoSquadNode Multiply(SceneGamebryoSquadNode other, double roundingUnit)
    {
        var value = Value * other.Value;
        var first = First * other.Value + Value * other.First;
        var second = Second * other.Value + Bound.Exact(2) * First * other.First + Value * other.Second;
        var carried = Sum(Sum(Product(Error, other.Value.Magnitude()), Product(other.Error, Value.Magnitude())),
            Product(Error, other.Error));
        return new(value, first, second, Sum(carried, Rounding(value, carried, roundingUnit)));
    }

    /// <summary>Encloses a branch whose Float32 decision cannot be settled over the interval.</summary>
    /// <param name="a">One branch's result.</param>
    /// <param name="b">The other branch's result.</param>
    /// <returns>The hull of both values and derivatives with the larger rounding bound; the caller records the discontinuity.</returns>
    internal static SceneGamebryoSquadNode Hull(SceneGamebryoSquadNode a, SceneGamebryoSquadNode b) => new(
        Enclose(Math.Min(a.Value.Low, b.Value.Low), Math.Max(a.Value.High, b.Value.High)),
        Enclose(Math.Min(a.First.Low, b.First.Low), Math.Max(a.First.High, b.First.High)),
        Enclose(Math.Min(a.Second.Low, b.Second.Low), Math.Max(a.Second.High, b.Second.High)),
        Math.Max(a.Error, b.Error));

    /// <summary>Bounds the rounding of one Float32 operation whose exact result lies within a carried error of an enclosure.</summary>
    /// <param name="value">The outward enclosure of the operation's exact result.</param>
    /// <param name="carried">The error already carried into the operation by its operands.</param>
    /// <param name="roundingUnit">The unit roundoff of the arithmetic.</param>
    /// <returns><c>roundingUnit * (|value| + carried) + 2^-149</c>, rounded outward.</returns>
    internal static double Rounding(Bound value, double carried, double roundingUnit) =>
        (Bound.Exact(roundingUnit) * (Bound.Exact(value.Magnitude()) + Bound.Exact(carried)) + Bound.Exact(Float32SubnormalUnit)).High;

    /// <summary>Constructs an outward enclosure of a closed real interval from its endpoints using only the shared interval operations.</summary>
    /// <param name="low">The lower endpoint.</param>
    /// <param name="high">The upper endpoint, at least the lower endpoint.</param>
    /// <returns>An interval containing <c>[low, high]</c>, at most a few binary64 units wider.</returns>
    /// <exception cref="NotSupportedException">The endpoints are not ordered finite numbers.</exception>
    /// <remarks>The shared interval type exposes only exact constants and symmetric neighborhoods. A symmetric neighborhood
    /// around the midpoint is not a rigorous hull when the endpoints differ greatly in magnitude, so this squares a
    /// symmetric neighborhood of zero, which the shared square rule clamps to <c>[0, width]</c>, and adds the lower endpoint.</remarks>
    internal static Bound Enclose(double low, double high)
    {
        // An endpoint that overflowed, or is undefined after an overflow, makes the enclosure unbounded: the whole
        // line. Nothing built on it can be accepted (every downstream comparison fails and the sub-interval splits),
        // so this never certifies more than a finite enclosure would; it only stops a wide sub-interval from throwing.
        if (!double.IsFinite(low) || !double.IsFinite(high) || !(low <= high))
            return Bound.Around(0, double.PositiveInfinity);
        if (low == high) return Bound.Exact(low);
        var width = Math.BitIncrement(high - low);
        var root = Math.BitIncrement(Math.Sqrt(width));
        return Bound.Exact(low) + Bound.Around(0, root).Square();
    }

    /// <summary>Adds two nonnegative bounds, rounding upward.</summary>
    /// <param name="a">The first bound.</param>
    /// <param name="b">The second bound.</param>
    /// <returns>The outward upper bound of the sum.</returns>
    private static double Sum(double a, double b) => (Bound.Exact(a) + Bound.Exact(b)).High;

    /// <summary>Multiplies two nonnegative bounds, rounding upward.</summary>
    /// <param name="a">The first bound.</param>
    /// <param name="b">The second bound.</param>
    /// <returns>The outward upper bound of the product.</returns>
    private static double Product(double a, double b) => (Bound.Exact(a) * Bound.Exact(b)).High;
}
