using System.Security.Cryptography;
using System.Text;
using Slfx77.Multitool.Core.Assets;
using Slfx77.Multitool.Core.Caching;
using Slfx77.Multitool.Core.Media;

namespace Slfx77.Multitool.Media.Audio;

/// <summary>Resolves optional waveform persistence on the background scan, independently of playback admission.</summary>
/// <remarks>
///     Input identity must describe actual retained decoding inputs, including companions, track selection,
///     synthesis settings and sound banks. Session generations, temporary paths and localized names are not identities.
/// </remarks>
public sealed class AudioWaveformCacheRequest
{
    private readonly string _decoderRecipe;
    private readonly string _directory;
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
    /// <remarks>
    ///     Rendered loops and synthesized MIDI must use their final prepared file. A cache miss makes a
    ///     bounded hash pass before progressive PCM scanning; neither pass delays native playback.
    /// </remarks>
    public static AudioWaveformCacheRequest FromPreparedFile(string directory, string preparedPath,
        string decoderRecipe, AudioWaveformOptions? options = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(preparedPath);
        if (!Path.IsPathFullyQualified(preparedPath))
        {
            throw new ArgumentException("Prepared waveform input requires an absolute path.", nameof(preparedPath));
        }

        return new AudioWaveformCacheRequest(directory, decoderRecipe,
            token => HashPreparedFileAsync(preparedPath, token), options);
    }

    /// <summary>
    ///     Identifies self-contained compressed media, one selected audio occurrence and the exact decoder
    ///     interpretation.
    /// </summary>
    /// <param name="directory">Dedicated persistent waveform storage.</param>
    /// <param name="preparedPath">Immutable prepared bytes retained throughout deferred hashing and waveform decoding.</param>
    /// <param name="selectedAudio">The exact supported selected occurrence from description.</param>
    /// <param name="description">
    ///     Original source timing and the complete occurrence catalog; relevant metadata is copied
    ///     immediately.
    /// </param>
    /// <param name="decoderRecipe">Explicit decoder implementation/runtime revision and interpretation choices.</param>
    /// <param name="additionalInputIdentity">
    ///     Optional deferred complete companion, runtime or interpretation fingerprint,
    ///     resolved on the waveform worker.
    /// </param>
    /// <param name="options">Envelope resolution and bounded read limits.</param>
    /// <param name="sourceReference">
    ///     Optional original stable source/path/occurrence identity; never a prepared-file path or
    ///     session generation.
    /// </param>
    /// <returns>A deferred bounded content-hash request; construction performs no file or cache access.</returns>
    /// <remarks>
    ///     Calling without additionalInputIdentity asserts that the prepared file and decoderRecipe completely
    ///     determine decoded audio. Adapters with incomplete companion, sound-bank or synthesis identity must remain uncached.
    ///     NativeId and NativeIndex identify the original occurrence. Without NativeId, Id must be a stable adapter identity;
    ///     volatile native-item IDs and absolute filesystem paths are rejected. Localized labels and temporary paths are never
    ///     hashed.
    ///     A dependency resolver may throw NotSupportedException when its complete identity is unavailable; OpenAsync then
    ///     disables persistence without disabling waveform generation.
    /// </remarks>
    public static AudioWaveformCacheRequest FromPreparedMediaFile(string directory, string preparedPath,
        DecodedMediaTrack selectedAudio, DecodedMediaDescription description, string decoderRecipe,
        Func<CancellationToken, ValueTask<AudioWaveformCacheKey>>? additionalInputIdentity = null,
        AudioWaveformOptions? options = null, AssetReference? sourceReference = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(preparedPath);
        if (!Path.IsPathFullyQualified(preparedPath))
        {
            throw new ArgumentException("Prepared waveform input requires an absolute path.", nameof(preparedPath));
        }

        var track = AudioWaveformPreparedMediaIdentity.Create(selectedAudio, description, sourceReference);
        return new AudioWaveformCacheRequest(directory, decoderRecipe,
            token => HashPreparedMediaFileAsync(preparedPath, track, additionalInputIdentity, token), options);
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
            using (var writer = new BinaryWriter(bytes, Encoding.UTF8, true))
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
        catch (Exception error) when (error is IOException or UnauthorizedAccessException or InvalidDataException
                                          or NotSupportedException)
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

    /// <summary>Combines the complete streaming content digest with already copied occurrence/timing metadata.</summary>
    private static async ValueTask<AudioWaveformCacheKey> HashPreparedMediaFileAsync(string path,
        AudioWaveformCacheKey track, Func<CancellationToken, ValueTask<AudioWaveformCacheKey>>? additionalInput,
        CancellationToken token)
    {
        AudioWaveformCacheKey? additional = null;
        if (additionalInput is not null)
        {
            additional = await additionalInput(token).ConfigureAwait(false) ??
                         throw new NotSupportedException("The complete waveform dependency identity is unavailable.");
        }

        token.ThrowIfCancellationRequested();
        var content = await HashPreparedFileAsync(path, token).ConfigureAwait(false);
        token.ThrowIfCancellationRequested();
        using var bytes = new MemoryStream();
        using (var writer = new BinaryWriter(bytes, Encoding.UTF8, true))
        {
            writer.Write("Multitool.Waveform.PreparedMedia.v1");
            writer.Write(content.Digest);
            writer.Write(track.Digest);
            writer.Write(additional is not null);
            if (additional is not null)
            {
                writer.Write(additional.Digest);
            }
        }

        return new AudioWaveformCacheKey(bytes.ToArray());
    }
}
