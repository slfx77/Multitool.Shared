// SPDX-License-Identifier: 0BSD

using System.Numerics;
using Bound = Slfx77.Multitool.Core.Models.Export.SceneClockInterval;
using Scalar = Slfx77.Multitool.Core.Models.Export.SceneScalarTaylorNode;

#pragma warning disable S1244 // Exact arithmetic-profile literals and zero bounds select operation schedules, not approximate values.

namespace Slfx77.Multitool.Core.Models.Export;

/// <summary>Bounds vector lengths, angular differences and floating-point error for direction transport.</summary>
internal static class SceneDirectionBounds
{
    /// <summary>Binary64 unit roundoff for round-to-nearest arithmetic.</summary>
    internal const double DoubleUnit = 1d / 9007199254740992;
    /// <summary>Binary32 unit roundoff for round-to-nearest arithmetic.</summary>
    internal const double FloatUnit = 1d / 16777216;

    /// <summary>Bounds a nonzero transported direction, preserving the source's final raw Float32 tangent store.</summary>
    /// <param name="vector">Three reference outputs and execution errors.</param>
    /// <param name="algebraicFloor">Singular-value-based norm floor.</param>
    /// <param name="binary32">Whether the target uses binary32 arithmetic.</param>
    /// <param name="normal">Whether scaled normalization precedes storage.</param>
    /// <returns>A degree radius against the exact reference direction.</returns>
    internal static double Direction(Scalar[] vector, double algebraicFloor, bool binary32, bool normal)
    {
        var floor = Math.Max(NormFloor(vector), algebraicFloor);
        if (!(floor > 0))
        {
            throw Unresolved();
        }

        if (!normal)
        {
            for (var lane = 0; lane < vector.Length; lane++)
            {
                vector[lane] = vector[lane].StoreFloat32();
                vector[lane].RequireFinite();
            }
        }

        var error = NormErrors(vector);
        var ratio = Divide(error, floor);
        if (!(ratio < 1))
        {
            throw Unresolved();
        }

        var degrees = Product(90, ratio);
        if (normal)
        {
            // Max-component scaling leaves one component exactly +/-1 and all others <=1. Six division,
            // product/add and correctly rounded sqrt stages plus final component division have a conservative
            // unit-vector error <=64u. Source uses binary64 then one Float32 store; target already uses binary32.
            var normalization = Product(64, binary32 ? FloatUnit : DoubleUnit);
            if (!binary32)
            {
                normalization = Sum(normalization,
                    Sum(Product(FloatUnit, Sum(1, normalization)), Product(2, float.Epsilon)));
            }

            degrees = Sum(degrees, Product(90, normalization));
        }

        return degrees;
    }

    /// <summary>Intersects independent completed-store direction bounds without adding execution or normalization error.</summary>
    /// <param name="first">Original stored direction after its optional ideal comparison transform.</param>
    /// <param name="last">Destination stored direction after its optional ideal comparison transform.</param>
    /// <returns>The smaller of the existing normalized-distance bound and a qualified acute-angle bound.</returns>
    /// <remarks>
    ///     The existing calculation runs first, preserving its domain failures. The supplementary bound
    ///     does not assume equal amplitudes, correlated boxes or shared parameter values. Runtime arithmetic
    ///     remains separately charged by the calling certificate.
    /// </remarks>
    internal static double StoredInputChange(Scalar[] first, Scalar[] last)
    {
        return Math.Min(InputChange(first, last, 1), AcuteInputChange(first, last));
    }

    /// <summary>Bounds an acute angle directly from outward cross-product and dot-product enclosures.</summary>
    /// <param name="first">Three finite ideal source component intervals.</param>
    /// <param name="last">Three finite ideal destination component intervals.</param>
    /// <returns>A conservative degree bound, or 180 when the optional calculation supplies no improvement.</returns>
    /// <remarks>
    ///     Each vector is divided by a constant positive magnitude, preserving every direction without
    ///     interval normalization. A strictly positive dot floor proves an acute angle, where theta is at most
    ///     tan(theta) = |cross|/dot in radians. Outward arithmetic and a lower bound on pi qualify conversion to
    ///     degrees without a transcendental-function error premise. This is ideal comparison arithmetic only;
    ///     completed stores and their original lengths are never changed.
    /// </remarks>
    private static double AcuteInputChange(Scalar[] first, Scalar[] last)
    {
        double firstScale = 0, lastScale = 0;
        for (var lane = 0; lane < 3; lane++)
        {
            firstScale = Math.Max(firstScale, first[lane].Value.Magnitude());
            lastScale = Math.Max(lastScale, last[lane].Value.Magnitude());
        }

        if (!(firstScale > 0) || !(lastScale > 0) || !double.IsFinite(firstScale) ||
            !double.IsFinite(lastScale))
        {
            return 180;
        }

        Span<Bound> a = stackalloc Bound[3];
        Span<Bound> b = stackalloc Bound[3];
        var dot = Bound.Exact(0);
        for (var lane = 0; lane < 3; lane++)
        {
            a[lane] = first[lane].Value / Bound.Exact(firstScale);
            b[lane] = last[lane].Value / Bound.Exact(lastScale);
            dot += a[lane] * b[lane];
        }

        if (!(dot.Low > 0))
        {
            return 180;
        }

        var crossSquared = Bound.Exact(0);
        for (var lane = 0; lane < 3; lane++)
        {
            var j = (lane + 1) % 3;
            var k = (lane + 2) % 3;
            crossSquared += (a[j] * b[k] - a[k] * b[j]).Square();
        }

        var ratio = crossSquared.Sqrt() / Bound.Exact(dot.Low);
        var degrees = (ratio * (Bound.Exact(180) / Bound.Exact(Math.BitDecrement(Math.PI)))).High;
        return double.IsFinite(degrees) && degrees >= 0 ? Math.Min(180, degrees) : 180;
    }

