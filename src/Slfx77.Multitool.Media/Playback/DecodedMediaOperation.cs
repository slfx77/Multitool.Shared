namespace Slfx77.Multitool.Media.Playback;

/// <summary>Retains one invocation's linked cancellation until the owning session observes completion.</summary>
internal sealed class DecodedMediaOperation : IDisposable
{
    private readonly CancellationTokenSource _cancellation;
    private Action? _complete;

    /// <summary>Creates one invocation already registered in the session's drain count.</summary>
    internal DecodedMediaOperation(long generation, CancellationTokenSource cancellation, Action complete)
    {
        Generation = generation;
        _cancellation = cancellation;
        _complete = complete;
    }

    /// <summary>The generation this invocation is allowed to publish.</summary>
    internal long Generation { get; }

    /// <summary>Caller, source shutdown and generation cancellation combined.</summary>
    internal CancellationToken Token => _cancellation.Token;

    /// <summary>Releases registrations before reporting this invocation drained.</summary>
    public void Dispose()
    {
        var complete = Interlocked.Exchange(ref _complete, null);
        if (complete is null)
        {
            return;
        }

        try
        {
            _cancellation.Dispose();
        }
        finally
        {
            complete();
        }
    }
}
