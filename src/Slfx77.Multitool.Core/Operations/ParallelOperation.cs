// SPDX-License-Identifier: 0BSD

namespace Slfx77.Multitool.Core.Operations;

/// <summary>Runs an existing adapter with bounded parallel scheduling and source-independent terminal accounting.</summary>
/// <typeparam name="TInput">The adapter's borrowed input and output plan.</typeparam>
/// <typeparam name="TResult">The adapter's unchanged normal return.</typeparam>
/// <remarks>
///     This sibling of <see cref="SequentialOperation{TInput,TResult}" /> owns no jobs, sources, cleanup or UI.
///     The caller retains resources until execution returns. Format-specific recovery remains in the adapter.
/// </remarks>
public sealed class ParallelOperation<TInput, TResult> :
    IExecutableOperation<ParallelOperationRequest<TInput, TResult>, ParallelOperationResult<TInput, TResult>>
{
    private readonly IExecutableOperation<TInput, TResult> _handler;

    /// <summary>Borrows the existing per-item handler without taking its resource ownership.</summary>
    /// <param name="handler">The adapter invoked for each admitted occurrence.</param>
    /// <exception cref="ArgumentNullException">The handler is null.</exception>
    public ParallelOperation(IExecutableOperation<TInput, TResult> handler)
    {
        ArgumentNullException.ThrowIfNull(handler);
        _handler = handler;
    }

    /// <summary>Drains bounded workers and retains results before observers can fail or request cancellation.</summary>
    /// <param name="request">The captured plan and synchronous worker observers.</param>
    /// <param name="cancellationToken">The original caller token forwarded to the parallel loop.</param>
    /// <returns>A terminal receipt containing all normal returns, processed accounting and the exact awaited failure.</returns>
    /// <exception cref="ArgumentNullException">The request is null.</exception>
    /// <remarks>
    ///     The parallel loop supplies its existing worker token to handlers. A normal return is recorded before the
    ///     completion observer; processed accounting advances only after that observer returns, before progress begins.
    ///     There is no post-return cancellation check that could suppress a committed result. Awaited parallel-loop
    ///     faults and cancellations are retained unchanged instead of rethrown; callers can rethrow with their existing
    ///     policy after capturing the receipt. Concurrent secondary faults retain Parallel.ForEachAsync await semantics;
    ///     this operation does not introduce independent-fault aggregation or a new cancellation owner.
    /// </remarks>
    public async Task<ParallelOperationResult<TInput, TResult>> ExecuteAsync(
        ParallelOperationRequest<TInput, TResult> request, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        var returned = new SequentialOperationItemResult<TInput, TResult>?[request.Items.Count];
        var processed = 0;
        Exception? executionFailure = null;
        try
        {
            await Parallel.ForEachAsync(Enumerable.Range(0, request.Items.Count),
                new ParallelOptions
                {
                    CancellationToken = cancellationToken,
                    MaxDegreeOfParallelism = request.MaximumConcurrency
                }, async (index, workerToken) =>
                {
                    var input = request.Items[index];
                    request.Starting?.Invoke(index, input);
                    var result = await _handler.ExecuteAsync(input, workerToken).ConfigureAwait(false);
                    var item = new SequentialOperationItemResult<TInput, TResult>(index, input, result);
                    returned[index] = item;
                    request.Completed?.Invoke(item);
                    var count = Interlocked.Increment(ref processed);
                    request.Progress?.Invoke(count);
                }).ConfigureAwait(false);
        }
        catch (Exception error)
        {
            executionFailure = error;
        }

        return new ParallelOperationResult<TInput, TResult>(
            returned.OfType<SequentialOperationItemResult<TInput, TResult>>(), processed, executionFailure);
    }
}
