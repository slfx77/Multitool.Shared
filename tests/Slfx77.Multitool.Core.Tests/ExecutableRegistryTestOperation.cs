using Slfx77.Multitool.Core.Operations;

namespace Slfx77.Multitool.Core.Tests;

/// <summary>Implements two contracts so tests distinguish registered types from a handler's other interfaces.</summary>
/// <param name="execute">The observable body of the object/object contract.</param>
internal sealed class ExecutableRegistryTestOperation(Func<object, CancellationToken, Task<object>> execute)
    : IExecutableOperation<object, object>, IExecutableOperation<string, int>
{
    /// <summary>The number of executions through the primary contract.</summary>
    internal int Calls { get; private set; }

    /// <summary>The number of executions through the unregistered alternate contract.</summary>
    internal int AlternateCalls { get; private set; }

    /// <summary>Counts and forwards the exact primary request and token.</summary>
    /// <param name="request">The original object passed to the registry.</param>
    /// <param name="cancellationToken">The unchanged invoking token.</param>
    /// <returns>The fixture delegate's exact task.</returns>
    public Task<object> ExecuteAsync(object request, CancellationToken cancellationToken = default)
    {
        Calls++;
        return execute(request, cancellationToken);
    }

    /// <summary>Exposes a valid alternate interface that the registry must not infer as a registration.</summary>
    /// <param name="request">The alternate string input.</param>
    /// <param name="cancellationToken">Unused token; this contract must not be reached by the wrong-pair test.</param>
    /// <returns>The string length if directly invoked.</returns>
    Task<int> IExecutableOperation<string, int>.ExecuteAsync(string request, CancellationToken cancellationToken)
    {
        AlternateCalls++;
        return Task.FromResult(request.Length);
    }
}
