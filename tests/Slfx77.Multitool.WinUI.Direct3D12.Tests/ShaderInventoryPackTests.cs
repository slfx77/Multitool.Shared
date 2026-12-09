// SPDX-License-Identifier: 0BSD

using System.Text;
using Slfx77.Multitool.WinUI.Direct3D12.Shaders;
using Vortice.Direct3D12;
using Xunit;

namespace Slfx77.Multitool.WinUI.Direct3D12.Tests;

/// <summary>Checks pack format 2 without a compiler: a round trip, and the rejection of damaged, foreign and stale packs.</summary>
public sealed class ShaderInventoryPackTests
{
    private const string Text = "float4 VSMain(float4 p : POSITION) : SV_Position { return p; }\n" +
                                "float4 PSMain() : SV_Target { return 1; }\n";

    private static readonly ShaderCompilerIdentity Fxc = new(ShaderCompilerFamily.Fxc, "d3dcompiler_47.dll 10.0.26100.1");
    private static readonly ShaderCompilerIdentity Dxc = new(ShaderCompilerFamily.Dxc, "dxcompiler 1.9.2609.5 (fixture)");

    /// <summary>One pack holds both compilers' entries; reading needs no seeking and copies nothing from the stream.</summary>
    [Fact]
    public void RoundTripKeepsEveryEntryAndBothCompilers()
    {
        var inventory = Inventory();
        var entries = Entries(inventory);
        var bytes = Write(inventory, [Dxc, Fxc], entries);
        Assert.Equal(bytes, Write(inventory, [Fxc, Dxc], entries));
        Assert.Equal("MTSHPACK"u8.ToArray(), bytes[..8]);

        using var input = new ForwardOnlyStream(bytes);
        var pack = ShaderInventoryPack.Read(input, inventory, "memory");
        Assert.Equal("set", pack.InventoryIdentifier);
        Assert.Equal("memory", pack.Origin);
        Assert.Equal(2, pack.Count);
        Assert.Equal(entries.Values.Sum(static bytecode => (long)bytecode.Length), pack.BytecodeBytes);
        Assert.Collection(pack.Compilers,
            compiler => Assert.Equal(Fxc.Text, compiler.Text),
            compiler => Assert.Equal(Dxc.Text, compiler.Text));
        foreach (var (key, bytecode) in entries)
        {
            Assert.True(pack.TryGetBytecode(key, out var stored));
            Assert.Equal(bytecode, stored.ToArray());
        }

        Assert.False(pack.TryGetBytecode("a.hlsl|PSMain|ps_6_0|", out _));
    }

    /// <summary>Damage anywhere in the file is refused with its reason, never served.</summary>
    [Fact]
    public void DamagedPacksAreRefused()
    {
        var inventory = Inventory();
        var bytes = Write(inventory, [Fxc, Dxc], Entries(inventory));

        var flipped = bytes.ToArray();
        flipped[^33] ^= 0x40;
        Assert.Contains("fails its digest", Reject(flipped, inventory), StringComparison.Ordinal);
        Assert.Contains("truncated", Reject(bytes[..^5], inventory), StringComparison.Ordinal);
        Assert.Contains("after its last entry", Reject([.. bytes, 0], inventory), StringComparison.Ordinal);
        Assert.Contains("wrong magic", Reject("BMTDXBC1"u8.ToArray().Concat(bytes[8..]).ToArray(), inventory),
            StringComparison.Ordinal);
        Assert.Contains("stale", Reject(Replace(bytes, "26100", "26200"), inventory), StringComparison.Ordinal);
    }

    /// <summary>A pack built from other sources, options, compilers or another inventory is stale for this build.</summary>
    [Fact]
    public void StaleAndForeignPacksAreRefused()
    {
        var bytes = Write(Inventory(), [Fxc, Dxc], Entries(Inventory()));
        Assert.Contains("stale", Reject(bytes, Inventory(Text + "\n")), StringComparison.Ordinal);
        var looser = new ShaderCompileOptions(2018, true, false, 3, true, false);
        Assert.Contains("stale", Reject(bytes, Inventory(options: looser)), StringComparison.Ordinal);
        Assert.Contains("the inventory needs Fxc", Reject(bytes, Inventory(vertexModel: ShaderModel.Model5_1)),
            StringComparison.Ordinal);
        Assert.Contains("not 'other'", Reject(bytes, Inventory(identifier: "other")), StringComparison.Ordinal);
    }

