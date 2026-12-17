// SPDX-License-Identifier: 0BSD

namespace Slfx77.Multitool.Core.Operations;

/// <summary>A captured finite plan with bounded concurrent execution and explicit synchronous observer boundaries.</summary>
/// <typeparam name="TInput">The adapter's borrowed input and output plan.</typeparam>
/// <typeparam name="TResult">The unchanged returned result.</typeparam>
public sealed class ParallelOperationRequest<TInput, TResult>
{
    /// <summary>Copies the plan and retains synchronous observers without capturing a synchronization context.</summary>
    /// <param name="items">The finite input sequence; referenced inputs remain borrowed until execution drains.</param>
    /// <param name="maximumConcurrency">The positive maximum number of simultaneous handlers and their observers.</param>
    /// <param name="starting">Runs before each handler, with the original zero-based occurrence index.</param>
    /// <param name="completed">Runs after a returned result has been recorded, before processed accounting advances.</param>
    /// <param name="progress">Runs after processed accounting advances; concurrent notifications may arrive out of order.</param>
    /// <exception cref="ArgumentNullException">The input sequence is null.</exception>
    /// <exception cref="ArgumentOutOfRangeException">The concurrency bound is not positive.</exception>
    /// <remarks>
    ///     Observers run on worker threads, may overlap, and must not be async-void. An observer exception stops
    ///     new scheduling through the existing parallel loop; already admitted workers drain before a terminal result returns.
    /// </remarks>
    public ParallelOperationRequest(IEnumerable<TInput> items, int maximumConcurrency,
        Action<int, TInput>? starting = null,
        Action<SequentialOperationItemResult<TInput, TResult>>? completed = null,
        Action<int>? progress = null)
    {
        ArgumentNullException.ThrowIfNull(items);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(maximumConcurrency);
        Items = Array.AsReadOnly(items.ToArray());
        MaximumConcurrency = maximumConcurrency;
        Starting = starting;
        Completed = completed;
        Progress = progress;
    }

    /// <summary>Gets the independent collection snapshot; referenced inputs are not deep-copied.</summary>
    public IReadOnlyList<TInput> Items { get; }

    /// <summary>Gets the positive maximum number of simultaneous iterations.</summary>
    public int MaximumConcurrency { get; }

    /// <summary>Gets the synchronous pre-handler observer, or null.</summary>
    public Action<int, TInput>? Starting { get; }

    /// <summary>Gets the synchronous observer of an already recorded normal return, or null.</summary>
    public Action<SequentialOperationItemResult<TInput, TResult>>? Completed { get; }

    /// <summary>Gets the synchronous processed-count observer, or null.</summary>
    public Action<int>? Progress { get; }
}
