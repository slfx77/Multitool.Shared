namespace Slfx77.Multitool.Media.Blender.Tests;

/// <summary>Locates the Blender project's sources, the readback script and the copied notices for source-level checks.</summary>
internal static class BlendTestPaths
{
    /// <summary>
    ///     The build-output copy of NOTICE.md, produced by the csproj notice rule (plan §1.2, Media.Processing
    ///     precedent).
    /// </summary>
    internal static string OutputNotice => Path.Combine(AppContext.BaseDirectory, "notices",
        "Slfx77.Multitool.Media.Blender", "NOTICE.md");

    /// <summary>The build-output copy of the importer, resolved at run time as blender/import_model.py (plan §1.2).</summary>
    internal static string OutputImportScript => Path.Combine(AppContext.BaseDirectory, "blender", "import_model.py");

    /// <summary>Finds the deployed importer and every sibling implementation module, with source fallback.</summary>
    /// <returns>A deterministic complete source inventory, or an empty list when the importer is unavailable.</returns>
    internal static IReadOnlyList<string> ImporterSources()
    {
        var script = File.Exists(OutputImportScript)
            ? OutputImportScript
            : BlenderSourceDirectory() is { } source
                ? Path.Combine(source, "Python", "import_model.py")
                : null;
        if (script is null || !File.Exists(script))
        {
            return [];
        }

        var directory = Path.GetDirectoryName(script)!;
        var modules = Path.Combine(directory, "blender_import");
        return new[] { script }
            .Concat(Directory.EnumerateFiles(directory, "*.py", SearchOption.TopDirectoryOnly)
                .Where(file => !string.Equals(file, script, StringComparison.OrdinalIgnoreCase)))
            .Concat(Directory.Exists(modules)
                ? Directory.EnumerateFiles(modules, "*.py", SearchOption.TopDirectoryOnly)
                : [])
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .OrderBy(file => file, StringComparer.Ordinal)
            .ToList();
    }

    /// <summary>Finds the Shared repository root by walking up from the test output, then by environment variable.</summary>
    /// <returns>The root, or null when the sources are unavailable (tests then skip, never pass).</returns>
    internal static string? SharedRoot()
    {
        for (var directory = new DirectoryInfo(AppContext.BaseDirectory);
             directory is not null;
             directory = directory.Parent)
        {
            if (File.Exists(Path.Combine(directory.FullName, "src", "Slfx77.Multitool.Media.Blender",
                    "Slfx77.Multitool.Media.Blender.csproj")))
            {
                return directory.FullName;
            }
        }

        var configured = Environment.GetEnvironmentVariable("MULTITOOL_SHARED_ROOT");
        if (!string.IsNullOrWhiteSpace(configured) && Directory.Exists(configured))
        {
            return Path.GetFullPath(configured);
        }

        return null;
    }

    /// <summary>The Blender project's source directory, or null.</summary>
    internal static string? BlenderSourceDirectory()
    {
        return SharedRoot() is { } root ? Path.Combine(root, "src", "Slfx77.Multitool.Media.Blender") : null;
    }

    /// <summary>The readback script path, or null.</summary>
    internal static string? ReadbackScript()
    {
        return SharedRoot() is { } root ? Path.Combine(root, "tools", "blender", "readback.py") : null;
    }
}
