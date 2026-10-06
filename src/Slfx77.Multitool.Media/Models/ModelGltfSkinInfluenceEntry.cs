// SPDX-License-Identifier: 0BSD

using Slfx77.Multitool.Core.Models.Export;

namespace Slfx77.Multitool.Media.Models;

/// <summary>Owns an exact influence signature alongside its immutable palette-specific prepared evidence.</summary>
/// <remarks>Storage and copying are O(slots). Comparisons inspect all ordered values until the first mismatch,
/// retaining signed-zero differences and duplicate or zero-weight identities without normalization.</remarks>
internal sealed class ModelGltfSkinInfluenceEntry
{
    private readonly int[] _indices;
    private readonly int[] _sourceBits;
    private readonly int[] _writtenBits;
    private SceneStoredNormalPreparation? _runtimeNormal;
    private SceneStoredNormalPreparation? _originalNormal;
    private SceneHierarchyOutputTransform? _normalOutput;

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
            if ((slot & 1023) == 0) token.ThrowIfCancellationRequested();
            _indices[slot] = indices[slot];
            _sourceBits[slot] = BitConverter.SingleToInt32Bits(sourceWeights[slot]);
            _writtenBits[slot] = BitConverter.SingleToInt32Bits(writtenWeights[slot]);
        }
        token.ThrowIfCancellationRequested();
        Evidence = evidence;
    }

    /// <summary>Immutable prepared evidence for the original palette and exact privately retained signature.</summary>
    internal SceneSkinPositionInfluences Evidence { get; }

    /// <summary>Retrieves only the selected arithmetic path under the exact retained output context.</summary>
    /// <param name="runtime">Selects the completed runtime hull instead of the original reference and errors.</param>
    /// <param name="output">The caller's immutable comparison-space transform owner.</param>
    /// <returns>A completed matching preparation, or null when it has not been retained.</returns>
    internal SceneStoredNormalPreparation? NormalPreparation(bool runtime, SceneHierarchyOutputTransform? output)
    {
        if (!ReferenceEquals(output, _normalOutput)) return null;
        return runtime ? _runtimeNormal : _originalNormal;
    }

    /// <summary>Allows only one output owner per entry so changing contexts cannot grow the cache without bound.</summary>
    /// <param name="output">The requested comparison-space transform owner.</param>
    /// <returns>Whether no preparation has been retained or the exact output owner matches.</returns>
    internal bool CanRetainNormal(SceneHierarchyOutputTransform? output) =>
        (_runtimeNormal is null && _originalNormal is null) || ReferenceEquals(output, _normalOutput);

    /// <summary>Publishes one completed map preparation after the cache reserves its conservative storage charge.</summary>
    /// <param name="preparation">The immutable preparation for this entry's exact selected map.</param>
    /// <param name="runtime">Whether this is runtime-hull rather than source-relative evidence.</param>
    /// <param name="output">The exact output context shared by both retained paths.</param>
    internal void RetainNormal(SceneStoredNormalPreparation preparation, bool runtime,
        SceneHierarchyOutputTransform? output)
    {
        _normalOutput = output;
        if (runtime) _runtimeNormal = preparation;
        else _originalNormal = preparation;
    }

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
            writtenWeights.Length != _indices.Length) return false;
        for (var slot = 0; slot < indices.Length; slot++)
        {
            if ((slot & 1023) == 0) token.ThrowIfCancellationRequested();
            if (indices[slot] != _indices[slot] ||
                BitConverter.SingleToInt32Bits(sourceWeights[slot]) != _sourceBits[slot] ||
                BitConverter.SingleToInt32Bits(writtenWeights[slot]) != _writtenBits[slot]) return false;
        }
        token.ThrowIfCancellationRequested();
        return true;
    }
}
