// SPDX-License-Identifier: 0BSD

using System.Runtime.ExceptionServices;

namespace Slfx77.Multitool.Core.Workflows;

/// <summary>Coalesces one window's display-only progress scopes and restores the newest remaining scope.</summary>
/// <remarks>
/// The caller owns its dispatcher and controls. Begin and scope updates may run on any thread. Dispose and
/// dispatched presentation run on the same serialized context; each native write must check the supplied guard.
/// This registry never schedules processing, changes cancellation, or acquires source ownership.
/// </remarks>
public sealed class WindowProgressController : IDisposable
{
    private readonly object _gate = new();
    private readonly List<WindowProgressScope> _active = [];
    private readonly List<Exception> _failures = [];
    private readonly Func<Action, bool> _tryEnqueue;
    private readonly Action<WindowProgressSnapshot?, Func<bool>> _present;
    private readonly Action<Exception> _reportFailure;
    private long _revision;
    private long _nextQueue;
    private long _queued;
    private bool _disposed;
    private bool _clearing;
    private bool _cleared;

    /// <summary>Borrows a window's deferred dispatcher, native presentation and diagnostic callbacks.</summary>
    /// <param name="tryEnqueue">Queues one callback on the serialized display context; false drops only that flush.</param>
    /// <param name="present">Applies the snapshot, or clears on null; checks its guard before every native write.</param>
    /// <param name="reportFailure">Observes original dispatch or presentation errors; observer errors are retained too.</param>
    /// <exception cref="ArgumentNullException">A required callback is null.</exception>
    public WindowProgressController(Func<Action, bool> tryEnqueue,
        Action<WindowProgressSnapshot?, Func<bool>> present, Action<Exception> reportFailure)
    {
        ArgumentNullException.ThrowIfNull(tryEnqueue);
        ArgumentNullException.ThrowIfNull(present);
        ArgumentNullException.ThrowIfNull(reportFailure);
        _tryEnqueue = tryEnqueue;
        _present = present;
        _reportFailure = reportFailure;
    }

    /// <summary>Admits a display scope without changing the application's existing operation admission.</summary>
    /// <param name="label">The original operation label, formatted by the caller's catalog when appropriate.</param>
    /// <param name="indeterminate">Whether the operation starts without a measurable total.</param>
    /// <returns>The independently disposable display scope; after retirement, a detached inert scope.</returns>
    /// <remarks>Window shutdown must not introduce a new failure into previously admitted processing.</remarks>
    /// <exception cref="ArgumentNullException">The label is null.</exception>
    public WindowProgressScope Begin(string label, bool indeterminate = false)
    {
        ArgumentNullException.ThrowIfNull(label);
        WindowProgressScope scope;
        lock (_gate)
        {
            if (_disposed) { return new WindowProgressScope(null, label, indeterminate); }
            scope = new WindowProgressScope(this, label, indeterminate);
            _active.Add(scope);
            _revision++;
        }
        RequestFlush();
        return scope;
    }

    /// <summary>Closes display admission, invalidates queued writes, and clears borrowed presentation.</summary>
    /// <remarks>
    /// Invoke on the serialized display context before asynchronous window shutdown. A failed final clear is retried;
    /// a successful clear is not repeated. Original observed failures remain observable on every retirement call.
    /// Reentrant retirement during the same clear is an immediate no-op. Borrowed callbacks are not disposed.
    /// </remarks>
    /// <exception cref="Exception">One original callback failure, or an aggregate of independent failures.</exception>
    [System.Diagnostics.CodeAnalysis.SuppressMessage("Major Code Smell", "S3877:Exceptions should not be thrown from unexpected methods",
        Justification = "Explicit display retirement reports retained callback failures; swallowing them would conceal failed native cleanup.")]
    public void Dispose()
    {
        bool clear;
        lock (_gate)
        {
            if (_clearing) { return; }
            if (!_disposed)
            {
                _disposed = true;
                _revision++;
                _queued = 0;
                foreach (var scope in _active) { scope.Detach(); }
                _active.Clear();
            }
            clear = !_cleared;
            _clearing = clear;
        }
        if (clear)
        {
            try
            {
                _present(null, IsClearing);
                lock (_gate) { _cleared = true; }
            }
            catch (Exception error) { RecordFailure(error); }
            finally { lock (_gate) { _clearing = false; } }
        }
        Exception[] failures;
        lock (_gate) { failures = [.. _failures]; }
        if (failures.Length == 1) { ExceptionDispatchInfo.Throw(failures[0]); }
        if (failures.Length > 1) { throw new AggregateException("Window progress retirement failed.", failures); }
    }

