namespace Slfx77.Multitool.Core.Media;

/// <summary>
///     Retains ordered media prerequisites such as an immutable prepared file followed by its existing source
///     snapshot lease.
/// </summary>
/// <remarks>
///     The root and acquired leases share the same prerequisites without copying bytes or creating a BrowserSession.
///     Releasing the root prevents new leases. The final reference drains prerequisites in order; a failed release
///     retains that prerequisite and all later owners for an explicit retry by the reference responsible for retirement.
/// </remarks>
public sealed class MediaInputOwner : IAsyncDisposable
{
    private readonly Lock _gate = new();
    private readonly IAsyncDisposable[] _owners;
    private int _leaseCount;
    private int _next;
    private Task? _retirement;
    private bool _rootReleased;
    private bool _rootRetiresInput;

    /// <summary>Takes ownership after copying and validating the complete dependency order.</summary>
    /// <param name="owners">Resources released from first to last; an empty array represents a documented borrowed input.</param>
    public MediaInputOwner(params IAsyncDisposable[] owners)
    {
        ArgumentNullException.ThrowIfNull(owners);
        foreach (var owner in owners)
        {
            ArgumentNullException.ThrowIfNull(owner);
        }

        _owners = [.. owners];
    }

    /// <summary>
    ///     Relinquishes the root reference and closes admission; without outstanding leases it owns ordered retirement
    ///     and retries.
    /// </summary>
    /// <returns>
    ///     Immediate completion when another lease retains the input, otherwise completion of this root's retirement
    ///     attempt.
    /// </returns>
    /// <remarks>
    ///     When leases remain, this method does not wait for them and repeated root disposal cannot retire their
    ///     prerequisites. The final lease is then responsible for awaiting and retrying actual input retirement.
    /// </remarks>
    public ValueTask DisposeAsync()
    {
        lock (_gate)
        {
            if (!_rootReleased)
            {
                _rootReleased = true;
                _rootRetiresInput = _leaseCount == 0;
            }

            return _rootRetiresInput ? RetireAsync() : ValueTask.CompletedTask;
        }
    }

    /// <summary>Retains the exact prepared file and source prerequisites while another decoder or native source is retiring.</summary>
    /// <returns>A new independently disposable reference to these same immutable input prerequisites.</returns>
    /// <remarks>
    ///     Acquire before handing the root to an operation that may dispose it. This does not validate or open
    ///     a path, resolve a different asset occurrence, or create a replacement source snapshot.
    /// </remarks>
    /// <exception cref="ObjectDisposedException">Root disposal has begun, even if existing leases still retain the input.</exception>
    /// <exception cref="OverflowException">The number of live leases cannot be represented.</exception>
    public MediaInputLease AcquireLease()
    {
        lock (_gate)
        {
            ObjectDisposedException.ThrowIf(_rootReleased, this);
            var lease = new MediaInputLease(this);
            _leaseCount = checked(_leaseCount + 1);
            return lease;
        }
    }

    /// <summary>Creates a closed private root whose sole lease exclusively owns an existing resource.</summary>
    /// <param name="input">The transferred original prerequisite, or null for an independent borrowed input.</param>
    /// <returns>The sole final-reference lease, with no exposed root and no construction-time resource release.</returns>
    internal static MediaInputLease CreateOwnedLease(IAsyncDisposable? input)
    {
        var owner = new MediaInputOwner(input is null ? [] : [input]);
        lock (owner._gate)
        {
            owner._rootReleased = true;
            owner._leaseCount = 1;
            return new MediaInputLease(owner);
        }
    }

    /// <summary>Relinquishes one lease exactly once and assigns actual retirement to the final reference.</summary>
    /// <param name="lease">The lease belonging to this owner; its release flags are accessed only under this gate.</param>
    /// <returns>Immediate completion for a nonfinal reference, or the final lease's current/retried retirement attempt.</returns>
    internal ValueTask ReleaseLeaseAsync(MediaInputLease lease)
    {
        lock (_gate)
        {
            if (!lease.ReferenceReleased)
            {
                lease.ReferenceReleased = true;
                _leaseCount--;
                lease.RetiresInput = _rootReleased && _leaseCount == 0;
            }

            return lease.RetiresInput ? RetireAsync() : ValueTask.CompletedTask;
        }
    }

    /// <summary>Shares the one active retirement attempt and retries only failed or canceled unfinished prerequisites.</summary>
    /// <returns>The current final-reference retirement, called only while holding the ownership gate.</returns>
    private ValueTask RetireAsync()
    {
        if (_retirement is null || _retirement.IsFaulted || _retirement.IsCanceled)
        {
            _retirement = ReleaseAsync();
        }

        return new ValueTask(_retirement);
    }

    /// <summary>Publishes the attempt before callbacks and remembers each successfully released resource.</summary>
    /// <returns>Completion after the final retained prerequisite drains; failures leave the current index available for retry.</returns>
    private async Task ReleaseAsync()
    {
        await Task.Yield();
        while (_next < _owners.Length)
        {
            await _owners[_next].DisposeAsync().ConfigureAwait(false);
            _next++;
        }
    }
}
