// SPDX-License-Identifier: 0BSD

using System.Diagnostics.CodeAnalysis;
using System.Numerics;
using Bound = Slfx77.Multitool.Core.Models.Export.SceneClockInterval;

namespace Slfx77.Multitool.Core.Models.Export;

/// <summary>Carries source value ranges together with a proved dyadic grid for their attainable values.</summary>
/// <remarks>
///     Every attainable value is an integer multiple of 2^QuantumExponent. This metadata comes from stored
///     inputs and the source arithmetic graph, never from merely sampling a range's endpoints. The default
///     value is exact positive zero. All fields are unmanaged for the existing fixed-size stack scratch.
/// </remarks>
internal readonly struct SceneGranny2DomainInterval
{
    /// <summary>Retains an already enclosed range and the proved grid of the operation that produced it.</summary>
    /// <param name="range">Finite ordered values supplied by the internal arithmetic implementation.</param>
    /// <param name="quantumExponent">The exponent of a grid shared by every attainable value.</param>
    /// <remarks>This trusted constructor does not infer stored-value provenance or prove the supplied grid.</remarks>
    internal SceneGranny2DomainInterval(Bound range, int quantumExponent)
    {
        Range = range;
        QuantumExponent = quantumExponent;
    }

    /// <summary>The successful-value range, retaining both signed endpoint zeros.</summary>
    internal Bound Range { get; }

    /// <summary>The exponent of a power-of-two grid containing every attainable value.</summary>
    internal int QuantumExponent { get; }

    /// <summary>The inclusive lower value bound.</summary>
    internal double Low => Range.Low;

    /// <summary>The inclusive upper value bound.</summary>
    internal double High => Range.High;

    /// <summary>Whether every attainable value is zero, possibly with either sign bit.</summary>
    internal bool IsZero => Low.Equals(0d) && High.Equals(0d);

    /// <summary>Seeds a finite exact constant with its actual dyadic exponent, preserving signed zero.</summary>
    /// <param name="value">One exact source constant, rather than a sampled endpoint of a variable expression.</param>
    /// <returns>The constant's singleton image and exact grid; zero uses an ignored exponent of zero.</returns>
    /// <exception cref="ArgumentOutOfRangeException">The constant is nonfinite.</exception>
    internal static SceneGranny2DomainInterval Exact(double value)
    {
        if (!double.IsFinite(value))
        {
            throw new ArgumentOutOfRangeException(nameof(value));
        }

        var bits = BitConverter.DoubleToUInt64Bits(value) & 0x7fffffffffffffffUL;
        if (bits == 0)
        {
            return new SceneGranny2DomainInterval(Bound.Exact(value), 0);
        }

        var exponent = (int)(bits >> 52);
        var significand = bits & 0x000fffffffffffffUL;
        if (exponent != 0)
        {
            significand |= 1UL << 52;
        }

        var quantum = (exponent == 0 ? -1074 : exponent - 1075) + BitOperations.TrailingZeroCount(significand);
        return new SceneGranny2DomainInterval(Bound.Exact(value), quantum);
    }

    /// <summary>Seeds values known to come from a Float32 store, rather than every real value inside the hull.</summary>
    /// <param name="first">Finite inclusive lower stored endpoint.</param>
    /// <param name="last">Finite inclusive upper stored endpoint.</param>
    /// <returns>A Float32 grid of 2^-149, or the exact grid for a singleton.</returns>
    /// <exception cref="ArgumentOutOfRangeException">The endpoints are nonfinite or reversed.</exception>
    [SuppressMessage("Sonar", "S1244", Justification =
        "Only identical stored values form a singleton; a tolerance could erase attainable interior values.")]
    internal static SceneGranny2DomainInterval StoredRange(float first, float last)
    {
        var range = Bound.FromBounds(first, last);
        var quantum = first.Equals(last) ? Exact(first).QuantumExponent : -149;
        return new SceneGranny2DomainInterval(range, quantum);
    }

    /// <summary>Reseeds a component after an actual source Float32 store has already been enclosed.</summary>
    /// <param name="range">Stored component bounds; the caller must establish that all interior values are also stored.</param>
    /// <returns>The same finite range with stored-value grid metadata.</returns>
    /// <exception cref="ArgumentException">An endpoint is not an exact finite stored Float32 value.</exception>
    /// <remarks>Checking the endpoints guards misuse; endpoint representability alone does not prove interior provenance.</remarks>
    [SuppressMessage("Sonar", "S1244", Justification =
        "Exact Float32 representability is required before assigning stored-value provenance; an epsilon is unsound.")]
    internal static SceneGranny2DomainInterval FromStoredRange(Bound range)
    {
        var first = (float)range.Low;
        var last = (float)range.High;
        if (!float.IsFinite(first) || !float.IsFinite(last) ||
            !((double)first).Equals(range.Low) || !((double)last).Equals(range.High))
        {
            throw new ArgumentException("Source component bounds must retain exact Float32 stores.", nameof(range));
        }

        return StoredRange(first, last);
    }
}
