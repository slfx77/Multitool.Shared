using Slfx77.Multitool.Core.Media;
using Slfx77.Multitool.Media.Audio;
using Slfx77.Multitool.Media.Playback;

namespace Slfx77.Multitool.WinUI.Playback;

/// <summary>Owns one optional background envelope scan and drains its decoder before input retirement.</summary>
/// <remarks>
///     The publication callback is awaited, allowing at most one dispatched snapshot in flight.
///     This helper owns no native player, clock, source identity or presentation state.
/// </remarks>
internal sealed class NativeWaveformPreparation : IAsyncDisposable
{
    private readonly NativeMediaAnalysisJob _job;
    private Exception? _openingRetirementFailure;
    private NativeWaveformSource? _source;

    /// <summary>Starts bounded generation away from native activation; all decoder ownership stays with the iterator.</summary>
    /// <param name="openSource">Opens an independent decoder and retained source lease.</param>
    /// <param name="publish">Awaits one checked presentation or cancellation, without retaining snapshot history.</param>
    /// <param name="sourceLifetime">The selected source lifetime, canceled without waiting for a dispatcher callback.</param>
    /// <param name="cacheRequest">Optional persistent identity and options, resolved independently of native playback.</param>
    /// <param name="sourceCache">
    ///     Optional cache factory requiring the actual independently opened decoder, before any PCM
    ///     reads.
    /// </param>
    internal NativeWaveformPreparation(Func<CancellationToken, ValueTask<IAudioSource>> openSource,
        Func<AudioWaveformEnvelope, CancellationToken, ValueTask> publish, CancellationToken sourceLifetime,
        AudioWaveformCacheRequest? cacheRequest = null,
        Func<IAudioSource, AudioWaveformCacheRequest?>? sourceCache = null)
    {
        ArgumentNullException.ThrowIfNull(openSource);
        ArgumentNullException.ThrowIfNull(publish);
        _job = new NativeMediaAnalysisJob(token => GenerateAsync(openSource, publish, cacheRequest, sourceCache, token),
            () => _source?.DisposalFailure ?? _openingRetirementFailure, sourceLifetime);
    }

    /// <summary>Completes after generation and decoder cleanup; failures are reported separately from native playback.</summary>
    internal Task Completion => _job.Completion;

    /// <summary>The optional generation or cleanup failure, available after Completion.</summary>
    internal Exception? Failure => _job.Failure;

    /// <summary>True after a verified persistent hit, false after cache admission/miss, or null while lookup is pending.</summary>
    internal bool? CacheHit { get; private set; }

    /// <summary>Optional persistence-admission failure, without changing waveform or playback availability.</summary>
    internal string? CacheUnavailableReason { get; private set; }

    /// <summary>Cancels pending publication and drains even a decoder that ignores cooperative cancellation.</summary>
    public ValueTask DisposeAsync()
    {
        return _job.DisposeAsync();
    }

    /// <summary>Publishes bounded waveform snapshots and persists a final envelope only after generator disposal succeeds.</summary>
    private async Task GenerateAsync(Func<CancellationToken, ValueTask<IAudioSource>> openSource,
        Func<AudioWaveformEnvelope, CancellationToken, ValueTask> publish, AudioWaveformCacheRequest? cacheRequest,
        Func<IAudioSource, AudioWaveformCacheRequest?>? sourceCache, CancellationToken token)
    {
        try
        {
            if (sourceCache is not null)
            {
                var opened = await OpenOwnedSourceAsync(openSource, token).ConfigureAwait(false);
                try
                {
                    cacheRequest = sourceCache(opened.Source);
                }
                catch (Exception error) when (error is IOException or UnauthorizedAccessException or ArgumentException
                                                  or NotSupportedException)
                {
                    cacheRequest = null;
                    CacheUnavailableReason = error.Message;
                }
            }

            var cached = cacheRequest is null ? null : await cacheRequest.OpenAsync(token).ConfigureAwait(false);
            CacheUnavailableReason ??= cacheRequest?.LastError;
            if (cached?.TryRead(token) is { } hit)
            {
                // Identity may require native negotiation; even a cache hit drains that source before publishing.
                if (_source is not null)
                {
                    await _source.DisposeAsync().ConfigureAwait(false);
                }

                token.ThrowIfCancellationRequested();
                CacheHit = true;
                await publish(hit, token).ConfigureAwait(false);
                return;
            }

            CacheHit = false;
            AudioWaveformEnvelope? final = null;
            await foreach (var envelope in AudioWaveformGenerator.GenerateAsync(
                               async cancellationToken => await OpenOwnedSourceAsync(openSource, cancellationToken)
                                   .ConfigureAwait(false),
                               cacheRequest?.Options, token))
            {
                token.ThrowIfCancellationRequested();
                await publish(envelope, token).ConfigureAwait(false);
                if (envelope.IsFinal)
                {
                    final = envelope;
                }
            }

            token.ThrowIfCancellationRequested();
            if (final is not null)
            {
                cached?.TryStore(final, token);
            }
        }
        finally
        {
            // Also covers cancellation or identity failure before the generator takes the opened source.
            if (_source is not null)
            {
                await _source.DisposeAsync().ConfigureAwait(false);
            }
        }
    }

    /// <summary>Takes one independent cursor and records unsafe opening cleanup before optional-cache handling can obscure it.</summary>
    private async ValueTask<NativeWaveformSource> OpenOwnedSourceAsync(
        Func<CancellationToken, ValueTask<IAudioSource>> openSource, CancellationToken token)
    {
        if (_source is not null)
        {
            return _source;
        }

        try
        {
            var source = await openSource(token).ConfigureAwait(false);
            _source = new NativeWaveformSource(source);
            return _source;
        }
        catch (Exception error)
        {
            if (error.Data.Contains(DecodedMediaAudioSource.RetainedSessionDataKey) ||
                error.Data.Contains(DecodedMediaProviderChain.RetirementDataKey) ||
                error.Data.Contains("WindowsFirstMediaInput.Retirement") ||
                error.Data.Contains("NativeFilePcmSource.Retirement"))
            {
                _openingRetirementFailure = error;
            }

            throw;
        }
    }
}
