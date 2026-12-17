// SPDX-License-Identifier: 0BSD

using Slfx77.Multitool.WinUI.Direct3D12.Shaders;
using Xunit;

namespace Slfx77.Multitool.WinUI.Direct3D12.Tests;

/// <summary>Checks that a pack folder reads each pack once, serves its bytes and names every failure.</summary>
public sealed class ShaderPackFolderTests
{
    private static readonly ShaderCompilerIdentity[] Compilers =
    [
        new(ShaderCompilerFamily.Fxc, "d3dcompiler_47.dll 10.0.26100.1"),
        new(ShaderCompilerFamily.Dxc, "dxcompiler 1.9.2609.5 (fixture)")
    ];

    /// <summary>The pack is read at the first request and served from memory after it, without copies.</summary>
    [Fact]
    public void ThePackIsReadOnceAndServedFromMemory()
    {
        var inventory = ShaderInventoryPackTests.Inventory();
        var entries = ShaderInventoryPackTests.Entries(inventory);
        var directory = Directory.CreateTempSubdirectory("multitool-shader-folder-");
        try
        {
            var path = WritePack(directory.FullName, inventory, entries);
            var packs = new ShaderPackFolder(directory.FullName);
            var first = inventory.Permutations[0];
            var served = packs.GetBytecode(inventory, first);
            Assert.Equal(entries[first.Key], served.ToArray());

            File.Delete(path);
            var second = inventory.Permutations[1];
            Assert.Equal(entries[second.Key], packs.GetBytecode(inventory, second.Key).ToArray());
            Assert.True(served.Equals(packs.GetBytecode(inventory, first)));
            Assert.Equal(new ShaderPackFolderStatistics(1, 3, 0), packs.Statistics);
        }
        finally
        {
            directory.Delete(true);
        }
    }

    /// <summary>A missing pack fails with the file, the key and the reason, and keeps failing without a new read.</summary>
    [Fact]
    public void AMissingPackNamesTheFileTheKeyAndTheReasonEveryTime()
    {
        var inventory = ShaderInventoryPackTests.Inventory();
        var directory = Directory.CreateTempSubdirectory("multitool-shader-folder-");
        try
        {
            var packs = new ShaderPackFolder(directory.FullName);
            var path = Path.Combine(directory.FullName, "set.shaderpack");
            var key = inventory.Permutations[0].Key;
            var failure = Assert.Throws<ShaderPackException>(() => packs.GetBytecode(inventory, key));
            Assert.Equal("set", failure.InventoryIdentifier);
            Assert.Equal(path, failure.PackPath);
            Assert.Equal(key, failure.Key);
            Assert.Equal("the pack file is missing", failure.Reason);
            Assert.Contains(path, failure.Message, StringComparison.Ordinal);
            Assert.Contains(key, failure.Message, StringComparison.Ordinal);

            WritePack(directory.FullName, inventory, ShaderInventoryPackTests.Entries(inventory));
            var other = inventory.Permutations[1];
            var again = Assert.Throws<ShaderPackException>(() => packs.GetBytecode(inventory, other));
            Assert.Equal(other.Key, again.Key);
            Assert.Equal("the pack file is missing", again.Reason);
            Assert.Equal(new ShaderPackFolderStatistics(0, 0, 2), packs.Statistics);
        }
        finally
        {
            directory.Delete(true);
        }
    }

    /// <summary>A key the pack lacks fails with the file, the key and the reason; the inventory's keys still serve.</summary>
    [Fact]
    public void AMissingKeyNamesTheFileTheKeyAndTheReason()
    {
        var inventory = ShaderInventoryPackTests.Inventory();
        var directory = Directory.CreateTempSubdirectory("multitool-shader-folder-");
        try
        {
            var path = WritePack(directory.FullName, inventory, ShaderInventoryPackTests.Entries(inventory));
            var packs = new ShaderPackFolder(directory.FullName);
            const string absent = "a.hlsl|PSMain|ps_5_1| EXTRA=1";
            var failure = Assert.Throws<ShaderPackException>(() => packs.GetBytecode(inventory, absent));
            Assert.Equal(path, failure.PackPath);
            Assert.Equal(absent, failure.Key);
            Assert.StartsWith("the pack does not hold this key", failure.Reason, StringComparison.Ordinal);
            Assert.False(packs.GetBytecode(inventory, inventory.Permutations[0]).IsEmpty);
            Assert.Equal(new ShaderPackFolderStatistics(1, 1, 1), packs.Statistics);
        }
        finally
        {
            directory.Delete(true);
        }
    }

    /// <summary>A pack checked against one inventory is not served to another inventory of the same name.</summary>
    [Fact]
    public void AnotherInventoryOfTheSameNameIsRefused()
    {
        var inventory = ShaderInventoryPackTests.Inventory();
        var directory = Directory.CreateTempSubdirectory("multitool-shader-folder-");
        try
        {
            WritePack(directory.FullName, inventory, ShaderInventoryPackTests.Entries(inventory));
            var packs = new ShaderPackFolder(directory.FullName);
            Assert.False(packs.GetBytecode(inventory, inventory.Permutations[0]).IsEmpty);
            var twin = ShaderInventoryPackTests.Inventory();
            Assert.Throws<ArgumentException>(() => packs.GetBytecode(twin, twin.Permutations[0]));
        }
        finally
        {
            directory.Delete(true);
        }
    }

    /// <summary>The application folder is the executable's, and a folder keeps its full path.</summary>
    [Fact]
    public void TheApplicationFolderIsTheExecutables()
    {
        Assert.Equal(Path.GetFullPath(AppContext.BaseDirectory), ShaderPackFolder.Application.FolderPath);
        Assert.Same(ShaderPackFolder.Application, ShaderPackFolder.Application);
        Assert.Throws<ArgumentException>(() => new ShaderPackFolder(" "));
    }

    /// <summary>The gallery's and the sample's options compile as an unflagged run-time compile did.</summary>
    [Fact]
    public void CompilerDefaultOptionsAreTheCompilersDefaultFlags()
    {
        Assert.Equal(ShaderCompiler.AllowUnboundedDescriptorTables, ShaderCompileOptions.CompilerDefault.ToFxcFlags());
    }

    /// <summary>Writes a pack file of the inventory into a folder.</summary>
    /// <param name="folder">The folder.</param>
    /// <param name="inventory">The inventory.</param>
    /// <param name="entries">The entries.</param>
    /// <returns>The pack's path.</returns>
    private static string WritePack(string folder, ShaderInventory inventory, Dictionary<string, byte[]> entries)
    {
        var path = Path.Combine(folder, ShaderInventoryPack.GetFileName(inventory.Identifier));
        File.WriteAllBytes(path, ShaderInventoryPackTests.Write(inventory, Compilers, entries));
        return path;
    }
}
