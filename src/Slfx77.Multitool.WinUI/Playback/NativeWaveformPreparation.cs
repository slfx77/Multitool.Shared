using Slfx77.Multitool.Core.Media;
using Slfx77.Multitool.Media.Audio;

namespace Slfx77.Multitool.WinUI.Playback;

/// <summary>Owns one optional background envelope scan and drains its decoder before input retirement.</summary>
/// <remarks>The publication callback is awaited, allowing at most one dispatched snapshot in flight.
/// This helper owns no native player, clock, source identity or presentation state.</remarks>
internal sealed class NativeWaveformPreparation : IAsyncDisposable
{
    private readonly CancellationTokenSource _cancellation;
    private readonly object _gate = new();
    private Task? _shutdown;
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
        _cancellation = CancellationTokenSource.CreateLinkedTokenSource(sourceLifetime);
        var token = _cancellation.Token;
        Completion = Task.Run(() => GenerateAsync(openSource, publish, token), CancellationToken.None);
    }

    /// <summary>Completes after generation and decoder cleanup; failures are reported separately from native playback.</summary>
    internal Task Completion { get; }
    /// <summary>The optional generation or cleanup failure, available after Completion.</summary>
    internal Exception? Failure { get; private set; }

    /// <summary>Cancels pending publication and drains even a decoder that ignores cooperative cancellation.</summary>
    public ValueTask DisposeAsync()
    {
        TaskCompletionSource completion;
        lock (_gate)
        {
            if (_shutdown is not null) return new ValueTask(_shutdown);
            completion = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            _shutdown = completion.Task;
        }
        _ = StopAsync(completion);
        return new ValueTask(completion.Task);
    }

    /// <summary>Preserves optional waveform failure while generator disposal completes before the task returns.</summary>
    private async Task GenerateAsync(Func<CancellationToken, ValueTask<IAudioSource>> openSource,
        Func<AudioWaveformEnvelope, CancellationToken, ValueTask> publish, CancellationToken token)
    {
        try
        {
            await foreach (var envelope in AudioWaveformGenerator.GenerateAsync(async cancellationToken =>
            {
                var source = await openSource(cancellationToken).ConfigureAwait(false);
                _source = new NativeWaveformSource(source);
                return _source;
            }, cancellationToken: token))
            {
                token.ThrowIfCancellationRequested();
                await publish(envelope, token).ConfigureAwait(false);
            }
        }
        catch (OperationCanceledException) when (token.IsCancellationRequested) { }
        catch (Exception error) { Failure = error; }
    }

    /// <summary>Observes cancellation callbacks without skipping the independently owned decoder's terminal cleanup.</summary>
    private async Task StopAsync(TaskCompletionSource completion)
    {
        Exception? failure = null;
        try { _cancellation.Cancel(); }
        catch (Exception error) { failure = error; }
        try { await Completion.ConfigureAwait(false); }
        finally { _cancellation.Dispose(); }
        if (_source?.DisposalFailure is { } disposalFailure)
            failure = failure is null ? disposalFailure : new AggregateException(failure, disposalFailure);
        if (failure is null) completion.TrySetResult();
        else completion.TrySetException(failure);
    }
}
