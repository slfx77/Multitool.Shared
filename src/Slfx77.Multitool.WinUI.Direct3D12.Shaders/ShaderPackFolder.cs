// SPDX-License-Identifier: 0BSD

using System.Collections.Concurrent;

namespace Slfx77.Multitool.WinUI.Direct3D12.Shaders;

/// <summary>The shader packs of one folder, each read once when its inventory is first asked for, and never compiled.</summary>
/// <remarks>
///     <para>
///         <see cref="Application" /> is the folder beside the executable, where the pack target
///         (<c>build/Multitool.ShaderPack.targets</c>) writes every pack an application draws with at build and publish.
///         Draw routes reach it through the preparation context they receive in <c>Initialize</c>.
///     </para>
///     <para>
///         The first request for an inventory opens its pack (<see cref="ShaderPackCache.Open" />) and keeps it in
///         memory for the folder's life. A pack that is missing or rejected fails that request and every later request of
///         the inventory with a <see cref="ShaderPackException" /> naming the pack file, the requested key and the reason;
///         the file is not read again. A key the pack lacks fails the same way. Nothing is compiled and nothing is written.
///     </para>
///     <para>
///         One inventory object answers for an identifier: asking with another inventory of the same identifier is a
///         programming error, because the pack was checked against the first one's sources. Safe from any thread.
///     </para>
///     <para>
///         <see cref="Statistics" /> counts packs read, entries served and failed requests, so a measurement can tell
///         bytecode read from a pack from bytecode a compiler produced (<see cref="ShaderCompiler.CacheStatistics" />).
///     </para>
/// </remarks>
public sealed class ShaderPackFolder
{
    private readonly ConcurrentDictionary<string, (ShaderInventory Inventory, Lazy<ShaderPackCache> Cache)> _packs =
        new(StringComparer.Ordinal);

    private long _packsRead;

    private long _served;

    private long _failures;

    /// <summary>Uses the packs of a folder.</summary>
    /// <param name="folderPath">The folder holding <c>{identifier}.shaderpack</c> files.</param>
    /// <exception cref="ArgumentException">The path is null or blank.</exception>
    public ShaderPackFolder(string folderPath)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(folderPath);
        FolderPath = Path.GetFullPath(folderPath);
    }

    /// <summary>Gets the packs beside the executable (<see cref="AppContext.BaseDirectory" />), shared by the process.</summary>
    public static ShaderPackFolder Application { get; } = new(AppContext.BaseDirectory);

    /// <summary>Gets the folder's full path.</summary>
    public string FolderPath { get; }

    /// <summary>Gets the folder's running totals: packs read, entries served and failed requests.</summary>
    public ShaderPackFolderStatistics Statistics => new(Interlocked.Read(ref _packsRead),
        Interlocked.Read(ref _served), Interlocked.Read(ref _failures));

    /// <summary>Serves one permutation's bytecode from its inventory's pack in this folder.</summary>
    /// <param name="inventory">The inventory of the running code.</param>
    /// <param name="permutation">The request, built as the inventory builds its permutation.</param>
    /// <returns>The pack's read-only bytes, kept for the folder's life.</returns>
    /// <exception cref="ArgumentNullException">An argument is null.</exception>
    /// <exception cref="ArgumentException">Another inventory of the same identifier was asked for first.</exception>
    /// <exception cref="ShaderPackException">The pack is missing or rejected, or it lacks the key.</exception>
    public ReadOnlyMemory<byte> GetBytecode(ShaderInventory inventory, ShaderPermutation permutation)
    {
        ArgumentNullException.ThrowIfNull(permutation);
        return GetBytecode(inventory, permutation.Key);
    }

    /// <summary>Serves one key's bytecode from its inventory's pack in this folder.</summary>
    /// <param name="inventory">The inventory of the running code.</param>
    /// <param name="key">The permutation's exact key.</param>
    /// <returns>The pack's read-only bytes, kept for the folder's life.</returns>
    /// <exception cref="ArgumentNullException">An argument is null.</exception>
    /// <exception cref="ArgumentException">Another inventory of the same identifier was asked for first.</exception>
    /// <exception cref="ShaderPackException">The pack is missing or rejected, or it lacks the key.</exception>
    public ReadOnlyMemory<byte> GetBytecode(ShaderInventory inventory, string key)
    {
        ArgumentNullException.ThrowIfNull(inventory);
        ArgumentNullException.ThrowIfNull(key);
        var entry = _packs.GetOrAdd(inventory.Identifier,
            static (_, state) => (state.Inventory,
                new Lazy<ShaderPackCache>(() => state.Folder.Open(state.Inventory),
                    LazyThreadSafetyMode.ExecutionAndPublication)),
            (Inventory: inventory, Folder: this));
        if (!ReferenceEquals(entry.Inventory, inventory))
        {
            throw new ArgumentException(
                $"Another inventory named '{inventory.Identifier}' already reads this folder's pack.", nameof(inventory));
        }

        ShaderPackCache cache;
        try
        {
            cache = entry.Cache.Value;
        }
        catch (ShaderPackException failure)
        {
            Interlocked.Increment(ref _failures);
            throw new ShaderPackException(failure.InventoryIdentifier, failure.PackPath, key, failure.Reason, failure);
        }

        ReadOnlyMemory<byte> bytecode;
        try
        {
            bytecode = cache.GetBytecode(inventory.Identifier, key);
        }
        catch (ShaderPackException)
        {
            Interlocked.Increment(ref _failures);
            throw;
        }

        Interlocked.Increment(ref _served);
        return bytecode;
    }

    /// <summary>Reads one inventory's pack from this folder and counts it once it is accepted.</summary>
    /// <param name="inventory">The inventory.</param>
    /// <returns>A cache over the pack.</returns>
    /// <exception cref="ShaderPackException">The pack is missing, damaged or stale.</exception>
    private ShaderPackCache Open(ShaderInventory inventory)
    {
        var cache = ShaderPackCache.Open(FolderPath, [inventory]);
        Interlocked.Increment(ref _packsRead);
        return cache;
    }
}
