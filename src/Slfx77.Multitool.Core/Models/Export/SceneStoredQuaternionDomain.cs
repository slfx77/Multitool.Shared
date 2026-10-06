// SPDX-License-Identifier: 0BSD

using B = Slfx77.Multitool.Core.Models.Export.SceneClockInterval;

namespace Slfx77.Multitool.Core.Models.Export;

/// <summary>Admits complete, bounded Cartesian domains of stored quaternion components.</summary>
/// <remarks>Domain preflight uses constant time and space, retaining both signed zeros. It never rounds
/// endpoints or truncates a domain to fit. Callers enumerate every admitted tuple before publishing an image.</remarks>
internal static class SceneStoredQuaternionDomain
{
    /// <summary>The fixed complete-domain cap shared by optional quaternion image refinements.</summary>
    internal const int MaximumTuples = 256;

    /// <summary>Maps four stored Float32 ranges to complete ordered integer domains within the Cartesian-product cap.</summary>
    /// <param name="raw">Borrowed raw component intervals, validated before integer conversion.</param>
    /// <param name="starts">Receives the first inclusive ordered Float32 key per lane.</param>
    /// <param name="counts">Receives complete positive lane cardinalities when admission succeeds.</param>
    /// <param name="tuples">Receives the total admitted tuple count, or zero on unsupported input.</param>
    /// <returns>Whether all endpoints are finite and exactly stored and the complete product fits the fixed cap.</returns>
    [System.Diagnostics.CodeAnalysis.SuppressMessage("Sonar", "S1244", Justification =
        "Domain admission requires an exact Float32 round trip; a tolerance could admit rounded endpoints and omit stored tuples.")]
    internal static bool TryCreate(ReadOnlySpan<B> raw, Span<uint> starts, Span<int> counts, out int tuples)
    {
        tuples = 0;
        if (raw.Length != 4 || starts.Length < 4 || counts.Length < 4) return false;
        var product = 1;
        for (var lane = 0; lane < 4; lane++)
        {
            var value = raw[lane];
            var low = (float)value.Low;
            var high = (float)value.High;
            if (!double.IsFinite(value.Low) || !double.IsFinite(value.High) || value.Low > value.High ||
                !float.IsFinite(low) || !float.IsFinite(high) ||
                !((double)low).Equals(value.Low) || !((double)high).Equals(value.High)) return false;
            // In this total ordering -0 immediately precedes +0; numeric interval endpoints include both.
            var start = low.Equals(0f) ? 0x7fffffffu : Ordered(low);
            var end = high.Equals(0f) ? 0x80000000u : Ordered(high);
            if (end < start) return false;
            var cardinality = (ulong)end - start + 1;
            if (cardinality > MaximumTuples || product > MaximumTuples / (int)cardinality) return false;
            starts[lane] = start;
            counts[lane] = (int)cardinality;
            product *= counts[lane];
        }
        tuples = product;
        return true;
    }

    /// <summary>Orders finite Float32 bit patterns numerically, retaining consecutive negative and positive zeros.</summary>
    /// <param name="value">A finite stored component.</param><returns>Its monotone unsigned integer key.</returns>
    private static uint Ordered(float value)
    {
        var bits = BitConverter.SingleToUInt32Bits(value);
        return (bits & 0x80000000u) == 0 ? bits | 0x80000000u : ~bits;
    }

    /// <summary>Restores one finite Float32 representation from an admitted inclusive integer range.</summary>
    /// <param name="value">An ordered key between validated finite endpoints.</param>
    /// <returns>The exact stored component, preserving either signed zero.</returns>
    internal static float FromOrdered(uint value) => BitConverter.UInt32BitsToSingle(
        (value & 0x80000000u) == 0 ? ~value : value & 0x7fffffffu);
}
