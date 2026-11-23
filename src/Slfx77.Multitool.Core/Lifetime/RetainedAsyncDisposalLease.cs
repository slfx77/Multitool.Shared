// SPDX-License-Identifier: 0BSD

namespace Slfx77.Multitool.Core.Lifetime;

/// <summary>Releases one passive collection input without canceling or repeating the operation that used it.</summary>
internal sealed class RetainedAsyncDisposalLease : IAsyncDisposable
{
    private readonly RetainedAsyncDisposalAttempt _attempt;
    private readonly RetainedAsyncDisposal _collection;
    private readonly IAsyncDisposable _owner;

    /// <summary>Captures the collection and original input after ownership validation and before publication.</summary>
    /// <param name="collection">The passive collection retaining failed cleanup.</param>
    /// <param name="owner">The unique original input identity.</param>
    /// <param name="attempt">The existing shared release implementation for this ownership transfer.</param>
    internal RetainedAsyncDisposalLease(RetainedAsyncDisposal collection, IAsyncDisposable owner,
        RetainedAsyncDisposalAttempt attempt)
    {
        _collection = collection;
        _owner = owner;
        _attempt = attempt;
    }

    /// <summary>Starts cleanup on the caller's context, joins an active attempt, or explicitly retries failed cleanup.</summary>
    /// <returns>Completion after actual cleanup and successful ownership removal; original failures propagate unchanged.</returns>
    /// <remarks>Disposal does not execute, cancel or retire any operation using this input. The caller first drains its users.</remarks>
    public ValueTask DisposeAsync()
    {
        return new ValueTask(_collection.ReleaseAsync(_owner, _attempt));
    }
}
