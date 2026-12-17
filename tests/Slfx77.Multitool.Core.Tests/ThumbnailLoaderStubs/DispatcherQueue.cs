using System.Collections.Concurrent;
using System.Diagnostics.CodeAnalysis;

namespace Microsoft.UI.Dispatching;

/// <summary>
///     Queues test presentation callbacks without running a Windows dispatcher or invoking callbacks on worker
///     threads.
/// </summary>
[SuppressMessage("Naming", "CA1711:Identifiers should not have incorrect suffix",
    Justification =
        "The platform stub must match Microsoft.UI.Dispatching.DispatcherQueue so unchanged production source can be linked.")]
public sealed class DispatcherQueue : IDisposable
{
    private readonly ConcurrentQueue<Action> _callbacks = new();
    private readonly SemaphoreSlim _ready = new(0);
    private int _enqueued;

    /// <summary>Gets the number of callbacks submitted, including callbacks already dispatched by the test.</summary>
    public int Enqueued => Volatile.Read(ref _enqueued);

    /// <summary>Releases the test signal after the owning loader has drained all decoder work.</summary>
    public void Dispose()
    {
        _ready.Dispose();
    }

    /// <summary>Retains a production loader callback until its test explicitly dispatches it.</summary>
    /// <param name="callback">The bitmap-publication callback.</param>
    /// <returns>True because the test queue remains available until its owner disposes it.</returns>
    public bool TryEnqueue(Action callback)
    {
        _callbacks.Enqueue(callback);
        Interlocked.Increment(ref _enqueued);
        _ready.Release();
        return true;
    }

    /// <summary>Waits until publication is queued without dispatching or consuming the callback.</summary>
    /// <param name="cancellationToken">The current test's cancellation token.</param>
    /// <returns>Completion when a queued callback is available for a later explicit dispatch.</returns>
    /// <exception cref="TimeoutException">The producer does not queue a callback within ten seconds.</exception>
    public async Task WaitForPendingAsync(CancellationToken cancellationToken)
    {
        if (!await _ready.WaitAsync(TimeSpan.FromSeconds(10), cancellationToken))
        {
            throw new TimeoutException("The thumbnail worker did not queue a callback.");
        }

        _ready.Release();
    }

    /// <summary>Waits for one callback and invokes it on the test's presentation path.</summary>
    /// <param name="cancellationToken">The current test's cancellation token.</param>
    /// <returns>Completion after one callback has run.</returns>
    /// <exception cref="TimeoutException">No worker publication arrives within ten seconds.</exception>
    public async Task DispatchNextAsync(CancellationToken cancellationToken)
    {
        if (!await _ready.WaitAsync(TimeSpan.FromSeconds(10), cancellationToken))
        {
            throw new TimeoutException("The thumbnail worker did not publish a callback.");
        }

        if (!_callbacks.TryDequeue(out var callback))
        {
            throw new InvalidOperationException("The presentation signal has no queued callback.");
        }

        callback();
    }
}
