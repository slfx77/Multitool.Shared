using Slfx77.Multitool.Core.Caching;

namespace Slfx77.Multitool.Media.Validation;

/// <summary>Performs one Khronos glTF Validator search and records every location it probes.</summary>
/// <remarks>
///     The order and statuses match tools/vendor/gltf-validator/gltf_validator_tool.py <c>locate</c>, which mirrors
///     this search for command-line use. Probe lines use the same wording in both so their output can be compared.
/// </remarks>
internal sealed class GltfValidatorLocator
{
    /// <summary>The application identifier whose per-user cache holds restored tools.</summary>
    internal const string CacheApplicationId = "Multitool";

    /// <summary>The cache category holding restored tools.</summary>
    internal const string CacheCategory = "tool-cache";

    /// <summary>The tool directory beneath the tool cache.</summary>
    internal const string ToolDirectoryName = "gltf-validator";

    private readonly GltfValidatorSearchOptions _options;

    private readonly GltfValidatorPin _pin;
    private readonly List<string> _probed = [];

    /// <summary>Starts an empty probe record for one search.</summary>
    /// <param name="pin">The pin that identifies the payload and the required version.</param>
    /// <param name="options">The validated search settings.</param>
    private GltfValidatorLocator(GltfValidatorPin pin, GltfValidatorSearchOptions options)
    {
        _pin = pin;
        _options = options;
    }

    /// <summary>
    ///     Searches the explicit path or first nonblank environment override, the per-user payload, legacy
    ///     candidates, then PATH, stopping at the first hit or at an invalid override or payload.
    /// </summary>
    /// <param name="options">The caller's search settings.</param>
    /// <param name="pin">The pin that identifies the payload and the required version.</param>
    /// <param name="runtimeIdentifier">This process's payload identifier, or null when none runs here.</param>
    /// <param name="cancellationToken">Cancels version probes and hashing with the caller's token.</param>
    /// <returns>The lookup, including every probed location.</returns>
    /// <exception cref="ArgumentException">An environment variable name is blank or the cache root override is blank.</exception>
    /// <exception cref="ArgumentOutOfRangeException">The version probe timeout is not positive or is too large.</exception>
    /// <exception cref="OperationCanceledException">The caller cancels.</exception>
    internal static async Task<GltfValidatorLookup> LocateAsync(GltfValidatorSearchOptions options,
        GltfValidatorPin pin,
        string? runtimeIdentifier, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        ArgumentNullException.ThrowIfNull(options);
        ArgumentNullException.ThrowIfNull(pin);
        Validate(options);
        var search = new GltfValidatorLocator(pin, options);
        var lookup = await search.OverrideAsync(cancellationToken).ConfigureAwait(false);
        if (lookup is not null)
        {
            return lookup;
        }

        GltfValidatorPlatform? platform = null;
        var supported = runtimeIdentifier is not null && pin.TryGetPlatform(runtimeIdentifier, out platform);
        lookup = supported
            ? await search.UserPayloadAsync(runtimeIdentifier!, platform!, cancellationToken).ConfigureAwait(false)
            : search.UnsupportedPayload();
        lookup ??= await search.LegacyAsync(cancellationToken).ConfigureAwait(false);
        if (lookup is not null)
        {
            return lookup;
        }

        if (!supported)
        {
            return search.Result(GltfValidatorLookupStatus.UnsupportedPlatform,
                $"No pinned glTF Validator payload runs on {GltfValidatorRuntime.Description}; set " +
                $"{KhronosGltfValidator.DefaultEnvironmentVariable} to a fully qualified validator executable.");
        }

        if (options.SearchPath)
        {
            lookup = await search.SearchPathAsync(cancellationToken).ConfigureAwait(false);
            if (lookup is not null)
            {
                return lookup;
            }
        }

        return search.Result(GltfValidatorLookupStatus.NotFound,
            $"The glTF Validator {pin.Version} was not found. Restore it with: {KhronosGltfValidator.RestoreCommand}");
    }

