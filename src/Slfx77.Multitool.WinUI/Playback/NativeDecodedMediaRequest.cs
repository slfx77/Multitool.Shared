namespace Slfx77.Multitool.WinUI.Playback;

/// <summary>Owns cancellation and completion of one native sample or Starting deferral.</summary>
internal sealed class NativeDecodedMediaRequest : IDisposable
{
    private readonly CancellationTokenSource _cancellation;
    private readonly object _gate = new();
    private readonly CancellationTokenRegistration _lifetime;
    private int _canceling;
    private bool _cleanupStarted;
    private Action? _complete;

    /// <summary>Retains a native deferral until its asynchronous work has stopped.</summary>
    public NativeDecodedMediaRequest(long version, Action complete, CancellationToken lifetime)
    {
        Version = version;
        _complete = complete;
        _cancellation = new CancellationTokenSource();
        Token = _cancellation.Token;
        _lifetime = lifetime.Register(Cancel);
    }

    /// <summary>The source seek version accepting this request.</summary>
    public long Version { get; }

    /// <summary>Cancellation that remains valid until completion.</summary>
    public CancellationToken Token { get; }

    /// <summary>Sample timing published by this request's worker, acknowledged only after its native deferral completes.</summary>
    internal NativeDecodedTargetSample? TargetSample { get; set; }

    /// <summary>Completes only after native deferral completion has been attempted.</summary>
    public TaskCompletionSource Completion { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);

    /// <summary>Completes the deferral and releases cancellation exactly once, including on native failure.</summary>
    public void Dispose()
    {
        Action? complete;
        bool cleanup;
        lock (_gate)
        {
            complete = _complete;
            _complete = null;
            cleanup = BeginCleanup();
        }

        try
        {
            complete?.Invoke();
        }
        finally
        {
            try
            {
                if (cleanup)
                {
                    ReleaseCancellation();
                }
            }
            finally
            {
                Completion.TrySetResult();
            }
        }
    }

    /// <summary>Cancels obsolete work without disposing registrations concurrently.</summary>
    public void Cancel()
    {
        lock (_gate)
        {
            if (_complete is null)
            {
                return;
            }

            _canceling++;
        }

        try
        {
            _cancellation.Cancel();
        }
        finally
        {
            bool cleanup;
            lock (_gate)
            {
                _canceling--;
                cleanup = BeginCleanup();
            }

            if (cleanup)
            {
                ReleaseCancellation();
            }
        }
    }

    /// <summary>Claims cancellation cleanup after completion and all explicit cancellation callbacks have returned.</summary>
    private bool BeginCleanup()
    {
        if (_cleanupStarted || _complete is not null || _canceling != 0)
        {
            return false;
        }

        _cleanupStarted = true;
        return true;
    }

    /// <summary>Unregisters parent cancellation outside locks before disposing the request's cancellation source.</summary>
    private void ReleaseCancellation()
    {
        _lifetime.Dispose();
        _cancellation.Dispose();
    }
}
