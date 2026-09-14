namespace Slfx77.Multitool.Core.Operations;

/// <summary>Records a normally returned result before an enclosing sequential runner can observe cancellation.</summary>
/// <typeparam name="TInput">The borrowed item request.</typeparam>
/// <typeparam name="TResult">The item's opaque result.</typeparam>
internal sealed class AccountingOperation<TInput, TResult> : IExecutableOperation<TInput, TResult>
{
    private readonly IExecutableOperation<TInput, TResult> _handler;
    private readonly Action _before;
    private readonly Action<TInput, TResult> _returned;

    /// <summary>Borrows the existing operation and the owning job's synchronous admission/accounting actions.</summary>
    /// <param name="handler">The single maintained item implementation.</param>
    /// <param name="before">Checks cancellation immediately before invoking that implementation.</param>
    /// <param name="returned">Records the normal return without a cancellation check in between.</param>
    internal AccountingOperation(IExecutableOperation<TInput, TResult> handler, Action before,
        Action<TInput, TResult> returned)
    {
        _handler = handler;
        _before = before;
        _returned = returned;
    }

    /// <summary>Forwards the original input/token and accounts for its successful return before yielding to the batch.</summary>
    /// <param name="request">The original input occurrence.</param>
    /// <param name="cancellationToken">The owning job token.</param>
    /// <returns>The unchanged adapter result, including a returned expected-failure result.</returns>
    /// <remarks>Handler faults propagate without inventing an item result; no output is inspected or rolled back.</remarks>
    public async Task<TResult> ExecuteAsync(TInput request, CancellationToken cancellationToken = default)
    {
        _before();
        var result = await _handler.ExecuteAsync(request, cancellationToken).ConfigureAwait(false);
        _returned(request, result);
        return result;
    }
}
