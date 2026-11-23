// SPDX-License-Identifier: 0BSD

using System.Diagnostics.CodeAnalysis;
using Bound = Slfx77.Multitool.Core.Models.Export.SceneClockInterval;

namespace Slfx77.Multitool.Core.Models.Export;

/// <summary>
///     Encloses a scalar operation graph with first and second parameter derivatives and a separate runtime error.
/// </summary>
/// <remarks>
///     The polynomial operations without a rounding argument charge no runtime rounding. The caller explicitly models
///     arithmetic precision with Round and Float32 stores with StoreFloat32. The overloads accepting a rounding unit
///     retain the established Squad schedule: one rounded operation with absolute underflow allowance 2^-149.
///     Derivatives describe the exact-real reference, never the discontinuous rounded execution. Runtime error is a
///     separate absolute envelope. This type does not choose x87 precision, spilling, FMA or normalization policies.
///     Nonfinite intermediates remain inadmissible so a bounded caller may subdivide; RequireFinite rejects them.
///     Each operation uses constant space and time, with no traversal or allocation.
/// </remarks>
internal readonly struct SceneScalarTaylorNode
{
    /// <summary>The Float32 round-to-nearest unit roundoff, 2^-24.</summary>
    internal const double Float32RoundingUnit = 1d / 16777216;

    /// <summary>The absolute rounding of a Float32 result in the subnormal range, 2^-149.</summary>
    internal static readonly double Float32SubnormalUnit = float.Epsilon;

    /// <summary>Retains already enclosed Taylor data and a nonnegative rounding bound.</summary>
    /// <param name="value">The outward value enclosure over the parameter interval.</param>
    /// <param name="first">The outward first-derivative enclosure with respect to the parameter.</param>
    /// <param name="second">The outward second-derivative enclosure with respect to the parameter.</param>
    /// <param name="error">Runtime-versus-exact bound; nonfinite values make the node inadmissible.</param>
    /// <exception cref="NotSupportedException">The rounding bound is negative.</exception>
    internal SceneScalarTaylorNode(Bound value, Bound first, Bound second, double error)
    {
        if (error < 0)
        {
            throw new NotSupportedException("A scalar Taylor rounding bound is negative.");
        }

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

    /// <summary>A bound on runtime deviation from the exact-real value under the explicitly charged operation schedule.</summary>
    internal double Error { get; }

    /// <summary>Whether all reference and widened runtime bounds are finite, ordered and usable for certification.</summary>
    internal bool IsFinite => OrderedFinite(Value) && OrderedFinite(First) && OrderedFinite(Second) &&
                              double.IsFinite(Error) && double.IsFinite(LowInclusive) && double.IsFinite(HighInclusive);

    /// <summary>Rejects an unbounded operation result before its enclosures can authorize an export.</summary>
    /// <exception cref="NotSupportedException">Reference, derivative or runtime error cannot be enclosed finitely.</exception>
    internal void RequireFinite()
    {
        if (!IsFinite)
        {
            throw new NotSupportedException("A scalar Taylor operation has no finite certified enclosure.");
        }
    }

    /// <summary>The lower end of the enclosure that also contains the sampler's Float32 value.</summary>
    internal double LowInclusive => Math.BitDecrement(Value.Low - Error);

    /// <summary>The upper end of the enclosure that also contains the sampler's Float32 value.</summary>
    internal double HighInclusive => Math.BitIncrement(Value.High + Error);

    /// <summary>Represents an exact Float32 constant, including the sampler's literals cast to their exact double value.</summary>
    /// <param name="value">The exact constant.</param>
    /// <returns>A node with zero derivatives and zero error.</returns>
    internal static SceneScalarTaylorNode Constant(double value)
    {
        return new SceneScalarTaylorNode(Bound.Exact(value), Bound.Exact(0), Bound.Exact(0), 0);
    }

    /// <summary>Represents the segment parameter itself over its interval.</summary>
    /// <param name="domain">The parameter interval.</param>
    /// <param name="error">The bound on the sampler's Float32 parameter against the exact parameter.</param>
    /// <returns>A node with unit first derivative and zero second derivative.</returns>
    internal static SceneScalarTaylorNode Parameter(Bound domain, double error)
    {
        return new SceneScalarTaylorNode(domain, Bound.Exact(1), Bound.Exact(0), error);
    }

    /// <summary>Adds reference polynomials and propagates existing errors without charging a runtime operation.</summary>
    /// <param name="other">The right operand, including its already charged runtime error.</param>
    /// <returns>The enclosing sum; a caller must separately charge every rounded arithmetic operation.</returns>
    internal SceneScalarTaylorNode Add(SceneScalarTaylorNode other)
    {
        return new SceneScalarTaylorNode(Value + other.Value, First + other.First, Second + other.Second,
            Sum(Error, other.Error));
    }

    /// <summary>Encloses one Float32 addition of two nodes.</summary>
    /// <param name="other">The right operand.</param>
    /// <param name="roundingUnit">The unit roundoff charged for the operation.</param>
    /// <returns>The sum node.</returns>
    internal SceneScalarTaylorNode Add(SceneScalarTaylorNode other, double roundingUnit)
    {
        return Add(other).Round(roundingUnit, Float32SubnormalUnit);
    }

    /// <summary>Subtracts reference polynomials and propagates existing errors without charging runtime rounding.</summary>
    /// <param name="other">The subtrahend and its already charged runtime error.</param>
    /// <returns>The enclosing difference, with unchanged arithmetic policy.</returns>
    internal SceneScalarTaylorNode Subtract(SceneScalarTaylorNode other)
    {
        return new SceneScalarTaylorNode(Value - other.Value, First - other.First, Second - other.Second,
            Sum(Error, other.Error));
    }

    /// <summary>Encloses one Float32 subtraction of two nodes.</summary>
    /// <param name="other">The subtrahend.</param>
    /// <param name="roundingUnit">The unit roundoff charged for the operation.</param>
    /// <returns>The difference node.</returns>
    internal SceneScalarTaylorNode Subtract(SceneScalarTaylorNode other, double roundingUnit)
    {
        return Subtract(other).Round(roundingUnit, Float32SubnormalUnit);
    }

    /// <summary>Multiplies reference polynomials using the product rule without charging runtime rounding.</summary>
    /// <param name="other">The other operand; repeated operands are safely treated as independent enclosures.</param>
    /// <returns>The product and its first two derivatives, including propagated operand errors.</returns>
    internal SceneScalarTaylorNode Multiply(SceneScalarTaylorNode other)
    {
        var value = Value * other.Value;
        var first = First * other.Value + Value * other.First;
        var second = Second * other.Value + Bound.Exact(2) * First * other.First + Value * other.Second;
        var carried = Sum(Sum(Product(Error, other.Value.Magnitude()), Product(other.Error, Value.Magnitude())),
            Product(Error, other.Error));
        return new SceneScalarTaylorNode(value, first, second, carried);
    }

    /// <summary>Encloses one Float32 multiplication of two nodes, treating both operands as independent enclosures.</summary>
    /// <param name="other">The right operand; a square of one node passes the node itself and only loosens the enclosure.</param>
    /// <param name="roundingUnit">The unit roundoff charged for the operation.</param>
    /// <returns>The product node.</returns>
    internal SceneScalarTaylorNode Multiply(SceneScalarTaylorNode other, double roundingUnit)
    {
        return Multiply(other).Round(roundingUnit, Float32SubnormalUnit);
    }

    /// <summary>Charges one explicitly selected arithmetic or storage rounding without changing the reference derivatives.</summary>
    /// <param name="roundingUnit">Finite nonnegative relative roundoff for the selected execution step.</param>
    /// <param name="absoluteRoundoff">Finite nonnegative absolute underflow allowance for that step.</param>
    /// <returns>The same reference with one outward rounding allowance added to its carried error.</returns>
    /// <exception cref="ArgumentOutOfRangeException">A supplied error allowance is negative or nonfinite.</exception>
    /// <remarks>Overflow and exponent-range admission remain the caller's responsibility; StoreFloat32 checks its own range.</remarks>
    internal SceneScalarTaylorNode Round(double roundingUnit, double absoluteRoundoff)
    {
        if (!double.IsFinite(roundingUnit) || roundingUnit < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(roundingUnit));
        }

        if (!double.IsFinite(absoluteRoundoff) || absoluteRoundoff < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(absoluteRoundoff));
        }

        return new SceneScalarTaylorNode(Value, First, Second,
            Sum(Error, Rounding(Value, Error, roundingUnit, absoluteRoundoff)));
    }

    /// <summary>Charges an explicit round-to-nearest Float32 store, including gradual underflow and overflow admission.</summary>
    /// <returns>An enclosing stored value, or an inadmissible node if any widened source value can store as nonfinite.</returns>
    /// <remarks>
    ///     This is a store boundary only; preceding x87 or other arithmetic must have its own qualified schedule.
    ///     The complete widened input also supplies its maximum binary32 conversion error; that store-only radius is
    ///     added to, never substituted for, the carried error. Gradual underflow and original finite admission remain.
    ///     Monotone rounding of the complete runtime interval provides an independent stored image. Its distance from
    ///     the unchanged ideal value can reduce the generic error, including inside one rounding cell. The ideal value
    ///     and both derivatives remain unchanged, so full-window and endpoint evaluations retain one reference graph.
    /// </remarks>
    internal SceneScalarTaylorNode StoreFloat32()
    {
        if (!IsFinite || !float.IsFinite((float)LowInclusive) || !float.IsFinite((float)HighInclusive))
        {
            return Unbounded;
        }

        var original = Round(Float32RoundingUnit, Float32SubnormalUnit);
        var stored = Bound.FromBounds((float)LowInclusive, (float)HighInclusive);
        var error = (stored - Value).Magnitude();
        var spacingError = Sum(Error, Float32RoundingBound.MaximumError(LowInclusive, HighInclusive));
        return new SceneScalarTaylorNode(Value, First, Second, Math.Min(original.Error, Math.Min(error, spacingError)));
    }


    /// <summary>
    ///     Encloses the Float32 reciprocal square root <c>1f / MathF.Sqrt(s)</c> of this squared-length node, the Xbox 360
    ///     unit-normalization center's factor.
    /// </summary>
    /// <param name="roundingUnit">The unit roundoff charged for each of the two correctly rounded operations.</param>
    /// <returns>
    ///     The smooth factor node <c>f = s^-1/2</c> with <c>f' = -1/2 s^-3/2 s'</c> and
    ///     <c>f'' = 3/4 s^-5/2 s'^2 - 1/2 s^-3/2 s''</c>, or an unbounded node when the exact squared length or its Float32
    ///     value is
    ///     not provably positive.
    /// </returns>
    /// <remarks>
    ///     The node has no thresholds, so it never reports a discontinuity. Its rounding bound charges both operations: the
    ///     Float32 operand lies within <see cref="Error" /> of an exact <c>s</c>, so its square root lies within
    ///     <c>Error / sqrt(s_lo)</c> of <c>sqrt(s)</c> before the correctly rounded square root adds its own rounding; the
    ///     rounded
    ///     root then lies within <c>e_r</c> of <c>sqrt(s) &gt;= r_lo</c>, so its reciprocal lies within
    ///     <c>e_r / (r_lo (r_lo - e_r))</c> of <c>s^-1/2</c> before the correctly rounded division adds its own.
    /// </remarks>
    internal SceneScalarTaylorNode ReciprocalSquareRoot(double roundingUnit)
    {
        if (!(Value.Low > 0) || !(LowInclusive > 0) || !double.IsFinite(Value.High) || !double.IsFinite(Error))
        {
            return Unbounded;
        }

        var root = Value.Sqrt();
        if (!(root.Low > 0))
        {
            return Unbounded;
        }

        var factor = Bound.Exact(1) / root;
        var cube = factor * factor * factor;
        var fifth = cube * factor * factor;
        var first = Bound.Exact(-0.5) * cube * First;
        var second = Bound.Exact(0.75) * fifth * First.Square() - Bound.Exact(0.5) * cube * Second;
        var rootCarried = (Bound.Exact(Error) / root).High;
        var rootError = Sum(rootCarried, Rounding(root, rootCarried, roundingUnit));
        var floor = Bound.Exact(root.Low) - Bound.Exact(rootError);
        if (!(floor.Low > 0))
        {
            return Unbounded;
        }

        var carried = (Bound.Exact(rootError) / (Bound.Exact(root.Low) * floor)).High;
        return new SceneScalarTaylorNode(factor, first, second, Sum(carried, Rounding(factor, carried, roundingUnit)));
    }

    /// <summary>
    ///     A node that encloses nothing: its value, derivatives and rounding bound are the whole line, so every certificate
    ///     comparison built on it fails and the sub-interval splits.
    /// </summary>
    private static SceneScalarTaylorNode Unbounded => new(Bound.Around(0, double.PositiveInfinity),
        Bound.Around(0, double.PositiveInfinity), Bound.Around(0, double.PositiveInfinity), double.PositiveInfinity);

    /// <summary>Encloses a branch whose Float32 decision cannot be settled over the interval.</summary>
    /// <param name="a">One branch's result.</param>
    /// <param name="b">The other branch's result.</param>
    /// <returns>The hull of both values and derivatives with the larger rounding bound; the caller records the discontinuity.</returns>
    internal static SceneScalarTaylorNode Hull(SceneScalarTaylorNode a, SceneScalarTaylorNode b)
    {
        return new SceneScalarTaylorNode(
            Enclose(Math.Min(a.Value.Low, b.Value.Low), Math.Max(a.Value.High, b.Value.High)),
            Enclose(Math.Min(a.First.Low, b.First.Low), Math.Max(a.First.High, b.First.High)),
            Enclose(Math.Min(a.Second.Low, b.Second.Low), Math.Max(a.Second.High, b.Second.High)),
            Math.Max(a.Error, b.Error));
    }

    /// <summary>Bounds the rounding of one Float32 operation whose exact result lies within a carried error of an enclosure.</summary>
    /// <param name="value">The outward enclosure of the operation's exact result.</param>
    /// <param name="carried">The error already carried into the operation by its operands.</param>
    /// <param name="roundingUnit">The unit roundoff of the arithmetic.</param>
    /// <returns><c>roundingUnit * (|value| + carried) + 2^-149</c>, rounded outward.</returns>
    internal static double Rounding(Bound value, double carried, double roundingUnit)
    {
        return Rounding(value, carried, roundingUnit, Float32SubnormalUnit);
    }

    /// <summary>Bounds one operation with independently selected relative and absolute rounding allowances.</summary>
    /// <param name="value">Exact-real reference enclosure before rounding.</param>
    /// <param name="carried">The existing absolute runtime deviation.</param>
    /// <param name="roundingUnit">Nonnegative relative unit roundoff.</param>
    /// <param name="absoluteRoundoff">Nonnegative absolute underflow allowance.</param>
    /// <returns>The outward additional error, or a nonfinite bound that cannot authorize conversion.</returns>
    private static double Rounding(Bound value, double carried, double roundingUnit, double absoluteRoundoff)
    {
        return (Bound.Exact(roundingUnit) * (Bound.Exact(value.Magnitude()) + Bound.Exact(carried)) +
                Bound.Exact(absoluteRoundoff)).High;
    }

    /// <summary>Checks one reference or derivative interval before it is used to certify a finite output.</summary>
    /// <param name="value">The enclosed quantity.</param>
    /// <returns>True only for ordered finite endpoints.</returns>
    private static bool OrderedFinite(Bound value)
    {
        return double.IsFinite(value.Low) && double.IsFinite(value.High) && value.Low <= value.High;
    }

    /// <summary>
    ///     Constructs an outward enclosure of a closed real interval from its endpoints using only the shared interval
    ///     operations.
    /// </summary>
    /// <param name="low">The lower endpoint.</param>
    /// <param name="high">The upper endpoint, at least the lower endpoint.</param>
    /// <returns>An interval containing <c>[low, high]</c>, at most a few binary64 units wider.</returns>
    /// <remarks>
    ///     The shared interval type exposes only exact constants and symmetric neighborhoods. A symmetric neighborhood
    ///     around the midpoint is not a rigorous hull when the endpoints differ greatly in magnitude, so this squares a
    ///     symmetric neighborhood of zero, which the shared square rule clamps to <c>[0, width]</c>, and adds the lower
    ///     endpoint.
    /// </remarks>
    [SuppressMessage("Sonar", "S1244", Justification =
        "Equal binary endpoints represent an exact singleton; a tolerance would erase a nonzero interval.")]
    internal static Bound Enclose(double low, double high)
    {
        // An endpoint that overflowed, or is undefined after an overflow, makes the enclosure unbounded: the whole
        // line. Nothing built on it can be accepted (every downstream comparison fails and the sub-interval splits),
        // so this never certifies more than a finite enclosure would; it only stops a wide sub-interval from throwing.
        if (!double.IsFinite(low) || !double.IsFinite(high) || !(low <= high))
        {
            return Bound.Around(0, double.PositiveInfinity);
        }

        if (low == high)
        {
            return Bound.Exact(low);
        }

        var width = Math.BitIncrement(high - low);
        var root = Math.BitIncrement(Math.Sqrt(width));
        return Bound.Exact(low) + Bound.Around(0, root).Square();
    }

    /// <summary>Adds two nonnegative bounds, rounding upward.</summary>
    /// <param name="a">The first bound.</param>
    /// <param name="b">The second bound.</param>
    /// <returns>The outward upper bound of the sum.</returns>
    private static double Sum(double a, double b)
    {
        return (Bound.Exact(a) + Bound.Exact(b)).High;
    }

    /// <summary>Multiplies two nonnegative bounds, rounding upward.</summary>
    /// <param name="a">The first bound.</param>
    /// <param name="b">The second bound.</param>
    /// <returns>The outward upper bound of the product.</returns>
    private static double Product(double a, double b)
    {
        return (Bound.Exact(a) * Bound.Exact(b)).High;
    }
}
