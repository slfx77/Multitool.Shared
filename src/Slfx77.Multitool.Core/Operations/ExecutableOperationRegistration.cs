namespace Slfx77.Multitool.Core.Operations;

/// <summary>Retains the exact registered request/result pair without reflection or runtime type discovery.</summary>
/// <typeparam name="TRequest">The type selected when the handler was registered.</typeparam>
/// <typeparam name="TResult">The result type selected when the handler was registered.</typeparam>
/// <param name="handler">The already validated executable handler.</param>
internal sealed class ExecutableOperationRegistration<TRequest, TResult>(
    IExecutableOperation<TRequest, TResult> handler)
{
    /// <summary>The executable associated with this exact registration pair.</summary>
    internal IExecutableOperation<TRequest, TResult> Handler { get; } = handler;
}
