using System.Diagnostics;
using System.Text.Json;

namespace Slfx77.Multitool.Core.Settings;

/// <summary>Persists small workflow options with atomic replacement and an optional one-time legacy import.</summary>
public sealed class WorkflowSettingsStore
{
    private const long MaximumBytes = 1024 * 1024;
    private readonly Func<IReadOnlyDictionary<string, string>>? _readLegacy;

    /// <summary>Creates a store without reading legacy data or creating files.</summary>
    /// <param name="path">The portable workflow JSON file, separate from global preferences.</param>
    /// <param name="readLegacy">Reads legacy values only when no portable file exists; it must not modify legacy storage.</param>
    public WorkflowSettingsStore(string path, Func<IReadOnlyDictionary<string, string>>? readLegacy = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(path);
        StoragePath = Path.GetFullPath(path);
        _readLegacy = readLegacy;
    }

    /// <summary>Gets the absolute portable storage path for diagnostics.</summary>
    public string StoragePath { get; }

    /// <summary>Reads a fresh snapshot, importing legacy values once if no portable file exists.</summary>
    /// <returns>A caller-owned snapshot with ordinal setting names.</returns>
    /// <exception cref="JsonException">Existing data has an unsupported schema or invalid values; it is retained.</exception>
    /// <exception cref="IOException">Storage cannot be read or the migration cannot be committed.</exception>
    public IReadOnlyDictionary<string, string> Load()
    {
        var values = ReadExisting();
        if (values is not null)
        {
            return values;
        }

        if (_readLegacy is null)
        {
            return new Dictionary<string, string>(StringComparer.Ordinal);
        }

        using var gate = AcquireWriteLock();
        values = ReadExisting();
        if (values is not null)
        {
            return values;
        }

        values = ImportLegacy();
        Publish(values);
        return values;
    }

    /// <summary>Updates one option while retaining concurrent writers' other options.</summary>
    /// <param name="name">A nonempty, invariant machine identifier.</param>
    /// <param name="value">The value, or null to remove it without reimporting a legacy value.</param>
    /// <returns>True when the stored value changed.</returns>
    /// <exception cref="IOException">Storage cannot be written or another writer holds the lock for five seconds.</exception>
    public bool Set(string name, string? value)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        using var gate = AcquireWriteLock();
        var existing = ReadExisting();
        var values = existing ?? ImportLegacy();
        var changed = value is null
            ? values.Remove(name)
            : !values.TryGetValue(name, out var previous) || !string.Equals(previous, value, StringComparison.Ordinal);
        if (value is not null)
        {
            values[name] = value;
        }

        // Even an empty import is committed so deleting an option never resurrects its legacy value.
        if (changed || existing is null)
        {
            Publish(values);
        }

        return changed;
    }

    /// <summary>Copies legacy strings without taking ownership of the legacy store or its dictionary.</summary>
    /// <returns>A validated mutable snapshot, empty when there is no importer.</returns>
    private Dictionary<string, string> ImportLegacy()
    {
        var values = new Dictionary<string, string>(StringComparer.Ordinal);
        if (_readLegacy is not null)
        {
            foreach (var pair in _readLegacy())
            {
                ArgumentException.ThrowIfNullOrWhiteSpace(pair.Key);
                ArgumentNullException.ThrowIfNull(pair.Value);
                values.Add(pair.Key, pair.Value);
            }
        }

        return values;
    }

    /// <summary>Reads bounded versioned JSON; only an absent file is treated as absent settings.</summary>
    /// <returns>The stored values, or null if no portable file exists.</returns>
    private Dictionary<string, string>? ReadExisting()
    {
        try
        {
            using var stream = new FileStream(StoragePath, FileMode.Open, FileAccess.Read,
                FileShare.Read | FileShare.Delete);
            if (stream.Length > MaximumBytes)
            {
                throw new JsonException("Workflow settings exceed the size limit.");
            }

            using var document = JsonDocument.Parse(stream, new JsonDocumentOptions { MaxDepth = 8 });
            var root = document.RootElement;
            if (root.ValueKind != JsonValueKind.Object || !root.TryGetProperty("version", out var version) ||
                version.ValueKind != JsonValueKind.Number || !version.TryGetInt32(out var number) || number != 1 ||
                !root.TryGetProperty("values", out var items) ||
                items.ValueKind != JsonValueKind.Object)
            {
                throw new JsonException("Unsupported workflow settings schema.");
            }

            var result = new Dictionary<string, string>(StringComparer.Ordinal);
            foreach (var item in items.EnumerateObject())
            {
                if (string.IsNullOrWhiteSpace(item.Name) || item.Value.ValueKind != JsonValueKind.String ||
                    !result.TryAdd(item.Name, item.Value.GetString()!))
                {
                    throw new JsonException("Workflow settings contain an invalid or duplicate option.");
                }
            }

            return result;
        }
        catch (FileNotFoundException)
        {
            return null;
        }
        catch (DirectoryNotFoundException)
        {
            return null;
        }
    }

    /// <summary>Acquires a process-independent file lock with a bounded wait, leaving the lock file reusable.</summary>
    /// <returns>The lock handle; disposing it allows the next writer to proceed.</returns>
    private FileStream AcquireWriteLock()
    {
        Directory.CreateDirectory(Path.GetDirectoryName(StoragePath)!);
        var start = Stopwatch.GetTimestamp();
        while (true)
        {
            try
            {
                return new FileStream(StoragePath + ".lock", FileMode.OpenOrCreate, FileAccess.ReadWrite,
                    FileShare.None);
            }
            catch (IOException) when (Stopwatch.GetElapsedTime(start) < TimeSpan.FromSeconds(5))
            {
                Thread.Sleep(20);
            }
        }
    }

    /// <summary>Commits a complete JSON snapshot under the caller's write lock; failures retain the previous file.</summary>
    /// <param name="values">The complete options snapshot.</param>
    private void Publish(Dictionary<string, string> values)
    {
        var temporary = StoragePath + "." + Guid.NewGuid().ToString("N") + ".tmp";
        try
        {
            using (var stream = new FileStream(temporary, FileMode.CreateNew, FileAccess.Write, FileShare.None))
            {
                using var writer = new Utf8JsonWriter(stream, new JsonWriterOptions { Indented = true });
                writer.WriteStartObject();
                writer.WriteNumber("version", 1);
                writer.WriteStartObject("values");
                foreach (var pair in values.OrderBy(item => item.Key, StringComparer.Ordinal))
                {
                    writer.WriteString(pair.Key, pair.Value);
                }

                writer.WriteEndObject();
                writer.WriteEndObject();
                writer.Flush();
                if (stream.Length > MaximumBytes)
                {
                    throw new IOException("Workflow settings exceed the size limit.");
                }

                stream.Flush(true);
            }

            File.Move(temporary, StoragePath, true);
        }
        finally
        {
            if (File.Exists(temporary))
            {
                File.Delete(temporary);
            }
        }
    }
}
