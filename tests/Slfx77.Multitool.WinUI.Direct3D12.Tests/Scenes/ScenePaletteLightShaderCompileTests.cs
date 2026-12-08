// SPDX-License-Identifier: 0BSD

using Slfx77.Multitool.WinUI.Direct3D12.Scenes;
using Xunit;

namespace Slfx77.Multitool.WinUI.Direct3D12.Tests.Scenes;

/// <summary>Compiles the checkout's palette light program under the scene's strict warnings-as-errors policy.</summary>
public sealed class ScenePaletteLightShaderCompileTests
{
    /// <summary>Whether the native Windows shader compiler is available on this host.</summary>
    public static bool IsWindows => OperatingSystem.IsWindows();

    /// <summary>Each vertex variant (no stream, one or two Int32 streams of every width, a position stream) compiles.</summary>
    /// <param name="signature">The input layout signature.</param>
    [Theory(Skip = "Requires the Windows HLSL compiler.", SkipUnless = nameof(IsWindows))]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(4)]
    [InlineData(1 + 5 * 2)]
    [InlineData(25)]
    [InlineData(26)]
    [InlineData(4 + 5 * 4 + 25)]
    public void VertexVariantsCompile(int signature)
    {
        Assert.NotEmpty(ScenePaletteLightPipelines.Compile(Source(), ScenePaletteLightPipelines.VertexEntry,
            ScenePaletteLightPipelines.VertexProfile, ScenePaletteLightPipelines.Macros(signature)));
    }

    /// <summary>The color and inspection pixel entries compile.</summary>
    /// <param name="entry">The entry.</param>
    [Theory(Skip = "Requires the Windows HLSL compiler.", SkipUnless = nameof(IsWindows))]
    [InlineData(ScenePaletteLightPipelines.ColorEntry)]
    [InlineData(ScenePaletteLightPipelines.InspectionEntry)]
    public void PixelEntriesCompile(string entry)
    {
        Assert.NotEmpty(ScenePaletteLightPipelines.Compile(Source(), entry, ScenePaletteLightPipelines.PixelProfile));
    }

    /// <summary>Reads the actual checkout program, never a copy of it.</summary>
    /// <returns>The production HLSL text.</returns>
    internal static string Source()
    {
        for (var directory = new DirectoryInfo(AppContext.BaseDirectory);
             directory is not null;
             directory = directory.Parent)
        {
            var path = Path.Combine(directory.FullName, "src", "Slfx77.Multitool.WinUI.Direct3D12", "Scenes", "Shaders",
                "ScenePaletteLight.hlsl");
            if (File.Exists(path))
            {
                return File.ReadAllText(path);
            }
        }

        throw new FileNotFoundException("The palette light tests require the checkout's production program.");
    }
}
