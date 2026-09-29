namespace Slfx77.Multitool.WinUI.Playback;

/// <summary>Retains native input cleanup and its owners until success; failed cleanup cannot disappear from shutdown.</summary>
/// <remarks>Access this collection on the owning dispatcher. Failed disposal is reported again, never blindly retried.</remarks>
internal sealed class NativeMediaRetirements
{
    private readonly List<(Task Completion, object Owners)> _pending = new();

    /// <summary>Tracks cleanup together with the input and independent decoder it is retiring.</summary>
    internal void Add(Task completion, object owners)
    {
        ArgumentNullException.ThrowIfNull(completion);
        ArgumentNullException.ThrowIfNull(owners);
        _pending.Add((completion, owners));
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
            _pending.RemoveAll(entry => ReferenceEquals(entry.Completion, completion));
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
