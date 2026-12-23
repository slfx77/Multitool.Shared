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
            "ps_6_0", ShaderInventoryTests.Table(), [], ShaderCompileOptions.Strict,
            TestContext.Current.CancellationToken));

        Assert.Contains("'broken.hlsl' (PSMain, ps_6_0)", failure.Message, StringComparison.Ordinal);
        Assert.Contains("undeclared", failure.Message, StringComparison.Ordinal);
    }

    /// <summary>
    ///     An include resolves by the provider's rule and not by DXC's folder search: a table names every header in
    ///     full, so the operand <c>lib/b.hlsli</c> in <c>lib/a.hlsli</c> is that header and not <c>lib/lib/b.hlsli</c>.
    /// </summary>
    [Fact(Skip = WindowsReason, SkipUnless = nameof(IsWindows))]
    public void IncludesResolveByTheProvidersRule()
    {
        AssertSignedDxil("nested", CompilePixel(ShaderInventoryTests.Table(
            ("lib/root.hlsl", "#include \"lib/a.hlsli\"\nfloat4 PSMain() : SV_Target { return A(); }\n"),
            ("lib/a.hlsli", "#include \"lib/b.hlsli\"\nfloat A() { return B(); }\n"),
            ("lib/b.hlsli", "float B() { return 0.5; }\n")), "lib/root.hlsl"));
    }

    /// <summary>A header the preprocessor never reads may be missing; one it reads is named with its line.</summary>
    [Fact(Skip = WindowsReason, SkipUnless = nameof(IsWindows))]
    public void MissingIncludeFailsOnlyWhereItIsRead()
    {
        const string text = "#if NEEDED\n#include \"gone.hlsli\"\n#endif\n" +
                            "float4 PSMain() : SV_Target { return 1; }\n";
        var skipped = ShaderInventoryTests.Table(("root.hlsl", "#define NEEDED 0\n" + text));
        var read = ShaderInventoryTests.Table(("root.hlsl", "#define NEEDED 1\n" + text));

        AssertSignedDxil("skipped", CompilePixel(skipped, "root.hlsl"));
        var failure = Assert.Throws<InvalidOperationException>(() => CompilePixel(read, "root.hlsl"));

        Assert.Contains("root.hlsl:3", failure.Message, StringComparison.Ordinal);
        Assert.Contains("'gone.hlsli' file not found", failure.Message, StringComparison.Ordinal);
    }

    /// <summary>A provider failure inside DXC's callback reaches the caller instead of ending as an HRESULT.</summary>
    [Fact(Skip = WindowsReason, SkipUnless = nameof(IsWindows))]
    public void ProviderFailureInsideTheCallbackIsKept()
    {
        var sources = new ShaderSourceTable(["root.hlsl", "a.hlsli", "b.hlsli"], static name => name switch
        {
            "root.hlsl" => "#include \"a.hlsli\"\nfloat4 PSMain() : SV_Target { return 1; }\n",
            "a.hlsli" => "#include \"b.hlsli\"\n",
            _ => throw new UnauthorizedAccessException("locked")
        });

        var failure = Assert.Throws<InvalidOperationException>(() => CompilePixel(sources, "root.hlsl"));

        Assert.Equal("locked", Assert.IsType<UnauthorizedAccessException>(failure.InnerException).Message);
    }

    /// <summary>Two headers DXC could not tell apart are refused; neither one is compiled twice.</summary>
    [Fact]
    public void IncludesSharingOnePathAreRefused()
    {
        var sources = ShaderInventoryTests.Table(("a.hlsli", "// one"), ("./a.hlsli", "// two"));

        var failure = Assert.Throws<InvalidDataException>(() => new DxcIncludeHandler(sources,
            new ShaderSource("root.hlsl", "#include \"a.hlsli\"\n#include \"./a.hlsli\"\n")));

        Assert.Contains("'a.hlsli' leads to both 'a.hlsli' and './a.hlsli'", failure.Message,
            StringComparison.Ordinal);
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

    /// <summary>Compiles the 6.0 pixel entry <c>PSMain</c> of a provider's root under the strict options.</summary>
    /// <param name="sources">The provider.</param>
    /// <param name="root">The root's name.</param>
    /// <returns>The container.</returns>
    private static byte[] CompilePixel(IShaderSourceProvider sources, string root)
    {
        var permutation = new ShaderPermutation(root, "PSMain", ShaderStage.Pixel, ShaderModel.Model6_0,
            ShaderCompileOptions.Strict, "test");
        return ShaderInventoryCompilation.Compile(new ShaderInventory("dxc", sources, [permutation]), permutation,
            TestContext.Current.CancellationToken);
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
