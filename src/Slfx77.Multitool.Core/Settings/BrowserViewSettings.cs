using Slfx77.Multitool.Core.Browsing;

namespace Slfx77.Multitool.Core.Settings;

/// <summary>Stores each browser's last explicitly selected layout in the existing workflow settings file.</summary>
public sealed class BrowserViewSettings
{
    private readonly string _key;
    private readonly WorkflowSettingsStore _store;

    /// <summary>Creates a browser-scoped setting without touching disk.</summary>
    /// <param name="store">The application's workflow store, separate from theme and language.</param>
    /// <param name="browserId">An invariant browser identifier; display labels must not be used.</param>
    /// <exception cref="ArgumentException">
    ///     The identifier is empty or contains anything except ASCII letters, digits, dots,
    ///     hyphens or underscores.
    /// </exception>
    public BrowserViewSettings(WorkflowSettingsStore store, string browserId)
    {
        ArgumentNullException.ThrowIfNull(store);
        ArgumentException.ThrowIfNullOrWhiteSpace(browserId);
        if (browserId.Length > 128 || browserId.Any(character =>
                !char.IsAsciiLetterOrDigit(character) && character is not ('.' or '-' or '_')))
        {
            throw new ArgumentException("Invalid browser setting identifier.", nameof(browserId));
        }

        _store = store;
        _key = "Browser." + browserId + ".ViewMode";
    }

    /// <summary>Reads a saved layout off the calling thread, preserving the caller's default for absent or future values.</summary>
    /// <param name="defaultMode">The browser's existing initial presentation.</param>
    /// <returns>The saved mode, or the supplied default without writing it back.</returns>
    /// <exception cref="ArgumentOutOfRangeException">The default is not a defined mode.</exception>
    /// <exception cref="IOException">The workflow store cannot be read.</exception>
    /// <exception cref="System.Text.Json.JsonException">The workflow store is malformed.</exception>
    public Task<BrowserViewMode> LoadAsync(BrowserViewMode defaultMode)
    {
        Validate(defaultMode);
        return Task.Run(() => _store.Load().TryGetValue(_key, out var value)
            ? value switch
            {
                "list" => BrowserViewMode.List,
                "thumbnails" => BrowserViewMode.Thumbnails,
                _ => defaultMode
            }
            : defaultMode);
    }

    /// <summary>Writes an explicit user choice off the calling thread, retaining other workflow options.</summary>
    /// <param name="mode">The chosen mode. Callers serialize writes in user-selection order.</param>
    /// <returns>Completion of the atomic workflow update.</returns>
    /// <exception cref="ArgumentOutOfRangeException">The mode is not defined.</exception>
    /// <exception cref="IOException">The workflow store cannot be written or its bounded lock wait expires.</exception>
    public Task SaveAsync(BrowserViewMode mode)
    {
        Validate(mode);
        return Task.Run(() => _store.Set(_key, mode == BrowserViewMode.List ? "list" : "thumbnails"));
    }

    /// <summary>Rejects undefined enum values before scheduling file work.</summary>
    /// <param name="mode">The requested presentation.</param>
    private static void Validate(BrowserViewMode mode)
    {
        if (mode is not (BrowserViewMode.List or BrowserViewMode.Thumbnails))
        {
            throw new ArgumentOutOfRangeException(nameof(mode));
        }
    }
}
