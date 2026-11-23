// SPDX-License-Identifier: 0BSD

namespace Slfx77.Multitool.Media.Blender;

/// <summary>Retains successful vertex comparisons while a single clip traversal subdivides a window.</summary>
/// <remarks>One table belongs to one placed primitive on the traversal worker. A parent's complete
/// bound is valid on both closed children, even when another vertex made the parent refuse.</remarks>
internal sealed class BlendDirectRigVertexCoverage(int capacity)
{
    // Each entry holds two Float32 times and three binary64 maxima. Limit the sum across all placements.
    internal const int MaximumEntriesPerTraversal = (1 << 20) / 32;

    private readonly Entry[] _entries = new Entry[capacity];
    private int _clip = -1;

    internal bool TryGet(int clip, int vertex, float first, float last, out Bounds bounds)
    {
        bounds = default;
        if (_clip != clip || (uint)vertex >= (uint)_entries.Length || first >= last)
        {
            return false;
        }
        ref readonly var entry = ref _entries[vertex];
        if (entry.First >= entry.Last || first < entry.First || last > entry.Last)
        {
            return false;
        }
        bounds = entry.Bounds;
        return true;
    }

    internal void Remember(int clip, int vertex, float first, float last, Bounds bounds)
    {
        if ((uint)vertex >= (uint)_entries.Length || first >= last)
        {
            return;
        }
        if (_clip != clip)
        {
            Array.Clear(_entries);
            _clip = clip;
        }
        _entries[vertex] = new Entry(first, last, bounds);
    }

    internal readonly record struct Bounds(double Position, double Angle, double Amplitude);
    private readonly record struct Entry(float First, float Last, Bounds Bounds);
}
