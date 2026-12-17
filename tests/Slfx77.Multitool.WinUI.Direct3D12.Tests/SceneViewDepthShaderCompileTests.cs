// SPDX-License-Identifier: 0BSD

using Slfx77.Multitool.WinUI.Direct3D12.Shaders;
using Vortice.D3DCompiler;
using Xunit;

namespace Slfx77.Multitool.WinUI.Direct3D12.Tests;

/// <summary>Compiles the maintained scene program's explicit-depth entries with the production strict warning policy.</summary>
public sealed class SceneViewDepthShaderCompileTests
{
    /// <summary>Whether the native Windows shader compiler is available on this host.</summary>
    public static bool IsWindows => OperatingSystem.IsWindows();

    /// <summary>Checks one real shader variant before allocating a renderer or GPU resource.</summary>
    /// <param name="samples">Visible sample count; inspection remains single-sample.</param>
    /// <param name="entry">Maintained pixel entry.</param>
    [Theory(Skip = "Requires the Windows HLSL compiler.", SkipUnless = nameof(IsWindows))]
    [InlineData(1, "PSMain")]
    [InlineData(4, "PSMain")]
    [InlineData(1, "PSInspection")]
    public void ExplicitDepthEntriesCompileStrictly(int samples, string entry)
    {
        var folder = new DirectoryInfo(AppContext.BaseDirectory);
        const string relative = "src/Slfx77.Multitool.WinUI.Direct3D12/Scenes/Shaders/Scene.hlsl";
        while (folder is not null && !File.Exists(Path.Combine(folder.FullName, relative)))
        {
            folder = folder.Parent;
        }

        Assert.NotNull(folder);
        var source = $"#define SCENE_VIEW_DEPTH_OFFSET 1\n#define SCENE_SAMPLE_COUNT {samples}\n" +
                     File.ReadAllText(Path.Combine(folder.FullName, relative));
        var bytes = ShaderCompiler.CompileSource(new ShaderSource("Scene.hlsl", source), entry, "ps_5_1",
            flags: ShaderFlags.EnableStrictness | ShaderFlags.IeeeStrictness |
                   ShaderFlags.OptimizationLevel3 | ShaderFlags.WarningsAreErrors,
            cancellationToken: TestContext.Current.CancellationToken);
        Assert.NotEmpty(bytes);
    }
}
