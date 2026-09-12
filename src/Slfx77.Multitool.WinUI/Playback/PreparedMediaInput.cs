using Windows.Media.Core;
using Slfx77.Multitool.Core.Playback;
using Slfx77.Multitool.Core.Media;

namespace Slfx77.Multitool.WinUI.Playback;

/// <summary>Owns a prepared native media source and the resources that keep its bytes available.</summary>
/// <remarks>Disposal releases the source first, then retained owners in the supplied order, including after failures.</remarks>
public sealed class PreparedMediaInput : IAsyncDisposable
{
    private readonly IAsyncDisposable[] _retainedOwners;
    private bool _disposed;

    /// <summary>Takes ownership of an already prepared source and a copy of its ordered retention list.</summary>
    /// <param name="source">The source to attach only after player error observation is ready.</param>
    /// <param name="retainedOwners">Resources disposed in order after the source, for example a file followed by its source lease.</param>
    /// <exception cref="ArgumentNullException">The source, retention list, or one of its elements is null.</exception>
    public PreparedMediaInput(MediaSource source, params IAsyncDisposable[] retainedOwners)
    {
        ArgumentNullException.ThrowIfNull(source);
        ArgumentNullException.ThrowIfNull(retainedOwners);
        foreach (var owner in retainedOwners) ArgumentNullException.ThrowIfNull(owner);
        Source = source;
        _retainedOwners = [.. retainedOwners];
    }

    /// <summary>The prepared source borrowed by the session's native player.</summary>
    public MediaSource Source { get; }

    /// <summary>Optionally opens an independent normalized decoder for the exact same retained source bytes.</summary>
    /// <remarks>The factory must never return a player-owned stream. It transfers a separate decoder and lease;
    /// failed factories release partial resources. NativeMediaSession drains its scan before disposing this input.
    /// Sound-bank, companion and synthesis choices must match the native preparation's actual inputs.</remarks>
    public Func<CancellationToken, ValueTask<IAudioSource>>? OpenWaveformSource { get; private set; }

    /// <summary>Attaches optional waveform decoding before transferring this input to a native session.</summary>
    /// <param name="openSource">An independent decoder factory bound to the same already retained input bytes.</param>
    /// <returns>This same owned input; no source, file, bytes or retention owners are copied or transferred.</returns>
    /// <remarks>Configure only during preparation, before adoption. Existing FromWaveAsync behavior is unchanged.</remarks>
    public PreparedMediaInput WithWaveformSource(Func<CancellationToken, ValueTask<IAudioSource>> openSource)
    {
        ArgumentNullException.ThrowIfNull(openSource);
        ObjectDisposedException.ThrowIf(_disposed, this);
        OpenWaveformSource = openSource;
        return this;
    }

    /// <summary>Creates a file source, taking retention ownership only when construction succeeds.</summary>
    /// <param name="path">The absolute prepared-file path, owned independently of mutable source paths.</param>
    /// <param name="retainedOwners">Resources disposed after the native source, in the supplied order.</param>
    /// <returns>An input owned by the caller until a session accepts it.</returns>
    /// <exception cref="ArgumentException">The path is not absolute or a retention owner is invalid.</exception>
    public static PreparedMediaInput FromFile(string path, params IAsyncDisposable[] retainedOwners)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(path);
        if (!Path.IsPathFullyQualified(path)) throw new ArgumentException("A prepared file requires an absolute path.", nameof(path));
        var source = MediaSource.CreateFromUri(new Uri(path));
        try { return new PreparedMediaInput(source, retainedOwners); }
        catch { source.Dispose(); throw; }
    }

    /// <summary>Prepares complete WAVE bytes through the common encoded-byte file writer.</summary>
    /// <param name="wave">The existing WAVE payload, unchanged until this operation completes.</param>
    /// <param name="cancellationToken">Cancels file preparation and releases incomplete output.</param>
    /// <param name="retainedOwners">Owners transferred only on success and disposed after the prepared file.</param>
    /// <returns>A paused-player input; the adapter remains responsible for validating WAVE contents.</returns>
    public static Task<PreparedMediaInput> FromWaveAsync(ReadOnlyMemory<byte> wave,
        CancellationToken cancellationToken = default, params IAsyncDisposable[] retainedOwners) =>
        FromBytesAsync(wave, ".wav", cancellationToken, retainedOwners);

    /// <summary>Prepares one encoded media payload without decoding it or caching it by source path.</summary>
    /// <param name="bytes">The already encoded payload, borrowed unchanged until completion.</param>
    /// <param name="extension">The adapter-identified filename extension, such as .wav or .mp3.</param>
    /// <param name="cancellationToken">Cancels preparation and releases incomplete output.</param>
    /// <param name="retainedOwners">Owners transferred only on success and disposed after the prepared file.</param>
    /// <returns>A native input that owns its independent prepared file.</returns>
    public static async Task<PreparedMediaInput> FromBytesAsync(ReadOnlyMemory<byte> bytes, string extension,
        CancellationToken cancellationToken = default, params IAsyncDisposable[] retainedOwners)
    {
        ArgumentNullException.ThrowIfNull(retainedOwners);
        foreach (var owner in retainedOwners) ArgumentNullException.ThrowIfNull(owner);
        var owners = retainedOwners.ToArray();
        var file = await PreparedMediaFile.CreateAsync(bytes, extension, cancellationToken);
        try
        {
            cancellationToken.ThrowIfCancellationRequested();
            return FromFile(file.FilePath, [file, .. owners]);
        }
        catch
        {
            await file.DisposeAsync();
            throw;
        }
    }

    /// <summary>Releases the native source and every retained resource exactly once.</summary>
    public async ValueTask DisposeAsync()
    {
        if (_disposed) return;
        _disposed = true;
        List<Exception>? failures = null;
        try { Source.Dispose(); }
        catch (Exception ex) { (failures ??= []).Add(ex); }
        foreach (var owner in _retainedOwners)
        {
            try { await owner.DisposeAsync(); }
            catch (Exception ex) { (failures ??= []).Add(ex); }
        }
        if (failures is { Count: > 0 }) throw new AggregateException(failures);
    }
}
