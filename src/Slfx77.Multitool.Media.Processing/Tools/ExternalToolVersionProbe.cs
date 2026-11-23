using System.ComponentModel;
using System.Diagnostics;

namespace Slfx77.Multitool.Media.Processing.Tools;

/// <summary>Reads external executable version metadata without starting a process.</summary>
/// <remarks>
///     The per-instance least-recently-used cache is bounded and keys entries by path, size, modification time,
///     reader profile, and any adjacent directory dependencies. Metadata observations are not runtime verification.
/// </remarks>
public sealed class ExternalToolVersionProbe
{
    private const int MaximumScannedDirectories = 1024;
    private const int MaximumVersionDirectories = 32;

    private readonly Dictionary<ExternalToolVersionCacheKey,
        LinkedListNode<KeyValuePair<ExternalToolVersionCacheKey, ExternalToolVersionResult>>> _cache = [];

    private readonly int _capacity;
    private readonly LinkedList<KeyValuePair<ExternalToolVersionCacheKey, ExternalToolVersionResult>> _recent = [];
    private readonly object _sync = new();

    /// <summary>Creates a metadata reader with a bounded cache owned by the caller.</summary>
    /// <param name="cacheCapacity">Maximum cached observations, between 1 and 4096; defaults to 128.</param>
    public ExternalToolVersionProbe(int cacheCapacity = 128)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(cacheCapacity, 1);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(cacheCapacity, 4096);
        _capacity = cacheCapacity;
    }

    /// <summary>Reads metadata using one explicit profile and reports unknown or ambiguous evidence without guessing.</summary>
    /// <param name="executablePath">A fully qualified existing executable path.</param>
    /// <param name="profile">The metadata source to consult; no profile runs the executable.</param>
    /// <returns>The metadata observation, including its source or the reason it is unknown.</returns>
    /// <exception cref="ArgumentException">The path is not fully qualified or the reader profile is invalid.</exception>
    public ExternalToolVersionResult Read(string executablePath, ExternalToolVersionReaderProfile profile)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(executablePath);
        if (!Path.IsPathFullyQualified(executablePath))
        {
            throw new ArgumentException("The executable path must be fully qualified.", nameof(executablePath));
        }

        if (!Enum.IsDefined(profile))
        {
            throw new ArgumentOutOfRangeException(nameof(profile));
        }

        if (profile == ExternalToolVersionReaderProfile.None)
        {
            return new ExternalToolVersionResult(null, ExternalToolVersionEvidence.None,
                "No version metadata was requested.");
        }

        var evidence = UsesDirectory(profile)
            ? ExternalToolVersionEvidence.AdjacentVersionDirectory
            : ExternalToolVersionEvidence.FileVersionResource;
        try
        {
            var path = Path.GetFullPath(executablePath);
            var snapshot = UsesDirectory(profile) ? ReadDirectories(path) : null;
            var key = GetKey(path, profile, snapshot);
            if (TryGetCached(key, out var cached))
            {
                return cached!;
            }

            var result = snapshot is null ? ReadFileVersion(path) : ReadDirectoryVersion(snapshot);
            var after = UsesDirectory(profile) ? ReadDirectories(path) : null;
            if (key != GetKey(path, profile, after))
            {
                return new ExternalToolVersionResult(null, evidence,
                    $"Version metadata changed while reading {path}; retry discovery.");
            }

            AddCached(key, result);
            return result;
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException or
                                          Win32Exception or NotSupportedException)
        {
            return new ExternalToolVersionResult(null, evidence,
                $"Could not read version metadata for {executablePath}: {error.Message}");
        }
    }

    /// <summary>Chooses the platform-specific metadata source without a fallback from failed Windows resources.</summary>
    private static bool UsesDirectory(ExternalToolVersionReaderProfile profile)
    {
        return profile == ExternalToolVersionReaderProfile.AdjacentVersionDirectory ||
               (profile == ExternalToolVersionReaderProfile.FileVersionOrAdjacentVersionDirectory &&
                !OperatingSystem.IsWindows());
    }

    /// <summary>Reads fixed numeric PE resource components, retaining the original resource text as evidence.</summary>
    private static ExternalToolVersionResult ReadFileVersion(string path)
    {
        var information = FileVersionInfo.GetVersionInfo(path);
        if (string.IsNullOrWhiteSpace(information.FileVersion))
        {
            return new ExternalToolVersionResult(null, ExternalToolVersionEvidence.FileVersionResource,
                $"No PE file-version resource was found in {path}.");
        }

        var version = new Version(information.FileMajorPart, information.FileMinorPart,
            information.FileBuildPart, information.FilePrivatePart);
        return new ExternalToolVersionResult(version, ExternalToolVersionEvidence.FileVersionResource,
            $"PE file-version resource in {path}: {information.FileVersion} ({version}); metadata only.");
    }

    /// <summary>Accepts exactly one numeric installation version directory, never the largest of several candidates.</summary>
    private static ExternalToolVersionResult ReadDirectoryVersion(ExternalToolVersionDirectorySnapshot snapshot)
    {
        if (snapshot.Problem is { } problem)
        {
            return new ExternalToolVersionResult(null, ExternalToolVersionEvidence.AdjacentVersionDirectory, problem);
        }

        if (snapshot.Directories.Count == 0)
        {
            return new ExternalToolVersionResult(null, ExternalToolVersionEvidence.AdjacentVersionDirectory,
                $"No adjacent numeric version directory was found beside {snapshot.Dependency}.");
        }

        if (snapshot.Directories.Count != 1)
        {
            return new ExternalToolVersionResult(null, ExternalToolVersionEvidence.AdjacentVersionDirectory,
                "Ambiguous adjacent version directories: " + string.Join(", ", snapshot.Directories) + ".");
        }

        var directory = snapshot.Directories[0];
        var version = Version.Parse(Path.GetFileName(directory));
        return new ExternalToolVersionResult(version, ExternalToolVersionEvidence.AdjacentVersionDirectory,
            $"Adjacent version directory {directory}: {version}; installation metadata only.");
    }

    /// <summary>Captures directory names with fixed enumeration and evidence bounds, following executable links.</summary>
    private static ExternalToolVersionDirectorySnapshot ReadDirectories(string path)
    {
        var file = new FileInfo(path);
        var resolved = file.LinkTarget is null ? path : file.ResolveLinkTarget(true)?.FullName ?? path;
        var parent = Path.GetDirectoryName(resolved)!;
        List<string> roots = [parent];
        if (string.Equals(Path.GetFileName(parent), "MacOS", StringComparison.Ordinal) &&
            string.Equals(Path.GetFileName(Path.GetDirectoryName(parent)), "Contents", StringComparison.Ordinal))
        {
            var resources = Path.Combine(Path.GetDirectoryName(parent)!, "Resources");
            if (Directory.Exists(resources))
            {
                roots.Add(resources);
            }
        }

        List<string> directories = [];
        var scanned = 0;
        foreach (var root in roots)
        {
            foreach (var directory in Directory.EnumerateDirectories(root))
            {
                if (++scanned > MaximumScannedDirectories)
                {
                    return new ExternalToolVersionDirectorySnapshot([], resolved,
                        $"Version directory discovery beside {resolved} exceeded {MaximumScannedDirectories} entries.");
                }

                var name = Path.GetFileName(directory);
                if (name.Any(character => character is not (>= '0' and <= '9') and not '.') ||
                    !Version.TryParse(name, out _))
                {
                    continue;
                }

                directories.Add(directory);
                if (directories.Count > MaximumVersionDirectories)
                {
                    return new ExternalToolVersionDirectorySnapshot([], resolved,
                        $"Ambiguous version metadata beside {resolved}: more than {MaximumVersionDirectories} version directories.");
                }
            }
        }

        directories.Sort(StringComparer.Ordinal);
        return new ExternalToolVersionDirectorySnapshot(directories.AsReadOnly(),
            resolved + "\n" + string.Join("\n", directories), null);
    }

    /// <summary>Captures the executable identity and every metadata dependency of the selected profile.</summary>
    private static ExternalToolVersionCacheKey GetKey(string path, ExternalToolVersionReaderProfile profile,
        ExternalToolVersionDirectorySnapshot? snapshot)
    {
        var information = new FileInfo(path);
        if (!information.Exists)
        {
            throw new FileNotFoundException("The executable does not exist.", path);
        }

        var normalized = OperatingSystem.IsWindows() ? information.FullName.ToUpperInvariant() : information.FullName;
        return new ExternalToolVersionCacheKey(normalized, information.Length, information.LastWriteTimeUtc.Ticks,
            profile, snapshot is null ? string.Empty : snapshot.Dependency + "\n" + snapshot.Problem);
    }

    /// <summary>Returns an unchanged cached observation and moves it to the front of the bounded LRU list.</summary>
    private bool TryGetCached(ExternalToolVersionCacheKey key, out ExternalToolVersionResult? result)
    {
        lock (_sync)
        {
            if (!_cache.TryGetValue(key, out var node))
            {
                result = null;
                return false;
            }

            _recent.Remove(node);
            _recent.AddFirst(node);
            result = node.Value.Value;
            return true;
        }
    }

    /// <summary>Adds a stable observation while limiting retained metadata to the configured capacity.</summary>
    private void AddCached(ExternalToolVersionCacheKey key, ExternalToolVersionResult result)
    {
        lock (_sync)
        {
            if (_cache.Remove(key, out var existing))
            {
                _recent.Remove(existing);
            }

            var node = _recent.AddFirst(
                new KeyValuePair<ExternalToolVersionCacheKey, ExternalToolVersionResult>(key, result));
            _cache.Add(key, node);
            if (_cache.Count <= _capacity)
            {
                return;
            }

            var oldest = _recent.Last!;
            _cache.Remove(oldest.Value.Key);
            _recent.RemoveLast();
        }
    }
}
