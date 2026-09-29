using Slfx77.Multitool.Core.Assets;
using Slfx77.Multitool.Core.Models.Sources;

namespace Slfx77.Multitool.Core.Models.Export;

/// <summary>
///     Supplies source ownership and explicit physical/logical path mapping without inferring paths from display
///     names.
/// </summary>
/// <remarks>The caller retains the existing source lease through planning and execution. Factories inspect no payload.</remarks>
public sealed class ModelInputItem
{
    /// <summary>Stores one validated input mapping. Only factories can create internally consistent mappings.</summary>
    private ModelInputItem(ModelSourceItem source, ModelInputOrigin origin, string physicalInputPath,
        string relativePath, string? inputDirectory, bool explicitlyNamed)
    {
        Source = source;
        Origin = origin;
        PhysicalInputPath = physicalInputPath;
        RelativePath = relativePath;
        InputDirectory = inputDirectory;
        ExplicitlyNamed = explicitlyNamed;
    }

    /// <summary>The exact borrowed occurrence and retained source; this item never disposes them.</summary>
    public ModelSourceItem Source { get; }

    /// <summary>The input's expansion category.</summary>
    public ModelInputOrigin Origin { get; }

    /// <summary>The actual loose input file or container path, normalized once for collision checks.</summary>
    public string PhysicalInputPath { get; }

    /// <summary>The original relative filename, including extension; container paths are not stripped to stems.</summary>
    public string RelativePath { get; }

    /// <summary>The directory expansion root, or null for named files and containers.</summary>
    public string? InputDirectory { get; }

    /// <summary>Whether an unsupported/non-model result is an explicitly requested input failure.</summary>
    public bool ExplicitlyNamed { get; }

    /// <summary>Maps a directly named loose file to its original basename.</summary>
    /// <param name="source">The exact already-retained input occurrence.</param>
    /// <param name="physicalFile">Its physical filesystem path; display names are never used as this identity.</param>
    /// <returns>A borrowed direct-file mapping.</returns>
    public static ModelInputItem File(ModelSourceItem source, string physicalFile)
    {
        ArgumentNullException.ThrowIfNull(source);
        var full = ModelPathPolicy.NormalizeAbsolute(physicalFile);
        var name = Path.GetFileName(full);
        if (name.Length == 0)
            throw new ArgumentException("A named model input requires a filename.", nameof(physicalFile));
        return new ModelInputItem(source, ModelInputOrigin.NamedFile, full, name, null, true);
    }

    /// <summary>Maps an adapter-expanded directory file while preserving its relative layout.</summary>
    /// <param name="source">The exact already-retained input occurrence.</param>
    /// <param name="physicalDirectory">The physical directory input root.</param>
    /// <param name="relativeFile">The actual file path relative to that root, not its display label.</param>
    /// <returns>A borrowed directory-file mapping.</returns>
    public static ModelInputItem DirectoryFile(ModelSourceItem source, string physicalDirectory, string relativeFile)
    {
        ArgumentNullException.ThrowIfNull(source);
        var root = ModelPathPolicy.NormalizeAbsolute(physicalDirectory);
        var relative = ModelPathPolicy.RequireSafeRelative(relativeFile);
        var full = ModelPathPolicy.NormalizeAbsolute(Path.Combine(root,
            relative.Replace('/', Path.DirectorySeparatorChar)));
        if (!ModelPathPolicy.IsWithin(full, root))
            throw new ArgumentException("The input file escapes its directory.", nameof(relativeFile));
        return new ModelInputItem(source, ModelInputOrigin.DirectoryFile, full, relative, root, false);
    }

    /// <summary>Maps a selected container occurrence without discarding duplicate-name occurrence identity.</summary>
    /// <param name="source">The exact already-retained container occurrence.</param>
    /// <param name="physicalContainer">The physical container file; the output uses its basename without extension.</param>
    /// <param name="entryPath">Optional adapter-declared logical entry path; null uses the occurrence's virtual path.</param>
    /// <param name="explicitlyNamed">Whether an unsupported/non-model entry should make the run fail.</param>
    /// <returns>A borrowed container-entry mapping; malformed destination names are reported during planning.</returns>
    public static ModelInputItem ContainerEntry(ModelSourceItem source, string physicalContainer,
        string? entryPath = null, bool explicitlyNamed = false)
    {
        ArgumentNullException.ThrowIfNull(source);
        var full = ModelPathPolicy.NormalizeAbsolute(physicalContainer);
        if (Path.GetFileNameWithoutExtension(full).Length == 0)
            throw new ArgumentException("A container input requires a basename.", nameof(physicalContainer));
        var relative = AssetPath.Normalize(entryPath ?? source.Reference.Path);
        if (relative.Length == 0 || relative.Length > 32768)
            throw new ArgumentException("A container entry requires a bounded relative filename.", nameof(entryPath));
        return new ModelInputItem(source, ModelInputOrigin.ContainerEntry, full, relative, null, explicitlyNamed);
    }
}
