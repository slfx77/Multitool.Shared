using System.Runtime.InteropServices;

namespace Slfx77.Multitool.Media.Validation;

/// <summary>Maps the running operating system and process architecture to a pinned payload identifier.</summary>
/// <remarks>
///     Built from the operating system and <see cref="RuntimeInformation.ProcessArchitecture" />, never from
///     RuntimeInformation.RuntimeIdentifier, which describes the build rather than where a payload can run. Upstream
///     ships x64 builds only: Windows and macOS arm64 run them through emulation; Linux arm64 cannot.
/// </remarks>
internal static class GltfValidatorRuntime
{
    /// <summary>The operating system name used by <see cref="GetRuntimeIdentifier" /> for Windows.</summary>
    internal const string Windows = "windows";

    /// <summary>The operating system name used by <see cref="GetRuntimeIdentifier" /> for Linux.</summary>
    internal const string Linux = "linux";

    /// <summary>The operating system name used by <see cref="GetRuntimeIdentifier" /> for macOS.</summary>
    internal const string MacOS = "macos";

    /// <summary>The payload identifier for this process, or null when no pinned payload runs here.</summary>
    internal static string? CurrentRuntimeIdentifier =>
        GetRuntimeIdentifier(CurrentOperatingSystem, RuntimeInformation.ProcessArchitecture);

    /// <summary>A short description of this operating system and process architecture for diagnostics.</summary>
    internal static string Description =>
        $"{RuntimeInformation.OSDescription} {RuntimeInformation.ProcessArchitecture}";

    /// <summary>The name of the running operating system as accepted by <see cref="GetRuntimeIdentifier" />.</summary>
    private static string CurrentOperatingSystem =>
        OperatingSystem.IsWindows() ? Windows
        : OperatingSystem.IsLinux() ? Linux
        : OperatingSystem.IsMacOS() ? MacOS
        : "other";

    /// <summary>Applies the pinned payload table.</summary>
    /// <param name="operatingSystem">
    ///     <see cref="Windows" />, <see cref="Linux" />, <see cref="MacOS" /> or any other
    ///     name for an unsupported system.
    /// </param>
    /// <param name="architecture">The process architecture.</param>
    /// <returns>win-x64 for Windows x64 or arm64, linux-x64 for Linux x64, osx-x64 for macOS x64 or arm64, else null.</returns>
    internal static string? GetRuntimeIdentifier(string operatingSystem, Architecture architecture)
    {
        return operatingSystem switch
        {
            Windows when architecture is Architecture.X64 or Architecture.Arm64 => "win-x64",
            Linux when architecture is Architecture.X64 => "linux-x64",
            MacOS when architecture is Architecture.X64 or Architecture.Arm64 => "osx-x64",
            _ => null
        };
    }
}
