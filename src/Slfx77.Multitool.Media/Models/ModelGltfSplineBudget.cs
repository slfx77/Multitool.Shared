// SPDX-License-Identifier: 0BSD

namespace Slfx77.Multitool.Media.Models;

/// <summary>Caps aggregate source-curve expansion across all clips before any derived key arrays are allocated.</summary>
internal sealed class ModelGltfSplineBudget
{
    /// <summary>At most two million derived keys across a document, independently of each curve's own cap.</summary>
    internal const int MaximumKeys = 2_097_152;

    private int _keys;
    private long _numericBytes;

    /// <summary>Caps expanded independent morph and property payload across clips before output channels are emitted.</summary>
    /// <param name="count">Conservative scalar, packed-copy and union-knot bytes for one complete node or property group.</param>
    /// <exception cref="NotSupportedException">Aggregate expansion exceeds the 128 MiB working-payload allowance.</exception>
    internal void ReserveMorphBytes(long count)
    {
        if (count < 0 || count > ModelGltfMorphTargetChannels.MaximumWorkingBytes - _numericBytes)
        {
            throw new NotSupportedException(
                "The document's packed numeric curves exceed the 128 MiB working-payload budget.");
        }

        _numericBytes += count;
    }

    /// <summary>Charges complete output keys, refusing overflow instead of truncating a curve or resetting between clips.</summary>
    /// <param name="count">The analytically or adaptively established number of derived keys.</param>
    /// <exception cref="NotSupportedException">The complete document exceeds its expansion limit.</exception>
    internal void Reserve(int count)
    {
        if (count < 0 || count > MaximumKeys - _keys)
        {
            throw new NotSupportedException(
                "The document's derived animation curves exceed the aggregate output-key budget.");
        }

        _keys += count;
    }
}
