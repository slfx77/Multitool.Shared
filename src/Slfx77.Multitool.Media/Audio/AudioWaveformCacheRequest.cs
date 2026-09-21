using System.Security.Cryptography;
using Slfx77.Multitool.Core.Caching;

namespace Slfx77.Multitool.Media.Audio;

/// <summary>Resolves optional waveform persistence on the background scan, independently of playback admission.</summary>
/// <remarks>Input identity must describe actual retained decoding inputs, including companions, track selection,
/// synthesis settings and sound banks. Session generations, temporary paths and localized names are not identities.</remarks>
public sealed class AudioWaveformCacheRequest
{
    private readonly string _directory;
    private readonly string _decoderRecipe;
    private readonly Func<CancellationToken, ValueTask<AudioWaveformCacheKey>> _inputIdentity;

    /// <summary>Retains a deferred identity resolver without opening storage or decoding media.</summary>
    /// <param name="directory">A dedicated waveform cache directory, separate from artwork and user files.</param>
    /// <param name="decoderRecipe">Invariant adapter/decoder revision and interpretation choices.</param>
    /// <param name="inputIdentity">Resolves the complete retained input identity on the waveform worker.</param>
    /// <param name="options">The exact envelope generation limits, included in persistent identity.</param>
    public AudioWaveformCacheRequest(string directory, string decoderRecipe,
        Func<CancellationToken, ValueTask<AudioWaveformCacheKey>> inputIdentity, AudioWaveformOptions? options = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(directory);
        ArgumentException.ThrowIfNullOrWhiteSpace(decoderRecipe);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(decoderRecipe.Length, 4096);
        ArgumentNullException.ThrowIfNull(inputIdentity);
        _directory = Path.GetFullPath(directory);
        _decoderRecipe = decoderRecipe;
        _inputIdentity = inputIdentity;
        Options = options ?? new AudioWaveformOptions();
    }

    /// <summary>The immutable options shared by identity calculation and envelope generation.</summary>
    public AudioWaveformOptions Options { get; }

    /// <summary>The latest optional storage/identity failure, without retaining an exception or source owner.</summary>
    public string? LastError { get; private set; }

    /// <summary>Identifies the exact final playback file with a bounded streaming hash after native playback can start.</summary>
    /// <param name="directory">Dedicated persistent waveform storage.</param>
    /// <param name="preparedPath">Immutable playback bytes retained until waveform retirement completes.</param>
    /// <param name="decoderRecipe">The PCM decoder revision and any interpretation not baked into these bytes.</param>
    /// <param name="options">Envelope resolution and bounded read limits.</param>
    /// <returns>A deferred request; construction performs no file access.</returns>
    /// <remarks>Rendered loops and synthesized MIDI must use their final prepared file. A cache miss makes a
    /// bounded hash pass before progressive PCM scanning; neither pass delays native playback.</remarks>
    public static AudioWaveformCacheRequest FromPreparedFile(string directory, string preparedPath,
        string decoderRecipe, AudioWaveformOptions? options = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(preparedPath);
        if (!Path.IsPathFullyQualified(preparedPath))
            throw new ArgumentException("Prepared waveform input requires an absolute path.", nameof(preparedPath));
        return new AudioWaveformCacheRequest(directory, decoderRecipe,
            token => HashPreparedFileAsync(preparedPath, token), options);
    }

    /// <summary>Opens a bounded cache and resolves its full versioned identity on the caller's background worker.</summary>
    /// <param name="cancellationToken">Cancels storage admission and input fingerprinting.</param>
    /// <returns>An entry handle, or null when optional storage or fingerprinting is unavailable.</returns>
    /// <exception cref="OperationCanceledException">The source was retired; no cache result should be published.</exception>
    public async ValueTask<AudioWaveformCacheEntry?> OpenAsync(CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        try
        {
            var cache = new AudioWaveformDiskCache(_directory, cancellationToken: cancellationToken);
            var input = await _inputIdentity(cancellationToken).ConfigureAwait(false);
            ArgumentNullException.ThrowIfNull(input);
            cancellationToken.ThrowIfCancellationRequested();
            using var bytes = new MemoryStream();
            using (var writer = new BinaryWriter(bytes, System.Text.Encoding.UTF8, leaveOpen: true))
            {
                writer.Write("Multitool.Waveform.Identity.v1");
                writer.Write(input.Digest);
                writer.Write(_decoderRecipe);
                writer.Write(AudioWaveformOptions.RecipeVersion);
                writer.Write(Options.MaximumBins);
                writer.Write(Options.ReadBufferFrames);
            }
            return new AudioWaveformCacheEntry(cache, new AudioWaveformCacheKey(bytes.ToArray()));
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException or InvalidDataException or NotSupportedException)
        {
            cancellationToken.ThrowIfCancellationRequested();
            LastError = error.Message;
            return null;
        }
    }

    /// <summary>Reads immutable prepared bytes with a fixed-size buffer while refusing cooperative writes.</summary>
    /// <param name="path">The prepared input whose owner outlives this hash operation and subsequent decoder.</param>
    /// <param name="token">Cancels bounded asynchronous reads.</param>
    /// <returns>A content fingerprint independent of source path and temporary filename.</returns>
    private static async ValueTask<AudioWaveformCacheKey> HashPreparedFileAsync(string path, CancellationToken token)
    {
        await using var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read,
            65536, FileOptions.Asynchronous | FileOptions.SequentialScan);
        return new AudioWaveformCacheKey(await SHA256.HashDataAsync(stream, token).ConfigureAwait(false));
    }
}
