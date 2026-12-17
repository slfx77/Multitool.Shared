// SPDX-License-Identifier: 0BSD

using B = Slfx77.Multitool.Core.Models.Export.SceneClockInterval;

namespace Slfx77.Multitool.Core.Models.Export;

/// <summary>Admits complete, bounded Cartesian domains of stored quaternion components.</summary>
/// <remarks>
///     Domain preflight uses constant time and space, retaining both signed zeros. It never rounds
///     endpoints or truncates a domain to fit. Callers enumerate every admitted tuple before publishing an image.
/// </remarks>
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
    internal static bool TryCreate(ReadOnlySpan<B> raw, Span<uint> starts, Span<int> counts, out int tuples)
    {
        tuples = 0;
        if (raw.Length != 4 || starts.Length < 4 || counts.Length < 4)
        {
            return false;
        }

        var product = 1;
        for (var lane = 0; lane < 4; lane++)
        {
            if (!SceneStoredFloatDomain.TryCreate(raw[lane], MaximumTuples, true,
                    out var start, out var cardinality) || product > MaximumTuples / cardinality)
            {
                return false;
            }

            starts[lane] = start;
            counts[lane] = cardinality;
            product *= cardinality;
        }

        tuples = product;
        return true;
    }

    /// <summary>Restores one finite Float32 representation from an admitted inclusive integer range.</summary>
    /// <param name="value">An ordered key between validated finite endpoints.</param>
    /// <returns>The exact stored component, preserving either signed zero.</returns>
    internal static float FromOrdered(uint value)
    {
        return SceneStoredFloatDomain.FromOrdered(value);
    }
}