    /// <summary>Bounds the angular change of two independently enclosed nonzero inputs through an invertible common map.</summary>
    /// <param name="first">Original exact input expression.</param>
    /// <param name="last">Written exact input expression.</param>
    /// <param name="condition">Map spectral-condition upper bound.</param>
    /// <returns>Conservative mapped angle in degrees.</returns>
    internal static double InputChange(Scalar[] first, Scalar[] last, double condition)
    {
        var firstNorm = NormInterval(first);
        var lastNorm = NormInterval(last);
        if (!(firstNorm.Low > 0) || !(lastNorm.Low > 0))
        {
            throw Unresolved();
        }

        var sum = Bound.Exact(0);
        for (var lane = 0; lane < 3; lane++)
        {
            sum += (first[lane].Value / firstNorm - last[lane].Value / lastNorm).Square();
        }

        var distance = sum.Sqrt().High;
        var mapped = Product(condition, distance);
        return mapped >= 1 ? 180 : Product(90, mapped);
    }

    /// <summary>Captures unchanged Float32 vector components as exact real constants.</summary>
    /// <param name="vector">Finite original or written vector.</param>
    /// <returns>Three constant scalar nodes.</returns>
    internal static Scalar[] Vector(Vector3 vector)
    {
        return [Scalar.Constant(vector.X), Scalar.Constant(vector.Y), Scalar.Constant(vector.Z)];
    }

    /// <summary>Retains completed component ranges as exact-real expressions without an additional runtime store.</summary>
    /// <param name="vector">Three validated stored-component intervals.</param>
    /// <returns>Three independent scalar nodes.</returns>
    internal static Scalar[] Vector(ReadOnlySpan<Bound> vector)
    {
        return
        [
            new(vector[0], Bound.Exact(0), Bound.Exact(0), 0),
            new(vector[1], Bound.Exact(0), Bound.Exact(0), 0),
            new(vector[2], Bound.Exact(0), Bound.Exact(0), 0)
        ];
    }

    /// <summary>Charges one explicitly qualified operation and rejects possible nonfinite binary32 arithmetic.</summary>
    /// <param name="value">Reference operation and propagated errors.</param>
    /// <param name="unit">Relative rounding unit, or zero for exact reference.</param>
    /// <param name="underflow">Absolute rounding allowance.</param>
    /// <returns>The charged finite operation.</returns>
    internal static Scalar Operation(Scalar value, double unit, double underflow)
    {
        var result = unit == 0 ? value : value.Round(unit, underflow);
        result.RequireFinite();
        if (unit == FloatUnit && Magnitude(result) > float.MaxValue)
        {
            throw new NotSupportedException("Direction transport may overflow the declared binary32 arithmetic.");
        }

        return result;
    }

    /// <summary>Bounds a row infinity norm, or the adjugate row norm obtained from cofactor columns.</summary>
    /// <param name="matrix">Nine matrix or cofactor nodes.</param>
    /// <param name="transpose">Whether rows are read as columns.</param>
    /// <returns>A finite upper infinity norm including all runtime error.</returns>
    internal static double RowNorm(Scalar[] matrix, bool transpose)
    {
        double maximum = 0;
        for (var row = 0; row < 3; row++)
        {
            double sum = 0;
            for (var column = 0; column < 3; column++)
            {
                sum = Sum(sum, Magnitude(matrix[transpose ? column * 3 + row : row * 3 + column]));
            }

            maximum = Math.Max(maximum, sum);
        }

        return maximum;
    }

    /// <summary>Bounds a reference vector or matrix Frobenius norm.</summary>
    /// <param name="values">Reference scalar components.</param>
    /// <param name="errors">Whether to include runtime deviations.</param>
    /// <returns>A finite norm upper bound.</returns>
    internal static double NormUpper(Scalar[] values, bool errors)
    {
        var sum = Bound.Exact(0);
        foreach (var value in values)
        {
            sum += Bound.Exact(errors ? Magnitude(value) : value.Value.Magnitude()).Square();
        }

        return Finite(sum.Sqrt().High);
    }

