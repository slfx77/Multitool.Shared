// SPDX-License-Identifier: 0BSD

using Slfx77.Multitool.ShaderPackTool;
using Slfx77.Multitool.WinUI.Direct3D12.Shaders;
using Xunit;

namespace Slfx77.Multitool.WinUI.Direct3D12.Tests;

/// <summary>Checks that the pack tool replaces a pack whole or not at all.</summary>
public sealed class ShaderPackFileTests
{
    private static readonly ShaderCompilerIdentity[] Compilers =
    [
        new(ShaderCompilerFamily.Fxc, "d3dcompiler_47.dll 10.0.26100.1"),
        new(ShaderCompilerFamily.Dxc, "dxcompiler 1.9.2609.5 (fixture)")
    ];

    /// <summary>The tool writes a pack the cache reads, under the inventory's file name, and leaves no temporary file.</summary>
    [Fact]
    public void AWrittenPackReadsBackAndNoTemporaryFileRemains()
    {
        var inventory = ShaderInventoryPackTests.Inventory();
        var entries = ShaderInventoryPackTests.Entries(inventory);
        var directory = Directory.CreateTempSubdirectory("multitool-shader-file-");
        try
        {
            var folder = Path.Combine(directory.FullName, "bin");
            var path = ShaderPackFile.Write(folder, inventory, Compilers, entries);
            Assert.Equal(Path.Combine(folder, "set.shaderpack"), path);
            var cache = ShaderPackCache.Open(folder, [inventory]);
            foreach (var permutation in inventory.Permutations)
            {
                Assert.Equal(entries[permutation.Key], cache.GetBytecode(inventory, permutation).ToArray());
            }

            Assert.Equal(path, Assert.Single(Directory.GetFiles(folder)));
        }
        finally
        {
            directory.Delete(true);
        }
    }

    /// <summary>A write that fails keeps the previous pack byte for byte and removes its temporary file.</summary>
    [Fact]
    public void AFailedWriteKeepsThePreviousPack()
    {
        var inventory = ShaderInventoryPackTests.Inventory();
        var entries = ShaderInventoryPackTests.Entries(inventory);
        var directory = Directory.CreateTempSubdirectory("multitool-shader-file-");
        try
        {
            var path = ShaderPackFile.Write(directory.FullName, inventory, Compilers, entries);
            var before = File.ReadAllBytes(path);

            var missingOne = new Dictionary<string, byte[]>(entries, StringComparer.Ordinal);
            missingOne.Remove(inventory.Permutations[0].Key);
            Assert.Throws<ArgumentException>(() => ShaderPackFile.Write(directory.FullName, inventory, Compilers,
                missingOne));

            var notContainers = entries.ToDictionary(static pair => pair.Key, static pair => pair.Value[4..],
                StringComparer.Ordinal);
            Assert.Throws<InvalidDataException>(() => ShaderPackFile.Write(directory.FullName, inventory, Compilers,
                notContainers));

            Assert.Equal(before, File.ReadAllBytes(path));
            Assert.Equal(path, Assert.Single(Directory.GetFiles(directory.FullName)));
        }
        finally
        {
            directory.Delete(true);
        }
    }
}
