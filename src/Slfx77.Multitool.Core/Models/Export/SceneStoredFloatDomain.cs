// SPDX-License-Identifier: 0BSD

using System.Diagnostics.CodeAnalysis;
using Bound = Slfx77.Multitool.Core.Models.Export.SceneClockInterval;

namespace Slfx77.Multitool.Core.Models.Export;

/// <summary>Maps complete small stored Float32 ranges to ordered integer domains without rounding endpoints.</summary>
internal static class SceneStoredFloatDomain
{
    /// <summary>Admits every stored value in a finite range under a caller's fixed cardinality cap.</summary>
    /// <param name="range">An inclusive range with exactly stored Float32 endpoints.</param>
    /// <param name="maximum">Positive maximum complete cardinality.</param>
    /// <param name="distinguishSingletonZero">
    ///     Whether an exact numeric zero includes both zero encodings.
    ///     False is appropriate only when subsequent operations cannot distinguish their numerical outputs.
    /// </param>
    /// <param name="start">Receives the first inclusive ordered key on success.</param>
    /// <param name="count">Receives complete positive cardinality, otherwise zero.</param>
    /// <returns>False for invalid endpoints or an over-budget complete range; no truncated range is admitted.</returns>
    /// <remarks>Time and space are constant. Varying ranges always retain both signed zeros where applicable.</remarks>
    [SuppressMessage("Sonar", "S1244",
        Justification =
            "Endpoint admission requires exact Float32 round trips; a tolerance would discard possible stored values.")]
    internal static bool TryCreate(Bound range, int maximum, bool distinguishSingletonZero,
        out uint start, out int count)
    {
        start = 0;
        count = 0;
        var low = (float)range.Low;
        var high = (float)range.High;
        if (maximum < 1 || !double.IsFinite(range.Low) || !double.IsFinite(range.High) || range.Low > range.High ||
            !float.IsFinite(low) || !float.IsFinite(high) ||
            !((double)low).Equals(range.Low) || !((double)high).Equals(range.High))
        {
            return false;
        }

        if (!distinguishSingletonZero && !(range.Low < range.High))
        {
            start = Ordered(low);
            count = 1;
            return true;
        }

        // Negative zero immediately precedes positive zero in this ordering.
        var first = low.Equals(0f) ? 0x7fffffffu : Ordered(low);
        var last = high.Equals(0f) ? 0x80000000u : Ordered(high);
        if (last < first)
        {
            return false;
        }

        var cardinality = (ulong)last - first + 1;
        if (cardinality > (ulong)maximum)
        {
            return false;
        }

        start = first;
        count = (int)cardinality;
        return true;
    }

    /// <summary>Orders finite Float32 encodings numerically, retaining consecutive signed zeros.</summary>
    /// <param name="value">Finite stored component.</param>
    /// <returns>Its monotone unsigned key.</returns>
    private static uint Ordered(float value)
    {
        var bits = BitConverter.SingleToUInt32Bits(value);
        return (bits & 0x80000000u) == 0 ? bits | 0x80000000u : ~bits;
    }

    /// <summary>Restores one Float32 representation inside an admitted finite ordered range.</summary>
    /// <param name="value">An ordered key between validated finite endpoints.</param>
    /// <returns>The exact stored component, including its zero sign.</returns>
    internal static float FromOrdered(uint value)
    {
        return BitConverter.UInt32BitsToSingle(
            (value & 0x80000000u) == 0 ? ~value : value & 0x7fffffffu);
    }
}
