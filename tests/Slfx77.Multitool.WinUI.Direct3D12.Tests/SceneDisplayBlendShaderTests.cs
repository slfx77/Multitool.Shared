// SPDX-License-Identifier: 0BSD

using Slfx77.Multitool.WinUI.Direct3D12.Shaders;
using Vortice.D3DCompiler;
using Xunit;

namespace Slfx77.Multitool.WinUI.Direct3D12.Tests;

/// <summary>Checks the real stock shader variant without allocating a renderer or graphics device.</summary>
public sealed class SceneDisplayBlendShaderTests
{
    /// <summary>Whether the Windows shader compiler is available.</summary>
    public static bool IsWindows => OperatingSystem.IsWindows();

    /// <summary>Encoded output is a distinct valid color program at both admitted sample counts.</summary>
    /// <param name="samples">The visible sample count.</param>
    [Theory(Skip = "Requires the Windows HLSL compiler.", SkipUnless = nameof(IsWindows))]
    [InlineData(1)]
    [InlineData(4)]
    public void ColorVariantCompilesAndChangesOutputProgram(int samples)
    {
        var ordinary = Compile("PSMain", "ps_5_1", samples, false);
        var encoded = Compile("PSMain", "ps_5_1", samples, true);
        Assert.NotEmpty(encoded);
        Assert.False(ordinary.AsSpan().SequenceEqual(encoded));
    }

    /// <summary>The opt-in leaves the actual vertex and integer inspection programs byte-identical.</summary>
    /// <param name="entry">The maintained entry point.</param>
    /// <param name="profile">Its shader model and stage.</param>
    [Theory(Skip = "Requires the Windows HLSL compiler.", SkipUnless = nameof(IsWindows))]
    [InlineData("VSMain", "vs_5_1")]
    [InlineData("PSInspection", "ps_5_1")]
    public void GeometryAndInspectionProgramsRemainIdentical(string entry, string profile)
    {
        Assert.Equal(Compile(entry, profile, 1, false), Compile(entry, profile, 1, true));
    }

    /// <summary>Compiles the checkout's production source with the same strict flags as the native scene compiler.</summary>
    private static byte[] Compile(string entry, string profile, int samples, bool displayBlend)
    {
        const string relative = "src/Slfx77.Multitool.WinUI.Direct3D12/Scenes/Shaders/Scene.hlsl";
        var folder = new DirectoryInfo(AppContext.BaseDirectory);
        while (folder is not null && !File.Exists(Path.Combine(folder.FullName, relative)))
        {
            folder = folder.Parent;
        }

        Assert.NotNull(folder);
        var source = $"#define SCENE_SAMPLE_COUNT {samples}\n#define SCENE_DISPLAY_BLEND {(displayBlend ? 1 : 0)}\n" +
                     File.ReadAllText(Path.Combine(folder.FullName, relative));
        return ShaderCompiler.CompileSource(new ShaderSource("Scene.hlsl", source), entry, profile,
            flags: ShaderFlags.EnableStrictness | ShaderFlags.IeeeStrictness |
                   ShaderFlags.OptimizationLevel3 | ShaderFlags.WarningsAreErrors,
            cancellationToken: TestContext.Current.CancellationToken);
    }
}
