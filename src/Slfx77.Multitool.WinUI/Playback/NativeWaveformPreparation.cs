using Slfx77.Multitool.Core.Media;
using Slfx77.Multitool.Media.Audio;
using Slfx77.Multitool.Media.Playback;

namespace Slfx77.Multitool.WinUI.Playback;

/// <summary>Owns one optional background envelope scan and drains its decoder before input retirement.</summary>
/// <remarks>The publication callback is awaited, allowing at most one dispatched snapshot in flight.
/// This helper owns no native player, clock, source identity or presentation state.</remarks>
internal sealed class NativeWaveformPreparation : IAsyncDisposable
{
    private readonly NativeMediaAnalysisJob _job;
    private NativeWaveformSource? _source;
    private Exception? _openingRetirementFailure;

    /// <summary>Starts bounded generation away from native activation; all decoder ownership stays with the iterator.</summary>
    /// <param name="openSource">Opens an independent decoder and retained source lease.</param>
    /// <param name="publish">Awaits one checked presentation or cancellation, without retaining snapshot history.</param>
    /// <param name="sourceLifetime">The selected source lifetime, canceled without waiting for a dispatcher callback.</param>
    /// <param name="cacheRequest">Optional persistent identity and options, resolved independently of native playback.</param>
    internal NativeWaveformPreparation(Func<CancellationToken, ValueTask<IAudioSource>> openSource,
        Func<AudioWaveformEnvelope, CancellationToken, ValueTask> publish, CancellationToken sourceLifetime,
        AudioWaveformCacheRequest? cacheRequest = null)
    {
        ArgumentNullException.ThrowIfNull(openSource);
        ArgumentNullException.ThrowIfNull(publish);
        _job = new NativeMediaAnalysisJob(token => GenerateAsync(openSource, publish, cacheRequest, token),
            () => _source?.DisposalFailure ?? _openingRetirementFailure, sourceLifetime);
    }

    /// <summary>Completes after generation and decoder cleanup; failures are reported separately from native playback.</summary>
    internal Task Completion => _job.Completion;
    /// <summary>The optional generation or cleanup failure, available after Completion.</summary>
    internal Exception? Failure => _job.Failure;

    /// <summary>Cancels pending publication and drains even a decoder that ignores cooperative cancellation.</summary>
    public ValueTask DisposeAsync() => _job.DisposeAsync();

    /// <summary>Publishes bounded waveform snapshots and persists a final envelope only after generator disposal succeeds.</summary>
    private async Task GenerateAsync(Func<CancellationToken, ValueTask<IAudioSource>> openSource,
        Func<AudioWaveformEnvelope, CancellationToken, ValueTask> publish, AudioWaveformCacheRequest? cacheRequest,
        CancellationToken token)
    {
        var cached = cacheRequest is null ? null : await cacheRequest.OpenAsync(token).ConfigureAwait(false);
        if (cached?.TryRead(token) is { } hit)
        {
            token.ThrowIfCancellationRequested();
            await publish(hit, token).ConfigureAwait(false);
            return;
        }
        AudioWaveformEnvelope? final = null;
        await foreach (var envelope in AudioWaveformGenerator.GenerateAsync(async cancellationToken =>
        {
            try
            {
                var source = await openSource(cancellationToken).ConfigureAwait(false);
                _source = new NativeWaveformSource(source);
                return _source;
            }
            catch (Exception error)
            {
                // Failed factory cleanup may still borrow the prepared file even before it returns a cursor.
                if (error.Data.Contains(DecodedMediaAudioSource.RetainedSessionDataKey) ||
                    error.Data.Contains(DecodedMediaProviderChain.RetirementDataKey) ||
                    error.Data.Contains("WindowsFirstMediaInput.Retirement") ||
                    error.Data.Contains("NativeFilePcmSource.Retirement")) _openingRetirementFailure = error;
                throw;
            }
        }, options: cacheRequest?.Options, cancellationToken: token))
        {
            token.ThrowIfCancellationRequested();
            await publish(envelope, token).ConfigureAwait(false);
            if (envelope.IsFinal) final = envelope;
        }
        // Iterator disposal must succeed before any result becomes persistent.
        token.ThrowIfCancellationRequested();
        if (final is not null) cached?.TryStore(final, token);
    }
}