    /// <summary>Returns the per-user tool-cache directory, the directory the restore tool writes beneath.</summary>
    /// <returns>ApplicationCacheLocation.GetDirectory("Multitool", "tool-cache").</returns>
    /// <exception cref="IOException">The platform supplies no per-user cache directory.</exception>
    internal static string GetDefaultToolCacheDirectory()
    {
        return ApplicationCacheLocation.GetDirectory(CacheApplicationId, CacheCategory);
    }

    /// <summary>Returns the payload directory for one version and runtime identifier.</summary>
    /// <param name="toolCache">The tool-cache directory.</param>
    /// <param name="version">The pinned version.</param>
    /// <param name="runtimeIdentifier">The payload's runtime identifier.</param>
    /// <returns>&lt;toolCache&gt;/gltf-validator/&lt;version&gt;/&lt;runtimeIdentifier&gt;.</returns>
    internal static string GetPayloadDirectory(string toolCache, string version, string runtimeIdentifier)
    {
        return Path.Combine(toolCache, ToolDirectoryName, version, runtimeIdentifier);
    }

    /// <summary>Rejects settings that cannot describe a search.</summary>
    /// <param name="options">The caller's settings.</param>
    private static void Validate(GltfValidatorSearchOptions options)
    {
        ArgumentNullException.ThrowIfNull(options.EnvironmentVariables, nameof(options));
        ArgumentNullException.ThrowIfNull(options.LegacyCandidates, nameof(options));
        foreach (var name in options.EnvironmentVariables)
        {
            if (string.IsNullOrWhiteSpace(name))
            {
                throw new ArgumentException("Validator environment variable names cannot be blank.", nameof(options));
            }
        }

        if (options.VersionProbeTimeout <= TimeSpan.Zero ||
            options.VersionProbeTimeout.TotalMilliseconds > int.MaxValue)
        {
            throw new ArgumentOutOfRangeException(nameof(options),
                "The version probe timeout must be positive and at most int.MaxValue milliseconds.");
        }

        if (options.CacheRootOverride is not null && string.IsNullOrWhiteSpace(options.CacheRootOverride))
        {
            throw new ArgumentException("The cache root override cannot be blank.", nameof(options));
        }
    }

    /// <summary>Step 1: the explicit path, else the first nonblank environment variable; never falls through.</summary>
    /// <param name="cancellationToken">Cancels the version probe.</param>
    /// <returns>The lookup when an override was configured, otherwise null.</returns>
    private async Task<GltfValidatorLookup?> OverrideAsync(CancellationToken cancellationToken)
    {
        GltfValidatorSource source;
        string label;
        string? value = null;
        if (!string.IsNullOrWhiteSpace(_options.ExplicitPath))
        {
            (source, label, value) = (GltfValidatorSource.Explicit, "explicit validator path", _options.ExplicitPath);
        }
        else
        {
            (source, label) = (GltfValidatorSource.Environment, string.Empty);
            var read = _options.ReadEnvironment ?? Environment.GetEnvironmentVariable;
            foreach (var name in _options.EnvironmentVariables)
            {
                var candidate = read(name);
                if (!string.IsNullOrWhiteSpace(candidate))
                {
                    label = "environment variable " + name;
                    value = candidate;
                    break;
                }

                _probed.Add($"{GltfValidatorSource.Environment} {name}: unset");
            }
        }

        if (value is null)
        {
            return null;
        }

        if (!Path.IsPathFullyQualified(value))
        {
            _probed.Add($"{source} {value}: not fully qualified");
            return Result(GltfValidatorLookupStatus.OverrideInvalid,
                $"The {label} must be a fully qualified path to the validator executable: {value}");
        }

        if (!File.Exists(value))
        {
            _probed.Add($"{source} {value}: missing");
            return Result(GltfValidatorLookupStatus.OverrideInvalid,
                $"The {label} does not name an existing file: {value}");
        }

        return await ProbeAsync(value, source, cancellationToken).ConfigureAwait(false);
    }

