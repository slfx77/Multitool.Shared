namespace Slfx77.Multitool.Core.Lifetime;

/// <summary>Owns one immutable contiguous allocation in its creating-thread resource range pool.</summary>
/// <remarks>
///     The lease is an ownership token, not a completion proof. It can be retained by
///     SubmissionResourceRetirement so reuse follows proven retirement. Copying the reference does not
///     create independent ownership, and repeated disposal cannot return a later allocation at the same start.
/// </remarks>
public sealed class ResourceRangeLease : IDisposable
{
    private readonly int _count;
    private readonly long _generation;
    private readonly ResourceRangePool _owner;
    private readonly int _start;

    /// <summary>Creates an immutable lease for one allocation admitted by its owner.</summary>
    /// <param name="owner">Pool whose live identity registration controls this lease.</param>
    /// <param name="start">First unit in the allocation.</param>
    /// <param name="count">Positive number of contiguous units.</param>
    /// <param name="generation">Monotonically increasing identity within the owning pool.</param>
    internal ResourceRangeLease(ResourceRangePool owner, int start, int count, long generation)
    {
        _owner = owner;
        _start = start;
        _count = count;
        _generation = generation;
    }

    /// <summary>Gets the first allocated unit while this exact lease and its owner remain live.</summary>
    /// <exception cref="ObjectDisposedException">The lease was returned or the pool closed.</exception>
    /// <exception cref="InvalidOperationException">Access is outside the owner's creating thread.</exception>
    public int Start
    {
        get
        {
            _owner.Validate(this);
            return _start;
        }
    }

    /// <summary>Gets the number of contiguous units while this exact lease and its owner remain live.</summary>
    /// <exception cref="ObjectDisposedException">The lease was returned or the pool closed.</exception>
    /// <exception cref="InvalidOperationException">Access is outside the owner's creating thread.</exception>
    public int Count
    {
        get
        {
            _owner.Validate(this);
            return _count;
        }
    }

    /// <summary>Gets this allocation's monotonically increasing identity within its pool while the lease remains live.</summary>
    /// <exception cref="ObjectDisposedException">The lease was returned or the pool closed.</exception>
    /// <exception cref="InvalidOperationException">Access is outside the owner's creating thread.</exception>
    public long Generation
    {
        get
        {
            _owner.Validate(this);
            return _generation;
        }
    }

    /// <summary>Returns this exact allocation once, permitting reuse only after the caller proves retirement.</summary>
    /// <exception cref="InvalidOperationException">
    ///     Access is outside the owner's creating thread, even after an earlier
    ///     return.
    /// </exception>
    /// <remarks>
    ///     Same-thread calls after a previous return or owner disposal are harmless. The method
    ///     establishes no device or execution proof; callers must not return ranges still referenced by work.
    /// </remarks>
    public void Dispose()
    {
        _owner.Return(this);
    }

    /// <summary>Compares the immutable pool identity without invoking any ownership transition.</summary>
    /// <param name="pool">Pool requesting an exact-owner check.</param>
    /// <returns>True only for the pool that created this lease.</returns>
    internal bool BelongsTo(ResourceRangePool pool)
    {
        return ReferenceEquals(_owner, pool);
    }
}
