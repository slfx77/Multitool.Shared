// SPDX-License-Identifier: 0BSD

using System.Text;
using Slfx77.Multitool.ShaderPackTool;
using Slfx77.Multitool.WinUI.Direct3D12.Shaders;
using Vortice.Direct3D;
using Vortice.Direct3D12;
using Xunit;

namespace Slfx77.Multitool.WinUI.Direct3D12.Tests;

/// <summary>Checks that an application's inventory reaches the pack tool whole.</summary>
public sealed class ShaderInventoryWorkListTests
{
    private const string WindowsReason = "FXC and DXC are Windows binaries.";

    /// <summary>Whether the native compilers can load here.</summary>
    public static bool IsWindows => OperatingSystem.IsWindows();

    /// <summary>Every field a compile or a fingerprint reads survives, and names resolve as before.</summary>
    [Fact]
    public void AnInventoryReadsBackTheSame()
    {
        var written = Inventory();

        var read = RoundTrip(written);

        Assert.Equal(written.Identifier, read.Identifier);
        Assert.Equal(written.LoadSourceTexts(), read.LoadSourceTexts());
        Assert.Equal(written.Permutations.Select(Describe), read.Permutations.Select(Describe));
        Assert.Equal("Common.hlsli", read.Sources.Load("SHARED\\common.HLSLI", "Lit.hlsl").Name);
        Assert.Throws<FileNotFoundException>(() => read.Sources.Load("common.hlsli", "Lit.hlsl"));
        Assert.Throws<FileNotFoundException>(() => read.Sources.Load("Common.hlsli", null));
    }

    /// <summary>The application accepts a pack compiled from its list, with both compilers' entries.</summary>
    [Fact(Skip = WindowsReason, SkipUnless = nameof(IsWindows))]
    public void TheApplicationAcceptsThePackCompiledFromItsList()
    {
        var application = Inventory();
        var tool = RoundTrip(application);
        using var pack = new MemoryStream();

        ShaderInventoryPack.Write(pack, tool, ShaderInventoryCompilation.ReadCompilers(tool),
            ShaderInventoryCompilation.CompileAll(tool, TestContext.Current.CancellationToken));
        pack.Position = 0;

        var accepted = ShaderInventoryPack.Read(pack, application, "memory");
        Assert.Equal(application.Permutations.Count, accepted.Count);
        foreach (var permutation in application.Permutations)
        {
            Assert.True(accepted.TryGetBytecode(permutation.Key, out var bytecode));
            Assert.Equal(ShaderInventoryCompilation.Compile(application, permutation,
                TestContext.Current.CancellationToken), bytecode.ToArray());
        }
    }

    /// <summary>A text that is not a whole work list is refused, with what is wrong.</summary>
    /// <param name="find">A part of a good list.</param>
    /// <param name="replacement">What replaces it.</param>
    /// <param name="message">What the refusal names.</param>
    [Theory]
    [InlineData("\"format\": 1", "\"format\": 2", "not of format 1")]
    [InlineData("\"entryPoint\"", "\"entry\"", "entryPoint")]
    [InlineData("\"stage\": \"Pixel\"", "\"stage\": \"Pixels\"", "stage")]
    [InlineData("\"identifier\": \"app\"", "\"identifier\": \"An App\"", "'An App'")]
    [InlineData("{", "", "damaged")]
    public void ADamagedListIsRefused(string find, string replacement, string message)
    {
        ArgumentNullException.ThrowIfNull(find);
        using var output = new MemoryStream();
        ShaderInventoryWorkList.Write(output, Inventory());
        var text = Encoding.UTF8.GetString(output.ToArray());
        var at = text.IndexOf(find, StringComparison.Ordinal);
        Assert.True(at >= 0, $"The list has no {find}.");
        using var input = new MemoryStream(Encoding.UTF8.GetBytes(
            text[..at] + replacement + text[(at + find.Length)..]));

        var failure = Assert.Throws<InvalidDataException>(() => ShaderInventoryWorkList.Read(input));

        Assert.Contains(message, failure.Message, StringComparison.Ordinal);
    }

    /// <summary>An inventory with an unresolved header is refused when it is written, not when it compiles.</summary>
    [Fact]
    public void AnIncompleteInventoryIsNotWritten()
    {
        var inventory = new ShaderInventory("app", ShaderInventoryTests.Table(("a.hlsl", "#include \"gone.hlsli\"\n")),
            [ShaderInventoryTests.Pixel("a.hlsl", "PSMain", "pixel")]);
        using var output = new MemoryStream();

        var failure = Assert.Throws<InvalidDataException>(() => ShaderInventoryWorkList.Write(output, inventory));

        Assert.Contains("'gone.hlsli' included from 'a.hlsl'", failure.Message, StringComparison.Ordinal);
        Assert.Equal(0, output.Length);
    }

    private static ShaderInventory RoundTrip(ShaderInventory inventory)
    {
        using var stream = new MemoryStream();
        ShaderInventoryWorkList.Write(stream, inventory);
        stream.Position = 0;
        return ShaderInventoryWorkList.Read(stream);
    }

    private static string Describe(ShaderPermutation permutation)
    {
        var definitions = permutation.Definitions.Concat(permutation.PrependedDefinitions)
            .Select(static macro => $"{macro.Name}:{macro.Definition ?? "null"}");
        return $"{permutation}|{permutation.Stage}|{permutation.Options}|{string.Join(',', definitions)}";
    }

    /// <summary>An inventory with both compilers, both kinds of definitions and its own naming rule.</summary>
    /// <returns>The inventory.</returns>
    private static ShaderInventory Inventory()
    {
        const string text = "#include \"SHARED\\common.HLSLI\"\n" +
                            "float4 PSMain() : SV_Target { return Shade(COLOR) * SCALE; }\n";
        return new ShaderInventory("app", new FileNameSources(("Lit.hlsl", text),
            ("Common.hlsli", "// \u00fcber \"quoted\"\nfloat4 Shade(float v) { return v; }\n")),
        [
            new ShaderPermutation("lit.hlsl", "PSMain", ShaderStage.Pixel, ShaderModel.Model5_1,
                ShaderCompileOptions.CompilerDefault, "the fixed form",
                [new ShaderMacro("SCALE", "2"), new ShaderMacro("UNUSED", null)], [new ShaderMacro("COLOR", "0.25")]),
            new ShaderPermutation("lit.hlsl", "PSMain", ShaderStage.Pixel, ShaderModel.Model6_6,
                ShaderCompileOptions.Strict, "the ported form",
                [new ShaderMacro("SCALE", "2"), new ShaderMacro("COLOR", "0.25")])
        ]);
    }

    /// <summary>Resolves by file name alone and without case, as an application over embedded resources may.</summary>
    /// <param name="texts">The texts by their canonical names.</param>
    private sealed class FileNameSources(params (string Name, string Text)[] texts) : IShaderSourceProvider
    {
        /// <inheritdoc />
        public ShaderSource Load(string name, string? includingSource)
        {
            var fileName = name[(name.LastIndexOfAny(['/', '\\']) + 1)..];
            foreach (var (canonical, text) in texts)
            {
                if (string.Equals(canonical, fileName, StringComparison.OrdinalIgnoreCase))
                {
                    return new ShaderSource(canonical, text);
                }
            }

            throw new FileNotFoundException("There is no such shader.", name);
        }
    }
}
