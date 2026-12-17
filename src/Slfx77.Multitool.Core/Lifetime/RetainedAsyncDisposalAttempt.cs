// SPDX-License-Identifier: 0BSD

namespace Slfx77.Multitool.Core.Lifetime;

/// <summary>Keeps one explicitly owned resource reachable until its asynchronous release succeeds.</summary>
internal sealed class RetainedAsyncDisposalAttempt
{
    private readonly Lock _gate = new();
    private Task? _attempt;
    private bool _failed;
    private IAsyncDisposable? _owner;

    /// <summary>Records a resource transferred to an existing scheduler or passive lifetime owner.</summary>
    /// <param name="owner">The exact resource retained through every failed or canceled release attempt.</param>
    /// <param name="failed">Whether the transferring caller has already observed this owner's cleanup failure.</param>
    internal RetainedAsyncDisposalAttempt(IAsyncDisposable owner, bool failed = false)
    {
        _owner = owner;
        _failed = failed;
    }

    /// <summary>Gets whether an earlier release failed and still requires an explicit retry.</summary>
    internal bool HasFailed
    {
        get
        {
            lock (_gate)
            {
                return _failed;
            }
        }
    }

    /// <summary>Starts one release attempt on the caller's context, or shares its already-running attempt.</summary>
    /// <returns>Completion of input release; the original disposal exception is preserved on failure.</returns>
    /// <remarks>The owning caller invokes initial cleanup or explicit retry; concurrent calls share the active attempt.</remarks>
    internal Task ReleaseAsync()
    {
        IAsyncDisposable owner;
        TaskCompletionSource completion;
        lock (_gate)
        {
            if (_owner is null)
            {
                return Task.CompletedTask;
            }

            if (_attempt is { IsCompleted: false })
            {
                return _attempt;
            }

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
