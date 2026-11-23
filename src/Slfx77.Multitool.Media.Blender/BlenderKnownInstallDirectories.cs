// SPDX-License-Identifier: 0BSD

namespace Slfx77.Multitool.Media.Blender;

/// <summary>Enumerates the platform's conventional Blender installation directories as concrete fully qualified paths.</summary>
/// <remarks>
///     The locator expands no globs and skips a directory without an executable with evidence, so a leftover
///     version data folder is never misreported as an installation. No application-local bundled directory is added.
/// </remarks>
public static class BlenderKnownInstallDirectories
{
    /// <summary>The largest list the locator accepts.</summary>
    public const int MaximumDirectories = 256;

    /// <summary>Lists candidate installation directories for the current platform in a deterministic order.</summary>
    /// <returns>Fully qualified directories, newest versioned installation first, bounded to 256 entries.</returns>
    /// <remarks>
    ///     Windows: every <c>Blender*</c> subdirectory of <c>%ProgramFiles%\Blender Foundation</c> and
    ///     <c>%LocalAppData%\Programs\Blender Foundation</c> ordered by parsed version descending, then the Steam
    ///     <c>steamapps\common\Blender</c> directory. macOS: the application bundle's <c>Contents/MacOS</c>.
    ///     Other platforms: <c>/usr/bin</c>, <c>/usr/local/bin</c> and <c>/snap/bin</c>.
    /// </remarks>
    public static IReadOnlyList<string> Enumerate()
    {
        var result = new List<string>();
        if (OperatingSystem.IsWindows())
        {
            AddVersionedInstalls(result, Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles));
            var local = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
            if (!string.IsNullOrEmpty(local))
            {
                AddVersionedInstalls(result, Path.Combine(local, "Programs"));
            }

            var programFilesX86 = Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86);
            if (!string.IsNullOrEmpty(programFilesX86))
            {
                Add(result, Path.Combine(programFilesX86, "Steam", "steamapps", "common", "Blender"));
            }
        }
        else if (OperatingSystem.IsMacOS())
        {
            Add(result, "/Applications/Blender.app/Contents/MacOS");
        }
        else
        {
            Add(result, "/usr/bin");
            Add(result, "/usr/local/bin");
            Add(result, "/snap/bin");
        }

        return result.AsReadOnly();
    }

    /// <summary>Adds every <c>Blender*</c> directory under a <c>Blender Foundation</c> root, newest parsed version first.</summary>
    /// <param name="result">The bounded output list.</param>
    /// <param name="root">The parent of the <c>Blender Foundation</c> directory, or empty when unavailable.</param>
    private static void AddVersionedInstalls(List<string> result, string root)
    {
        if (string.IsNullOrEmpty(root))
        {
            return;
        }

        var foundation = Path.Combine(root, "Blender Foundation");
        string[] directories;
        try
        {
            if (!Directory.Exists(foundation))
            {
                return;
            }

            directories = Directory.GetDirectories(foundation, "Blender*");
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException)
        {
            return;
        }

        var ordered = directories
            .Select(directory => (Directory: directory, Version: ParseSuffix(directory)))
            .OrderByDescending(entry => entry.Version)
            .ThenBy(entry => entry.Directory, StringComparer.Ordinal);
        foreach (var entry in ordered)
        {
            Add(result, entry.Directory);
        }
    }

    /// <summary>Parses the version that follows the <c>Blender</c> prefix, treating unparsable names as version zero.</summary>
    /// <param name="directory">A <c>Blender*</c> directory path.</param>
    /// <returns>The parsed version, or 0.0 when the suffix is not a version.</returns>
    private static Version ParseSuffix(string directory)
    {
        var suffix = Path.GetFileName(directory)["Blender".Length..].Trim();
        return Version.TryParse(suffix, out var version) ? version : new Version(0, 0);
    }

    /// <summary>Appends one fully qualified directory while the bound allows.</summary>
    /// <param name="result">The bounded output list.</param>
    /// <param name="directory">A candidate directory.</param>
    private static void Add(List<string> result, string directory)
    {
        if (result.Count >= MaximumDirectories || !Path.IsPathFullyQualified(directory))
        {
            return;
        }

        result.Add(directory);
    }
}
