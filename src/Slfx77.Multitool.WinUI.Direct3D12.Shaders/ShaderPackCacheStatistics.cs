// SPDX-License-Identifier: 0BSD

namespace Slfx77.Multitool.WinUI.Direct3D12.Shaders;

/// <summary>A reading of a <see cref="ShaderPackCache" />'s counters and of what its packs hold.</summary>
/// <param name="Hits">Requests answered from a pack.</param>
/// <param name="KeysInUse">Distinct keys answered at least once, BMT's count of first uses of shipped bytecode.</param>
/// <param name="Misses">Requests that raised a <see cref="ShaderPackException" /> because no loaded pack held the key.</param>
/// <param name="Entries">Entries of all loaded packs.</param>
/// <param name="RetainedBytes">Bytecode bytes of all loaded packs, held in memory for the cache's life.</param>
/// <remarks>Counts only grow. Compare two readings taken around an operation; other threads add to the same counts.</remarks>
public readonly record struct ShaderPackCacheStatistics(long Hits, int KeysInUse, long Misses, int Entries,
    long RetainedBytes);
