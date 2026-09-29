namespace Slfx77.Multitool.Core.Operations;

/// <summary>
///     Runs one adapter at a time without renaming outputs, interpreting result fields or rolling back successful
///     work.
/// </summary>
/// <typeparam name="TInput">The adapter's input and output plan type.</typeparam>
/// <typeparam name="TResult">The adapter's unchanged result type.</typeparam>
public sealed class SequentialOperation<TInput, TResult> :
    IExecutableOperation<SequentialOperationRequest<TInput, TResult>,
        IReadOnlyList<SequentialOperationItemResult<TInput, TResult>>>
{
    private readonly IExecutableOperation<TInput, TResult> _handler;

    /// <summary>Retains an executable adapter whose source ownership and output policy are defined by its request.</summary>
    /// <param name="handler">The per-item implementation; it is borrowed and never disposed by the batch operation.</param>
    /// <exception cref="ArgumentNullException">The handler is null.</exception>
    public SequentialOperation(IExecutableOperation<TInput, TResult> handler)
    {
        ArgumentNullException.ThrowIfNull(handler);
        _handler = handler;
    }

    /// <summary>Executes the snapshot in order, checking cancellation before and after each handler and observer.</summary>
    /// <param name="request">The captured plan; its caller retains source leases until this task terminates.</param>
    /// <param name="cancellationToken">The job token, independent of browser navigation.</param>
    /// <returns>Ordered results, including expected failures returned by the adapter.</returns>
    /// <exception cref="ArgumentNullException">The request is null.</exception>
    /// <exception cref="OperationCanceledException">The job was canceled; previously written outputs are retained.</exception>
    /// <remarks>
    ///     Handler and observer exceptions propagate. Earlier observed results remain with the observer; no partial list
    ///     is returned on failure.
    /// </remarks>
    public async Task<IReadOnlyList<SequentialOperationItemResult<TInput, TResult>>> ExecuteAsync(
        SequentialOperationRequest<TInput, TResult> request, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        cancellationToken.ThrowIfCancellationRequested();
        var results = new List<SequentialOperationItemResult<TInput, TResult>>(request.Items.Count);
        for (var index = 0; index < request.Items.Count; index++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var input = request.Items[index];
            request.Starting?.Invoke(index, input);
            cancellationToken.ThrowIfCancellationRequested();
            var result = await _handler.ExecuteAsync(input, cancellationToken).ConfigureAwait(false);
            cancellationToken.ThrowIfCancellationRequested();
            var completed = new SequentialOperationItemResult<TInput, TResult>(index, input, result);
            results.Add(completed);
            request.Completed?.Invoke(completed);
            cancellationToken.ThrowIfCancellationRequested();
        }

        return results.AsReadOnly();
    }
}
