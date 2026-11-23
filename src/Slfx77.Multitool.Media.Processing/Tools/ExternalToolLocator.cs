using System.Text.Json;
using Slfx77.Multitool.Core.Settings;

namespace Slfx77.Multitool.Media.Processing.Tools;

/// <summary>Finds external executables through explicit paths, shared settings, PATH, then known installations.</summary>
/// <remarks>
///     Explicit and saved selections are authoritative: an invalid or unsuitable selection never falls through.
///     Discovery can skip unsuitable candidates. No bundled helper or implicit working-directory search is added.
///     This class performs filesystem and metadata reads only; it never starts a process or saves a detected path.
/// </remarks>
public sealed class ExternalToolLocator
{
    private const int MaximumProbeEntries = 4096;
    private const int MaximumProbeEntryLength = 2048;
    private readonly ExternalToolSettings _settings;
    private readonly ExternalToolVersionProbe _versionProbe;

    /// <summary>Creates a locator using the shared settings store and a caller-owned metadata cache.</summary>
    /// <param name="settings">The shared settings store; tests may inject an isolated storage path.</param>
    /// <param name="versionProbe">An optional bounded metadata cache, otherwise a new cache is created.</param>
    public ExternalToolLocator(ExternalToolSettings settings, ExternalToolVersionProbe? versionProbe = null)
    {
        ArgumentNullException.ThrowIfNull(settings);
        _settings = settings;
        _versionProbe = versionProbe ?? new ExternalToolVersionProbe();
    }

    /// <summary>Searches for the first executable satisfying the descriptor, retaining ordered rejection evidence.</summary>
    /// <param name="descriptor">The generic executable names, metadata policy, and known installation directories.</param>
    /// <param name="options">Optional per-search paths and PATH overrides.</param>
    /// <returns>The executable or an actionable failure with the locations examined.</returns>
    /// <exception cref="ArgumentException">The descriptor's metadata policy or directory list is invalid.</exception>
    public ExternalToolLookup Locate(ExternalToolDescriptor descriptor, ExternalToolSearchOptions? options = null)
    {
        ArgumentNullException.ThrowIfNull(descriptor);
        if (!Enum.IsDefined(descriptor.VersionReaderProfile))
        {
            throw new ArgumentException("The metadata reader profile is invalid.", nameof(descriptor));
        }

        if (descriptor.MinimumVersion is not null &&
            descriptor.VersionReaderProfile == ExternalToolVersionReaderProfile.None)
        {
            throw new ArgumentException("A minimum version requires a version metadata reader.", nameof(descriptor));
        }

        ArgumentNullException.ThrowIfNull(descriptor.KnownInstallDirectories);
        options ??= new ExternalToolSearchOptions();
        var knownDirectories = options.KnownInstallDirectories ?? descriptor.KnownInstallDirectories;
        if (knownDirectories.Count > 256)
        {
            throw new ArgumentException("Provide at most 256 known installation directories.", nameof(options));
        }

        List<string> probed = [];
        if (options.ExplicitPath is { } selected)
        {
            return ProbeSelection(descriptor, selected, ExternalToolSource.Explicit, probed);
        }

        string? saved;
        try
        {
            saved = _settings.GetPath(descriptor.ToolId);
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException or JsonException)
        {
            RecordProbe(probed, $"SavedSetting {_settings.StoragePath}: could not read selection: {error.Message}");
            return Result(ExternalToolLookupStatus.SettingsInvalid, null,
                $"The shared {descriptor.DisplayName} setting could not be read: {error.Message}", probed);
        }

        if (saved is not null)
        {
            return ProbeSelection(descriptor, saved, ExternalToolSource.SavedSetting, probed);
        }

        RecordProbe(probed, $"SavedSetting {descriptor.ToolId}: unset");

        ExternalToolLookup? rejected = null;
        if (options.SearchPath)
        {
            var path = options.PathVariable ?? Environment.GetEnvironmentVariable("PATH") ?? string.Empty;
            foreach (var directory in path.Split(Path.PathSeparator))
            {
                var lookup = ProbeDirectory(descriptor, directory, ExternalToolSource.Path, probed);
                if (lookup?.Status == ExternalToolLookupStatus.Found)
                {
                    return lookup;
                }

                rejected ??= lookup;
            }
        }

        foreach (var directory in knownDirectories)
        {
            var lookup = ProbeDirectory(descriptor, directory, ExternalToolSource.KnownInstall, probed);
            if (lookup?.Status == ExternalToolLookupStatus.Found)
            {
                return lookup;
            }

            rejected ??= lookup;
        }

        return rejected is null
            ? Result(ExternalToolLookupStatus.NotFound, null,
                $"{descriptor.DisplayName} was not found in PATH or the known installation directories.", probed)
            : rejected with { Probed = Array.AsReadOnly(probed.ToArray()) };
    }

    /// <summary>Validates an authoritative selection before any fallback source can be consulted.</summary>
    private ExternalToolLookup ProbeSelection(ExternalToolDescriptor descriptor, string selected,
        ExternalToolSource source, List<string> probed)
    {
        if (!TryNormalize(selected, out var path, out var problem))
        {
            RecordProbe(probed, $"{source} {selected}: {problem}");
            return Result(ExternalToolLookupStatus.SelectionInvalid, null,
                $"The {source} {descriptor.DisplayName} path is invalid: {problem}", probed);
        }

        if (Directory.Exists(path))
        {
            if (!descriptor.AllowDirectoryPath)
            {
                RecordProbe(probed, $"{source} {path}: a file is required");
                return Result(ExternalToolLookupStatus.SelectionInvalid, null,
                    $"The {source} {descriptor.DisplayName} path must name an executable file: {path}", probed);
            }

            var lookup = ProbeDirectory(descriptor, path!, source, probed);
            return lookup ?? Result(ExternalToolLookupStatus.SelectionInvalid, null,
                $"The {source} {descriptor.DisplayName} directory contains no matching executable: {path}", probed);
        }

        return ProbeExecutable(descriptor, path!, source, probed);
    }

