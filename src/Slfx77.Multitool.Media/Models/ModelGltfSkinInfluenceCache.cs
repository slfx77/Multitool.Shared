// SPDX-License-Identifier: 0BSD

using Slfx77.Multitool.Core.Models.Export;

namespace Slfx77.Multitool.Media.Models;

/// <summary>Reuses prepared ordered influence evidence within one immutable skin palette and hierarchy phase.</summary>
/// <remarks>
///     This sequential cache borrows lookup spans and owns copies only for retained entries. Every slot, including
///     zero weights and duplicate joints, participates in identity. Entries remain bounded by count and a conservative
///     retained-byte allowance; a full cache prepares later misses without retaining them. No evidence crosses palettes.
///     Lookup work is O(slots times colliding entries), bounded by 1,024 entries; preparation remains O(slots).
///     Retained storage is at most 8 MiB by the declared per-entry estimate, excluding the shared immutable palette.
/// </remarks>
internal sealed class ModelGltfSkinInfluenceCache
{
    internal const int MaximumEntries = 1024;
    internal const long MaximumRetainedBytes = 8L * 1024 * 1024;
    private const long EntryBaseBytes = 8192;
    private const long BytesPerSlot = 24;
    private readonly Dictionary<ulong, List<ModelGltfSkinInfluenceEntry>> _buckets = [];
    private readonly SceneSkinPositionPalette _palette;
    private int _count;
    private long _retainedBytes;

    /// <summary>Binds an empty cache to one completed palette, whose phase and output context cannot change.</summary>
    /// <param name="palette">Immutable palette retained by every prepared influence owner.</param>
    /// <exception cref="ArgumentNullException">The palette is null.</exception>
    internal ModelGltfSkinInfluenceCache(SceneSkinPositionPalette palette)
    {
        ArgumentNullException.ThrowIfNull(palette);
        _palette = palette;
    }

    /// <summary>Finds exact retained evidence or prepares the unchanged influence vector through Core.</summary>
    /// <param name="indices">Borrowed ordered joint identities, including zero-weight and duplicate slots.</param>
    /// <param name="sourceWeights">Borrowed source weights; all Float32 bits participate in identity.</param>
    /// <param name="writtenWeights">Borrowed actual written weights in the same unchanged order.</param>
    /// <param name="token">Cancellation before lookup, during long hashes/comparisons, and before cache publication.</param>
    /// <returns>An immutable prepared owner for this palette; capped misses are returned without retention.</returns>
    /// <exception cref="ArgumentException">Core rejects lengths, identities or finite weights.</exception>
    /// <exception cref="NotSupportedException">Core cannot prove the original finite influence arithmetic.</exception>
    /// <exception cref="OperationCanceledException">Cancellation is requested before the lookup completes.</exception>
    /// <remarks>
    ///     The caller must not mutate borrowed spans during this call. Input arrays may be reused afterward.
    ///     The estimate covers two copies of the three input arrays plus fixed matrix evidence, key, bucket and owner
    ///     overhead.
    ///     Preparation failures and canceled requests are never retained.
    /// </remarks>
    internal SceneSkinPositionInfluences GetOrPrepare(ReadOnlySpan<int> indices,
        ReadOnlySpan<float> sourceWeights, ReadOnlySpan<float> writtenWeights, CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        if (indices.Length is < 1 or > SceneSkinPositionCertificate.MaximumInfluences ||
            sourceWeights.Length != indices.Length || writtenWeights.Length != indices.Length)
        {
            return SceneSkinPositionCertificate.PrepareInfluences(_palette, indices, sourceWeights, writtenWeights,
                token);
        }

        var hash = Hash(indices, sourceWeights, writtenWeights, token);
        _buckets.TryGetValue(hash, out var bucket);
        if (bucket is not null)
        {
            foreach (var entry in bucket)
            {
                token.ThrowIfCancellationRequested();
                if (entry.Matches(indices, sourceWeights, writtenWeights, token))
                {
                    return entry.Evidence;
                }
            }
        }

        var prepared =
            SceneSkinPositionCertificate.PrepareInfluences(_palette, indices, sourceWeights, writtenWeights, token);
        var retainedBytes = EntryBaseBytes + BytesPerSlot * indices.Length;
        if (_count >= MaximumEntries || retainedBytes > MaximumRetainedBytes - _retainedBytes)
        {
            return prepared;
        }

        var retained = new ModelGltfSkinInfluenceEntry(indices, sourceWeights, writtenWeights, prepared, token);
        token.ThrowIfCancellationRequested();
        if (bucket is null)
        {
            bucket = [];
            _buckets.Add(hash, bucket);
        }

        bucket.Add(retained);
        _count++;
        _retainedBytes += retainedBytes;
        return prepared;
    }

    /// <summary>Hashes the full ordered signature; hash collisions still require complete bitwise comparison.</summary>
    /// <param name="indices">Validated-width ordered identities.</param>
    /// <param name="sourceWeights">Same-width source Float32 values.</param>
    /// <param name="writtenWeights">Same-width written Float32 values.</param>
    /// <param name="token">Cancellation at bounded intervals through large influence vectors.</param>
    /// <returns>The FNV-1a 64-bit hash of count and little-endian index/source/written words.</returns>
    private static ulong Hash(ReadOnlySpan<int> indices, ReadOnlySpan<float> sourceWeights,
        ReadOnlySpan<float> writtenWeights, CancellationToken token)
    {
        var hash = AddWord(14695981039346656037UL, (uint)indices.Length);
        for (var slot = 0; slot < indices.Length; slot++)
        {
            if ((slot & 1023) == 0)
            {
                token.ThrowIfCancellationRequested();
            }

            hash = AddWord(hash, unchecked((uint)indices[slot]));
            hash = AddWord(hash, unchecked((uint)BitConverter.SingleToInt32Bits(sourceWeights[slot])));
            hash = AddWord(hash, unchecked((uint)BitConverter.SingleToInt32Bits(writtenWeights[slot])));
        }

        return hash;
    }

    /// <summary>Consumes one word in a fixed byte order using defined unchecked FNV-1a arithmetic.</summary>
    /// <param name="hash">The preceding hash state.</param>
    /// <param name="value">One exact signature word.</param>
    /// <returns>The state after all four bytes, independently of machine byte order.</returns>
    private static ulong AddWord(ulong hash, uint value)
    {
        for (var index = 0; index < 4; index++)
        {
            hash = unchecked((hash ^ (byte)value) * 1099511628211UL);
            value >>= 8;
        }

        return hash;
    }
}
