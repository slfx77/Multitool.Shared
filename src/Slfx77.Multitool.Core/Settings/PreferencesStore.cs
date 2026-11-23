using System.Globalization;
using System.Text.Json;
using Slfx77.Multitool.Core.Localization;

namespace Slfx77.Multitool.Core.Settings;

/// <summary>Reads and atomically writes portable theme/language preferences without reflection serialization.</summary>
public sealed class PreferencesStore : IDisposable
{
    private readonly string _path;
    private readonly SemaphoreSlim _saveGate = new(1, 1);
    private bool _disposed;

    /// <summary>Creates a preference store at an explicit path.</summary>
    /// <param name="path">The preferences file; directories are created only when saving.</param>
    public PreferencesStore(string path)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(path);
        _path = Path.GetFullPath(path);
    }

    /// <summary>Releases the save gate after callers have awaited all pending operations.</summary>
    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        _saveGate.Dispose();
    }

    /// <summary>Loads stored preferences or the defaults when the file does not exist.</summary>
    /// <param name="cancellationToken">Cancels reading.</param>
    /// <returns>The stored preferences.</returns>
    /// <exception cref="JsonException">The file is invalid; it remains unchanged for recovery.</exception>
    public async Task<ApplicationPreferences> LoadAsync(CancellationToken cancellationToken = default)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        try
        {
            await using var stream = new FileStream(_path, FileMode.Open, FileAccess.Read,
                FileShare.Read | FileShare.Delete,
                4096, FileOptions.Asynchronous);
            using var document = await JsonDocument.ParseAsync(stream, cancellationToken: cancellationToken)
                .ConfigureAwait(false);
            var root = document.RootElement;
            if (root.ValueKind != JsonValueKind.Object || !root.TryGetProperty("version", out var version) ||
                version.ValueKind != JsonValueKind.Number || !version.TryGetInt32(out var number) || number != 1)
            {
                throw new JsonException("Unsupported preferences version.");
            }

            var theme = root.TryGetProperty("theme", out var themeValue) && themeValue.ValueKind == JsonValueKind.String
                ? themeValue.GetString() switch
                {
                    "system" => ThemeMode.System,
                    "light" => ThemeMode.Light,
                    "dark" => ThemeMode.Dark,
                    _ => throw new JsonException("Unknown theme preference.")
                }
                : ThemeMode.System;
            var language = root.TryGetProperty("language", out var languageValue) &&
                           languageValue.ValueKind == JsonValueKind.String
                ? languageValue.GetString() ?? string.Empty
                : string.Empty;
            ValidateLanguage(language);
            return new ApplicationPreferences(theme, language);
        }
        catch (FileNotFoundException)
        {
            return new ApplicationPreferences();
        }
        catch (DirectoryNotFoundException)
        {
            return new ApplicationPreferences();
        }
    }

    /// <summary>Saves preferences through a sibling temporary file, leaving the old file intact on failure.</summary>
    /// <param name="preferences">The global preferences.</param>
    /// <param name="cancellationToken">Cancels writing before publication.</param>
    /// <returns>Completion of the atomic file replacement.</returns>
    public async Task SaveAsync(ApplicationPreferences preferences, CancellationToken cancellationToken = default)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        ArgumentNullException.ThrowIfNull(preferences);
        ValidateLanguage(preferences.Language);
        var theme = preferences.Theme switch
        {
            ThemeMode.System => "system",
            ThemeMode.Light => "light",
            ThemeMode.Dark => "dark",
            _ => throw new ArgumentException("Unknown theme preference.", nameof(preferences))
        };
        await _saveGate.WaitAsync(cancellationToken).ConfigureAwait(false);
        var temporary = _path + "." + Guid.NewGuid().ToString("N", CultureInfo.InvariantCulture) + ".tmp";
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(_path)!);
            await using (var stream = new FileStream(temporary, FileMode.CreateNew, FileAccess.Write, FileShare.None,
                             4096, FileOptions.Asynchronous))
            {
                await using var writer = new Utf8JsonWriter(stream, new JsonWriterOptions { Indented = true });
                writer.WriteStartObject();
                writer.WriteNumber("version", 1);
                writer.WriteString("theme", theme);
                writer.WriteString("language", preferences.Language);
                writer.WriteEndObject();
                await writer.FlushAsync(cancellationToken).ConfigureAwait(false);
                await stream.FlushAsync(cancellationToken).ConfigureAwait(false);
            }

            cancellationToken.ThrowIfCancellationRequested();
            File.Move(temporary, _path, true);
        }
        finally
        {
            try
            {
                if (File.Exists(temporary))
                {
                    File.Delete(temporary);
                }
            }
            finally
            {
                // A cleanup failure must not prevent a later save from acquiring the gate.
                _saveGate.Release();
            }
        }
    }

    /// <summary>Checks that a display-language name can be resolved without changing process culture.</summary>
    private static void ValidateLanguage(string language)
    {
        ArgumentNullException.ThrowIfNull(language);
        if (language.Length > 0 && !string.Equals(language, DisplayLanguage.PseudoLanguage,
                StringComparison.OrdinalIgnoreCase))
        {
            _ = CultureInfo.GetCultureInfo(language);
        }
    }
}
