namespace Slfx77.Multitool.WinUI.Direct3D12.Scenes;

/// <summary>Retains incomplete input releases separately from unrelated scene cleanup failures.</summary>
/// <remarks>
///     Registration may run on preparation workers. Only the request's serialized retirement operation
///     releases inputs, after actual preparation drainage and complete native retirement. Earlier faulted
///     tasks retain their original diagnostics; successful release resolves only the matching input.
/// </remarks>
internal sealed class NativeSceneInputRetirement
{
    private readonly object _gate = new();

    private readonly Dictionary<NativeSceneInput, NativeSceneCleanupException> _inputs =
        new(ReferenceEqualityComparer.Instance);

    private readonly HashSet<Exception> _unmapped = new(ReferenceEqualityComparer.Instance);

    /// <summary>Gets the number of unresolved input identities and unrelated cleanup errors.</summary>
    internal int FailureCount
    {
        get
        {
            lock (_gate)
            {
                return _inputs.Count + _unmapped.Count;
            }
        }
    }

    /// <summary>Gets whether at least one exact input still requires a successful release.</summary>
    internal bool HasPendingInputs
    {
        get
        {
            lock (_gate)
            {
                return _inputs.Count != 0;
            }
        }
    }

    /// <summary>Tests whether the exact input still has an unresolved release.</summary>
    /// <param name="input">The retained identity, never a source name or a directly disposed owner.</param>
    /// <returns>True until that input's internal release completes successfully.</returns>
    internal bool Contains(NativeSceneInput input)
    {
        lock (_gate)
        {
            return _inputs.ContainsKey(input);
        }
    }

    /// <summary>Registers exact failed inputs while retaining unrelated aggregate leaves as permanent blockers.</summary>
    /// <param name="failure">A cleanup exception or an aggregate of actual cleanup failures.</param>
    /// <remarks>
    ///     A typed input exception is opaque: its earlier preparation failure is diagnostic context,
    ///     not another cleanup obligation. Only the latest failure per input is retained here; callers'
    ///     earlier faulted tasks remain unchanged. Empty aggregates and ordinary wrappers remain blockers.
    /// </remarks>
    internal void Retain(Exception failure)
    {
        ArgumentNullException.ThrowIfNull(failure);
        var pending = new Stack<Exception>();
        var visited = new HashSet<Exception>(ReferenceEqualityComparer.Instance);
        pending.Push(failure);
        lock (_gate)
        {
            while (pending.TryPop(out var current))
            {
                if (!visited.Add(current))
                {
                    continue;
                }

                if (current is NativeSceneCleanupException inputFailure)
                {
                    _inputs[inputFailure.FailedInput] = inputFailure;
                }
                else if (current is AggregateException { InnerExceptions.Count: > 0 } aggregate)
                {
                    foreach (var inner in aggregate.InnerExceptions)
                    {
                        pending.Push(inner);
                    }
                }
                else
                {
                    _unmapped.Add(current);
                }
            }
        }
    }

    /// <summary>Identifies historical failures whose exact claimed inputs have all completed source release.</summary>
    /// <param name="failure">The original cleanup wrapper or nonempty aggregate of cleanup wrappers.</param>
    /// <returns>True only when every leaf is a typed input failure with actual successful claimant release.</returns>
    /// <exception cref="ArgumentNullException">The failure is null.</exception>
    /// <remarks>
    ///     Ordinary wrappers, empty aggregates, cancellation and mixed errors remain unresolved. Typed preparation
    ///     context is opaque. This diagnostic never releases an owner or establishes native retirement, and leaves
    ///     the original failure and its task unchanged.
    /// </remarks>
    internal static bool IsResolvedFailure(Exception failure)
    {
        ArgumentNullException.ThrowIfNull(failure);
        var pending = new Stack<Exception>();
        var visited = new HashSet<Exception>(ReferenceEqualityComparer.Instance);
        pending.Push(failure);
        while (pending.TryPop(out var current))
        {
            if (!visited.Add(current))
            {
                continue;
            }

            if (current is NativeSceneCleanupException inputFailure)
            {
                if (!inputFailure.FailedInput.IsSourceReleaseComplete)
                {
                    return false;
                }
            }
            else if (current is AggregateException { InnerExceptions.Count: > 0 } aggregate)
            {
                foreach (var inner in aggregate.InnerExceptions)
                {
                    pending.Push(inner);
                }
            }
            else
            {
                return false;
            }
        }

        return true;
    }

    /// <summary>Copies unresolved failures without granting release permission or exposing mutable collections.</summary>
    /// <returns>One current failure per retained input, followed by unrelated cleanup blockers.</returns>
    internal Exception[] SnapshotFailures()
    {
        lock (_gate)
        {
            return [.. _inputs.Values, .. _unmapped];
        }
    }

    /// <summary>Retries retained exact inputs through their existing claimant route after both lifecycle proofs.</summary>
    /// <param name="preparationDrained">True only after the owning preparation's actual shutdown task has settled.</param>
    /// <param name="nativeRetired">True only after all native dependents retired successfully.</param>
    /// <returns>Completion after every captured input has been attempted; failures remain in this registry.</returns>
    /// <exception cref="InvalidOperationException">Either required retirement proof is absent.</exception>
    /// <remarks>
    ///     The owning request serializes attempts. An input controls its own retry admission and ordered
    ///     media prerequisites; arbitrary owners remain one-shot. SourceOwner is never invoked directly.
    /// </remarks>
    internal async Task ReleasePendingAsync(bool preparationDrained, bool nativeRetired)
    {
        if (!preparationDrained || !nativeRetired)
        {
            throw new InvalidOperationException(
                "Scene input release requires complete preparation and native retirement.");
        }

        NativeSceneInput[] inputs;
        lock (_gate)
        {
            inputs = [.. _inputs.Keys];
        }

        foreach (var input in inputs)
        {
            try
            {
                await input.ReleaseAsync();
                lock (_gate)
                {
                    _inputs.Remove(input);
                }
            }
            catch (Exception failure)
            {
                Retain(failure);
            }
        }
    }
}
