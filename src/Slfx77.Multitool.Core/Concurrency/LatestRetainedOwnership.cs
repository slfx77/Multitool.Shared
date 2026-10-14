// SPDX-License-Identifier: 0BSD

namespace Slfx77.Multitool.Core.Concurrency;

/// <summary>Keeps one admitted preparation input reachable until its asynchronous release succeeds.</summary>
internal sealed class LatestRetainedOwnership
{
    private readonly Lock _gate = new();
    private IAsyncDisposable? _owner;
    private Task? _attempt;
    private bool _failed;

    /// <summary>Records an input whose ownership has transferred with an admitted preparation.</summary>
    /// <param name="owner">The input released after preparation, independently of any playback lease.</param>
    internal LatestRetainedOwnership(IAsyncDisposable owner)
    {
        _owner = owner;
    }

    /// <summary>Gets whether an earlier release failed and still requires an explicit retry.</summary>
    internal bool HasFailed
    {
        get
        {
            lock (_gate) return _failed;
        }
    }

    /// <summary>Starts one release attempt on the caller's context, or shares its already-running attempt.</summary>
    /// <returns>Completion of input release; the original disposal exception is preserved on failure.</returns>
    /// <remarks>Only initial preparation cleanup and the scheduler's explicit retry entry point invoke this method.</remarks>
    internal Task ReleaseAsync()
    {
        IAsyncDisposable owner;
        TaskCompletionSource completion;
        lock (_gate)
        {
            if (_owner is null) return Task.CompletedTask;
            if (_attempt is { IsCompleted: false }) return _attempt;
            owner = _owner;
            completion = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            _attempt = completion.Task;
        }

        _ = CompleteReleaseAsync(owner, completion);
        return completion.Task;
    }

    /// <summary>Releases on the invoking context and retains the input when its disposal fails.</summary>
    /// <param name="owner">The input held throughout this attempt.</param>
    /// <param name="completion">The attempt published before user disposal code can reenter.</param>
    /// <returns>Completion after recording ownership and publishing the original result.</returns>
    private async Task CompleteReleaseAsync(IAsyncDisposable owner, TaskCompletionSource completion)
    {
        try
        {
            await owner.DisposeAsync();
            lock (_gate)
            {
                _owner = null;
                _failed = false;
                completion.SetResult();
            }
        }
        catch (Exception exception)
        {
            lock (_gate)
            {
                _failed = true;
                completion.SetException(exception);
            }
        }
    }
}
