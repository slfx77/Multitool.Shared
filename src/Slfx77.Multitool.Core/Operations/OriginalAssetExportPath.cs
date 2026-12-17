// SPDX-License-Identifier: 0BSD
// Adapted from AWE Multitool; see NOTICE.md for source provenance.

using Slfx77.Multitool.Core.Assets;

namespace Slfx77.Multitool.Core.Operations;

/// <summary>Resolves planned outputs and preserves portable no-overwrite checks from the cabinet exporter.</summary>
internal static class OriginalAssetExportPath
{
    /// <summary>Resolves a relative plan beneath its output root without sanitizing or choosing new names.</summary>
    /// <param name="outputRoot">The caller-selected root directory.</param>
    /// <param name="relativePath">The adapter's safe, already planned relative path.</param>
    /// <returns>The absolute root, normalized relative path and absolute destination.</returns>
    /// <exception cref="ArgumentException">The plan is empty, rooted or contains traversal.</exception>
    /// <exception cref="InvalidDataException">The resolved destination escapes the root.</exception>
    internal static (string Root, string Relative, string Destination) Resolve(string outputRoot, string relativePath)
    {
        ArgumentException.ThrowIfNullOrEmpty(outputRoot);
        ArgumentException.ThrowIfNullOrEmpty(relativePath);
        var relative = AssetPath.Normalize(relativePath);
        if (relative.Length == 0)
        {
            throw new ArgumentException("An export needs a relative filename.", nameof(relativePath));
        }

        var root = Path.GetFullPath(outputRoot);
        var destination = Path.GetFullPath(Path.Combine(root, relative.Replace('/', Path.DirectorySeparatorChar)));
        var prefix = Path.EndsInDirectorySeparator(root) ? root : root + Path.DirectorySeparatorChar;
        var comparison = OperatingSystem.IsWindows() ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal;
        if (!destination.StartsWith(prefix, comparison))
        {
            throw new InvalidDataException(
                $"Entry '{relativePath}' resolves outside the output directory and was refused.");
        }

        return (root, relative, destination);
    }

    /// <summary>Creates descendant directories while refusing linked descendants and existing case aliases.</summary>
    /// <param name="root">The validated absolute output root.</param>
    /// <param name="directory">The validated absolute parent of the final file.</param>
    /// <exception cref="IOException">An output descendant is linked, case-aliased or outside the root.</exception>
    internal static void EnsureDirectory(string root, string directory)
    {
        Directory.CreateDirectory(root);
        var relative = Path.GetRelativePath(root, directory);
        var current = root;
        foreach (var segment in relative.Split(Path.DirectorySeparatorChar, StringSplitOptions.RemoveEmptyEntries))
        {
            if (segment == ".")
            {
                continue;
            }

            if (segment == "..")
            {
                throw new IOException("Archive export directory escaped the output root.");
            }

            var aliases = Directory.EnumerateFileSystemEntries(current)
                .Where(path => StringComparer.OrdinalIgnoreCase.Equals(Path.GetFileName(path), segment)).ToArray();
            if (aliases.Any(path => !StringComparer.Ordinal.Equals(Path.GetFileName(path), segment)))
            {
                throw new IOException("Archive export directory has a case-equivalent existing path: " + segment);
            }

            current = Path.Combine(current, segment);
            if ((Directory.Exists(current) || File.Exists(current)) &&
                (File.GetAttributes(current) & FileAttributes.ReparsePoint) != 0)
            {
                throw new IOException("Archive export does not follow linked output descendants.");
            }

            Directory.CreateDirectory(current);
        }
    }

    /// <summary>Refuses existing files, directories and links under a portable case-insensitive filename identity.</summary>
    /// <param name="destination">The absolute file path whose parent already exists.</param>
    /// <exception cref="IOException">An existing entry aliases the planned file.</exception>
    internal static void RefuseExisting(string destination)
    {
        var name = Path.GetFileName(destination);
        if (Directory.EnumerateFileSystemEntries(Path.GetDirectoryName(destination)!)
            .Any(path => StringComparer.OrdinalIgnoreCase.Equals(Path.GetFileName(path), name)))
        {
            throw new IOException("Archive export destination already exists: " + destination);
        }
    }
}