    /// <summary>Updates a retained fraction; hidden scopes retain their latest value without unnecessary dispatch.</summary>
    /// <param name="scope">The original scope.</param>
    /// <param name="value">The caller's fraction, including legitimate regression after a total grows.</param>
    internal void Report(WindowProgressScope scope, double value)
    {
        var permille = double.IsNaN(value) ? 0 : (int)Math.Clamp(value * 1000.0, 0.0, 1000.0);
        lock (_gate)
        {
            if (_disposed || scope.Retired || scope.Permille == permille) { return; }
            scope.Permille = permille;
            if (_active.Count == 0 || !ReferenceEquals(_active[^1], scope)) { return; }
            _revision++;
        }
        RequestFlush();
    }

    /// <summary>Retains an updated original label, including live language changes.</summary>
    /// <param name="scope">The original scope.</param>
    /// <param name="label">The new display label.</param>
    internal void SetLabel(WindowProgressScope scope, string label)
    {
        ArgumentNullException.ThrowIfNull(label);
        lock (_gate)
        {
            if (_disposed || scope.Retired) { return; }
            scope.Label = label;
            _revision++;
        }
        RequestFlush();
    }

    /// <summary>Preserves an operation's independent determinate or indeterminate phase.</summary>
    /// <param name="scope">The original scope.</param>
    /// <param name="indeterminate">Whether its total is unknown.</param>
    internal void SetIndeterminate(WindowProgressScope scope, bool indeterminate)
    {
        lock (_gate)
        {
            if (_disposed || scope.Retired) { return; }
            scope.Indeterminate = indeterminate;
            _revision++;
        }
        RequestFlush();
    }

    /// <summary>Removes only one scope, preserving newer scopes and restoring older active progress.</summary>
    /// <param name="scope">The scope being retired.</param>
    internal void Remove(WindowProgressScope scope)
    {
        lock (_gate)
        {
            if (_disposed || scope.Retired) { return; }
            scope.Retired = true;
            _active.Remove(scope);
            _revision++;
        }
        RequestFlush();
    }

    /// <summary>Queues at most one pending display flush without invoking native callbacks under a state lock.</summary>
    private void RequestFlush()
    {
        long ticket;
        lock (_gate)
        {
            if (_disposed || _queued != 0) { return; }
            ticket = ++_nextQueue;
            _queued = ticket;
        }
        try
        {
            if (!_tryEnqueue(() => Flush(ticket))) { ReleaseTicket(ticket); }
        }
        catch (Exception error)
        {
            ReleaseTicket(ticket);
            RecordFailure(error);
        }
    }

    /// <summary>Allows a later update to retry a refused or failed dispatcher submission.</summary>
    /// <param name="ticket">The exact submission, never a later accepted callback.</param>
    private void ReleaseTicket(long ticket)
    {
        lock (_gate) { if (_queued == ticket) { _queued = 0; } }
    }

    /// <summary>Captures the latest active state on the borrowed serialized context.</summary>
    /// <param name="ticket">The accepted pending callback identity.</param>
    private void Flush(long ticket)
    {
        WindowProgressSnapshot? snapshot;
        long revision;
        lock (_gate)
        {
            if (_disposed || _queued != ticket) { return; }
            _queued = 0;
            revision = _revision;
            var scope = _active.Count > 0 ? _active[^1] : null;
            snapshot = scope is null ? null : new WindowProgressSnapshot(scope.Label, scope.Permille / 1000.0, scope.Indeterminate);
        }
        try { _present(snapshot, () => IsCurrent(revision)); }
        catch (Exception error) { RecordFailure(error); }
    }

    /// <summary>Rejects remaining writes after a presentation callback reenters admission or retirement.</summary>
    /// <param name="revision">The displayed state captured before any native callback.</param>
    /// <returns>Whether that state still owns the borrowed display.</returns>
    private bool IsCurrent(long revision)
    {
        lock (_gate) { return !_disposed && revision == _revision; }
    }

    /// <summary>Allows only the current serialized final-clear callback to write during retirement.</summary>
    /// <returns>Whether final presentation clearing is still active.</returns>
    private bool IsClearing()
    {
        lock (_gate) { return _clearing; }
    }

    /// <summary>Preserves original failures and independent observer errors without throwing into operation workers.</summary>
    /// <param name="error">The original enqueue, presentation or final-clear failure.</param>
    private void RecordFailure(Exception error)
    {
        lock (_gate)
        {
            if (!_failures.Contains(error, ReferenceEqualityComparer.Instance)) { _failures.Add(error); }
        }
        try { _reportFailure(error); }
        catch (Exception reportingError)
        {
            lock (_gate)
            {
                if (!_failures.Contains(reportingError, ReferenceEqualityComparer.Instance)) { _failures.Add(reportingError); }
            }
        }
    }
}
