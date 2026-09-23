using Slfx77.Multitool.Core.Media;
using Slfx77.Multitool.Media.Playback;

namespace Slfx77.Multitool.WinUI.Playback;

/// <summary>Measures an independently owned decoded input without consuming the player's samples or delaying activation.</summary>
internal sealed class NativeTimelinePreparation : IAsyncDisposable
{
    private readonly NativeMediaAnalysisJob _job;
    private IDecodedMediaSession? _source;
    private Exception? _retirementFailure;

    /// <summary>Starts one bounded scan; the shared analysis lifetime drains it before the playback input may retire.</summary>
    internal NativeTimelinePreparation(Func<CancellationToken, ValueTask<IDecodedMediaSession>> openSource,
        DecodedMediaDescription expected, Func<DecodedMediaTimeline, CancellationToken, ValueTask> publish,
        CancellationToken sourceLifetime)
    {
        ArgumentNullException.ThrowIfNull(openSource);
        ArgumentNullException.ThrowIfNull(expected);
        ArgumentNullException.ThrowIfNull(publish);
        _job = new NativeMediaAnalysisJob(token => ScanAsync(openSource, expected, publish, token),
            () => _retirementFailure, sourceLifetime);
    }

    /// <summary>Completes after scanning, source cleanup and at most one awaited publication.</summary>
    internal Task Completion => _job.Completion;
    /// <summary>Optional analysis failure; it does not stop otherwise playable media.</summary>
    internal Exception? Failure => _job.Failure;
    /// <summary>Cancels and drains the independently owned cursor, preserving failed cleanup prerequisites.</summary>
    public ValueTask DisposeAsync() => _job.DisposeAsync();

    /// <summary>Publishes only after a complete scan and successful retirement of its independently owned decoder.</summary>
    private async Task ScanAsync(Func<CancellationToken, ValueTask<IDecodedMediaSession>> openSource,
        DecodedMediaDescription expected, Func<DecodedMediaTimeline, CancellationToken, ValueTask> publish,
        CancellationToken token)
    {
        DecodedMediaTimeline? result = null;
        Exception? failure = null;
        try
        {
            _source = await openSource(token).ConfigureAwait(false);
            result = await DecodedMediaTimelineScanner.ReadAsync(_source, expected, token).ConfigureAwait(false);
        }
        catch (Exception error)
        {
            failure = error;
            if (error.Data.Contains(WindowsFirstMediaInput.RetirementDataKey) ||
                error.Data.Contains(DecodedMediaProviderChain.RetirementDataKey)) _retirementFailure = error;
        }
        if (_source is not null)
        {
            try { await _source.DisposeAsync().ConfigureAwait(false); _source = null; }
            catch (Exception error)
            {
                _retirementFailure = error;
                failure = failure is null ? error : new AggregateException(failure, error);
            }
        }
        if (failure is not null) System.Runtime.ExceptionServices.ExceptionDispatchInfo.Capture(failure).Throw();
        token.ThrowIfCancellationRequested();
        await publish(result!, token).ConfigureAwait(false);
    }
}
