namespace Slfx77.Multitool.DevTools;

/// <summary>
///     Admits only explicit contained source projects without widening authored discovery or following filesystem
///     links.
/// </summary>
internal static class SemanticReferenceProjects
{
    /// <summary>Validates all requested project identities before any MSBuild evaluation begins.</summary>
    /// <param name="root">Absolute selected repository root.</param>
    /// <param name="requested">Repository-relative project files; an empty array preserves ordinary discovery.</param>
    /// <param name="authored">Already discovered projects whose bodies belong to the authored inventory.</param>
    /// <returns>Unique absolute semantic-only project paths in deterministic order.</returns>
    internal static IReadOnlyList<string> Select(string root, string[] requested, IReadOnlyList<string> authored)
    {
        if (requested is null)
        {
            throw new InvalidDataException(
                "SemanticReferenceProjects must be an array of repository-relative project paths.");
        }

        var comparer = OperatingSystem.IsWindows() ? StringComparer.OrdinalIgnoreCase : StringComparer.Ordinal;
        var authoredPaths = authored.ToHashSet(comparer);
        var selected = new HashSet<string>(comparer);
        foreach (var relative in requested)
        {
            var path = RequireContainedFile(root, relative);
            if (!Path.GetExtension(path).Equals(".csproj", StringComparison.OrdinalIgnoreCase))
            {
                throw new InvalidDataException($"Semantic reference must name a .csproj file: {relative}");
            }

            if (authoredPaths.Contains(path))
            {
                throw new InvalidDataException($"Project cannot be both authored and semantic-only: {relative}");
            }

            if (!selected.Add(path))
            {
                throw new InvalidDataException($"Duplicate semantic reference project: {relative}");
            }
        }

        return selected.Order(StringComparer.Ordinal).ToArray();
    }

    /// <summary>Requires an existing repository-contained file with no link in its path inside the repository.</summary>
    /// <param name="root">Absolute selected repository root.</param>
    /// <param name="relative">Repository-relative project or evaluated Compile input.</param>
    /// <returns>The normalized absolute file path, without reading its contents.</returns>
    internal static string RequireContainedFile(string root, string relative)
    {
        root = Path.TrimEndingDirectorySeparator(Path.GetFullPath(root));
        if (string.IsNullOrWhiteSpace(relative) || (relative.Length > 1 && relative[1] == ':'))
        {
            throw new InvalidDataException($"Expected a nonempty repository-relative semantic input: {relative}");
        }

        var path = SourceDiscovery.ContainedPath(root, SourceDiscovery.Normalize(relative));
        if (!File.Exists(path))
        {
            throw new InvalidDataException($"Semantic source input is missing or is not a file: {relative}");
        }

        var comparison = OperatingSystem.IsWindows() ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal;
        for (var current = path; !current.Equals(root, comparison); current = Path.GetDirectoryName(current)!)
        {
            if ((File.GetAttributes(current) & FileAttributes.ReparsePoint) != 0)
            {
                throw new InvalidDataException($"Semantic source input cannot follow a filesystem link: {relative}");
            }
        }

        return path;
    }
}
