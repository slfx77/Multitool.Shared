using Slfx77.Multitool.Core.Media;
using Slfx77.Multitool.Media.Audio;
using Slfx77.Multitool.Media.Playback;

namespace Slfx77.Multitool.WinUI.Playback;

/// <summary>Owns a pre-acquired input lease while the original native source retires before decoded fallback preparation.</summary>
/// <remarks>
///     Unused requests release their lease. Preparation transfers ownership on entry, including cancellation
///     and failure; subsequent request disposal never releases a lease borrowed by the replacement decoder.
/// </remarks>
internal sealed class PreparedMediaFallbackRequest : IAsyncDisposable
{
    private readonly MediaWaveformCacheOptions? _cacheOptions;
    private readonly Lock _gate = new();
    private readonly MediaDecoderInput _input;
    private readonly MediaInputLease _lease;
    private readonly DecodedMediaProviderChain _providers;
    private readonly NativeMediaFallbackSelection? _selection;
    private readonly AudioWaveformCacheRequest? _waveformCache;
    private readonly Func<CancellationToken, ValueTask<IAudioSource>>? _waveformSource;
    private bool _disposed;
    private Task? _retirement;
    private bool _transferred;

    /// <summary>Snapshots exact-input preparation context and acquires a lease before the native input can be disposed.</summary>
    /// <param name="owner">The still-active root retained by the original native input.</param>
    /// <param name="input">The original immutable-file and source context.</param>
    /// <param name="providers">The ordered fallback providers.</param>
    /// <param name="waveformSource">An independent PCM factory over the same retained bytes, when configured.</param>
    /// <param name="waveformCache">The matching optional waveform cache request.</param>
    /// <param name="cacheOptions">Application storage for the actual fallback decoder's independent analysis cursor.</param>
    /// <param name="selection">The last complete native selection, captured before source retirement.</param>
    internal PreparedMediaFallbackRequest(MediaInputOwner owner, MediaDecoderInput input,
        DecodedMediaProviderChain providers,
        Func<CancellationToken, ValueTask<IAudioSource>>? waveformSource, AudioWaveformCacheRequest? waveformCache,
        MediaWaveformCacheOptions? cacheOptions = null, NativeMediaFallbackSelection? selection = null)
    {
        _input = input;
        _providers = providers;
        _waveformSource = waveformSource;
        _waveformCache = waveformCache;
        _cacheOptions = cacheOptions;
        _selection = selection;
        // Acquire last: no later construction step may fail after taking this live reference.
        _lease = owner.AcquireLease();
    }

    /// <summary>
    ///     Releases an unused lease with retryable cleanup; transferred input remains owned by preparation or its
    ///     returned decoder.
    /// </summary>
    /// <returns>Immediate completion after transfer, otherwise the current or explicitly retried unused-lease retirement.</returns>
    public ValueTask DisposeAsync()
    {
        lock (_gate)
        {
            _disposed = true;
            if (_transferred) return ValueTask.CompletedTask;
            if (_retirement is null || _retirement.IsFaulted || _retirement.IsCanceled)
                _retirement = _lease.DisposeAsync().AsTask();
            return new ValueTask(_retirement);
        }
    }

    /// <summary>Transfers this request's input lease once and prepares a decoded replacement after native retirement.</summary>
    /// <param name="cancellationToken">The active replacement/source lifetime.</param>
    /// <returns>
    ///     The owning decoded input with metadata and matching waveform configuration, without another fallback
    ///     registration.
    /// </returns>
    /// <exception cref="ObjectDisposedException">Unused request disposal already began.</exception>
    /// <exception cref="InvalidOperationException">Preparation was previously requested.</exception>
    /// <remarks>
    ///     The caller must retain failed cleanup owners recorded on the original exception under
    ///     WindowsFirstMediaInput or DecodedMediaProviderChain retirement keys. Disposing this request after transfer
    ///     does not release those owners or bypass an unfinished decoder's drain.
    /// </remarks>
    internal Task<PreparedMediaInput> PrepareAsync(CancellationToken cancellationToken)
    {
        lock (_gate)
        {
            ObjectDisposedException.ThrowIf(_disposed, this);
            if (_transferred) throw new InvalidOperationException("A media fallback request can prepare only once.");
            _transferred = true;
        }

        return PrepareCoreAsync(cancellationToken);
    }

    /// <summary>
    ///     Reuses the initial decoded-admission path and restores only waveform configuration tied to the retained
    ///     source.
    /// </summary>
    /// <param name="cancellationToken">The same owning preparation lifetime.</param>
    /// <returns>The replacement source after its independent waveform factory is configured.</returns>
    private async Task<PreparedMediaInput> PrepareCoreAsync(CancellationToken cancellationToken)
    {
        var prepared = await WindowsFirstMediaInput
            .PrepareDecodedAsync(_input, _lease, _providers, _cacheOptions, cancellationToken, _selection)
            .ConfigureAwait(false);
        try
        {
            // A source-only override carries no track correspondence. The decoded factory already
            // supplies an independent cursor bound to the restored selected audio occurrence.
            if (_selection is null && _waveformSource is not null)
                prepared.WithWaveformSource(_waveformSource, _waveformCache);
            return prepared;
        }
        catch (Exception failure)
        {
            await WindowsFirstMediaInput.RetireAfterFailureAsync(prepared, failure).ConfigureAwait(false);
            throw;
        }
    }
}
