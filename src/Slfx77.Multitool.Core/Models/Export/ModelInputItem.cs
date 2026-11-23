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
    private static readonly IReadOnlyDictionary<string, string> EmptyReaderOptions = ModelOptionBag.Copy(null);

    /// <summary>Stores one validated input mapping. Only factories can create internally consistent mappings.</summary>
    private ModelInputItem(ModelSourceItem source, ModelInputOrigin origin, string physicalInputPath,
        string relativePath, string? inputDirectory, bool explicitlyNamed,
        IReadOnlyDictionary<string, string>? readerOptions = null, string? outputRelativePath = null)
    {
        Source = source;
        Origin = origin;
        PhysicalInputPath = physicalInputPath;
        RelativePath = relativePath;
        InputDirectory = inputDirectory;
        ExplicitlyNamed = explicitlyNamed;
        ReaderOptions = readerOptions ?? EmptyReaderOptions;
        ReaderOptionCharacters = ReaderOptions.Sum(static pair => pair.Key.Length + pair.Value.Length);
        OutputRelativePath = outputRelativePath;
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

    /// <summary>Immutable reader choices for this exact input, overriding matching batch application options.</summary>
    /// <remarks>These options do not change source occurrence identity, output names or writer policy.</remarks>
    public IReadOnlyDictionary<string, string> ReaderOptions { get; }

    /// <summary>Retained option text charged to the output request's aggregate metadata budget.</summary>
    internal int ReaderOptionCharacters { get; }

    /// <summary>An optional output-relative filename whose extension is replaced by the selected writer format.</summary>
    /// <remarks>
    ///     Adapters may distinguish multiple models in one physical container without changing source identity
    ///     or input collision protection. Null retains the original origin-specific output layout.
    /// </remarks>
    public string? OutputRelativePath { get; }

    /// <summary>Captures input-specific reader choices while preserving the complete borrowed source and path mapping.</summary>
    /// <param name="readerOptions">A complete replacement option bag for this input; null clears its overrides.</param>
    /// <returns>A new immutable input mapping with independently copied options and the same borrowed source owner.</returns>
    /// <exception cref="ArgumentException">An option exceeds the existing bounded model-option contract.</exception>
    public ModelInputItem WithReaderOptions(IReadOnlyDictionary<string, string>? readerOptions)
    {
        return new ModelInputItem(Source, Origin, PhysicalInputPath, RelativePath, InputDirectory, ExplicitlyNamed,
            readerOptions is null ? EmptyReaderOptions : ModelOptionBag.Copy(readerOptions), OutputRelativePath);
    }

    /// <summary>Captures an adapter's output layout independently of the original physical input mapping.</summary>
    /// <param name="relativeFile">
    ///     A safe output-relative filename including its source extension, or null for the default
    ///     layout.
    /// </param>
    /// <returns>A new mapping retaining the same borrowed source, original paths and immutable reader options.</returns>
    /// <exception cref="ArgumentException">The supplied output-relative filename is empty, unsafe or oversized.</exception>
    public ModelInputItem WithOutputRelativePath(string? relativeFile)
    {
        return new ModelInputItem(Source, Origin, PhysicalInputPath, RelativePath, InputDirectory, ExplicitlyNamed,
            ReaderOptions,
            relativeFile is null ? null : ModelPathPolicy.RequireSafeRelative(relativeFile));
    }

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
        {
            throw new ArgumentException("A named model input requires a filename.", nameof(physicalFile));
        }

        return new ModelInputItem(source, ModelInputOrigin.NamedFile, full, name, null, true);
    }

    /// <summary>Maps an adapter-expanded directory file while preserving its relative layout.</summary>
    /// <param name="source">The exact already-retained input occurrence.</param>
    /// <param name="physicalDirectory">The physical directory input root.</param>
    /// <param name="relativeFile">The actual file path relative to that root, not its display label.</param>
    /// <returns>A borrowed directory-file mapping.</returns>
    public static ModelInputItem DirectoryFile(ModelSourceItem source, string physicalDirectory, string relativeFile)
    {
        return DirectoryFile(source, physicalDirectory, relativeFile, false);
    }

    /// <summary>Maps a directory-relative file while preserving whether the user explicitly selected it.</summary>
    /// <param name="source">The exact already-retained input occurrence.</param>
    /// <param name="physicalDirectory">The physical directory input root.</param>
    /// <param name="relativeFile">The actual file path relative to that root.</param>
    /// <param name="explicitlyNamed">
    ///     True for an explicitly checked file, so unsupported content reports a failure instead of
    ///     a discovery skip.
    /// </param>
    /// <returns>A borrowed directory-file mapping with the requested unsupported-input policy.</returns>
    public static ModelInputItem DirectoryFile(ModelSourceItem source, string physicalDirectory, string relativeFile,
        bool explicitlyNamed)
    {
        ArgumentNullException.ThrowIfNull(source);
        var root = ModelPathPolicy.NormalizeAbsolute(physicalDirectory);
        var relative = ModelPathPolicy.RequireSafeRelative(relativeFile);
        var full = ModelPathPolicy.NormalizeAbsolute(Path.Combine(root,
            relative.Replace('/', Path.DirectorySeparatorChar)));
        if (!ModelPathPolicy.IsWithin(full, root))
        {
            throw new ArgumentException("The input file escapes its directory.", nameof(relativeFile));
        }

        return new ModelInputItem(source, ModelInputOrigin.DirectoryFile, full, relative, root, explicitlyNamed);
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
        {
            throw new ArgumentException("A container input requires a basename.", nameof(physicalContainer));
        }

        var relative = AssetPath.Normalize(entryPath ?? source.Reference.Path);
        if (relative.Length == 0 || relative.Length > 32768)
        {
            throw new ArgumentException("A container entry requires a bounded relative filename.", nameof(entryPath));
        }

        return new ModelInputItem(source, ModelInputOrigin.ContainerEntry, full, relative, null, explicitlyNamed);
    }
}
