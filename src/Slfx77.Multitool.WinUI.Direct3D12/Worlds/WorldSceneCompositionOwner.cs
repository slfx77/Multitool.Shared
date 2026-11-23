using System.Runtime.ExceptionServices;
using Slfx77.Multitool.Core.Concurrency;

namespace Slfx77.Multitool.WinUI.Direct3D12.Worlds;

/// <summary>Owns the presenter's complete context-bound presentation and clear operations with one active worker.</summary>
/// <remarks>
///     The existing latest-only coordinator links source, supersession and shutdown cancellation. An operation is
///     registered before callbacks run; superseded queued operations never start. A provider that ignores cancellation
///     still holds its slot until it finishes, and disposal drains it rather than abandoning its borrowed source.
///     The current token remains retained after presentation for camera and native-view bindings. UI work stays on the
///     calling context; only the presentation's explicit composition Task.Run executes on a worker.
/// </remarks>
internal sealed class WorldSceneCompositionOwner : IAsyncDisposable
{
    private readonly HashSet<Task> _clears = [];
    private readonly object _gate = new();
    private readonly LatestOnlyJob _operations = new(1);
    private readonly HashSet<Task> _pending = [];
    private Task? _disposal;

    /// <summary>Closes admission, cancels every retained token and drains every admitted operation.</summary>
    /// <returns>The coordinator's retained shutdown outcome; callback failures remain fail-closed on retry.</returns>
    public ValueTask DisposeAsync()
    {
        TaskCompletionSource completion;
        Task[] pending;
        lock (_gate)
        {
            if (_disposal is { } current)
            {
                return new ValueTask(current);
            }

            completion = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            _disposal = completion.Task;
            pending = [.. _pending];
        }

        _ = DisposeCoreAsync(pending, completion);
        return new ValueTask(completion.Task);
    }

    /// <summary>Supersedes earlier work and runs a whole presentation, including layout and native adoption.</summary>
    /// <param name="present">The presentation on the calling context, supplied an owned linked token.</param>
    /// <param name="sourceLifetime">The external source lifetime, independent of the retained selection token.</param>
    /// <returns>False for canceled or never-started work; otherwise the presentation's result.</returns>
    /// <exception cref="ArgumentNullException">The callback is null.</exception>
    /// <exception cref="ObjectDisposedException">Shutdown already closed admission.</exception>
    internal async Task<bool> PresentAsync(Func<CancellationToken, Task<bool>> present,
        CancellationToken sourceLifetime)
    {
        ArgumentNullException.ThrowIfNull(present);
        var (completion, clears) = Register(false);
        try
        {
            var result = false;
            await _operations.RunRetainedOnContextAsync(async token =>
            {
                await Task.WhenAll(clears);
                token.ThrowIfCancellationRequested();
                var presented = await present(token);
                token.ThrowIfCancellationRequested();
                result = presented;
            }, sourceLifetime: sourceLifetime);
            return result;
        }
        finally
        {
            Complete(completion);
        }
    }

    /// <summary>Supersedes earlier work and serializes native clear with all presentations.</summary>
    /// <param name="clear">The current-only context-bound clear action; obsolete actions may be skipped.</param>
    /// <param name="beginRetirement">
    ///     Optional synchronous capture/detachment of the entry-time native graph, returning its asynchronous retirement.
    ///     It runs after ownership admission and before the clear callback; it must not defer graph selection until later.
    /// </param>
    /// <returns>Completion after prior work and captured native retirement drain, even if the clear callback is skipped.</returns>
    /// <exception cref="ArgumentNullException">The callback is null.</exception>
    /// <exception cref="ObjectDisposedException">Shutdown already closed admission.</exception>
    internal async Task ClearAsync(Func<CancellationToken, Task> clear, Func<Task>? beginRetirement = null)
    {
        ArgumentNullException.ThrowIfNull(clear);
        var (completion, predecessors) = Register(true);
        var admitted = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        try
        {
            // The paused action is already owned before native retirement can invoke reentrant callbacks.
            Task action;
            try
            {
                action = _operations.RunRetainedOnContextAsync(async token =>
                {
                    await admitted.Task;
                    token.ThrowIfCancellationRequested();
                    await clear(token);
                });
            }
            catch (Exception failure)
            {
                action = Task.FromException(failure);
            }

            Task retirement;
            try
            {
                retirement = beginRetirement is null
                    ? Task.CompletedTask
                    : beginRetirement() ??
                      Task.FromException(new InvalidOperationException("Native retirement returned no completion."));
            }
            catch (Exception failure)
            {
                retirement = Task.FromException(failure);
            }
            finally
            {
                admitted.TrySetResult();
            }

            await AwaitAllAsync([.. predecessors, action, retirement]);
        }
        finally
        {
            Complete(completion);
        }
    }

    /// <summary>Registers a completion-only drain marker before any callback can reenter admission or shutdown.</summary>
    /// <param name="clear">Whether to capture all earlier operations, rather than only pending clear obligations.</param>
    /// <returns>The owned marker and an entry-time snapshot excluding this operation and all later operations.</returns>
    private (TaskCompletionSource Completion, Task[] Predecessors) Register(bool clear)
    {
        lock (_gate)
        {
            ObjectDisposedException.ThrowIf(_disposal is not null, this);
            Task[] predecessors = clear ? [.. _pending] : [.. _clears];
            var completion = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            _pending.Add(completion.Task);
            if (clear)
            {
                _clears.Add(completion.Task);
            }

            return (completion, predecessors);
        }
    }

    /// <summary>Releases a marker only after its complete operation and entry-time obligations have drained.</summary>
    /// <param name="completion">The marker; request failures remain on the original request task.</param>
    private void Complete(TaskCompletionSource completion)
    {
        lock (_gate)
        {
            completion.SetResult();
            _pending.Remove(completion.Task);
            _clears.Remove(completion.Task);
        }
    }

    /// <summary>Closes the existing scheduler and drains every facade obligation registered before shutdown.</summary>
    /// <param name="pending">The registered completion-only markers.</param>
    /// <param name="completion">The retained shutdown result, published before cancellation can reenter.</param>
    private async Task DisposeCoreAsync(Task[] pending, TaskCompletionSource completion)
    {
        try
        {
            Task shutdown;
            try
            {
                shutdown = _operations.DisposeAsync().AsTask();
            }
            catch (Exception failure)
            {
                shutdown = Task.FromException(failure);
            }

            await AwaitAllAsync([.. pending, shutdown]);
            completion.SetResult();
        }
        catch (Exception failure)
        {
            completion.SetException(failure);
        }
    }

    /// <summary>Waits every independent drain before propagating one failure or aggregating independent failures.</summary>
    /// <param name="tasks">The owning operations, including completion-only markers.</param>
    private static async Task AwaitAllAsync(Task[] tasks)
    {
        var all = Task.WhenAll(tasks);
        try
        {
            await all;
        }
        catch when (all.Exception is { } failure)
        {
            if (failure.InnerExceptions.Count == 1)
            {
                ExceptionDispatchInfo.Capture(failure.InnerExceptions[0]).Throw();
            }

            throw failure;
        }
    }
}
