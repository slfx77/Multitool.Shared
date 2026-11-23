// SPDX-License-Identifier: 0BSD

namespace Slfx77.Multitool.Media.Models;

/// <summary>Retains original clip identities across prepared standard channels and final merged animation output.</summary>
/// <remarks>
///     Names never identify clips. Metadata-only sources have no output ordinal. Arrays are privately owned;
///     work and storage are O(source clips + prepared clips + pointer channels), with bounded input visits.
///     The source-bound lowering result owns the association; matching counts alone do not establish equal source
///     contents.
/// </remarks>
internal sealed class ModelGltfAnimationMap
{
    private const int MaximumEntries = 1_048_576;
    private readonly int?[] _output;
    private readonly int?[] _prepared;

    /// <summary>Retains completed privately owned ordinal arrays and their exact domain sizes.</summary>
    /// <param name="prepared">Original-to-prepared indices, with null for sources without standard channels.</param>
    /// <param name="output">Original-to-final indices, with null for sources without any output channels.</param>
    /// <param name="preparedCount">Number of actual standard animation objects.</param>
    /// <param name="outputCount">Number of merged standard/pointer animation objects.</param>
    private ModelGltfAnimationMap(int?[] prepared, int?[] output, int preparedCount, int outputCount)
    {
        _prepared = prepared;
        _output = output;
        PreparedCount = preparedCount;
        OutputCount = outputCount;
    }

    /// <summary>Original clip count, including metadata-only and omitted exclusive alternatives.</summary>
    internal int SourceCount => _prepared.Length;

    /// <summary>Exact number of prepared standard animation objects.</summary>
    internal int PreparedCount { get; }

    /// <summary>Exact number of final animations after adding pointer-only clips.</summary>
    internal int OutputCount { get; }

    /// <summary>Builds one source-indexed map from actually retained standard objects and lowered pointer channels.</summary>
    /// <param name="sourceCount">Original clip count, including sources without playback.</param>
    /// <param name="preparedSources">Original source indices in actual prepared-object order, strictly increasing.</param>
    /// <param name="pointerSources">Original identities of lowered material/visibility channels; repetition is allowed.</param>
    /// <param name="token">Cancels each bounded input visit and final publication.</param>
    /// <returns>An immutable mapping with final clips ordered by original source index.</returns>
    /// <exception cref="ArgumentException">A source index is outside its domain or prepared identities repeat or reorder.</exception>
    /// <exception cref="ArgumentOutOfRangeException">The source count is negative.</exception>
    /// <exception cref="NotSupportedException">A clip or pointer visit budget is exceeded.</exception>
    internal static ModelGltfAnimationMap Create(int sourceCount, IReadOnlyList<int> preparedSources,
        IEnumerable<int> pointerSources, CancellationToken token)
    {
        ArgumentNullException.ThrowIfNull(preparedSources);
        ArgumentNullException.ThrowIfNull(pointerSources);
        token.ThrowIfCancellationRequested();
        ArgumentOutOfRangeException.ThrowIfNegative(sourceCount);
        if (sourceCount > MaximumEntries || preparedSources.Count > sourceCount)
        {
            throw new NotSupportedException("Animation identity mapping exceeds its bounded clip domain.");
        }

        var prepared = new int?[sourceCount];
        var output = new int?[sourceCount];
        var previous = -1;
        for (var index = 0; index < preparedSources.Count; index++)
        {
            token.ThrowIfCancellationRequested();
            var original = preparedSources[index];
            if ((uint)original >= (uint)sourceCount || original <= previous)
            {
                throw new ArgumentException("Prepared clips must retain unique ascending original identities.",
                    nameof(preparedSources));
            }

            prepared[original] = index;
            output[original] = 0;
            previous = original;
        }

        var visits = 0;
        foreach (var original in pointerSources)
        {
            token.ThrowIfCancellationRequested();
            if (++visits > MaximumEntries)
            {
                throw new NotSupportedException(
                    "Animation identity mapping exceeds its bounded pointer-channel visits.");
            }

            if ((uint)original >= (uint)sourceCount)
            {
                throw new ArgumentException("A lowered pointer channel has no original clip identity.",
                    nameof(pointerSources));
            }

            output[original] = 0;
        }

        var count = 0;
        for (var index = 0; index < sourceCount; index++)
        {
            token.ThrowIfCancellationRequested();
            if (output[index].HasValue)
            {
                output[index] = count++;
            }
        }

        token.ThrowIfCancellationRequested();
        return new ModelGltfAnimationMap(prepared, output, preparedSources.Count, count);
    }

    /// <summary>Resolves an original source identity into the prepared geometry-animation domain.</summary>
    /// <param name="sourceIndex">Original zero-based clip index.</param>
    /// <returns>The prepared index, or null when this source has no standard channels.</returns>
    internal int? PreparedIndex(int sourceIndex)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(sourceIndex);
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(sourceIndex, SourceCount);
        return _prepared[sourceIndex];
    }

    /// <summary>Resolves an original source identity into the final merged animation domain.</summary>
    /// <param name="sourceIndex">Original zero-based clip index.</param>
    /// <returns>The final index, or null when this source has no output channels.</returns>
    internal int? OutputIndex(int sourceIndex)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(sourceIndex);
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(sourceIndex, SourceCount);
        return _output[sourceIndex];
    }

    /// <summary>Rejects a map reused with a different source count, prepared domain size or final graph size.</summary>
    /// <param name="sourceCount">Current original clip count.</param>
    /// <param name="preparedCount">Current prepared standard clip count.</param>
    /// <param name="outputCount">Actual final graph count when available.</param>
    /// <exception cref="InvalidDataException">A supplied domain count differs from the retained mapping.</exception>
    internal void RequireCounts(int sourceCount, int preparedCount, int? outputCount = null)
    {
        if (sourceCount != SourceCount || preparedCount != PreparedCount ||
            (outputCount.HasValue && outputCount.Value != OutputCount))
        {
            throw new InvalidDataException(
                "The animation identity map differs from the source, prepared or final clip domain.");
        }
    }
}
