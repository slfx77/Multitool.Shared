// SPDX-License-Identifier: 0BSD

using B = Slfx77.Multitool.Core.Models.Export.SceneClockInterval;

namespace Slfx77.Multitool.Core.Models.Export;

/// <summary>Retains source normalization correlation through matrix construction over a bounded stored quaternion domain.</summary>
/// <remarks>
///     The caller must first complete the original sampling, normalization and finite matrix admission. This optional
///     proof enumerates every stored raw quaternion tuple, normalizes each through the existing source arithmetic,
///     and unions the resulting matrix images after conversion. It does not equate source and destination executions,
///     alter destination sanitation, or remove independently admitted matrix schedules. Work is O(K) for K at most
///     256 tuples and auxiliary storage is O(1); only the current tuple and sixteen accumulated matrix lanes survive.
///     A wider domain retains the caller's original proof rather than sampling or truncating its stored values.
/// </remarks>
public static class SceneTrsNormalizedRotationMatrixImages
{
    /// <summary>The maximum complete Cartesian product admitted for an optional source matrix image.</summary>
    public const int MaximumTuples = SceneStoredQuaternionDomain.MaximumTuples;

    /// <summary>Encloses source quaternion normalization and matrix construction without first merging normalized components.</summary>
    /// <param name="raw">Exactly four finite intervals whose endpoints are stored Float32 components in XYZW order.</param>
    /// <param name="images">Receives sixteen owned matrix intervals after complete success, otherwise an empty array.</param>
    /// <param name="token">Cancels before admission, before each tuple, and before publishing the complete result.</param>
    /// <returns>Whether the entire stored domain fits the cap and every tuple has a supported finite source matrix image.</returns>
    /// <exception cref="OperationCanceledException">Cancellation was requested before completion.</exception>
    /// <remarks>
    ///     Both signed zero representations are retained wherever the numeric interval contains zero. Cardinality is
    ///     checked before multiplication, so neither enumeration nor budget admission can overflow. Unsupported norm
    ///     or matrix construction never publishes a partial union. Existing normalization and polynomial helpers retain
    ///     all their arithmetic and Float32 storage allowances for every enumerated tuple.
    /// </remarks>
    public static bool TryEnclose(IReadOnlyList<B> raw, out B[] images, CancellationToken token = default)
    {
        images = [];
        token.ThrowIfCancellationRequested();
        Span<uint> starts = stackalloc uint[4];
        Span<int> counts = stackalloc int[4];
        if (raw is null || raw.Count != 4)
        {
            return false;
        }

        Span<B> stored = stackalloc B[4];
        for (var lane = 0; lane < stored.Length; lane++)
        {
            stored[lane] = raw[lane];
        }

        if (!SceneStoredQuaternionDomain.TryCreate(stored, starts, counts, out var tuples))
        {
            return false;
        }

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
                    point[lane] = B.Exact(SceneStoredQuaternionDomain.FromOrdered(starts[lane] + digit));
                }

                var normalized = SceneTrsRotationImages.NormalizeSource(point);
                if (!SceneTrsQuaternionImages.TryRuntimeImages(normalized, out var matrix))
                {
                    return false;
                }

                if (union is null)
                {
                    union = matrix;
                }
                else
                {
                    for (var lane = 0; lane < union.Length; lane++)
                    {
                        union[lane] = B.FromBounds(Math.Min(union[lane].Low, matrix[lane].Low),
                            Math.Max(union[lane].High, matrix[lane].High));
                    }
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
}
