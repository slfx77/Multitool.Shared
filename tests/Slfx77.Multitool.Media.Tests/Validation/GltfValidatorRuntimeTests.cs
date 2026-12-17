using System.Runtime.InteropServices;
using Slfx77.Multitool.Media.Validation;
using Xunit;

namespace Slfx77.Multitool.Media.Tests.Validation;

/// <summary>Pins the payload table built from the operating system and the process architecture.</summary>
public sealed class GltfValidatorRuntimeTests
{
    /// <summary>Upstream ships x64 only: Windows and macOS arm64 use it through emulation, Linux arm64 cannot.</summary>
    /// <param name="operatingSystem">The operating system name.</param>
    /// <param name="architecture">The process architecture.</param>
    /// <param name="expected">The expected payload identifier, or null when none runs.</param>
    [Theory]
    [InlineData("windows", Architecture.X64, "win-x64")]
    [InlineData("windows", Architecture.Arm64, "win-x64")]
    [InlineData("windows", Architecture.X86, null)]
    [InlineData("linux", Architecture.X64, "linux-x64")]
    [InlineData("linux", Architecture.Arm64, null)]
    [InlineData("macos", Architecture.X64, "osx-x64")]
    [InlineData("macos", Architecture.Arm64, "osx-x64")]
    [InlineData("freebsd", Architecture.X64, null)]
    public void PayloadTableFollowsTheProcessArchitecture(string operatingSystem, Architecture architecture,
        string? expected)
    {
        Assert.Equal(expected, GltfValidatorRuntime.GetRuntimeIdentifier(operatingSystem, architecture));
    }

    /// <summary>The current identifier comes from this process, never from the build's runtime identifier.</summary>
    [Fact]
    public void CurrentIdentifierMatchesThisProcess()
    {
        var expected = (OperatingSystem.IsWindows(), OperatingSystem.IsLinux(), OperatingSystem.IsMacOS(),
                RuntimeInformation.ProcessArchitecture) switch
            {
                (true, _, _, Architecture.X64 or Architecture.Arm64) => "win-x64",
                (_, true, _, Architecture.X64) => "linux-x64",
                (_, _, true, Architecture.X64 or Architecture.Arm64) => "osx-x64",
                _ => null
            };
        Assert.Equal(expected, GltfValidatorRuntime.CurrentRuntimeIdentifier);
    }
}
