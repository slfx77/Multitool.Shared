namespace Slfx77.Multitool.DevTools;

/// <summary>Discovers managed source without walking corpora, generated output, or imported trees.</summary>
internal static class SourceDiscovery
{
    private static readonly HashSet<string> IgnoredDirectories = new(StringComparer.OrdinalIgnoreCase)
    {
        ".git", ".vs", ".worktrees", "bin", "obj", "node_modules", "packages", "Sample", "Samples",
        "TestOutput", "TestResults", "output", "publish", "vendor", "third_party", "third-party", "native"
    };

    /// <summary>Returns sorted project paths within explicitly selected, contained source roots.</summary>
    public static IReadOnlyList<string> Projects(string root, SourcePolicy policy, List<ExcludedSource> exclusions,
        HashSet<string>? sourceFiles = null)
    {
        if (policy.SchemaVersion != 1 || policy.SourceRoots.Length == 0)
        {
            throw new InvalidDataException("Source policy requires schemaVersion 1 and at least one source root.");
        }

        foreach (var exclusion in policy.Exclusions)
        {
            ContainedPath(root, exclusion.Path);
            if (string.IsNullOrWhiteSpace(exclusion.Reason) || string.IsNullOrWhiteSpace(exclusion.Kind))
            {
                throw new InvalidDataException("Each source exclusion requires a kind and reason.");
            }
        }

        var result = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var relative in policy.SourceRoots)
        {
            var path = ContainedPath(root, relative);
            if (Directory.Exists(path))
            {
                Walk(root, path, policy, exclusions, result, sourceFiles);
            }
        }

        return result.Order(StringComparer.Ordinal).ToArray();
    }

    /// <summary>Resolves a repository-relative path and rejects paths escaping the selected repository.</summary>
    public static string ContainedPath(string root, string relative)
    {
        if (Path.IsPathRooted(relative))
        {
            throw new InvalidDataException($"Expected a repository-relative path: {relative}");
        }

        var fullRoot = Path.GetFullPath(root);
        var fullPath = Path.GetFullPath(Path.Combine(fullRoot, relative));
        var comparison = OperatingSystem.IsWindows() ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal;
        if (fullPath != fullRoot && !fullPath.StartsWith(fullRoot.TrimEnd(Path.DirectorySeparatorChar)
                                                         + Path.DirectorySeparatorChar, comparison))
        {
            throw new InvalidDataException($"Path escapes repository: {relative}");
        }

        return fullPath;
    }

    /// <summary>Finds a reviewed explicit exclusion covering one repository-relative path.</summary>
    public static SourceExclusion? Exclusion(string relative, SourcePolicy policy)
    {
        var normalized = Normalize(relative).TrimEnd('/');
        return policy.Exclusions.FirstOrDefault(item =>
        {
            var prefix = Normalize(item.Path).TrimEnd('/');
            return normalized.Equals(prefix, StringComparison.OrdinalIgnoreCase)
                   || normalized.StartsWith(prefix + "/", StringComparison.OrdinalIgnoreCase);
        });
    }

    /// <summary>Normalizes report paths without changing source-file contents.</summary>
    public static string Normalize(string value)
    {
        return value.Replace('\\', '/');
    }

    /// <summary>Walks source directories without following filesystem links.</summary>
    private static void Walk(string root, string directory, SourcePolicy policy,
        List<ExcludedSource> exclusions, HashSet<string> projects, HashSet<string>? sourceFiles)
    {
        var relative = Normalize(Path.GetRelativePath(root, directory));
        var explicitExclusion = Exclusion(relative, policy);
        if (explicitExclusion is not null)
        {
            exclusions.Add(new ExcludedSource(relative, explicitExclusion.Kind, explicitExclusion.Reason));
            return;
        }

        if (IgnoredDirectories.Contains(Path.GetFileName(directory)))
        {
            exclusions.Add(new ExcludedSource(relative, "excluded-directory",
                "Generated output, corpus, native, or vendor boundary."));
            return;
        }

        if ((File.GetAttributes(directory) & FileAttributes.ReparsePoint) != 0)
        {
            exclusions.Add(new ExcludedSource(relative, "filesystem-link",
                "Source discovery does not follow filesystem links."));
            return;
        }

        foreach (var project in Directory.EnumerateFiles(directory, "*.csproj").Order(StringComparer.Ordinal))
        {
            var projectRelative = Normalize(Path.GetRelativePath(root, project));
            var excludedProject = Exclusion(projectRelative, policy);
            if (excludedProject is null)
            {
                projects.Add(project);
            }
            else
            {
                exclusions.Add(new ExcludedSource(projectRelative, excludedProject.Kind, excludedProject.Reason));
            }
        }

        if (sourceFiles is not null)
        {
            foreach (var source in Directory.EnumerateFiles(directory, "*.cs"))
            {
                sourceFiles.Add(Path.GetFullPath(source));
            }
        }

        foreach (var child in Directory.EnumerateDirectories(directory).Order(StringComparer.Ordinal))
        {
            Walk(root, child, policy, exclusions, projects, sourceFiles);
        }
    }
}
