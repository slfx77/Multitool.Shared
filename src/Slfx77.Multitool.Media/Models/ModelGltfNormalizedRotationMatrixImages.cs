// SPDX-License-Identifier: 0BSD

using B = Slfx77.Multitool.Core.Models.Export.SceneClockInterval;

namespace Slfx77.Multitool.Media.Models;

/// <summary>Retains source normalization correlation through matrix construction over a bounded stored quaternion domain.</summary>
/// <remarks>
/// The caller must first complete the original sampling, normalization and finite matrix admission. This optional
/// proof enumerates every stored raw quaternion tuple, normalizes each through the existing source arithmetic,
/// and unions the resulting matrix images after conversion. It does not equate source and destination executions,
/// alter destination sanitation, or remove independently admitted matrix schedules. Work is O(K) for K at most
/// 256 tuples and auxiliary storage is O(1); only the current tuple and sixteen accumulated matrix lanes survive.
/// A wider domain retains the caller's original proof rather than sampling or truncating its stored values.
/// </remarks>
internal static class ModelGltfNormalizedRotationMatrixImages
{
    /// <summary>The maximum complete Cartesian product admitted for an optional source matrix image.</summary>
    internal const int MaximumTuples = 256;

    /// <summary>Encloses source quaternion normalization and matrix construction without first merging normalized components.</summary>
    /// <param name="raw">Exactly four finite intervals whose endpoints are stored Float32 components in XYZW order.</param>
    /// <param name="images">Receives sixteen owned matrix intervals after complete success, otherwise an empty array.</param>
    /// <param name="token">Cancels before admission, before each tuple, and before publishing the complete result.</param>
    /// <returns>Whether the entire stored domain fits the cap and every tuple has a supported finite source matrix image.</returns>
    /// <exception cref="OperationCanceledException">Cancellation was requested before completion.</exception>
    /// <remarks>
    /// Both signed zero representations are retained wherever the numeric interval contains zero. Cardinality is
    /// checked before multiplication, so neither enumeration nor budget admission can overflow. Unsupported norm
    /// or matrix construction never publishes a partial union. Existing normalization and polynomial helpers retain
    /// all their arithmetic and Float32 storage allowances for every enumerated tuple.
    /// </remarks>
    internal static bool TryEnclose(IReadOnlyList<B> raw, out B[] images, CancellationToken token = default)
    {
        images = [];
        token.ThrowIfCancellationRequested();
        Span<uint> starts = stackalloc uint[4];
        Span<int> counts = stackalloc int[4];
        if (!TryDomain(raw, starts, counts, out var tuples)) return false;
        var point = new B[4];
        B[]? union = null;
        try
        {
            for (var tuple = 0; tuple < tuples; tuple++)
            {
                token.ThrowIfCancellationRequested();
                var remaining = tuple;
                for (var lane = 0; lane < point.Length; lane++)
                {
                    var digit = (uint)(remaining % counts[lane]);
                    remaining /= counts[lane];
                    point[lane] = B.Exact(FromOrdered(starts[lane] + digit));
                }
                var normalized = ModelGltfHierarchyRotationImages.NormalizeSource(point);
                if (!ModelGltfHeldQuaternionImages.TryRuntimeImages(normalized, out var matrix)) return false;
                if (union is null) union = matrix;
                else
                {
                    for (var lane = 0; lane < union.Length; lane++)
                        union[lane] = B.FromBounds(Math.Min(union[lane].Low, matrix[lane].Low),
                            Math.Max(union[lane].High, matrix[lane].High));
                }
            }
        }
        catch (NotSupportedException)
        {
            return false;
        }
        token.ThrowIfCancellationRequested();
        images = union!;
        return true;
    }

    /// <summary>Maps four stored Float32 ranges to complete ordered integer domains within the Cartesian-product cap.</summary>
    /// <param name="raw">Borrowed raw component intervals, validated before integer conversion.</param>
    /// <param name="starts">Receives the first inclusive ordered Float32 key per lane.</param>
    /// <param name="counts">Receives complete positive lane cardinalities when admission succeeds.</param>
    /// <param name="tuples">Receives the total admitted tuple count, or zero on unsupported input.</param>
    /// <returns>Whether all endpoints are finite and exactly stored and the complete product fits the fixed cap.</returns>
    [System.Diagnostics.CodeAnalysis.SuppressMessage("Sonar", "S1244", Justification =
        "Domain admission requires an exact Float32 round trip; a tolerance could admit rounded endpoints and omit stored tuples.")]
    private static bool TryDomain(IReadOnlyList<B> raw, Span<uint> starts, Span<int> counts, out int tuples)
    {
        tuples = 0;
        if (raw is null || raw.Count != 4) return false;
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
    private static float FromOrdered(uint value) => BitConverter.UInt32BitsToSingle(
        (value & 0x80000000u) == 0 ? ~value : value & 0x7fffffffu);
}
