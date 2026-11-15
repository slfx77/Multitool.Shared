// SPDX-License-Identifier: 0BSD

namespace Slfx77.Multitool.Core.Lifetime;

/// <summary>Owns one immutable reservation and resource identity through preparation, publication and retirement.</summary>
/// <typeparam name="TKey">Complete source, occurrence and appearance identity within the enclosing cache.</typeparam>
/// <typeparam name="TResource">Resource whose ownership transfers only when Attach succeeds.</typeparam>
/// <remarks>
///     Attach before fallible resource initialization, then call MarkPrepared before enlisting this entry
///     in the existing submission owner. Synchronously initialized resources that need no pending submission may
///     instead use PublishPrepared. Dispose is an explicit caller-proven-retirement operation, not ordinary scope
///     exit: earlier uses must also have retired. No publication, frame count, submission or pin return proves this.
/// </remarks>
public sealed class ResourceResidencyEntry<TKey, TResource> : ISubmissionParticipant, IDisposable
    where TKey : notnull where TResource : class, IDisposable
{
    private readonly long _allocationBytes;
    private readonly long _generation;
    private readonly TKey _key;
    private readonly ResourceResidencyCache<TKey, TResource> _owner;

    /// <summary>Creates a reservation token before the cache changes any current entry.</summary>
    /// <param name="owner">The sole cache authorized to mutate this token.</param>
    /// <param name="slot">Exact key slot retained across removal and key recreation.</param>
    /// <param name="key">Caller's immutable full cache key.</param>
    /// <param name="generation">Monotonically increasing identity within the owner.</param>
    /// <param name="allocationBytes">Complete admitted charge, retained until successful release.</param>
    internal ResourceResidencyEntry(ResourceResidencyCache<TKey, TResource> owner,
        ResourceResidencySlot<TKey, TResource> slot, TKey key, long generation, long allocationBytes)
    {
        _owner = owner;
        Slot = slot;
        _key = key;
        _generation = generation;
        _allocationBytes = allocationBytes;
    }

    /// <summary>Gets the caller-supplied identity, including after release, on the creating thread.</summary>
    public TKey Key
    {
        get
        {
            _owner.VerifyAccess();
            return _key;
        }
    }

    /// <summary>Gets this token's generation within the exact cache instance.</summary>
    public long Generation
    {
        get
        {
            _owner.VerifyAccess();
            return _generation;
        }
    }

    /// <summary>Gets the immutable byte charge, even after it has been returned.</summary>
    public long AllocationBytes
    {
        get
        {
            _owner.VerifyAccess();
            return _allocationBytes;
        }
    }

    /// <summary>Gets the current state without inferring resource readiness or completion.</summary>
    public ResourceResidencyState State
    {
        get
        {
            _owner.VerifyAccess();
            return CurrentState;
        }
    }

    /// <summary>Gets the attached resource for initialization or current use; retiring entries require an existing pin.</summary>
    /// <exception cref="InvalidOperationException">No resource is attached or access is on another thread.</exception>
    /// <exception cref="ObjectDisposedException">The entry is retiring or released.</exception>
    public TResource Resource => _owner.Borrow(this);

    /// <summary>Gets the exact retained key slot without dictionary lookup.</summary>
    internal ResourceResidencySlot<TKey, TResource> Slot { get; }

    /// <summary>Gets or sets state exclusively through the creating-thread cache.</summary>
    internal ResourceResidencyState CurrentState { get; set; }

    /// <summary>Gets or sets the resource held until its Dispose succeeds.</summary>
    internal TResource? AttachedResource { get; set; }

    /// <summary>Gets or sets the active borrow count without storing individual pins in the cache.</summary>
    internal int PinCount { get; set; }

    /// <summary>Gets or sets exact-entry callbacks allocated lazily before this entry's first pin.</summary>
    internal ResourceResidencyCache<TKey, TResource>.PinCallbacks? CachedPinCallbacks { get; set; }

    /// <summary>Gets or sets whether synchronous publication or one submission outcome resolved this candidate.</summary>
    internal bool PublicationResolved { get; set; }

    /// <summary>Equivalent to ReleaseAfterRetirement; requires the caller's complete retirement proof.</summary>
    /// <exception cref="InvalidOperationException">Pins remain or access is invalid.</exception>
    public void Dispose()
    {
        ReleaseAfterRetirement();
    }

    /// <summary>Publishes only a submitted, prepared, exact current candidate; other outcomes retain it for retirement.</summary>
    /// <param name="outcome">Actual outcome supplied by the existing command submission owner.</param>
    /// <exception cref="ArgumentOutOfRangeException">The outcome is unknown.</exception>
    /// <exception cref="InvalidOperationException">
    ///     Synchronous publication or an outcome already resolved this
    ///     candidate, or access is invalid.
    /// </exception>
    /// <exception cref="ObjectDisposedException">The entry has already released.</exception>
    /// <remarks>
    ///     This changes only preallocated references and counters. It invokes no comparer, resource disposer,
    ///     fence or native operation. Submitted means accepted ordering, not completed work.
    /// </remarks>
    public void OnSubmissionOutcome(SubmissionOutcome outcome)
    {
        _owner.Report(this, outcome);
    }

    /// <summary>Transfers resource ownership before initialization; rejection leaves the incoming resource caller-owned.</summary>
    /// <param name="resource">Unshared resource matching the complete reserved byte charge.</param>
    /// <exception cref="ArgumentNullException">The resource is null.</exception>
    /// <exception cref="InvalidOperationException">The entry is stale, already attached, or the resource is already owned.</exception>
    /// <exception cref="ObjectDisposedException">The cache is closed or entry released.</exception>
    public void Attach(TResource resource)
    {
        _owner.Attach(this, resource);
    }

    /// <summary>Marks the exact current attached candidate ready for its publication path without publishing it.</summary>
    /// <exception cref="InvalidOperationException">The entry is stale, unattached or no longer reserved.</exception>
    /// <exception cref="ObjectDisposedException">The cache is closed or entry released.</exception>
    public void MarkPrepared()
    {
        _owner.MarkPrepared(this);
    }

    /// <summary>Pins this exact prepared candidate before it becomes visible through resident key lookup.</summary>
    /// <returns>A borrow that remains valid after publication, replacement or closure until returned.</returns>
    /// <exception cref="InvalidOperationException">
    ///     The entry is not the current prepared candidate, pin counts
    ///     are exhausted, a callback is active, or access is outside the creating thread.
    /// </exception>
    /// <exception cref="ObjectDisposedException">The cache is closed or this entry has released.</exception>
    /// <remarks>
    ///     Use only for work whose own ordering makes this prepared resource usable. A pin does not submit
    ///     initialization commands, imply completed GPU work, or make a candidate publicly resident.
    /// </remarks>
    public ResourceResidencyPin<TResource> AcquirePreparedPin()
    {
        return _owner.AcquirePreparedPin(this);
    }

    /// <summary>Publishes this exact prepared candidate when readiness requires no pending submission.</summary>
    /// <exception cref="InvalidOperationException">
    ///     The entry is not the current prepared candidate, publication
    ///     was already resolved, a callback is active, or access is outside the creating thread.
    /// </exception>
    /// <exception cref="ObjectDisposedException">The cache is closed or this entry has released.</exception>
    /// <remarks>
    ///     The caller must establish synchronous readiness before using this alternative to submission
    ///     notification. This is a one-shot publication decision; later submission outcomes are rejected. It neither
    ///     submits commands nor proves retirement of this resource or the resident it replaces.
    /// </remarks>
    public void PublishPrepared()
    {
        _owner.PublishPrepared(this);
    }

    /// <summary>Releases this exact entry after the caller proves all of its GPU users have retired.</summary>
    /// <exception cref="InvalidOperationException">Pins remain or access is invalid.</exception>
    /// <remarks>
    ///     A resource release failure retains its owner and full charge for retry. Same-thread calls after
    ///     successful release are harmless. Current-recording abandonment does not retire earlier uses of a resident.
    /// </remarks>
    public void ReleaseAfterRetirement()
    {
        _owner.Release(this);
    }
}