    /// <summary>Step 2: the per-user payload, identified by the pinned executable hash; never falls through.</summary>
    /// <param name="runtimeIdentifier">This process's payload identifier.</param>
    /// <param name="platform">The pinned platform for that identifier.</param>
    /// <param name="cancellationToken">Cancels hashing.</param>
    /// <returns>The lookup when the payload directory exists, otherwise null.</returns>
    private async Task<GltfValidatorLookup?> UserPayloadAsync(string runtimeIdentifier, GltfValidatorPlatform platform,
        CancellationToken cancellationToken)
    {
        string toolCache;
        try
        {
            toolCache = _options.CacheRootOverride is { } root
                ? Path.GetFullPath(root)
                : GetDefaultToolCacheDirectory();
        }
        catch (IOException error)
        {
            _probed.Add($"{GltfValidatorSource.UserPayload}: {error.Message}");
            return null;
        }

        var payload = GetPayloadDirectory(toolCache, _pin.Version, runtimeIdentifier);
        if (!EntryExists(payload))
        {
            _probed.Add($"{GltfValidatorSource.UserPayload} {payload}: absent");
            return null;
        }

        var executable = Path.Combine(payload, Path.Combine(platform.Executable.Path.Split('/')));
        string? digest = null;
        if (File.Exists(executable))
        {
            try
            {
                digest = await GltfValidatorVersionProbe.ComputeSha256Async(executable, cancellationToken)
                    .ConfigureAwait(false);
            }
            catch (Exception error) when (error is IOException or UnauthorizedAccessException)
            {
                // An unreadable executable is reported below as an invalid payload.
            }
        }

        if (digest is null || !string.Equals(digest, platform.Executable.Sha256, StringComparison.Ordinal))
        {
            _probed.Add($"{GltfValidatorSource.UserPayload} {payload}: invalid");
            return Result(GltfValidatorLookupStatus.PayloadInvalid,
                $"The per-user payload {executable} is missing or does not match the pinned SHA-256; repair it with: " +
                KhronosGltfValidator.RestoreCommand);
        }

        _probed.Add($"{GltfValidatorSource.UserPayload} {payload}: found");
        return Result(GltfValidatorLookupStatus.Found, null,
            new GltfValidatorLocation(executable, GltfValidatorSource.UserPayload, _pin.Version, digest, true));
    }

    /// <summary>Records that no pinned payload exists for this host, then lets the search continue.</summary>
    /// <returns>Always null.</returns>
    private GltfValidatorLookup? UnsupportedPayload()
    {
        _probed.Add($"{GltfValidatorSource.UserPayload}: no pinned payload for {GltfValidatorRuntime.Description}");
        return null;
    }

    /// <summary>Step 3: the first fully qualified legacy candidate that exists.</summary>
    /// <param name="cancellationToken">Cancels the version probe.</param>
    /// <returns>The probed candidate's lookup, or null when none exists.</returns>
    private async Task<GltfValidatorLookup?> LegacyAsync(CancellationToken cancellationToken)
    {
        foreach (var candidate in _options.LegacyCandidates)
        {
            if (string.IsNullOrEmpty(candidate) || !Path.IsPathFullyQualified(candidate))
            {
                _probed.Add($"{GltfValidatorSource.Legacy} {candidate}: not fully qualified");
            }
            else if (!File.Exists(candidate))
            {
                _probed.Add($"{GltfValidatorSource.Legacy} {candidate}: missing");
            }
            else
            {
                return await ProbeAsync(candidate, GltfValidatorSource.Legacy, cancellationToken).ConfigureAwait(false);
            }
        }

        return null;
    }

