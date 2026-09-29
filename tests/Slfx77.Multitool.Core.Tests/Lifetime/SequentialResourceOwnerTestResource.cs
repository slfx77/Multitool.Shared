// SPDX-License-Identifier: 0BSD

namespace Slfx77.Multitool.Core.Tests.Lifetime;

/// <summary>Records the exact synchronous switch and asynchronous final-release calls made by one owner.</summary>
internal sealed class SequentialResourceOwnerTestResource : IDisposable, IAsyncDisposable
{
    private readonly Action? _dispose;
    private readonly Func<ValueTask>? _disposeAsync;
    private readonly List<string> _events;
    private readonly string _name;

    /// <summary>Creates a resource with independently controllable switch and final-release behavior.</summary>
    /// <param name="name">The identity written to the ordered event list.</param>
    /// <param name="events">The test's observed factory and disposal order.</param>
    /// <param name="dispose">Optional synchronous switch failure or completion.</param>
    /// <param name="disposeAsync">Optional final-release failure or pending completion.</param>
    internal SequentialResourceOwnerTestResource(string name, List<string> events,
        Action? dispose = null, Func<ValueTask>? disposeAsync = null)
    {
        _name = name;
        _events = events;
        _dispose = dispose;
        _disposeAsync = disposeAsync;
    }

    /// <summary>The number of synchronous switch-release attempts.</summary>
    internal int DisposeCalls { get; private set; }

    /// <summary>The number of final asynchronous-release attempts.</summary>
    internal int DisposeAsyncCalls { get; private set; }

    /// <summary>Records asynchronous retirement before returning or throwing the test's controlled result.</summary>
    /// <returns>The supplied completion, or an already completed retirement.</returns>
    public ValueTask DisposeAsync()
    {
        DisposeAsyncCalls++;
        _events.Add("dispose-async:" + _name);
        return _disposeAsync?.Invoke() ?? ValueTask.CompletedTask;
    }

    /// <summary>Records synchronous retirement before invoking the test's optional behavior.</summary>
    public void Dispose()
    {
        DisposeCalls++;
        _events.Add("dispose:" + _name);
        _dispose?.Invoke();
    }
}
