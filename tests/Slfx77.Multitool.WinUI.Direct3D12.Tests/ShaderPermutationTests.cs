// SPDX-License-Identifier: 0BSD

using Slfx77.Multitool.WinUI.Direct3D12.Shaders;
using Vortice.D3DCompiler;
using Vortice.Direct3D;
using Vortice.Direct3D12;
using Xunit;

namespace Slfx77.Multitool.WinUI.Direct3D12.Tests;

/// <summary>Checks a permutation's derived profile, compiler, key and composed text without compiling.</summary>
public sealed class ShaderPermutationTests
{
    /// <summary>The shader model alone decides the profile and the compiler.</summary>
    /// <param name="stage">The stage.</param>
    /// <param name="model">The shader model.</param>
    /// <param name="profile">The expected profile.</param>
    /// <param name="compiler">The expected compiler.</param>
    [Theory]
    [InlineData(ShaderStage.Vertex, ShaderModel.Model5_1, "vs_5_1", ShaderCompilerFamily.Fxc)]
    [InlineData(ShaderStage.Pixel, ShaderModel.Model5_1, "ps_5_1", ShaderCompilerFamily.Fxc)]
    [InlineData(ShaderStage.Compute, ShaderModel.Model5_1, "cs_5_1", ShaderCompilerFamily.Fxc)]
    [InlineData(ShaderStage.Pixel, ShaderModel.Model6_0, "ps_6_0", ShaderCompilerFamily.Dxc)]
    [InlineData(ShaderStage.Compute, ShaderModel.Model6_6, "cs_6_6", ShaderCompilerFamily.Dxc)]
    public void ShaderModelDecidesProfileAndCompiler(ShaderStage stage, ShaderModel model, string profile,
        ShaderCompilerFamily compiler)
    {
        var permutation = new ShaderPermutation("a.hlsl", "main", stage, model, ShaderCompileOptions.Strict, "test");
        Assert.Equal(profile, permutation.Profile);
        Assert.Equal(compiler, permutation.Compiler);
    }

    /// <summary>Keys keep BMT's format, so a BMT permutation keeps its pack key; prepended definitions keep their order.</summary>
    [Fact]
    public void KeyKeepsBmtFormatAndAppendsPrependedDefinitionsInOrder()
    {
        var plain = new ShaderPermutation("reference.frag.hlsl", "main", ShaderStage.Pixel, ShaderModel.Model5_1,
            ShaderCompileOptions.Strict, "test");
        Assert.Equal("reference.frag.hlsl|main|ps_5_1|", plain.Key);

        // BMT's BuildCacheKey sorts NAME=VALUE pairs ordinally after one space.
        var defined = new ShaderPermutation("reference.frag.hlsl", "main", ShaderStage.Pixel, ShaderModel.Model5_1,
            ShaderCompileOptions.Strict, "test",
            [new ShaderMacro("REFERENCE_MODERN_STANDARD", "1"), new ShaderMacro("ALPHA_TO_COVERAGE", "1")]);
        Assert.Equal("reference.frag.hlsl|main|ps_5_1| ALPHA_TO_COVERAGE=1,REFERENCE_MODERN_STANDARD=1", defined.Key);

        var prepended = new ShaderPermutation("Scene.hlsl", "PSMain", ShaderStage.Pixel, ShaderModel.Model5_1,
            ShaderCompileOptions.Strict, "test",
            prependedDefinitions: [new ShaderMacro("SCENE_VIEW_DEPTH_OFFSET", "1"), new ShaderMacro("SCENE_SAMPLE_COUNT", "4")]);
        Assert.Equal("Scene.hlsl|PSMain|ps_5_1||prepended SCENE_VIEW_DEPTH_OFFSET=1,SCENE_SAMPLE_COUNT=4",
            prepended.Key);
    }

    /// <summary>Prepended definitions become the exact lines a call site writes in front of the text.</summary>
    [Fact]
    public void ComposedRootTextMatchesTheCallSitesConcatenation()
    {
        var permutation = new ShaderPermutation("Scene.hlsl", "PSMain", ShaderStage.Pixel, ShaderModel.Model5_1,
            ShaderCompileOptions.Strict, "test",
            prependedDefinitions: [new ShaderMacro("SCENE_DISPLAY_BLEND", "1"), new ShaderMacro("SCENE_SAMPLE_COUNT", "4")]);
        const string source = "float4 PSMain() : SV_Target { return 1; }\r\n";
        Assert.Equal("#define SCENE_DISPLAY_BLEND 1\n#define SCENE_SAMPLE_COUNT " + "4\n" + source,
            permutation.ComposeRootText(source));

        var plain = new ShaderPermutation("Scene.hlsl", "PSMain", ShaderStage.Pixel, ShaderModel.Model5_1,
            ShaderCompileOptions.Strict, "test");
        Assert.Same(source, plain.ComposeRootText(source));
    }

    /// <summary>The strict options map to exactly the flags the scene compiler has always passed.</summary>
    [Fact]
    public void StrictOptionsMapToTheSceneFlags()
    {
        Assert.Equal(ShaderFlags.EnableStrictness | ShaderFlags.IeeeStrictness | ShaderFlags.OptimizationLevel3 |
                     ShaderFlags.WarningsAreErrors, ShaderCompileOptions.Strict.ToFxcFlags());
        var bmt = new ShaderCompileOptions(2018, false, false, 1, false, true);
        Assert.Equal(ShaderCompiler.AllowUnboundedDescriptorTables, bmt.ToFxcFlags());
        Assert.Equal("language=2018;strict=1;ieee=1;optimization=3;warnings-as-errors=1;unbounded=0",
            ShaderCompileOptions.Strict.ToString());
    }

    /// <summary>Unsupported models, malformed definitions and options are refused when the entry is written.</summary>
    [Fact]
    public void MalformedPermutationsAreRefused()
    {
        var strict = ShaderCompileOptions.Strict;
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            new ShaderPermutation("a.hlsl", "main", ShaderStage.Pixel, ShaderModel.ShaderModelNone, strict, "test"));
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            new ShaderPermutation("a.hlsl", "main", (ShaderStage)9, ShaderModel.Model5_1, strict, "test"));
        Assert.Throws<ArgumentException>(() => new ShaderPermutation("a.hlsl", " ", ShaderStage.Pixel,
            ShaderModel.Model5_1, strict, "test"));
        Assert.Throws<ArgumentException>(() => new ShaderPermutation("a.hlsl", "main", ShaderStage.Pixel,
            ShaderModel.Model5_1, strict, "test", [new ShaderMacro("TWO WORDS", "1")]));
        Assert.Throws<ArgumentException>(() => new ShaderPermutation("a.hlsl", "main", ShaderStage.Pixel,
            ShaderModel.Model5_1, strict, "test", prependedDefinitions: [new ShaderMacro("A", "1\n#define B 2")]));
        Assert.Throws<ArgumentOutOfRangeException>(() => new ShaderCompileOptions(2019, true, true, 3, true, false));
        Assert.Throws<ArgumentOutOfRangeException>(() => new ShaderCompileOptions(2018, true, true, 4, true, false));
    }
}
