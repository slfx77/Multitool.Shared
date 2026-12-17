// SPDX-License-Identifier: 0BSD

using Slfx77.Multitool.Media.Processing.Tools;

namespace Slfx77.Multitool.Media.Blender;

/// <summary>Describes the Blender executable for the shared external-tool locator.</summary>
/// <remarks>
///     Executable names are plain file names: <c>blender.exe</c> on Windows, <c>blender</c> on Linux and
///     <c>Blender</c> inside a macOS application bundle's <c>Contents/MacOS</c>. The version is read from the PE
///     resource on Windows and from the single numeric directory beside the executable elsewhere, never by launching it.
/// </remarks>
public static class BlenderToolDescriptor
{
    /// <summary>The shared settings key for the saved Blender path.</summary>
    public const string ToolId = "blender";

    /// <summary>The name used in diagnostics.</summary>
    public const string DisplayName = "Blender";

    private static readonly ExternalToolDescriptor Template =
        new(ToolId, DisplayName, ["blender.exe", "blender", "Blender"])
        {
            AllowDirectoryPath = true,
            MinimumVersion = new Version(5, 0),
            VersionReaderProfile = ExternalToolVersionReaderProfile.FileVersionOrAdjacentVersionDirectory
        };

    /// <summary>The minimum accepted metadata version; the import script enforces the same minimum at run time.</summary>
    public static Version MinimumVersion => Template.MinimumVersion!;

    /// <summary>Creates the descriptor with the known installation directories enumerated now.</summary>
    /// <returns>A descriptor whose directory list reflects the current filesystem, bounded to 256 entries.</returns>
    /// <remarks>
    ///     The list is enumerated per call rather than cached in a static field so an installation added
    ///     while the application runs is found on the next preflight.
    /// </remarks>
    public static ExternalToolDescriptor Create()
    {
        return Template with { KnownInstallDirectories = BlenderKnownInstallDirectories.Enumerate() };
    }
}
