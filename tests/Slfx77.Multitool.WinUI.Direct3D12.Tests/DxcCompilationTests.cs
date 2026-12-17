// SPDX-License-Identifier: 0BSD

using System.Buffers.Binary;
using Slfx77.Multitool.ShaderPackTool;
using Slfx77.Multitool.WinUI.Direct3D12.Shaders;
using Vortice.Direct3D;
using Vortice.Direct3D12;
using Xunit;

namespace Slfx77.Multitool.WinUI.Direct3D12.Tests;

/// <summary>Compiles shader model 6 permutations through the pack tool's own DXC call, as the pack target does.</summary>
public sealed class DxcCompilationTests
{
    private const string WindowsReason = "DXC's native libraries are Windows binaries.";

    private const string Text = "float4 VSMain(float4 p : POSITION) : SV_Position { return p; }\n" +
                                "float4 PSMain() : SV_Target { return COLOR_SCALE; }\n";

    /// <summary>Whether the native compiler can load here.</summary>
    public static bool IsWindows => OperatingSystem.IsWindows();

    /// <summary>A 6.0 pixel and vertex entry compile to signed DXIL containers through the inventory mapping.</summary>
    /// <remarks>DXC parses the whole root for each entry, so both entries define the macro the pixel entry reads.</remarks>
    [Fact(Skip = WindowsReason, SkipUnless = nameof(IsWindows))]
    public void ShaderModel6EntriesCompileToSignedDxil()
    {
        var inventory = new ShaderInventory("dxc", ShaderInventoryTests.Table(("a.hlsl", Text)),
        [
            new ShaderPermutation("a.hlsl", "PSMain", ShaderStage.Pixel, ShaderModel.Model6_0,
                ShaderCompileOptions.Strict, "pixel", [new ShaderMacro("COLOR_SCALE", "0.5")]),
            new ShaderPermutation("a.hlsl", "VSMain", ShaderStage.Vertex, ShaderModel.Model6_0,
                ShaderCompileOptions.Strict, "vertex", [new ShaderMacro("COLOR_SCALE", "1")])
        ]);

        var entries = ShaderInventoryCompilation.CompileAll(inventory, TestContext.Current.CancellationToken);

        Assert.Equal(2, entries.Count);
        foreach (var (key, bytecode) in entries)
        {
            AssertSignedDxil(key, bytecode);
        }
    }

    /// <summary>The compiler default options and an undefined macro reach DXC as arguments, not as text.</summary>
    [Fact]
    public void ArgumentsCarryEntryProfileOptionsAndDefinitionsInOrder()
    {
        var arguments = DxcCompilation.BuildArguments("a.hlsl", "PSMain", "ps_6_0",
            [new ShaderMacro("B", "2"), new ShaderMacro("A", null)], ShaderCompileOptions.Strict);

        string[] leading = ["a.hlsl", "-E", "PSMain", "-T", "ps_6_0"];
        string[] definitions = ["-D", "B=2", "-D", "A"];
        Assert.Equal(leading, arguments.Take(5));
        Assert.Equal(definitions, arguments.TakeLast(4));
        Assert.Equal(ShaderCompileOptions.Strict.ToDxcArguments(), arguments.Skip(5).SkipLast(4));
    }

    /// <summary>A failing compile names the root, entry and profile, and carries DXC's own diagnostics.</summary>
    [Fact(Skip = WindowsReason, SkipUnless = nameof(IsWindows))]
    public void CompileFailureCarriesDiagnostics()
    {
        var failure = Assert.Throws<InvalidOperationException>(() => DxcCompilation.Compile(
            new ShaderSource("broken.hlsl", "float4 PSMain() : SV_Target { return undeclared; }\n"), "PSMain",
            "ps_6_0", [], ShaderCompileOptions.Strict, TestContext.Current.CancellationToken));

        Assert.Contains("'broken.hlsl' (PSMain, ps_6_0)", failure.Message, StringComparison.Ordinal);
        Assert.Contains("undeclared", failure.Message, StringComparison.Ordinal);
    }

    /// <summary>The identity names both libraries with their file versions and DXC's commit.</summary>
    [Fact(Skip = WindowsReason, SkipUnless = nameof(IsWindows))]
    public void IdentityNamesCompilerValidatorAndCommit()
    {
        var identity = DxcCompilation.ReadIdentity();

        Assert.Equal(ShaderCompilerFamily.Dxc, identity.Family);
        Assert.StartsWith("dxcompiler.dll 1.9.", identity.Text, StringComparison.Ordinal);
        Assert.Contains(", commit ", identity.Text, StringComparison.Ordinal);
        Assert.Contains("; dxil.dll 1.9.", identity.Text, StringComparison.Ordinal);
    }

    /// <summary>Checks a DXBC container holds a DXIL part and a non-zero digest: the validator signed it.</summary>
    /// <param name="key">The permutation key, for the message.</param>
    /// <param name="bytecode">The container.</param>
    private static void AssertSignedDxil(string key, byte[] bytecode)
    {
        Assert.True(bytecode.AsSpan(0, 4).SequenceEqual("DXBC"u8), $"{key} is not a DXBC container.");
        Assert.True(bytecode.AsSpan(4, 16).ContainsAnyExcept((byte)0), $"{key} is unsigned: its digest is zero.");
        Assert.Equal((uint)bytecode.Length, BinaryPrimitives.ReadUInt32LittleEndian(bytecode.AsSpan(24)));
        var partCount = BinaryPrimitives.ReadInt32LittleEndian(bytecode.AsSpan(28));
        var parts = Enumerable.Range(0, partCount)
            .Select(index => BinaryPrimitives.ReadInt32LittleEndian(bytecode.AsSpan(32 + (index * 4))))
            .Select(offset => System.Text.Encoding.ASCII.GetString(bytecode, offset, 4))
            .ToArray();
        Assert.Contains("DXIL", parts);
    }
}
