using System.Text.Json;

namespace Slfx77.Multitool.Core.Settings;

/// <summary>Persists optional external-tool paths shared by all Multitool applications for the current user.</summary>
/// <remarks>
///     The default store is <c>Multitool.Shared/external-tools.json</c> in the platform configuration root
///     used by <see cref="SettingsLocation" /> for theme and language preferences. No individual application's identifier
///     participates in this location. Tool discovery, version checks, and process execution belong to callers.
/// </remarks>
public sealed class ExternalToolSettings
{
    private readonly WorkflowSettingsStore _store;

    /// <summary>Creates a store at the shared per-user, per-machine location without accessing the file.</summary>
    public ExternalToolSettings() : this(DefaultStoragePath)
    {
    }

    /// <summary>Creates a store at an explicit portable location without accessing the file.</summary>
    /// <param name="storagePath">A fully qualified settings file path, shared by every participating application.</param>
    /// <exception cref="ArgumentException">The storage path is empty, invalid, or not fully qualified.</exception>
    /// <remarks>Applications normally use the parameterless constructor; this overload supports portable deployments.</remarks>
    public ExternalToolSettings(string storagePath)
    {
        _store = new WorkflowSettingsStore(NormalizePath(storagePath, nameof(storagePath)));
    }

    /// <summary>Gets the shared settings file under the platform configuration root used for theme and language.</summary>
    /// <remarks>The directory key is always <c>Multitool.Shared</c>, never an individual application's identifier.</remarks>
    public static string DefaultStoragePath => Path.Combine(
        Path.GetDirectoryName(SettingsLocation.ForApplication("Multitool.Shared"))!, "external-tools.json");

    /// <summary>Gets the fully qualified portable storage path for diagnostics.</summary>
    public string StoragePath => _store.StoragePath;

    /// <summary>Reads a tool's saved path from a fresh snapshot, or null when no path has been selected.</summary>
    /// <param name="toolId">
    ///     A stable lowercase identifier, such as <c>blender</c>, <c>ffmpeg</c>, or
    ///     <c>fluidsynth.soundfont</c>.
    /// </param>
    /// <returns>The normalized fully qualified path, which may refer to a missing file or directory.</returns>
    /// <exception cref="ArgumentException">The tool identifier is invalid.</exception>
    /// <exception cref="JsonException">Stored data or the selected tool's path is invalid; the file is retained.</exception>
    /// <exception cref="IOException">The settings cannot be read.</exception>
    /// <remarks>A stale saved path is returned for the caller to diagnose; it is never replaced by a discovered path.</remarks>
    public string? GetPath(string toolId)
    {
        ValidateToolId(toolId);
        if (!_store.Load().TryGetValue(toolId, out var path))
        {
            return null;
        }

        try
        {
            return NormalizePath(path, nameof(path));
        }
        catch (Exception exception) when (exception is ArgumentException or NotSupportedException
                                              or PathTooLongException)
        {
            throw new JsonException("The saved external-tool path must be valid and fully qualified.", exception);
        }
    }

    /// <summary>Atomically saves one explicit path, or removes it, while retaining every other stored tool setting.</summary>
    /// <param name="toolId">
    ///     A stable lowercase ASCII identifier starting with a letter; subsequent characters may also be
    ///     digits, dots, hyphens, or underscores.
    /// </param>
    /// <param name="path">A fully qualified file or directory path, or null to reset this tool to discovery.</param>
    /// <returns>True when the saved selection changed.</returns>
    /// <exception cref="ArgumentException">
    ///     The identifier or non-null path is empty or invalid, or the path is not fully
    ///     qualified.
    /// </exception>
    /// <exception cref="JsonException">Existing data is corrupt or has an unsupported schema; it is retained unchanged.</exception>
    /// <exception cref="IOException">Storage cannot be written or another writer holds the lock for five seconds.</exception>
    /// <remarks>
    ///     Paths are normalized without checking existence or expanding environment variables. Empty strings are
    ///     rejected; reset uses null. Independent threads, instances, and processes share the workflow store's
    ///     file lock and read-modify-write protocol. Settings for unknown tool identifiers are retained unchanged.
    /// </remarks>
    public bool SetPath(string toolId, string? path)
    {
        ValidateToolId(toolId);
        return _store.Set(toolId, path is null ? null : NormalizePath(path, nameof(path)));
    }

    /// <summary>Removes a tool's explicit selection so the caller may use discovery again.</summary>
    /// <param name="toolId">The stable identifier of the tool to reset.</param>
    /// <returns>True when a saved selection was removed.</returns>
    /// <exception cref="ArgumentException">The tool identifier is invalid.</exception>
    /// <exception cref="JsonException">Existing data is corrupt or has an unsupported schema; it is retained unchanged.</exception>
    /// <exception cref="IOException">Storage cannot be written or another writer holds the lock for five seconds.</exception>
    public bool Reset(string toolId)
    {
        return SetPath(toolId, null);
    }

    /// <summary>Rejects identifiers whose casing or presentation characters could create inconsistent shared keys.</summary>
    /// <param name="toolId">The identifier used verbatim as the ordinal storage key.</param>
    private static void ValidateToolId(string toolId)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(toolId);
        if (toolId[0] is < 'a' or > 'z' || toolId.Any(character =>
                character is not (>= 'a' and <= 'z') and not (>= '0' and <= '9') and not '.' and not '-' and not '_'))
        {
            throw new ArgumentException(
                "Tool identifiers must start with a lowercase ASCII letter and contain only lowercase ASCII letters, digits, dots, hyphens, or underscores.",
                nameof(toolId));
        }
    }

    /// <summary>Normalizes a path only after excluding working-directory-dependent selections.</summary>
    /// <param name="path">The explicit file or directory path.</param>
    /// <param name="parameterName">The public argument name for validation errors.</param>
    /// <returns>The normalized fully qualified path without checking the filesystem.</returns>
    private static string NormalizePath(string path, string parameterName)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(path, parameterName);
        if (!Path.IsPathFullyQualified(path))
        {
            throw new ArgumentException("The path must be fully qualified.", parameterName);
        }

        return Path.GetFullPath(path);
    }
}
