namespace Slfx77.Multitool.Media.Validation;

/// <summary>Immutable settings for one Khronos glTF Validator search.</summary>
/// <remarks>
///     The search stops at the first hit: the explicit path, else the first nonblank environment variable; the
///     per-user payload for this runtime identifier; the legacy candidates; then PATH. An invalid override or payload
///     ends the search instead of falling through. <see cref="ReadEnvironment" />, <see cref="PathVariable" /> and
///     <see cref="CacheRootOverride" /> replace process-wide state and exist for tests and hosts that isolate it.
/// </remarks>
public sealed class GltfValidatorSearchOptions
{
    /// <summary>Environment variable names read in order; the first nonblank value is the override.</summary>
    /// <remarks>Defaults to <see cref="KhronosGltfValidator.DefaultEnvironmentVariable" /> alone.</remarks>
    public IReadOnlyList<string> EnvironmentVariables { get; init; } =
        [KhronosGltfValidator.DefaultEnvironmentVariable];

    /// <summary>A caller-selected executable that, when nonblank, replaces every environment variable.</summary>
    public string? ExplicitPath { get; init; }

    /// <summary>Fully qualified paths from older installation layouts, probed in order after the user payload.</summary>
    public IReadOnlyList<string> LegacyCandidates { get; init; } = [];

    /// <summary>Whether PATH is searched for gltf_validator.exe (Windows) or gltf_validator (elsewhere).</summary>
    public bool SearchPath { get; init; } = true;

    /// <summary>
    ///     Whether a probed candidate must report the pinned version; otherwise it is accepted with
    ///     <see cref="GltfValidatorLocation.MatchesPin" /> false.
    /// </summary>
    public bool RequirePinnedVersion { get; init; } = true;

    /// <summary>The cancellation deadline for each candidate's version probe.</summary>
    public TimeSpan VersionProbeTimeout { get; init; } = TimeSpan.FromSeconds(10);

    /// <summary>Replaces environment variable reads for the override step, or null for the process environment.</summary>
    public Func<string, string?>? ReadEnvironment { get; init; }

    /// <summary>Replaces the PATH value searched in the last step, or null for the process PATH.</summary>
    public string? PathVariable { get; init; }

    /// <summary>Replaces the per-user Multitool tool-cache directory, or null for the platform cache location.</summary>
    public string? CacheRootOverride { get; init; }
}