    /// <summary>Step 4: the first fully qualified PATH directory holding the platform's executable name.</summary>
    /// <param name="cancellationToken">Cancels the version probe.</param>
    /// <returns>The probed candidate's lookup, or null when PATH holds none.</returns>
    private async Task<GltfValidatorLookup?> SearchPathAsync(CancellationToken cancellationToken)
    {
        var name = OperatingSystem.IsWindows() ? "gltf_validator.exe" : "gltf_validator";
        var value = _options.PathVariable ?? Environment.GetEnvironmentVariable("PATH") ?? string.Empty;
        foreach (var directory in value.Split(Path.PathSeparator))
        {
            if (directory.Length == 0 || !Path.IsPathFullyQualified(directory))
            {
                continue;
            }

            var candidate = Path.Combine(directory, name);
            if (File.Exists(candidate))
            {
                return await ProbeAsync(candidate, GltfValidatorSource.SearchPath, cancellationToken)
                    .ConfigureAwait(false);
            }
        }

        _probed.Add($"{GltfValidatorSource.SearchPath} {name}: not on PATH");
        return null;
    }

    /// <summary>Identifies an explicit, environment, legacy or PATH candidate by its version banner and hash.</summary>
    /// <param name="path">The fully qualified existing candidate.</param>
    /// <param name="source">The step that supplied it.</param>
    /// <param name="cancellationToken">Cancels the probe and hashing.</param>
    /// <returns>Found, VersionMismatch or ProbeFailed.</returns>
    private async Task<GltfValidatorLookup> ProbeAsync(string path, GltfValidatorSource source,
        CancellationToken cancellationToken)
    {
        var probe = await GltfValidatorVersionProbe.RunAsync(path, _options.VersionProbeTimeout, cancellationToken)
            .ConfigureAwait(false);
        if (probe.Failure is not null)
        {
            _probed.Add($"{source} {path}: probe failed");
            return Result(GltfValidatorLookupStatus.ProbeFailed, $"The version probe of {path} {probe.Failure}.");
        }

        if (probe.Version is null)
        {
            _probed.Add($"{source} {path}: no version banner");
            return Result(GltfValidatorLookupStatus.ProbeFailed,
                $"{path} did not print a '{GltfValidatorVersionProbe.BannerPrefix}...' banner for --version.");
        }

        string digest;
        try
        {
            digest = await GltfValidatorVersionProbe.HashAsync(path, cancellationToken).ConfigureAwait(false);
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException)
        {
            _probed.Add($"{source} {path}: unreadable");
            return Result(GltfValidatorLookupStatus.ProbeFailed, $"{path} cannot be hashed: {error.Message}");
        }

        var location = new GltfValidatorLocation(path, source, probe.Version, digest,
            string.Equals(probe.Version, _pin.Version, StringComparison.Ordinal));
        if (!location.MatchesPin && _options.RequirePinnedVersion)
        {
            _probed.Add($"{source} {path}: version {probe.Version}");
            return Result(GltfValidatorLookupStatus.VersionMismatch,
                $"{path} reports version {probe.Version}; the pin requires {_pin.Version}.", location);
        }

        _probed.Add($"{source} {path}: found");
        return Result(GltfValidatorLookupStatus.Found, null, location);
    }

    /// <summary>Builds a lookup carrying every probe recorded so far.</summary>
    /// <param name="status">How the search ended.</param>
    /// <param name="problem">The user-facing explanation, or null when found.</param>
    /// <param name="location">The located or mismatching executable, when there is one.</param>
    /// <returns>An immutable lookup.</returns>
    private GltfValidatorLookup Result(GltfValidatorLookupStatus status, string? problem,
        GltfValidatorLocation? location = null)
    {
        return new GltfValidatorLookup(status, location, Array.AsReadOnly(_probed.ToArray()), problem);
    }

    /// <summary>Reports whether a file, directory or link exists at a path without following a dangling link.</summary>
    /// <param name="path">The payload directory.</param>
    /// <returns>False only when nothing exists there; an unreadable entry counts as present.</returns>
    private static bool EntryExists(string path)
    {
        try
        {
            _ = File.GetAttributes(path);
            return true;
        }
        catch (Exception error) when (error is FileNotFoundException or DirectoryNotFoundException)
        {
            return false;
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException)
        {
            // Present but unreadable: the hash check reports the payload as invalid rather than falling through.
            return true;
        }
    }
}
