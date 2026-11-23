namespace Slfx77.Multitool.WinUI.Images;

/// <summary>One running thumbnail decode's own cancellation, linked to its source session's.</summary>
/// <remarks>
///     The worker creates one for each decode and publishes it on the tile, so recycling or resetting the tile stops the
///     decode while retiring the source still stops every decode. As with the session's cancellation, the decoder's
///     registered callbacks run synchronously on the canceling thread, here the presentation thread, so they must not
///     wait for the decode they cancel. A callback failure is retained for the worker to report, never thrown at the
///     presentation thread.
/// </remarks>
internal sealed class ThumbnailDecode : IDisposable
{
    private readonly CancellationTokenSource _cancellation;
    private readonly Lock _gate = new();
    private Exception? _callbackFailure;
    private bool _canceled;
    private bool _finished;

    /// <summary>Creates the decode's token, linked to the session's retirement token.</summary>
    /// <param name="session">The source session's retirement token.</param>
    internal ThumbnailDecode(CancellationToken session)
    {
        _cancellation = CancellationTokenSource.CreateLinkedTokenSource(session);
        Token = _cancellation.Token;
    }

    /// <summary>The token the decoder observes; canceled by the tile or by the session's retirement.</summary>
    internal CancellationToken Token { get; }

    /// <summary>Whether the tile canceled this decode, independently of the session's retirement.</summary>
    internal bool IsCanceled
    {
        get
        {
            lock (_gate)
            {
                return _canceled;
            }
        }
    }

    /// <summary>Releases the token once the decoder has returned; later cancellation only marks the decode.</summary>
    public void Dispose()
    {
        lock (_gate)
        {
            if (_finished)
            {
                return;
            }

            _finished = true;
        }

        _cancellation.Dispose();
    }

    /// <summary>Cancels this decode once; after the decoder has returned, only marks it canceled.</summary>
    /// <remarks>
    ///     Runs the decoder's cancellation callbacks under this decode's gate, so its token cannot be released while
    ///     they run. Their failure is retained for <see cref="TakeCallbackFailure" />.
    /// </remarks>
    internal void Cancel()
    {
        lock (_gate)
        {
            if (_canceled)
            {
                return;
            }

            _canceled = true;
            if (_finished)
            {
                return;
            }

            try
            {
                _cancellation.Cancel();
            }
            catch (AggregateException failure)
            {
                _callbackFailure = failure;
            }
        }
    }

    /// <summary>Rejects the result of a decode its tile canceled, even when the decoder ignored the token.</summary>
    /// <exception cref="OperationCanceledException">The tile canceled this decode.</exception>
    internal void ThrowIfCanceled()
    {
        if (IsCanceled)
        {
            throw new OperationCanceledException("The tile abandoned this thumbnail decode.", Token);
        }
    }

    /// <summary>Takes the failure raised by one of the decoder's cancellation callbacks, at most once.</summary>
    /// <returns>The aggregated callback failure, or null when every callback returned normally.</returns>
    internal Exception? TakeCallbackFailure()
    {
        lock (_gate)
        {
            var failure = _callbackFailure;
            _callbackFailure = null;
            return failure;
        }
    }
}