    /// <summary>The writer refuses a pack that could not be read back: a missing compiler, key or container.</summary>
    [Fact]
    public void WriterRefusesIncompletePacks()
    {
        var inventory = Inventory();
        var entries = Entries(inventory);
        Assert.Throws<ArgumentException>(() => Write(inventory, [Fxc], entries));
        Assert.Throws<ArgumentException>(() => Write(inventory, [Fxc, Dxc],
            new Dictionary<string, byte[]>(entries.Take(1))));
        var notContainers = entries.ToDictionary(static pair => pair.Key, static pair => pair.Value[4..]);
        Assert.Throws<InvalidDataException>(() => Write(inventory, [Fxc, Dxc], notContainers));
    }

    /// <summary>A missing file is a named error: inventory, file and reason.</summary>
    [Fact]
    public void MissingFileIsANamedError()
    {
        var inventory = Inventory();
        var path = Path.Combine(Path.GetTempPath(), $"multitool-absent-{Guid.NewGuid():N}", "set.shaderpack");
        var failure = Assert.Throws<ShaderPackException>(() => ShaderInventoryPack.ReadFile(path, inventory));
        Assert.Equal("set", failure.InventoryIdentifier);
        Assert.Equal(path, failure.PackPath);
        Assert.Null(failure.Key);
        Assert.Equal("the pack file is missing", failure.Reason);
        Assert.Contains(path, failure.Message, StringComparison.Ordinal);
    }

    /// <summary>Creates a two-entry inventory: a 5.1 pixel entry and a vertex entry at the given model.</summary>
    /// <param name="text">The root text.</param>
    /// <param name="options">The pixel entry's options, or null for the strict options.</param>
    /// <param name="vertexModel">The vertex entry's shader model.</param>
    /// <param name="identifier">The inventory identifier.</param>
    /// <returns>The inventory.</returns>
    internal static ShaderInventory Inventory(string text = Text, ShaderCompileOptions? options = null,
        ShaderModel vertexModel = ShaderModel.Model6_0, string identifier = "set")
    {
        return new ShaderInventory(identifier, ShaderInventoryTests.Table(("a.hlsl", text)),
        [
            new ShaderPermutation("a.hlsl", "PSMain", ShaderStage.Pixel, ShaderModel.Model5_1,
                options ?? ShaderCompileOptions.Strict, "pixel"),
            new ShaderPermutation("a.hlsl", "VSMain", ShaderStage.Vertex, vertexModel, ShaderCompileOptions.Strict,
                "vertex")
        ]);
    }

    /// <summary>Creates distinct container-signed bytecode for every key.</summary>
    /// <param name="inventory">The inventory.</param>
    /// <returns>Key to bytecode.</returns>
    internal static Dictionary<string, byte[]> Entries(ShaderInventory inventory)
    {
        return inventory.Permutations.ToDictionary(static permutation => permutation.Key,
            static permutation => "DXBC"u8.ToArray().Concat(Encoding.UTF8.GetBytes(permutation.Key)).ToArray(),
            StringComparer.Ordinal);
    }

    /// <summary>Writes a pack to memory.</summary>
    /// <param name="inventory">The inventory.</param>
    /// <param name="compilers">The compiler identities.</param>
    /// <param name="entries">The entries.</param>
    /// <returns>The pack's bytes.</returns>
    internal static byte[] Write(ShaderInventory inventory, ShaderCompilerIdentity[] compilers,
        IReadOnlyDictionary<string, byte[]> entries)
    {
        using var output = new MemoryStream();
        ShaderInventoryPack.Write(output, inventory, compilers, entries);
        return output.ToArray();
    }

    /// <summary>Reads bytes that must be refused.</summary>
    /// <param name="bytes">The pack's bytes.</param>
    /// <param name="inventory">The inventory read against.</param>
    /// <returns>The reason given.</returns>
    private static string Reject(byte[] bytes, ShaderInventory inventory)
    {
        using var input = new MemoryStream(bytes);
        return Assert.Throws<InvalidDataException>(() => ShaderInventoryPack.Read(input, inventory, "memory")).Message;
    }

    /// <summary>Replaces one ASCII run in a copy of the bytes with another of the same length.</summary>
    /// <param name="bytes">The bytes.</param>
    /// <param name="from">The run to find, which must occur.</param>
    /// <param name="to">Its replacement.</param>
    /// <returns>The changed copy.</returns>
    private static byte[] Replace(byte[] bytes, string from, string to)
    {
        var copy = bytes.ToArray();
        var at = copy.AsSpan().IndexOf(Encoding.ASCII.GetBytes(from));
        Assert.True(at >= 0);
        Encoding.ASCII.GetBytes(to).CopyTo(copy, at);
        return copy;
    }
}