    /// <summary>Searches one absolute directory without asking the operating system to resolve an executable name.</summary>
    private ExternalToolLookup? ProbeDirectory(ExternalToolDescriptor descriptor, string directory,
        ExternalToolSource source, List<string> probed)
    {
        if (!TryNormalize(directory, out var path, out var problem))
        {
            RecordProbe(probed, $"{source} {directory}: ignored ({problem}); no working-directory fallback");
            return null;
        }

        ExternalToolLookup? rejected = null;
        foreach (var name in descriptor.ExecutableNames)
        {
            var candidate = Path.Combine(path!, name);
            if (!File.Exists(candidate))
            {
                RecordProbe(probed, $"{source} {candidate}: executable missing");
                continue;
            }

            var lookup = ProbeExecutable(descriptor, candidate, source, probed);
            if (lookup.Status == ExternalToolLookupStatus.Found)
            {
                return lookup;
            }

            rejected ??= lookup;
        }

        return rejected is null ? null : rejected with { Probed = Array.AsReadOnly(probed.ToArray()) };
    }

    /// <summary>Requires a real executable file and, when requested, unambiguous compatible metadata.</summary>
    private ExternalToolLookup ProbeExecutable(ExternalToolDescriptor descriptor, string path,
        ExternalToolSource source, List<string> probed)
    {
        if (!File.Exists(path))
        {
            RecordProbe(probed, $"{source} {path}: executable missing");
            return Result(ExternalToolLookupStatus.SelectionInvalid, null,
                $"The {source} {descriptor.DisplayName} executable does not exist or cannot be accessed: {path}",
                probed);
        }

        try
        {
            if (!OperatingSystem.IsWindows() && (File.GetUnixFileMode(path) &
                                                 (UnixFileMode.UserExecute | UnixFileMode.GroupExecute |
                                                  UnixFileMode.OtherExecute)) == 0)
            {
                RecordProbe(probed, $"{source} {path}: no Unix executable permission bits");
                return Result(ExternalToolLookupStatus.NotExecutable, null,
                    $"The {descriptor.DisplayName} file has no executable permission bits: {path}", probed);
            }
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException)
        {
            RecordProbe(probed, $"{source} {path}: permission check failed: {error.Message}");
            return Result(ExternalToolLookupStatus.SelectionInvalid, null,
                $"The {descriptor.DisplayName} executable permissions could not be read: {error.Message}", probed);
        }

        ExternalToolVersionResult? version = null;
        if (descriptor.VersionReaderProfile != ExternalToolVersionReaderProfile.None)
        {
            version = _versionProbe.Read(path, descriptor.VersionReaderProfile);
            RecordProbe(probed, $"{source} {path}: {version.Detail}");
        }

        var location = new ExternalToolLocation(path, source, version);
        if (version is { Version: null })
        {
            return Result(ExternalToolLookupStatus.VersionUnknown, location,
                $"The {descriptor.DisplayName} version is unknown: {version.Detail}", probed);
        }

        if (descriptor.MinimumVersion is { } minimum && CompareVersions(version!.Version!, minimum) < 0)
        {
            return Result(ExternalToolLookupStatus.VersionTooOld, location,
                $"{descriptor.DisplayName} {minimum} or newer is required; metadata reports {version.Version} at {path}.",
                probed);
        }

        RecordProbe(probed, $"{source} {path}: found (executable and configured metadata requirements only)");
        return Result(ExternalToolLookupStatus.Found, location, null, probed);
    }

    /// <summary>Normalizes only fully qualified paths; blank and relative paths cannot introduce the current directory.</summary>
    private static bool TryNormalize(string path, out string? normalized, out string? problem)
    {
        normalized = null;
        problem = "path must be nonempty and fully qualified";
        if (string.IsNullOrWhiteSpace(path) || !Path.IsPathFullyQualified(path))
        {
            return false;
        }

        try
        {
            normalized = Path.GetFullPath(path);
            problem = null;
            return true;
        }
        catch (Exception error) when (error is ArgumentException or NotSupportedException or PathTooLongException)
        {
            problem = error.Message;
            return false;
        }
    }

    /// <summary>Compares numeric versions with omitted build and revision components interpreted as zero.</summary>
    private static int CompareVersions(Version version, Version minimum)
    {
        return new Version(version.Major, version.Minor, Math.Max(version.Build, 0), Math.Max(version.Revision, 0))
            .CompareTo(
                new Version(minimum.Major, minimum.Minor, Math.Max(minimum.Build, 0), Math.Max(minimum.Revision, 0)));
    }

    /// <summary>Bounds retained diagnostic text while preserving an explicit notice when evidence is truncated.</summary>
    private static void RecordProbe(List<string> probed, string entry)
    {
        if (probed.Count > MaximumProbeEntries)
        {
            return;
        }

        if (probed.Count == MaximumProbeEntries)
        {
            probed.Add("Further search evidence omitted after 4096 entries.");
            return;
        }

        probed.Add(entry.Length <= MaximumProbeEntryLength ? entry : entry[..MaximumProbeEntryLength] + " [truncated]");
    }

    /// <summary>Returns the outcome and an immutable snapshot of the ordered search evidence.</summary>
    private static ExternalToolLookup Result(ExternalToolLookupStatus status, ExternalToolLocation? location,
        string? problem, List<string> probed)
    {
        return new ExternalToolLookup(status, location, problem, Array.AsReadOnly(probed.ToArray()));
    }
}
