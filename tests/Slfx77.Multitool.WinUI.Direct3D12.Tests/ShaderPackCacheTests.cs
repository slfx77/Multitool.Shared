// SPDX-License-Identifier: 0BSD

using Slfx77.Multitool.WinUI.Direct3D12.Shaders;
using Xunit;

namespace Slfx77.Multitool.WinUI.Direct3D12.Tests;

/// <summary>Checks that the pack-backed cache serves only from packs and turns every miss into a named error.</summary>
public sealed class ShaderPackCacheTests
{
    private static readonly ShaderCompilerIdentity[] Compilers =
    [
        new(ShaderCompilerFamily.Fxc, "d3dcompiler_47.dll 10.0.26100.1"),
        new(ShaderCompilerFamily.Dxc, "dxcompiler 1.9.2609.5 (fixture)")
    ];

    /// <summary>A held key returns the pack's own bytes and is counted once as in use.</summary>
    [Fact]
    public void HeldKeysAreServedWithoutCopiesAndCounted()
    {
        var inventory = ShaderInventoryPackTests.Inventory();
        var entries = ShaderInventoryPackTests.Entries(inventory);
        var cache = new ShaderPackCache([Read(inventory, entries)]);
        var permutation = inventory.Permutations[0];
        var first = cache.GetBytecode(inventory, permutation);
        var second = cache.GetBytecode(inventory.Identifier, permutation.Key);
        Assert.Equal(entries[permutation.Key], first.ToArray());
        Assert.True(first.Equals(second));
        var statistics = cache.Statistics;
        Assert.Equal(2L, statistics.Hits);
        Assert.Equal(1, statistics.KeysInUse);
        Assert.Equal(0L, statistics.Misses);
        Assert.Equal(2, statistics.Entries);
        Assert.Equal($"set: {permutation.Key}", Assert.Single(cache.KeysInUse()));
    }

    /// <summary>A key no pack holds is an error naming inventory, file and key; nothing is compiled instead.</summary>
    [Fact]
    public void MissIsAnErrorNamingInventoryFileAndKey()
    {
        var inventory = ShaderInventoryPackTests.Inventory();
        var cache = new ShaderPackCache([Read(inventory, ShaderInventoryPackTests.Entries(inventory))]);
        const string absent = "a.hlsl|PSMain|ps_5_1| EXTRA=1";
        var failure = Assert.Throws<ShaderPackException>(() => cache.GetBytecode("set", absent));
        Assert.Equal("set", failure.InventoryIdentifier);
        Assert.Equal("pack.shaderpack", failure.PackPath);
        Assert.Equal(absent, failure.Key);
        Assert.Contains("'set'", failure.Message, StringComparison.Ordinal);
        Assert.Contains("'pack.shaderpack'", failure.Message, StringComparison.Ordinal);
        Assert.Contains(absent, failure.Message, StringComparison.Ordinal);

        var unloaded = Assert.Throws<ShaderPackException>(() => cache.GetBytecode("neutral", absent));
        Assert.Null(unloaded.PackPath);
        Assert.Equal(2L, cache.Statistics.Misses);
        Assert.Equal(0L, cache.Statistics.Hits);
    }

    /// <summary>Opening reads each inventory's pack by its file name; a missing pack fails the opening.</summary>
    [Fact]
    public void OpenReadsPacksBesideEachOtherAndFailsOnAMissingOne()
    {
        var inventory = ShaderInventoryPackTests.Inventory();
        var directory = Directory.CreateTempSubdirectory("multitool-shader-pack-");
        try
        {
            var path = Path.Combine(directory.FullName, ShaderInventoryPack.GetFileName(inventory.Identifier));
            File.WriteAllBytes(path, ShaderInventoryPackTests.Write(inventory, Compilers,
                ShaderInventoryPackTests.Entries(inventory)));
            var cache = ShaderPackCache.Open(directory.FullName, [inventory]);
            Assert.Equal(2, cache.Statistics.Entries);

            var other = ShaderInventoryPackTests.Inventory(identifier: "other");
            var failure = Assert.Throws<ShaderPackException>(() =>
                ShaderPackCache.Open(directory.FullName, [inventory, other]));
            Assert.Equal("other", failure.InventoryIdentifier);
            Assert.Equal(Path.Combine(directory.FullName, "other.shaderpack"), failure.PackPath);
        }
        finally
        {
            directory.Delete(true);
        }
    }

    /// <summary>Two packs of one inventory are refused.</summary>
    [Fact]
    public void TwoPacksOfOneInventoryAreRefused()
    {
        var inventory = ShaderInventoryPackTests.Inventory();
        var entries = ShaderInventoryPackTests.Entries(inventory);
        Assert.Throws<ArgumentException>(() => new ShaderPackCache([Read(inventory, entries), Read(inventory, entries)]));
    }

    /// <summary>Writes and reads a pack in memory under the origin name <c>pack.shaderpack</c>.</summary>
    /// <param name="inventory">The inventory.</param>
    /// <param name="entries">The entries.</param>
    /// <returns>The pack.</returns>
    private static ShaderInventoryPack Read(ShaderInventory inventory, Dictionary<string, byte[]> entries)
    {
        using var input = new MemoryStream(ShaderInventoryPackTests.Write(inventory, Compilers, entries));
        return ShaderInventoryPack.Read(input, inventory, "pack.shaderpack");
    }
}
