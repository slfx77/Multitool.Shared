namespace Slfx77.Multitool.Core.Operations;

/// <summary>Executes a portable operation with explicit request, result and cancellation contracts.</summary>
/// <typeparam name="TRequest">The complete input contract owned by the caller.</typeparam>
/// <typeparam name="TResult">The operation's result after its documented completion boundary.</typeparam>
public interface IExecutableOperation<TRequest, TResult>
{
    /// <summary>Runs the operation without choosing GUI presentation or CLI serialization.</summary>
    /// <param name="request">The operation-specific inputs and ownership requirements.</param>
    /// <param name="cancellationToken">Cancels only this operation's work.</param>
    /// <returns>The completed result; operation failures propagate to the invoking workflow.</returns>
    Task<TResult> ExecuteAsync(TRequest request, CancellationToken cancellationToken = default);
}