    /// <summary>Encloses a reference vector's exact Euclidean length.</summary>
    /// <param name="values">Reference components, without runtime deviations.</param>
    /// <returns>A nonnegative length interval.</returns>
    internal static Bound NormInterval(Scalar[] values)
    {
        var sum = Bound.Exact(0);
        foreach (var value in values)
        {
            sum += value.Value.Square();
        }

        return sum.Sqrt();
    }

    /// <summary>Returns a nonnegative direct reference norm floor.</summary>
    /// <param name="values">Reference vector components.</param>
    /// <returns>Zero when independent intervals cannot prove a nonzero vector.</returns>
    internal static double NormFloor(Scalar[] values)
    {
        return Math.Max(0, NormInterval(values).Low);
    }

    /// <summary>Bounds the Euclidean length of an execution's separate component deviations.</summary>
    /// <param name="values">Reference scalars carrying runtime errors.</param>
    /// <returns>Finite error norm.</returns>
    private static double NormErrors(Scalar[] values)
    {
        var sum = Bound.Exact(0);
        foreach (var value in values)
        {
            sum += Bound.Exact(value.Error).Square();
        }

        return Finite(sum.Sqrt().High);
    }

    /// <summary>Bounds a scalar's reference plus runtime magnitude.</summary>
    /// <param name="value">Qualified scalar node.</param>
    /// <returns>A finite nonnegative magnitude.</returns>
    internal static double Magnitude(Scalar value)
    {
        return Sum(value.Value.Magnitude(), value.Error);
    }

    /// <summary>Extracts an absolute floor only when the interval has a proven invariant nonzero sign.</summary>
    /// <param name="value">Finite determinant or scalar enclosure.</param>
    /// <returns>Positive floor, or zero if its sign is unresolved.</returns>
    internal static double PositiveMagnitude(Bound value)
    {
        return value.Low > 0 ? value.Low : Math.Max(0, -value.High);
    }

    /// <summary>Adds nonnegative bounds with outward rounding.</summary>
    /// <param name="first">First nonnegative radius.</param>
    /// <param name="last">Second radius.</param>
    /// <returns>Finite outward sum.</returns>
    internal static double Sum(double first, double last)
    {
        return Finite(SceneHierarchyArithmetic.Sum(first, last));
    }

    /// <summary>Multiplies nonnegative bounds with outward rounding.</summary>
    /// <param name="first">First nonnegative magnitude.</param>
    /// <param name="last">Second magnitude.</param>
    /// <returns>Finite outward product.</returns>
    internal static double Product(double first, double last)
    {
        return first == 0 || last == 0 ? 0 : Finite((Bound.Exact(first) * Bound.Exact(last)).High);
    }

    /// <summary>Divides finite nonnegative bounds using a proved positive lower denominator.</summary>
    /// <param name="value">Nonnegative numerator.</param>
    /// <param name="divisor">Positive lower denominator.</param>
    /// <returns>Finite quotient upper bound.</returns>
    internal static double Divide(double value, double divisor)
    {
        return value == 0 ? 0 : Finite((Bound.Exact(value) / Bound.Exact(divisor)).High);
    }

    /// <summary>Returns an outward lower quotient for positive norm and determinant floors.</summary>
    /// <param name="value">Nonnegative numerator floor.</param>
    /// <param name="divisor">Positive denominator upper bound.</param>
    /// <returns>Nonnegative quotient floor.</returns>
    internal static double DivideFloor(double value, double divisor)
    {
        return Math.Max(0, (Bound.Exact(value) / Bound.Exact(divisor)).Low);
    }

    /// <summary>Returns an outward lower product of nonnegative floors.</summary>
    /// <param name="first">First floor.</param>
    /// <param name="last">Second floor.</param>
    /// <returns>Nonnegative product floor.</returns>
    internal static double ProductFloor(double first, double last)
    {
        return Math.Max(0, (Bound.Exact(first) * Bound.Exact(last)).Low);
    }

    /// <summary>Subtracts a certified error without claiming a negative magnitude floor.</summary>
    /// <param name="value">Reference magnitude floor.</param>
    /// <param name="error">Execution error radius.</param>
    /// <returns>Nonnegative remaining floor.</returns>
    internal static double SubtractFloor(double value, double error)
    {
        return Math.Max(0, (Bound.Exact(value) - Bound.Exact(error)).Low);
    }

    /// <summary>Refuses nonfinite bounds rather than publishing a fabricated directional radius.</summary>
    /// <param name="value">Candidate nonnegative bound.</param>
    /// <returns>The unchanged finite bound.</returns>
    private static double Finite(double value)
    {
        return double.IsFinite(value) && value >= 0 ? value : throw Unresolved();
    }

    /// <summary>Explains the unresolved map/vector domain so callers can narrow the parameter interval.</summary>
    /// <returns>A concrete unsupported-domain exception without discarding source evidence.</returns>
    internal static NotSupportedException Unresolved()
    {
        return new NotSupportedException(
            "Direction transport cannot prove a finite nonzero vector and invariant determinant; narrow the parameter window or retain the diagnostic.");
    }
}
#pragma warning restore S1244
