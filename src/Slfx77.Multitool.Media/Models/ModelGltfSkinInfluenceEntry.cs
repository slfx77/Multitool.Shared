// SPDX-License-Identifier: 0BSD

using Slfx77.Multitool.Core.Models.Export;

namespace Slfx77.Multitool.Media.Models;

/// <summary>Owns an exact influence signature alongside its immutable palette-specific prepared evidence.</summary>
/// <remarks>
///     Storage and copying are O(slots). Comparisons inspect all ordered values until the first mismatch,
///     retaining signed-zero differences and duplicate or zero-weight identities without normalization.
/// </remarks>
internal sealed class ModelGltfSkinInfluenceEntry
{
    private readonly int[] _indices;
    private readonly int[] _sourceBits;
    private readonly int[] _writtenBits;

    /// <summary>Copies a validated signature before the caller reuses its scratch arrays.</summary>
    /// <param name="indices">Borrowed complete ordered joint identities.</param>
    /// <param name="sourceWeights">Borrowed source weights of matching length.</param>
    /// <param name="writtenWeights">Borrowed actual written weights of matching length.</param>
    /// <param name="evidence">Core-owned evidence already prepared from this exact signature and cache palette.</param>
    /// <param name="token">Cancellation while copying and before successful construction.</param>
    /// <exception cref="OperationCanceledException">Cancellation is requested before copying completes.</exception>
    internal ModelGltfSkinInfluenceEntry(ReadOnlySpan<int> indices, ReadOnlySpan<float> sourceWeights,
        ReadOnlySpan<float> writtenWeights, SceneSkinPositionInfluences evidence, CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        _indices = new int[indices.Length];
        _sourceBits = new int[indices.Length];
        _writtenBits = new int[indices.Length];
        for (var slot = 0; slot < indices.Length; slot++)
        {
            if ((slot & 1023) == 0)
            {
                token.ThrowIfCancellationRequested();
            }

            _indices[slot] = indices[slot];
            _sourceBits[slot] = BitConverter.SingleToInt32Bits(sourceWeights[slot]);
            _writtenBits[slot] = BitConverter.SingleToInt32Bits(writtenWeights[slot]);
        }

        token.ThrowIfCancellationRequested();
        Evidence = evidence;
    }

    /// <summary>Immutable prepared evidence for the original palette and exact privately retained signature.</summary>
    internal SceneSkinPositionInfluences Evidence { get; }

    /// <summary>Resolves a hash match using the count and every stored signature bit.</summary>
    /// <param name="indices">Borrowed candidate identities in original order.</param>
    /// <param name="sourceWeights">Borrowed source Float32 values.</param>
    /// <param name="writtenWeights">Borrowed actual written Float32 values.</param>
    /// <param name="token">Cancellation before comparison and during large matching prefixes.</param>
    /// <returns>Whether the full ordered signature equals the retained one, including signed-zero bits.</returns>
    /// <exception cref="OperationCanceledException">Cancellation is requested before comparison completes.</exception>
    internal bool Matches(ReadOnlySpan<int> indices, ReadOnlySpan<float> sourceWeights,
        ReadOnlySpan<float> writtenWeights, CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        if (indices.Length != _indices.Length || sourceWeights.Length != _indices.Length ||
            writtenWeights.Length != _indices.Length)
        {
            return false;
        }

        for (var slot = 0; slot < indices.Length; slot++)
        {
            if ((slot & 1023) == 0)
            {
                token.ThrowIfCancellationRequested();
            }

            if (indices[slot] != _indices[slot] ||
                BitConverter.SingleToInt32Bits(sourceWeights[slot]) != _sourceBits[slot] ||
                BitConverter.SingleToInt32Bits(writtenWeights[slot]) != _writtenBits[slot])
            {
                return false;
            }
        }

        token.ThrowIfCancellationRequested();
        return true;
    }
}
