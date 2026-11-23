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
    private readonly NativeMediaFinalDeclineRecovery? _finalDeclineRecovery;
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
        : this(owner, input, providers, waveformSource, waveformCache, cacheOptions, selection, null)
    {
    }

    /// <summary>Snapshots the existing single-use request plus one optional application preparation callback.</summary>
    /// <param name="owner">The active root retained until this request acquires its lease.</param>
    /// <param name="input">The exact immutable input context.</param>
    /// <param name="providers">The existing ordered decoded providers.</param>
    /// <param name="waveformSource">Optional independent analysis over the original bytes.</param>
    /// <param name="waveformCache">The matching optional waveform cache identity.</param>
    /// <param name="cacheOptions">Optional application analysis storage.</param>
    /// <param name="selection">The last complete observed native selection, or null before observation.</param>
    /// <param name="finalDeclineRecovery">Optional late recovery after cleanup-safe final decoded decline.</param>
    internal PreparedMediaFallbackRequest(MediaInputOwner owner, MediaDecoderInput input,
        DecodedMediaProviderChain providers,
        Func<CancellationToken, ValueTask<IAudioSource>>? waveformSource, AudioWaveformCacheRequest? waveformCache,
        MediaWaveformCacheOptions? cacheOptions, NativeMediaFallbackSelection? selection,
        NativeMediaFinalDeclineRecovery? finalDeclineRecovery)
    {
        _input = input;
        _providers = providers;
        _waveformSource = waveformSource;
        _waveformCache = waveformCache;
        _cacheOptions = cacheOptions;
        _selection = selection;
        _finalDeclineRecovery = finalDeclineRecovery;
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
            if (_transferred)
            {
                return ValueTask.CompletedTask;
            }

            if (_retirement is null || _retirement.IsFaulted || _retirement.IsCanceled)
            {
                _retirement = _lease.DisposeAsync().AsTask();
            }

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
            if (_transferred)
            {
                throw new InvalidOperationException("A media fallback request can prepare only once.");
            }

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
        if (_finalDeclineRecovery is not null)
        {
            return await PrepareWithFinalDeclineRecoveryAsync(cancellationToken).ConfigureAwait(false);
        }

        var prepared = await WindowsFirstMediaInput
            .PrepareDecodedAsync(_input, _lease, _providers, _cacheOptions, cancellationToken, _selection)
            .ConfigureAwait(false);
        try
        {
            // A source-only override carries no track correspondence. The decoded factory already
            // supplies an independent cursor bound to the restored selected audio occurrence.
            if (_selection is null && _waveformSource is not null)
            {
                prepared.WithWaveformSource(_waveformSource, _waveformCache);
            }

            return prepared;
        }
        catch (Exception failure)
        {
            await WindowsFirstMediaInput.RetireAfterFailureAsync(prepared, failure).ConfigureAwait(false);
            throw;
        }
    }

    /// <summary>
    ///     Keeps the original bytes across the decoded attempt and one application attempt without replacing the session
    ///     owner.
    /// </summary>
    /// <param name="cancellationToken">The existing replacement preparation token.</param>
    /// <returns>An owning decoded or application input; null application results rethrow the exact caught decline.</returns>
    private async Task<PreparedMediaInput> PrepareWithFinalDeclineRecoveryAsync(CancellationToken cancellationToken)
    {
        IAsyncDisposable? retained = _lease;
        PreparedMediaInput? prepared = null;
        try
        {
            var owner = new MediaInputOwner(_lease);
            retained = owner;
            var recovered = false;
            try
            {
                // Decoded admission owns only this child. The request root retains the immutable input
                // even after the decoded chain has drained and released every declined attempt.
                prepared = await WindowsFirstMediaInput.PrepareDecodedAsync(_input, owner.AcquireLease(),
                    _providers, _cacheOptions, cancellationToken, _selection).ConfigureAwait(false);
            }
            catch (MediaDecoderProvidersDeclinedException decline) when (CanRecover(decline))
            {
                var context = _selection?.CreateFinalDeclineContext(_input, decline)
                              ?? new NativeMediaFinalDeclineContext(_input, decline, null, null);
                cancellationToken.ThrowIfCancellationRequested();
                // Ownership transfers as the callback is invoked, including a synchronous throw.
                prepared = await _finalDeclineRecovery!(context, owner.AcquireLease(), cancellationToken)
                    .ConfigureAwait(false);
                if (prepared is null)
                {
                    throw;
                }

                recovered = true;
            }

            cancellationToken.ThrowIfCancellationRequested();
            var result = prepared ??
                         throw new InvalidOperationException("Fallback preparation returned no owning input.");
            // A converted replacement cannot inherit analysis factories or cache identity over the original bytes.
            if (!recovered && _selection is null && _waveformSource is not null)
            {
                result.WithWaveformSource(_waveformSource, _waveformCache);
            }

            try
            {
                await retained.DisposeAsync().ConfigureAwait(false);
            }
            catch (Exception cleanup)
            {
                // Preserve this failed final release for an explicit retry rather than disposing it twice here.
                PreserveRetirement(cleanup, cleanup, retained);
                retained = null;
                throw;
            }

            return result;
        }
        catch (Exception failure)
        {
            // A callback result has not been activated. Close it before releasing original prerequisites;
            // OwnedPreparation remains responsible for stale results returned successfully from this factory.
            if (prepared is not null)
            {
                await RetirePreservingFailureAsync(prepared, failure).ConfigureAwait(false);
            }

            if (retained is not null)
            {
                await RetirePreservingFailureAsync(retained, failure).ConfigureAwait(false);
            }

            throw;
        }
    }

    /// <summary>Accepts only the directly caught chain marker after complete successful cleanup of the failed attempt.</summary>
    private static bool CanRecover(MediaDecoderProvidersDeclinedException decline)
    {
        return decline.IsFinalChainDecline &&
               !decline.Data.Contains(DecodedMediaProviderChain.CleanupFailureDataKey) &&
               !decline.Data.Contains(DecodedMediaProviderChain.RetirementDataKey) &&
               !decline.Data.Contains(WindowsFirstMediaInput.CleanupFailureDataKey) &&
               !decline.Data.Contains(WindowsFirstMediaInput.RetirementDataKey);
    }

    /// <summary>Retires one owner while preserving the first error and every already recorded retry owner.</summary>
    /// <param name="owner">The unadopted result or request-local original-input owner.</param>
    /// <param name="failure">The unchanged primary failure receiving cleanup diagnostics.</param>
    private static async Task RetirePreservingFailureAsync(IAsyncDisposable owner, Exception failure)
    {
        try
        {
            await owner.DisposeAsync().ConfigureAwait(false);
        }
        catch (Exception cleanup)
        {
            PreserveRetirement(failure, cleanup, owner);
        }
    }

    /// <summary>Keeps existing retry owners reachable under their documented keys without replacing the primary exception.</summary>
    private static void PreserveRetirement(Exception failure, Exception cleanup, IAsyncDisposable owner)
    {
        var previousFailure = failure.Data[WindowsFirstMediaInput.CleanupFailureDataKey] as Exception;
        failure.Data[WindowsFirstMediaInput.CleanupFailureDataKey] = previousFailure is null
            ? cleanup
            : new AggregateException(previousFailure, cleanup);
        var previousOwner = failure.Data[WindowsFirstMediaInput.RetirementDataKey] as IAsyncDisposable;
        failure.Data[WindowsFirstMediaInput.RetirementDataKey] =
            previousOwner is null || ReferenceEquals(previousOwner, owner)
                ? owner
                : new MediaInputOwner(previousOwner, owner);
    }
}
