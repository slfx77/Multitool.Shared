// SPDX-License-Identifier: 0BSD

namespace Slfx77.Multitool.Core.Operations;

/// <summary>Retains normal returns and the original awaited execution failure after every parallel worker drains.</summary>
/// <typeparam name="TInput">The original borrowed input and output plan.</typeparam>
/// <typeparam name="TResult">The adapter's unchanged returned value.</typeparam>
/// <remarks>
///     This receipt owns neither sources nor results. Inputs, values and exceptions are not deep-copied.
///     Results use original occurrence indices, so equal names and repeated input references remain distinct.
/// </remarks>
public sealed class ParallelOperationResult<TInput, TResult>
{
    /// <summary>Freezes returned occurrences and accounting after execution and observers have stopped.</summary>
    /// <param name="results">Normally returned occurrences ordered by original index.</param>
    /// <param name="processedCount">Iterations whose completion observer returned before progress began.</param>
    /// <param name="executionFailure">The exact exception caught while awaiting the parallel loop, or null.</param>
    internal ParallelOperationResult(IEnumerable<SequentialOperationItemResult<TInput, TResult>> results,
        int processedCount, Exception? executionFailure)
    {
        Results = Array.AsReadOnly(results.ToArray());
        ProcessedCount = processedCount;
        ExecutionFailure = executionFailure;
    }

    /// <summary>Gets normally returned occurrences in original index order, including returns before observer failure.</summary>
    public IReadOnlyList<SequentialOperationItemResult<TInput, TResult>> Results { get; }

    /// <summary>Gets the number of normally returned results recorded before completion observers.</summary>
    public int ReturnedCount => Results.Count;

    /// <summary>Gets the count advanced after completion observers and before progress observers.</summary>
    public int ProcessedCount { get; }

    /// <summary>Gets the exact awaited fault or cancellation, retaining its original token and diagnostics.</summary>
    public Exception? ExecutionFailure { get; }
}
