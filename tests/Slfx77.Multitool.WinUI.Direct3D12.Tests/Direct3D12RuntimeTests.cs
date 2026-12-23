// SPDX-License-Identifier: 0BSD

using System.Diagnostics;
using Slfx77.Multitool.WinUI.Direct3D12.Shaders;
using Vortice.Direct3D;
using Vortice.Direct3D12;
using Vortice.DXGI;
using Xunit;

namespace Slfx77.Multitool.WinUI.Direct3D12.Tests;

/// <summary>The Direct3D 12 runtime that ships with the applications, and the sentence for a PC without it.</summary>
[Collection(Direct3D12DeviceTestGroup.Name)]
public sealed class Direct3D12RuntimeTests
{
    /// <summary>The process draws with the file beside the program; a second call leaves a live device alone.</summary>
    [Fact]
    public void TheShippedRuntimeServesTheProcess()
    {
        Assert.SkipUnless(OperatingSystem.IsWindows(), "Direct3D 12 requires Windows.");
        Assert.SkipWhen(OperatingSystem.IsWindows() && !OperatingSystem.IsWindowsVersionAtLeast(10, 0, 19045, 3393),
            "This Windows cannot load a shipped Direct3D 12 runtime.");
        using var factory = DXGI.CreateDXGIFactory2<IDXGIFactory4>(false);
        using var adapter = factory.EnumWarpAdapter<IDXGIAdapter1>();
        D3D12.D3D12CreateDevice(adapter, FeatureLevel.Level_12_1, out ID3D12Device? device).CheckError();
        using (device)
        {
            Assert.Null(Direct3D12Runtime.WindowsRuntimeReason);
            using var process = Process.GetCurrentProcess();
            var loaded = Assert.Single(process.Modules.Cast<ProcessModule>(), static module =>
                module.ModuleName.Equals("D3D12Core.dll", StringComparison.OrdinalIgnoreCase));
            Assert.Equal(Path.Combine(AppContext.BaseDirectory, Direct3D12Runtime.FolderName, "D3D12Core.dll"),
                loaded.FileName, ignoreCase: true);

            Assert.Null(Direct3D12Runtime.Apply(Path.Combine(AppContext.BaseDirectory, Direct3D12Runtime.FolderName)));
            Assert.True(device!.DeviceRemovedReason.Success);
            Assert.True(Direct3D12Runtime.RunsRequiredShaderModel(device),
                $"highest shader model {Direct3D12Runtime.GetHighestShaderModel(device)}");
        }
    }

    /// <summary>Without the file the process keeps Windows' own runtime and says why.</summary>
    [Fact]
    public void AMissingFileKeepsWindowsOwnRuntime()
    {
        var folder = Path.Combine(AppContext.BaseDirectory, "no-such-folder");

        Assert.Contains(folder, Direct3D12Runtime.Apply(folder), StringComparison.Ordinal);
    }

    /// <summary>The sentence names the minimum Windows 10 and the version found; the build tells 10 from 11.</summary>
    /// <param name="build">The Windows build.</param>
    /// <param name="revision">Its update revision.</param>
    /// <param name="displayVersion">Windows' name of the version.</param>
    /// <param name="detected">The version as the sentence ends.</param>
    [Theory]
    [InlineData(19044, 1288, "21H2", "Windows 10 21H2 (build 19044.1288)")]
    [InlineData(26100, 4652, "24H2", "Windows 11 24H2 (build 26100.4652)")]
    [InlineData(17763, 0, null, "Windows 10 (build 17763.0)")]
    public void TheUnsupportedMessageNamesTheVersions(int build, int revision, string? displayVersion, string detected)
    {
        Assert.Equal(
            "Support for Shader Model 6.6 is required. If you are using Windows 10, please ensure you are using at " +
            "least 22H2 (build 19045.3393). Detected: " + detected,
            Direct3D12Runtime.FormatUnsupportedMessage(build, revision, displayVersion));
    }

    /// <summary>The property reads this PC's own version.</summary>
    [Fact]
    public void TheUnsupportedMessageReadsThisPc()
    {
        Assert.SkipUnless(OperatingSystem.IsWindows(), "The message reads the Windows registry.");
        if (OperatingSystem.IsWindows())
        {
            Assert.Contains($"(build {Environment.OSVersion.Version.Build}.", Direct3D12Runtime.UnsupportedMessage,
                StringComparison.Ordinal);
        }
    }
}
