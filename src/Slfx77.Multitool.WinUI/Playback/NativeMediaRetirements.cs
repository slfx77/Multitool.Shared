namespace Slfx77.Multitool.WinUI.Playback;

/// <summary>Retains native input cleanup and its owners until success; failed cleanup cannot disappear from shutdown.</summary>
/// <remarks>
///     Access on the owning dispatcher. Failed disposal is reported again unless an explicit cleanup-only retry was
///     registered.
/// </remarks>
internal sealed class NativeMediaRetirements
{
    private readonly List<(Task Completion, object Owners, Func<Task>? RetryInputCleanup)> _pending = new();
    private Task? _inputCleanupRetry;

    /// <summary>Tracks cleanup together with its owners and any explicitly admitted prerequisite-only retry.</summary>
    /// <param name="completion">The initial cleanup; failed native or dependent teardown remains represented here.</param>
    /// <param name="owners">Exact resources retained until their corresponding cleanup succeeds.</param>
    /// <param name="retryInputCleanup">
    ///     Optional retry that never replays native/dependent teardown. It must return the original failed completion
    ///     when that failure is not eligible, and must not await its own enclosing retry pass.
    /// </param>
    internal void Add(Task completion, object owners, Func<Task>? retryInputCleanup = null)
    {
        ArgumentNullException.ThrowIfNull(completion);
        ArgumentNullException.ThrowIfNull(owners);
        _pending.Add((completion, owners, retryInputCleanup));
    }

    /// <summary>Retains partially activated owners when failed native cleanup makes prerequisite disposal unsafe.</summary>
    /// <remarks>
    ///     The adopting callback returns normally to transfer ownership, then reports this same failure.
    ///     Its fault task is observed here and retained for subsequent shutdown reporting without retrying disposal.
    /// </remarks>
    internal void AddFailed(Exception failure, object owners)
    {
        ArgumentNullException.ThrowIfNull(failure);
        var completion = Task.FromException(failure);
        _ = completion.Exception;
        Add(completion, owners);
    }

    /// <summary>Releases retained owner references only after their exact cleanup has completed successfully.</summary>
    internal void RemoveSuccessful(Task completion)
    {
        if (completion.IsCompletedSuccessfully)
        {
            _pending.RemoveAll(entry => ReferenceEquals(entry.Completion, completion));
        }
    }

    /// <summary>Joins an active explicit retry, preserving every record without a safe prerequisite-only retry.</summary>
    /// <returns>Completion only after all currently retained cleanup succeeds, including independent unretryable records.</returns>
    /// <remarks>
    ///     Publish before callbacks can reenter. Original completion objects remain historical; only the corresponding
    ///     current record advances to its retry task. Successful owners are removed by the ordinary drain.
    /// </remarks>
    internal Task RetryInputCleanupAsync()
    {
        if (_inputCleanupRetry is { IsCompleted: false })
        {
            return _inputCleanupRetry;
        }

        var completion = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        _inputCleanupRetry = completion.Task;
        _ = RetryInputCleanupCoreAsync(completion);
        return completion.Task;
    }

    /// <summary>Drains admitted work before starting explicit retries and then reuses the ordinary all-record drain.</summary>
    /// <param name="completion">The retry pass published before any callback can observe or reenter it.</param>
    private async Task RetryInputCleanupCoreAsync(TaskCompletionSource completion)
    {
        try
        {
            var pending = _pending.ToArray();
            await Task.WhenAll(pending.Select(entry => entry.Completion)).ConfigureAwait(
                ConfigureAwaitOptions.ContinueOnCapturedContext | ConfigureAwaitOptions.SuppressThrowing);
            foreach (var entry in pending)
            {
                if (entry.Completion.IsCompletedSuccessfully || entry.RetryInputCleanup is null)
                {
                    continue;
                }

                Task retry;
                try
                {
                    retry = entry.RetryInputCleanup();
                }
                catch (Exception error)
                {
                    retry = Task.FromException(error);
                }

                var index = _pending.FindIndex(current => ReferenceEquals(current.Completion, entry.Completion) &&
                                                          ReferenceEquals(current.Owners, entry.Owners) &&
                                                          ReferenceEquals(current.RetryInputCleanup,
                                                              entry.RetryInputCleanup));
                if (index >= 0)
                {
                    _pending[index] = (retry, entry.Owners, entry.RetryInputCleanup);
                }
            }

            await DrainAsync();
            completion.TrySetResult();
        }
        catch (Exception error)
        {
            completion.TrySetException(error);
        }
    }

    /// <summary>
    ///     Drains successive snapshots, including work added by pending recoveries, and preserves failed owners for later
    ///     reporting.
    /// </summary>
    internal async Task DrainAsync()
    {
        while (_pending.Count != 0)
        {
            var pending = _pending.Select(entry => entry.Completion).ToArray();
            try
            {
                await Task.WhenAll(pending);
            }
            finally
            {
                _pending.RemoveAll(entry => entry.Completion.IsCompletedSuccessfully);
            }
        }
    }
}
