using System.Collections;

namespace Slfx77.Multitool.Core.Models;

/// <summary>A fixed-capacity bank of borrowed layer identities published with its pose.</summary>
internal sealed class SceneAnimationLayerBuffer : IReadOnlyList<SceneAnimationLayer>
{
    private readonly SceneAnimationLayer[] _items;

    /// <summary>Allocates the numeric payload already included in the owning workspace budget.</summary>
    /// <param name="capacity">Maximum simultaneous identities, including zero-weight entries.</param>
    internal SceneAnimationLayerBuffer(int capacity)
    {
        _items = new SceneAnimationLayer[capacity];
    }

    /// <summary>The number of identities in the current bank.</summary>
    public int Count { get; internal set; }

    /// <summary>Returns one retained layer; unused capacity is never visible.</summary>
    /// <param name="index">A position in the published layer sequence.</param>
    /// <returns>The clip identity, time and weight copied during evaluation.</returns>
    public SceneAnimationLayer this[int index] => (uint)index < (uint)Count
        ? _items[index]
        : throw new ArgumentOutOfRangeException(nameof(index));

    /// <summary>Enumerates only the retained identities; the owning workspace's borrowed lifetime applies.</summary>
    /// <returns>A sequence in caller-supplied mixing order.</returns>
    public IEnumerator<SceneAnimationLayer> GetEnumerator()
    {
        for (var index = 0; index < Count; index++)
        {
            yield return _items[index];
        }
    }

    /// <summary>Provides the same retained sequence to nongeneric consumers.</summary>
    /// <returns>An enumerator over active entries.</returns>
    IEnumerator IEnumerable.GetEnumerator()
    {
        return GetEnumerator();
    }

    /// <summary>Writes one unpublished identity without allocating a per-sample array.</summary>
    /// <param name="index">An already admitted capacity index.</param>
    /// <param name="layer">The exact caller-supplied value.</param>
    internal void Set(int index, SceneAnimationLayer layer)
    {
        _items[index] = layer;
    }
}
