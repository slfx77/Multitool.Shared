namespace Slfx77.Multitool.Core.Media;

/// <summary>Retains the same immutable prepared input and source prerequisites as a MediaInputOwner.</summary>
/// <remarks>
///     This handle does not own a new source, path or browsing session. It keeps the owner's original
///     prerequisites alive while a replacement decoder prepares or an older native source drains.
/// </remarks>
public sealed class MediaInputLease : IAsyncDisposable
{
    private readonly MediaInputOwner _owner;

    /// <summary>Creates an unexposed handle while the owning root atomically increments its reference count.</summary>
    /// <param name="owner">The owner whose unchanged input prerequisites this lease retains.</param>
    internal MediaInputLease(MediaInputOwner owner)
    {
        _owner = owner;
    }

    /// <summary>Whether this reference has been relinquished; only the owning MediaInputOwner's gate accesses this flag.</summary>
    internal bool ReferenceReleased { get; set; }

    /// <summary>Whether this handle is responsible for final retirement and its retries, guarded by the owner's gate.</summary>
    internal bool RetiresInput { get; set; }

    /// <summary>Relinquishes this reference once, draining prerequisites only if this is the final released reference.</summary>
    /// <returns>Immediate completion while another reference remains, or completion of ordered final input retirement.</returns>
    /// <remarks>
    ///     A failed or canceled final retirement remains retryable by disposing this same lease again.
    ///     Successfully released prerequisites are not repeated; previously released nonfinal leases remain completed.
    /// </remarks>
    public ValueTask DisposeAsync()
    {
        return _owner.ReleaseLeaseAsync(this);
    }
}
