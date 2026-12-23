// SPDX-License-Identifier: 0BSD

using System.Globalization;
using System.Runtime.Versioning;
using Microsoft.Win32;
using SharpGen.Runtime;
using Vortice.Direct3D;
using Vortice.Direct3D12;

namespace Slfx77.Multitool.WinUI.Direct3D12.Shaders;

/// <summary>Puts the process on the Direct3D 12 runtime that the application ships, and checks its devices.</summary>
/// <remarks>
///     <para>
///         Shader model 6.6 needs a newer Direct3D 12 runtime than Windows 10 has. The build puts Microsoft's
///         redistributable one, <c>D3D12Core.dll</c>, into the folder <see cref="FolderName" /> beside the executable
///         (<c>build/Multitool.Direct3D12Runtime.targets</c>). <see cref="UseShipped" /> makes it the runtime of the
///         whole process, so every device, debug interface and root signature comes from the same version on every PC.
///         It needs neither Windows' developer mode nor exports of the executable.
///     </para>
///     <para>
///         Windows itself must know how to load such a runtime: Windows 10 learned that in version 22H2, build
///         19045.3393. On an older one, or without the file, the process keeps Windows' own runtime.
///         <see cref="RunsRequiredShaderModel" /> then decides, and <see cref="UnsupportedMessage" /> tells the user.
///     </para>
///     <para>Safe from any thread.</para>
/// </remarks>
public static class Direct3D12Runtime
{
    /// <summary>The folder beside the executable that holds the shipped runtime.</summary>
    public const string FolderName = "D3D12";

    /// <summary>The shipped runtime's version, as the redistributable package <c>1.621.0</c> numbers it.</summary>
    public const uint ShippedVersion = 621;

    /// <summary>The shader model that every ported program targets.</summary>
    public const ShaderModel RequiredShaderModel = ShaderModel.Model6_6;

    private static readonly Guid SdkConfiguration = new("7cda6aca-a03e-49c8-9458-0334d20e07ce");

    private static int _used;

    /// <summary>Gets why the process kept Windows' own runtime, or null when the shipped one serves it.</summary>
    /// <remarks>Also null before <see cref="UseShipped" /> ran.</remarks>
    public static string? WindowsRuntimeReason { get; private set; }

    /// <summary>
    ///     Gets the sentence that a view shows instead of its picture when no device runs
    ///     <see cref="RequiredShaderModel" />; it names this PC's Windows version.
    /// </summary>
    [SupportedOSPlatform("windows")]
    public static string UnsupportedMessage
    {
        get
        {
            using var version = Registry.LocalMachine.OpenSubKey(@"SOFTWARE\Microsoft\Windows NT\CurrentVersion");
            return FormatUnsupportedMessage(Environment.OSVersion.Version.Build, version?.GetValue("UBR") as int? ?? 0,
                version?.GetValue("DisplayVersion") as string);
        }
    }

    /// <summary>Makes the shipped runtime the process's Direct3D 12 runtime.</summary>
    /// <remarks>
    ///     Call it before the process creates its first Direct3D 12 device: with a live device of Windows' own runtime
    ///     the call changes nothing. Later calls do nothing. Two threads that call it first at the same time both apply
    ///     the same runtime, which Direct3D accepts, so neither waits for the other.
    /// </remarks>
    public static void UseShipped()
    {
        if (Volatile.Read(ref _used) != 0 || !OperatingSystem.IsWindows())
        {
            return;
        }

        WindowsRuntimeReason = Apply(Path.Combine(AppContext.BaseDirectory, FolderName));
        Volatile.Write(ref _used, 1);
    }

    /// <summary>Reads the highest shader model that a device runs.</summary>
    /// <param name="device">The device.</param>
    /// <returns>The model, or 5.1 when the runtime knows none of the 6.x models.</returns>
    /// <exception cref="ArgumentNullException">The device is null.</exception>
    public static ShaderModel GetHighestShaderModel(ID3D12Device device)
    {
        ArgumentNullException.ThrowIfNull(device);

        // A runtime rejects a model it does not know instead of answering with the highest it does, so ask downward.
        for (var asked = ShaderModel.Model6_9; asked >= ShaderModel.Model6_0; asked--)
        {
            var data = new FeatureDataShaderModel { HighestShaderModel = asked };
            if (device.CheckFeatureSupport(Feature.ShaderModel, ref data))
            {
                return data.HighestShaderModel;
            }
        }

        return ShaderModel.Model5_1;
    }

    /// <summary>Tells whether a device runs <see cref="RequiredShaderModel" />.</summary>
    /// <param name="device">The device.</param>
    /// <returns>True when the applications can draw with it.</returns>
    /// <exception cref="ArgumentNullException">The device is null.</exception>
    public static bool RunsRequiredShaderModel(ID3D12Device device)
    {
        return GetHighestShaderModel(device) >= RequiredShaderModel;
    }

    /// <summary>Writes the sentence for one Windows version.</summary>
    /// <param name="build">The build, such as 19044; 22000 and later are Windows 11.</param>
    /// <param name="revision">The update revision, such as 1288.</param>
    /// <param name="displayVersion">Windows' name of the version, such as 21H2, or null when it states none.</param>
    /// <returns>The sentence.</returns>
    internal static string FormatUnsupportedMessage(int build, int revision, string? displayVersion)
    {
        var name = build >= 22000 ? "Windows 11" : "Windows 10";
        var version = string.IsNullOrWhiteSpace(displayVersion) ? string.Empty : $" {displayVersion}";
        return "Support for Shader Model 6.6 is required. If you are using Windows 10, please ensure you are using " +
               "at least 22H2 (build 19045.3393). Detected: " + name + version +
               string.Create(CultureInfo.InvariantCulture, $" (build {build}.{revision})");
    }

    /// <summary>Applies the runtime of a folder to the process.</summary>
    /// <param name="folder">The folder that holds <c>D3D12Core.dll</c>.</param>
    /// <returns>Null when it serves the process, otherwise the reason why Windows' own runtime stays.</returns>
    internal static string? Apply(string folder)
    {
        if (!File.Exists(Path.Combine(folder, "D3D12Core.dll")))
        {
            return $"'{folder}' holds no D3D12Core.dll";
        }

        try
        {
            using var configuration = D3D12.D3D12GetInterface<ID3D12SDKConfiguration1>(SdkConfiguration);
            using var factory = configuration.CreateDeviceFactory(ShippedVersion,
                folder + Path.DirectorySeparatorChar);
            factory.ApplyToGlobalState();
            return null;
        }
        catch (Exception exception) when (exception is SharpGenException or EntryPointNotFoundException)
        {
            return exception.Message.ReplaceLineEndings(" ").Trim();
        }
    }
}
