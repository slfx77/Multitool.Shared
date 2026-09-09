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

        var segments = normalized.Split('/', StringSplitOptions.RemoveEmptyEntries);
        if (segments.Contains("..", StringComparer.Ordinal))
        {
            throw new ArgumentException("Asset paths cannot traverse outside their source.", nameof(path));
        }

        return string.Join('/', segments.Where(static segment => segment != "."));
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
        return directory.Length == 0 || comparer.Equals(path, directory) ||
               (path.Length > directory.Length && path[directory.Length] == '/' &&
                comparer.Equals(path[..directory.Length], directory));
    }
}
