// SPDX-License-Identifier: 0BSD

using System.Collections.Concurrent;
using System.Collections.Frozen;

namespace Slfx77.Multitool.WinUI.Direct3D12.Shaders;

/// <summary>An application's bytecode: key to bytes, served only from the packs it was given, never compiled.</summary>
/// <remarks>
///     <para>
///         There is no miss source. A key that no loaded pack holds is a <see cref="ShaderPackException" /> naming the
///         inventory, the pack file and the key; it is counted, and nothing is compiled instead. A missing, damaged or
///         stale pack fails while the cache is opened, with the same exception naming the file and the reason. Code that
///         must compile (the pack tool, compile tests) uses the compiler directly and never goes through this cache.
///     </para>
///     <para>
///         The name differs from the internal <c>ShaderBytecodeCache</c>, which is something else: the process-wide
///         memory that <see cref="ShaderCompiler" /> keeps of its own compilations, which compiles on a miss. That cache
///         stays while callers still compile at run time (NMT's routes and BMT's adapter; the pack tool and compile tests
///         compile by design) and goes with run-time compilation. Shared's own passes, the gallery and the sample read
///         their packs through <see cref="ShaderPackFolder" />.
///     </para>
///     <para>
///         Packs stay in memory for the cache's life and nothing is written to disk. Lookups return the pack's own
///         read-only bytes without copying. Safe from any thread.
///     </para>
/// </remarks>
public sealed class ShaderPackCache
{
    private readonly ConcurrentDictionary<(string Inventory, string Key), byte> _keysInUse = new();
    private readonly FrozenDictionary<string, ShaderInventoryPack> _packs;
    private long _hits;
    private long _misses;

    /// <summary>Creates a cache over validated packs, at most one per inventory.</summary>
    /// <param name="packs">The packs, each already read against its inventory.</param>
    /// <exception cref="ArgumentNullException">The sequence or a pack is null.</exception>
    /// <exception cref="ArgumentException">Two packs belong to one inventory.</exception>
    public ShaderPackCache(IEnumerable<ShaderInventoryPack> packs)
    {
        ArgumentNullException.ThrowIfNull(packs);
        var byInventory = new Dictionary<string, ShaderInventoryPack>(StringComparer.Ordinal);
        foreach (var pack in packs)
        {
            ArgumentNullException.ThrowIfNull(pack, nameof(packs));
            if (!byInventory.TryAdd(pack.InventoryIdentifier, pack))
            {
                throw new ArgumentException(
                    $"Two packs of the inventory '{pack.InventoryIdentifier}': '{byInventory[pack.InventoryIdentifier].Origin}' and '{pack.Origin}'.",
                    nameof(packs));
            }
        }

        _packs = byInventory.ToFrozenDictionary(StringComparer.Ordinal);
    }

    /// <summary>Gets the counters and what the packs hold.</summary>
    public ShaderPackCacheStatistics Statistics => new(Interlocked.Read(ref _hits), _keysInUse.Count,
        Interlocked.Read(ref _misses), _packs.Values.Sum(static pack => pack.Count),
        _packs.Values.Sum(static pack => pack.BytecodeBytes));

    /// <summary>Opens the pack of each inventory from one folder, normally the executable's.</summary>
    /// <param name="directory">The folder holding the packs, such as <see cref="AppContext.BaseDirectory" />.</param>
    /// <param name="inventories">The inventories the application draws with.</param>
    /// <returns>A cache over every pack.</returns>
    /// <exception cref="ArgumentNullException">An argument is null.</exception>
    /// <exception cref="ShaderPackException">A pack is missing, damaged or stale; the file and reason are named.</exception>
    public static ShaderPackCache Open(string directory, IEnumerable<ShaderInventory> inventories)
    {
        ArgumentNullException.ThrowIfNull(directory);
        ArgumentNullException.ThrowIfNull(inventories);
        var packs = new List<ShaderInventoryPack>();
        foreach (var inventory in inventories)
        {
            ArgumentNullException.ThrowIfNull(inventory, nameof(inventories));
            packs.Add(ShaderInventoryPack.ReadFile(
                Path.Combine(directory, ShaderInventoryPack.GetFileName(inventory.Identifier)), inventory));
        }

        return new ShaderPackCache(packs);
    }

    /// <summary>Serves one permutation's bytecode from its inventory's pack.</summary>
    /// <param name="inventoryIdentifier">The inventory.</param>
    /// <param name="key">The permutation's exact key.</param>
    /// <returns>The pack's read-only bytes, kept for the cache's life.</returns>
    /// <exception cref="ArgumentNullException">An argument is null.</exception>
    /// <exception cref="ShaderPackException">No pack of the inventory is loaded, or its pack lacks the key.</exception>
    public ReadOnlyMemory<byte> GetBytecode(string inventoryIdentifier, string key)
    {
        ArgumentNullException.ThrowIfNull(inventoryIdentifier);
        ArgumentNullException.ThrowIfNull(key);
        if (!_packs.TryGetValue(inventoryIdentifier, out var pack))
        {
            Interlocked.Increment(ref _misses);
            throw new ShaderPackException(inventoryIdentifier, null, key,
                "no pack of this inventory is loaded, and bytecode is never compiled at run time");
        }

        if (!pack.TryGetBytecode(key, out var bytecode))
        {
            Interlocked.Increment(ref _misses);
            throw new ShaderPackException(inventoryIdentifier, pack.Origin, key,
                "the pack does not hold this key; add the permutation to the inventory and rebuild the pack");
        }

        Interlocked.Increment(ref _hits);
        _keysInUse.TryAdd((inventoryIdentifier, key), 0);
        return bytecode;
    }

    /// <summary>Serves one permutation's bytecode from its inventory's pack.</summary>
    /// <param name="inventory">The inventory.</param>
    /// <param name="permutation">One of its permutations.</param>
    /// <returns>The pack's read-only bytes, kept for the cache's life.</returns>
    /// <exception cref="ArgumentNullException">An argument is null.</exception>
    /// <exception cref="ShaderPackException">No pack of the inventory is loaded, or its pack lacks the key.</exception>
    public ReadOnlyMemory<byte> GetBytecode(ShaderInventory inventory, ShaderPermutation permutation)
    {
        ArgumentNullException.ThrowIfNull(inventory);
        ArgumentNullException.ThrowIfNull(permutation);
        return GetBytecode(inventory.Identifier, permutation.Key);
    }

    /// <summary>Lists the keys answered so far, so a run can name the shaders its pictures used.</summary>
    /// <returns>A snapshot of <c>inventory: key</c> lines, ordered ordinally.</returns>
    public string[] KeysInUse()
    {
        return
        [
            .. _keysInUse.Keys.Select(static use => $"{use.Inventory}: {use.Key}").Order(StringComparer.Ordinal)
        ];
    }
}
