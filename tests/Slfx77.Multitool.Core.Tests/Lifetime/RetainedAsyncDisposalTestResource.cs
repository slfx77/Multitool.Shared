// SPDX-License-Identifier: 0BSD

namespace Slfx77.Multitool.Core.Tests.Lifetime;

/// <summary>Observes actual independent cleanup attempts without providing an action or workflow abstraction.</summary>
/// <param name="cleanup">The optional original cleanup callback, receiving its one-based attempt number.</param>
internal sealed class RetainedAsyncDisposalTestResource(Func<int, ValueTask>? cleanup = null) : IAsyncDisposable
{
    private int _calls;

    /// <summary>Gets the number of actual resource cleanup calls, including failures and retries.</summary>
    internal int Calls => Volatile.Read(ref _calls);

    /// <summary>Invokes the original resource callback once for this actual cleanup attempt.</summary>
    /// <returns>The callback's unchanged asynchronous result, or immediate success without a callback.</returns>
    public ValueTask DisposeAsync()
    {
        var attempt = Interlocked.Increment(ref _calls);
        return cleanup?.Invoke(attempt) ?? ValueTask.CompletedTask;
    }
}
