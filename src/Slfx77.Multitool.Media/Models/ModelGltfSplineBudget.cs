// SPDX-License-Identifier: 0BSD
namespace Slfx77.Multitool.Media.Models;

/// <summary>Caps aggregate source-curve expansion across all clips before any derived key arrays are allocated.</summary>
internal sealed class ModelGltfSplineBudget
{
    /// <summary>At most two million derived keys across a document, independently of each curve's own cap.</summary>
    internal const int MaximumKeys = 2_097_152;
    private int _keys;

    /// <summary>Charges complete output keys, refusing overflow instead of truncating a curve or resetting between clips.</summary>
    /// <param name="count">The analytically or adaptively established number of derived keys.</param>
    /// <exception cref="NotSupportedException">The complete document exceeds its expansion limit.</exception>
    internal void Reserve(int count)
    {
        if (count < 0 || count > MaximumKeys - _keys)
            throw new NotSupportedException("The document's derived animation curves exceed the aggregate output-key budget.");
        _keys += count;
    }
}
