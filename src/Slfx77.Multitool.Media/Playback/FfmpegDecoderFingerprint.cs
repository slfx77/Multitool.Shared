namespace Slfx77.Multitool.Media.Playback;

/// <summary>Captures optional FFmpeg identity for an application's own sample-production recipe.</summary>
/// <remarks>
///     Construct this before starting the decoder. Reading identity reuses Shared's bounded executable hashing,
///     static-build validation and runtime-library evidence. It never identifies media content or accesses a
///     playback cursor. Unknown binaries, wrappers, updates or dependencies leave analysis available without caching.
/// </remarks>
public sealed class FfmpegDecoderFingerprint
{
    private readonly (long Length, long WriteTicks)? _admittedStamp;
    private readonly string _executable;
    private readonly string _recipe;
    private readonly string[] _requiredLibraries;

    /// <summary>Captures the configured executable stamp and copies the application's immutable identity requirements.</summary>
    /// <param name="executable">The executable used by the decoder; only an absolute native-binary path can be cached.</param>
    /// <param name="recipe">A nonblank invariant sample-production recipe of at most 4096 characters.</param>
    /// <param name="requiredLibraries">One to 32 FFmpeg library names whose complete runtime versions are required.</param>
    /// <exception cref="ArgumentException">A path or recipe is blank, or a recipe/library bound is invalid.</exception>
    /// <exception cref="ArgumentNullException">The library collection is null.</exception>
    /// <remarks>
    ///     Capturing a missing, relative or unavailable executable succeeds with an uncacheable identity.
    ///     No process is launched and no executable payload is read here, so hashing cannot delay playback admission.
    /// </remarks>
    public FfmpegDecoderFingerprint(string executable, string recipe, IReadOnlyList<string> requiredLibraries)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(executable);
        ArgumentException.ThrowIfNullOrWhiteSpace(recipe);
        ArgumentNullException.ThrowIfNull(requiredLibraries);
        if (recipe.Length > 4096)
        {
            throw new ArgumentException("The decoder recipe exceeds 4096 characters.", nameof(recipe));
        }

        if (requiredLibraries.Count is < 1 or > 32)
        {
            throw new ArgumentException("Specify between one and 32 runtime libraries.", nameof(requiredLibraries));
        }

        var libraries = new string[requiredLibraries.Count];
        for (var index = 0; index < libraries.Length; index++)
        {
            var name = requiredLibraries[index];
            if (string.IsNullOrEmpty(name) || name.Length > 64 ||
                name.Any(value => !char.IsAsciiLetterOrDigit(value) && value != '_'))
            {
                throw new ArgumentException(
                    "Runtime library names require one to 64 ASCII letters, digits or underscores.",
                    nameof(requiredLibraries));
            }

            libraries[index] = name;
        }

        _executable = executable;
        _recipe = recipe;
        _requiredLibraries = libraries;
        _admittedStamp = FfmpegAnalysisIdentity.CaptureExecutableStamp(executable);
    }

    /// <summary>Obtains bounded canonical implementation bytes without reading or repositioning any media source.</summary>
    /// <param name="cancellationToken">Cancels fingerprint work after its process and file reads drain.</param>
    /// <returns>Complete executable/runtime/recipe identity, or null when persistence cannot be qualified.</returns>
    /// <exception cref="OperationCanceledException">The original caller canceled identity preparation.</exception>
    /// <remarks>
    ///     The caller retains its analysis cursor until this operation finishes. The existing policy rejects
    ///     shared-library builds, shims and executable changes; ordinary identity failures do not prevent playback.
    /// </remarks>
    public ValueTask<byte[]?> ReadAsync(CancellationToken cancellationToken = default)
    {
        return FfmpegAnalysisIdentity.ReadAsync(_executable, _recipe, _requiredLibraries,
            _admittedStamp, cancellationToken);
    }
}
