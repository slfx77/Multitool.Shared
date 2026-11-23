// SPDX-License-Identifier: 0BSD

namespace Slfx77.Multitool.Core.Operations;

/// <summary>Turns caller-selected item failures into explicit results so the existing job can continue with later inputs.</summary>
/// <typeparam name="TInput">The borrowed original request type.</typeparam>
/// <typeparam name="TResult">The unchanged underlying operation result type.</typeparam>
/// <remarks>
///     This adapter owns neither scheduling nor input lifetime. It preserves the handler's execution context,
///     never recovers cancellation, and does not check cancellation after a normal return that may represent a committed
///     write.
/// </remarks>
public sealed class RecoverableOperation<TInput, TResult> : IExecutableOperation<TInput, OperationAttempt<TResult>>
{
    private readonly IExecutableOperation<TInput, TResult> _handler;
    private readonly Func<Exception, bool> _isRecoverable;

    /// <summary>Borrows an existing operation and the workflow's explicit per-item recovery policy.</summary>
    /// <param name="handler">The operation invoked once for each admitted request; it is never disposed here.</param>
    /// <param name="isRecoverable">Classifies non-cancellation failures; false or a thrown exception stops execution.</param>
    /// <exception cref="ArgumentNullException">The handler or recovery predicate is null.</exception>
    public RecoverableOperation(IExecutableOperation<TInput, TResult> handler, Func<Exception, bool> isRecoverable)
    {
        ArgumentNullException.ThrowIfNull(handler);
        ArgumentNullException.ThrowIfNull(isRecoverable);
        _handler = handler;
        _isRecoverable = isRecoverable;
    }

    /// <summary>Invokes the borrowed handler and retains either its normal return or an explicitly accepted failure.</summary>
    /// <param name="request">The exact captured request forwarded without copying or mutation.</param>
    /// <param name="cancellationToken">Checked before admission and forwarded unchanged to the handler.</param>
    /// <returns>The normal result or original accepted failure; there is no cancellation check after a successful return.</returns>
    /// <exception cref="OperationCanceledException">
    ///     Admission is canceled or the handler throws cancellation, including a
    ///     foreign token.
    /// </exception>
    /// <exception cref="Exception">The handler failure is not accepted, or the recovery predicate itself throws.</exception>
    public async Task<OperationAttempt<TResult>> ExecuteAsync(TInput request,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        try
        {
            return OperationAttempt<TResult>.Succeeded(
                await _handler.ExecuteAsync(request, cancellationToken).ConfigureAwait(false));
        }
        catch (Exception failure) when (failure is not OperationCanceledException)
        {
            // Run policy in the catch body: exceptions thrown by a catch filter would be discarded.
            if (!_isRecoverable(failure))
            {
                throw;
            }

            return OperationAttempt<TResult>.Failed(failure);
        }
    }
}
