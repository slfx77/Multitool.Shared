namespace Slfx77.Multitool.Core.Assets;

/// <summary>Normalizes relative virtual paths without depending on the host operating system.</summary>
public static class AssetPath
{
    /// <summary>Returns a slash-separated relative path without empty or dot segments.</summary>
    /// <param name="path">A virtual path within one source.</param>
    /// <returns>The normalized relative path.</returns>
    /// <exception cref="ArgumentException">The path is rooted or contains traversal or a null character.</exception>
    public static string Normalize(string path)
    {
        ArgumentNullException.ThrowIfNull(path);
        var normalized = path.Replace('\\', '/');
        if (normalized.StartsWith('/') || normalized.Contains('\0') ||
            (normalized.Length >= 2 && char.IsAsciiLetter(normalized[0]) && normalized[1] == ':'))
        {
            throw new ArgumentException("Asset paths must be relative to their source.", nameof(path));
        }

        var canonical = true;
        var segmentStart = 0;
        for (var index = 0; index <= normalized.Length; index++)
        {
            if (index < normalized.Length && normalized[index] != '/')
            {
                continue;
            }

            var length = index - segmentStart;
            if (length == 2 && normalized[segmentStart] == '.' && normalized[segmentStart + 1] == '.')
            {
                throw new ArgumentException("Asset paths cannot traverse outside their source.", nameof(path));
            }

            if (length == 0 || (length == 1 && normalized[segmentStart] == '.'))
            {
                canonical = false;
            }

            segmentStart = index + 1;
        }

        if (canonical || normalized.Length == 0)
        {
            return normalized;
        }

        var segments = normalized.Split('/', StringSplitOptions.RemoveEmptyEntries);
        var result = string.Join('/', segments.Where(static segment => segment != "."));
        if (result.Length >= 2 && char.IsAsciiLetter(result[0]) && result[1] == ':')
        {
            throw new ArgumentException("Asset paths must be relative to their source.", nameof(path));
        }

        return result;
    }

    /// <summary>Tests a path against a directory boundary, including the directory itself.</summary>
    /// <param name="path">A normalized asset path.</param>
    /// <param name="directory">A normalized directory path, or empty for the root.</param>
    /// <param name="comparer">The source's path comparer.</param>
    /// <returns>Whether the path is within the directory.</returns>
    public static bool IsWithin(string path, string directory, StringComparer comparer)
    {
        ArgumentNullException.ThrowIfNull(path);
        ArgumentNullException.ThrowIfNull(directory);
        ArgumentNullException.ThrowIfNull(comparer);
        if (directory.Length == 0 || comparer.Equals(path, directory))
        {
            return true;
        }

        if (ReferenceEquals(comparer, StringComparer.Ordinal) ||
            ReferenceEquals(comparer, StringComparer.OrdinalIgnoreCase))
        {
            var comparison = ReferenceEquals(comparer, StringComparer.Ordinal)
                ? StringComparison.Ordinal
                : StringComparison.OrdinalIgnoreCase;
            return path.Length > directory.Length && path[directory.Length] == '/' &&
                   path.AsSpan(0, directory.Length).Equals(directory, comparison);
        }

        // Linguistic and custom comparers can equate different-length spellings.
        // Compare complete ancestors at their actual separators, including the root.
        var current = path;
        while (current.Length > 0)
        {
            var separator = current.LastIndexOf('/');
            current = separator >= 0 ? current[..separator] : string.Empty;
            if (comparer.Equals(current, directory))
            {
                return true;
            }
        }

        return false;
    }
}
