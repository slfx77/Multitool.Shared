using Slfx77.Multitool.Core.Assets;

namespace Slfx77.Multitool.Core.Models.Export;

/// <summary>Applies the model program's lexical output identity and explicit filename validation.</summary>
/// <remarks>Full-path normalization does not resolve links or prove physical-file identity.</remarks>
public static class ModelPathPolicy
{
    /// <summary>Compares output paths without case on Windows and macOS, and ordinally on other platforms.</summary>
    public static StringComparer Comparer => OperatingSystem.IsWindows() || OperatingSystem.IsMacOS()
        ? StringComparer.OrdinalIgnoreCase
        : StringComparer.Ordinal;

    /// <summary>Normalizes a caller path once, rejecting empty or unbounded path text.</summary>
    /// <param name="path">A relative or absolute filesystem path.</param>
    /// <returns>The full path, with redundant trailing separators removed except on filesystem roots.</returns>
    public static string NormalizeAbsolute(string path)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(path);
        if (path.Length > 32768)
        {
            throw new ArgumentException("The filesystem path exceeds the model path budget.", nameof(path));
        }

        var full = Path.TrimEndingDirectorySeparator(Path.GetFullPath(path));
        if (full.Length > 32768)
        {
            throw new ArgumentException("The normalized filesystem path exceeds the model path budget.", nameof(path));
        }

        if (OperatingSystem.IsWindows())
        {
            var root = Path.GetPathRoot(full)!;
            if (full.Length > root.Length)
            {
                RequireSafeRelative(full[root.Length..]);
            }
        }

        return full;
    }

    /// <summary>Validates virtual paths as destination names without silently sanitizing their segments.</summary>
    /// <param name="path">The relative path declared by an input adapter.</param>
    /// <returns>A nonempty normalized slash-separated relative path.</returns>
    internal static string RequireSafeRelative(string path)
    {
        ArgumentNullException.ThrowIfNull(path);
        if (path.Length > 32768)
        {
            throw new ArgumentException("The relative model path exceeds its budget.", nameof(path));
        }

        var relative = AssetPath.Normalize(path);
        if (relative.Length == 0)
        {
            throw new ArgumentException("A model output needs a filename.", nameof(path));
        }

        foreach (var segment in relative.Split('/'))
        {
            if (segment.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0)
            {
                throw new ArgumentException("A model output contains an invalid filename: " + segment, nameof(path));
            }

            if (OperatingSystem.IsWindows() &&
                (segment.EndsWith(' ') || segment.EndsWith('.') || IsWindowsDevice(segment)))
            {
                throw new ArgumentException(
                    "A model output contains an aliased or reserved Windows filename: " + segment, nameof(path));
            }
        }

        return relative;
    }

    /// <summary>Tests a normalized physical path against a separator-aware directory boundary.</summary>
    /// <param name="candidate">A full file or directory path.</param>
    /// <param name="directory">A normalized full directory path.</param>
    /// <returns>Whether the path equals the directory or is its descendant under output-path identity.</returns>
    internal static bool IsWithin(string candidate, string directory)
    {
        if (Comparer.Equals(candidate, directory))
        {
            return true;
        }

        var prefix = Path.EndsInDirectorySeparator(directory) ? directory : directory + Path.DirectorySeparatorChar;
        var comparison = Comparer == StringComparer.OrdinalIgnoreCase
            ? StringComparison.OrdinalIgnoreCase
            : StringComparison.Ordinal;
        return candidate.StartsWith(prefix, comparison);
    }

    /// <summary>Finds a strict descendant using a prefix lower bound without scanning the complete path set.</summary>
    /// <param name="path">The normalized candidate file or directory.</param>
    /// <param name="orderedPaths">Normalized paths sorted by the shared platform comparer.</param>
    /// <returns>Whether a protected path requires the candidate to be a directory.</returns>
    internal static bool HasSortedDescendant(string path, string[] orderedPaths)
    {
        var prefix = Path.EndsInDirectorySeparator(path) ? path : path + Path.DirectorySeparatorChar;
        var index = Array.BinarySearch(orderedPaths, prefix, Comparer);
        if (index < 0)
        {
            index = ~index;
        }

        return index < orderedPaths.Length && !Comparer.Equals(orderedPaths[index], path) &&
               IsWithin(orderedPaths[index], path);
    }

    /// <summary>Recognizes Windows device basenames even when a filename extension is present.</summary>
    /// <param name="segment">A single filename segment.</param>
    /// <returns>Whether Win32 would interpret the name as a device alias.</returns>
    private static bool IsWindowsDevice(string segment)
    {
        var stem = segment.Split('.')[0].ToUpperInvariant();
        if (stem is "CON" or "PRN" or "AUX" or "NUL" or "CONIN$" or "CONOUT$")
        {
            return true;
        }

        return stem.Length == 4 && (stem.StartsWith("COM", StringComparison.Ordinal) ||
                                    stem.StartsWith("LPT", StringComparison.Ordinal)) &&
               stem[3] is >= '1' and <= '9' or '\u00B9' or '\u00B2' or '\u00B3';
    }
}
