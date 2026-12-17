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
    internal NativeWaveformPreparation(Func<CancellationToken, ValueTask<IAudioSource>> openSource,
        Func<AudioWaveformEnvelope, CancellationToken, ValueTask> publish, CancellationToken sourceLifetime)
    {
        ArgumentNullException.ThrowIfNull(openSource);
        ArgumentNullException.ThrowIfNull(publish);
        _job = new NativeMediaAnalysisJob(token => GenerateAsync(openSource, publish, token),
            () => _source?.DisposalFailure ?? _openingRetirementFailure, sourceLifetime);
    }

    /// <summary>Completes after generation and decoder cleanup; failures are reported separately from native playback.</summary>
    internal Task Completion => _job.Completion;

    /// <summary>The optional generation or cleanup failure, available after Completion.</summary>
    internal Exception? Failure => _job.Failure;

    /// <summary>Cancels pending publication and drains even a decoder that ignores cooperative cancellation.</summary>
    public ValueTask DisposeAsync()
    {
        return _job.DisposeAsync();
    }

    /// <summary>Publishes bounded waveform snapshots and drains the independently opened source.</summary>
    private async Task GenerateAsync(Func<CancellationToken, ValueTask<IAudioSource>> openSource,
        Func<AudioWaveformEnvelope, CancellationToken, ValueTask> publish, CancellationToken token)
    {
        try
        {
            await foreach (var envelope in AudioWaveformGenerator.GenerateAsync(
                               async cancellationToken => await OpenOwnedSourceAsync(openSource, cancellationToken)
                                   .ConfigureAwait(false), cancellationToken: token))
            {
                token.ThrowIfCancellationRequested();
                await publish(envelope, token).ConfigureAwait(false);
            }
        }
        finally
        {
            if (_source is not null)
            {
                await _source.DisposeAsync().ConfigureAwait(false);
            }
        }
    }

    /// <summary>Takes one independent cursor and records cleanup failures while opening it.</summary>
    private async ValueTask<NativeWaveformSource> OpenOwnedSourceAsync(
        Func<CancellationToken, ValueTask<IAudioSource>> openSource, CancellationToken token)
    {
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
