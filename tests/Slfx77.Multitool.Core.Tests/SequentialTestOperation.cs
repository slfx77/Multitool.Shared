using Slfx77.Multitool.Core.Operations;

namespace Slfx77.Multitool.Core.Tests;

/// <summary>Exposes a controlled adapter task without supplying another batch loop or interpreting results.</summary>
/// <typeparam name="TInput">The synthetic item type.</typeparam>
/// <typeparam name="TResult">The unchanged adapter result type.</typeparam>
internal sealed class SequentialTestOperation<TInput, TResult> : IExecutableOperation<TInput, TResult>
{
    private readonly Func<TInput, CancellationToken, Task<TResult>> _execute;

    /// <summary>Retains the test's per-item behavior.</summary>
    /// <param name="execute">The synchronous or asynchronous behavior observed by the real batch operation.</param>
    internal SequentialTestOperation(Func<TInput, CancellationToken, Task<TResult>> execute)
    {
        _execute = execute;
    }

    /// <summary>Forwards the exact input and token, including the delegate's original task or synchronous failure.</summary>
    /// <param name="request">The planned occurrence passed by the batch.</param>
    /// <param name="cancellationToken">The unchanged job token.</param>
    /// <returns>The controlled adapter's task.</returns>
    public Task<TResult> ExecuteAsync(TInput request, CancellationToken cancellationToken = default)
    {
        return _execute(request, cancellationToken);
    }
}
