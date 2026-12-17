// SPDX-License-Identifier: 0BSD

using System.Text.RegularExpressions;
using Slfx77.Multitool.WinUI.Direct3D12.Shaders;
using Vortice.Direct3D;
using Vortice.Direct3D12;
using Xunit;

namespace Slfx77.Multitool.WinUI.Direct3D12.Tests;

/// <summary>Checks the inventory's own rules and the shared validation kit on small in-memory sets.</summary>
public sealed class ShaderInventoryTests
{
    private static readonly Regex EntryNames = new("^(?:VS|PS)[A-Z]\\w*$", RegexOptions.CultureInvariant,
        TimeSpan.FromSeconds(1));

    /// <summary>Two permutations with one key are refused, and the message names the key.</summary>
    [Fact]
    public void SharedKeysAreRefusedByName()
    {
        var sources = Table(("a.hlsl", "float4 PSMain() : SV_Target { return 1; }"));
        var first = Pixel("a.hlsl", "PSMain", "first");
        var second = Pixel("a.hlsl", "PSMain", "second");
        var failure = Assert.Throws<ArgumentException>(() => new ShaderInventory("set", sources, [first, second]));
        Assert.Contains(first.Key, failure.Message, StringComparison.Ordinal);
        Assert.Throws<ArgumentException>(() => new ShaderInventory("Set", sources, [first]));
        Assert.Throws<ArgumentException>(() => new ShaderInventory("set", sources, []));
    }

    /// <summary>A set whose sources, entries and includes are all reached passes, and its texts include its headers.</summary>
    [Fact]
    public void CompleteSetPassesAndLoadsItsHeaders()
    {
        var sources = Table(
            ("a.hlsl", "#include \"common.hlsli\"\nfloat4 VSMain(float4 p : POSITION) : SV_Position { return p; }\n" +
                       "float4 PSMain() : SV_Target { return Shade(); }\nfloat4 Shade2() { return 0; }"),
            ("common.hlsli", "float4 Shade() { return 1; }"));
        var inventory = new ShaderInventory("set", sources,
            [Pixel("a.hlsl", "PSMain", "pixel"), Vertex("a.hlsl", "VSMain", "vertex")]);
        Assert.Empty(ShaderInventoryValidation.Validate(inventory, ["a.hlsl"], EntryNames));
        string[] texts = ["a.hlsl", "common.hlsli"];
        ShaderCompilerFamily[] compilers = [ShaderCompilerFamily.Fxc];
        Assert.Equal(texts, inventory.LoadSourceTexts().Keys);
        Assert.Equal(compilers, inventory.Compilers);
        Assert.True(inventory.TryGetPermutation("a.hlsl|PSMain|ps_5_1|", out var found));
        Assert.Equal("pixel", found.Purpose);
    }

    /// <summary>Every rule the kit checks is reported once, by name.</summary>
    [Fact]
    public void EveryBrokenRuleIsReported()
    {
        var sources = Table(
            ("a.hlsl", "#include \"missing.hlsli\"\nfloat4 PSMain() : SV_Target { return 1; }\n" +
                       "float4 PSForgotten() : SV_Target { return 0; }"),
            ("b.hlsl", "float4 PSOther() : SV_Target { return 1; }"),
            ("c.hlsl", "float4 PSUnshipped() : SV_Target { return 1; }"));
        var inventory = new ShaderInventory("set", sources,
            [Pixel("a.hlsl", "PSMain", "pixel"), Pixel("a.hlsl", "PSAbsent", "typo"), Pixel("c.hlsl", "PSUnshipped", "x")]);
        var problems = ShaderInventoryValidation.Validate(inventory, ["a.hlsl", "b.hlsl"], EntryNames);
        Assert.Collection(problems,
            problem => Assert.Contains("'missing.hlsli' included from 'a.hlsl' does not resolve", problem,
                StringComparison.Ordinal),
            problem => Assert.Equal("the source 'b.hlsl' is reached by no permutation", problem),
            problem => Assert.Contains("names the source 'c.hlsl', which the set does not ship", problem,
                StringComparison.Ordinal),
            problem => Assert.Contains("the entry point 'PSAbsent' is declared in neither 'a.hlsl'", problem,
                StringComparison.Ordinal),
            problem => Assert.Equal("the entry point 'PSForgotten' of 'a.hlsl' is reached by no permutation", problem));
        Assert.Throws<InvalidDataException>(() => inventory.LoadSourceTexts());
    }

    /// <summary>The composed root carries the canonical name the provider gives and the prepended lines.</summary>
    [Fact]
    public void LoadRootComposesTheCompiledText()
    {
        var sources = Table(("a.hlsl", "float4 PSMain() : SV_Target { return VALUE; }"));
        var permutation = new ShaderPermutation("a.hlsl", "PSMain", ShaderStage.Pixel, ShaderModel.Model5_1,
            ShaderCompileOptions.Strict, "test", prependedDefinitions: [new ShaderMacro("VALUE", "1")]);
        var inventory = new ShaderInventory("set", sources, [permutation]);
        var root = inventory.LoadRoot(permutation);
        Assert.Equal("a.hlsl", root.Name);
        Assert.Equal("#define VALUE 1\nfloat4 PSMain() : SV_Target { return VALUE; }", root.Text);
        Assert.Throws<ArgumentException>(() => inventory.LoadRoot(Pixel("a.hlsl", "PSMain", "a copy")));
    }

    /// <summary>Creates a table over fixed texts.</summary>
    /// <param name="texts">Name and text pairs.</param>
    /// <returns>The provider.</returns>
    internal static ShaderSourceTable Table(params (string Name, string Text)[] texts)
    {
        var byName = texts.ToDictionary(static pair => pair.Name, static pair => pair.Text, StringComparer.Ordinal);
        return new ShaderSourceTable(byName.Keys, name => byName[name]);
    }

    /// <summary>Creates a shader model 5.1 pixel permutation under the strict options.</summary>
    /// <param name="source">The root.</param>
    /// <param name="entry">The entry point.</param>
    /// <param name="purpose">The purpose.</param>
    /// <returns>The permutation.</returns>
    internal static ShaderPermutation Pixel(string source, string entry, string purpose)
    {
        return new ShaderPermutation(source, entry, ShaderStage.Pixel, ShaderModel.Model5_1, ShaderCompileOptions.Strict,
            purpose);
    }

    /// <summary>Creates a shader model 5.1 vertex permutation under the strict options.</summary>
    /// <param name="source">The root.</param>
    /// <param name="entry">The entry point.</param>
    /// <param name="purpose">The purpose.</param>
    /// <returns>The permutation.</returns>
    private static ShaderPermutation Vertex(string source, string entry, string purpose)
    {
        return new ShaderPermutation(source, entry, ShaderStage.Vertex, ShaderModel.Model5_1,
            ShaderCompileOptions.Strict, purpose);
    }
}
