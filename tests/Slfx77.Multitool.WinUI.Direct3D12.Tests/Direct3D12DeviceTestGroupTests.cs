// SPDX-License-Identifier: 0BSD

using Xunit;

namespace Slfx77.Multitool.WinUI.Direct3D12.Tests;

/// <summary>Every test class that creates a D3D12 device is in the device collection, so no two of them draw at once.</summary>
public sealed class Direct3D12DeviceTestGroupTests
{
    // The ways a test class reaches a device: the fixture and its two factories, the scene harness, the palette draws and
    // the native calls themselves.
    private static readonly string[] DeviceMarkers =
    [
        "ShaderPipelineGpuFixture(", "ShaderPipelineGpuFixture.CreateDevice(", "ShaderPipelineGpuFixture.CreateWarpDevice(",
        "SceneShaderGpuHarness", "ScenePaletteLightGpuDraw.Draw(", "ScenePaletteLightInspectionDraw.Inspect(",
        "EnumWarpAdapter", "D3D12CreateDevice("
    ];

    /// <summary>Reads this project's test sources; a class with tests that names a device route carries the collection.</summary>
    [Fact]
    public void EveryClassThatCreatesADeviceIsInTheDeviceCollection()
    {
        var root = ProjectFolder();
        var tagged = 0;
        var missing = new List<string>();
        foreach (var path in Directory.EnumerateFiles(root, "*.cs", SearchOption.AllDirectories))
        {
            var relative = Path.GetRelativePath(root, path).Replace(Path.DirectorySeparatorChar, '/');
            if (relative.StartsWith("bin/", StringComparison.Ordinal) || relative.StartsWith("obj/", StringComparison.Ordinal) ||
                relative == "Direct3D12DeviceTestGroupTests.cs")
            {
                continue;
            }

            var source = File.ReadAllText(path);
            var declaresTests = source.Contains("[Fact", StringComparison.Ordinal) ||
                                source.Contains("[Theory", StringComparison.Ordinal);
            if (!declaresTests || !DeviceMarkers.Any(marker => source.Contains(marker, StringComparison.Ordinal)))
            {
                continue;
            }

            if (source.Contains("[Collection(Direct3D12DeviceTestGroup.Name)]", StringComparison.Ordinal))
            {
                tagged++;
            }
            else
            {
                missing.Add(relative);
            }
        }

        Assert.Empty(missing);
        Assert.True(tagged >= 16, $"only {tagged} device test classes were found under {root}");
    }

    /// <summary>The project folder of these tests, found from the test binary upward.</summary>
    /// <returns>The folder that holds this project's sources.</returns>
    /// <exception cref="DirectoryNotFoundException">The sources are not above the test binary.</exception>
    private static string ProjectFolder()
    {
        for (var directory = new DirectoryInfo(AppContext.BaseDirectory);
             directory is not null;
             directory = directory.Parent)
        {
            if (File.Exists(Path.Combine(directory.FullName, "Direct3D12DeviceTestGroup.cs")))
            {
                return directory.FullName;
            }
        }

        throw new DirectoryNotFoundException("The device collection test requires this project's sources.");
    }
}
