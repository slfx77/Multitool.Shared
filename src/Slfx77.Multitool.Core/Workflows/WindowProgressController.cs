// SPDX-License-Identifier: 0BSD

using System.Diagnostics.CodeAnalysis;
using System.Runtime.ExceptionServices;
using Slfx77.Multitool.Core.Documents;
using Slfx77.Multitool.Core.Localization;

namespace Slfx77.Multitool.Core.Workflows;

/// <summary>Coalesces one window's display-only progress scopes and restores the newest remaining scope.</summary>
/// <remarks>
///     The caller owns its dispatcher and controls. Begin and scope updates may run on any thread. Language configuration,
///     language changes, Dispose and dispatched presentation run on the same serialized context; each native write must
///     check the supplied guard.
///     This registry never schedules processing, changes cancellation, or acquires source ownership.
/// </remarks>
public sealed class WindowProgressController : IDisposable
{
    private readonly List<WindowProgressScope> _active = [];
    private readonly List<Exception> _failures = [];
    private readonly object _gate = new();
    private readonly Action<WindowProgressSnapshot?, Func<bool>> _present;
    private readonly Action<Exception> _reportFailure;
    private readonly Func<Action, bool> _tryEnqueue;
    private IStringCatalog? _catalog;
    private bool _cleared;
    private bool _clearing;
    private bool _disposed;
    private DisplayLanguage? _language;
    private long _nextQueue;
    private long _queued;
    private long _revision;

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

    /// <summary>Closes display admission, invalidates queued writes, and clears borrowed presentation.</summary>
    /// <remarks>
    ///     Invoke on the serialized display context before asynchronous window shutdown. A failed final clear is retried;
    ///     a successful clear is not repeated. Original observed failures remain observable on every retirement call.
    ///     Reentrant retirement during the same clear is an immediate no-op. The borrowed language subscription is detached
    ///     before native clearing, including failed clears. Borrowed callbacks and the language owner are not disposed.
    /// </remarks>
    /// <exception cref="Exception">One original callback failure, or an aggregate of independent failures.</exception>
    [SuppressMessage("Major Code Smell", "S3877:Exceptions should not be thrown from unexpected methods",
        Justification =
            "Explicit display retirement reports retained callback failures; swallowing them would conceal failed native cleanup.")]
    public void Dispose()
    {
        bool clear;
        DisplayLanguage? language = null;
        lock (_gate)
        {
            if (_clearing)
            {
                return;
            }

            if (!_disposed)
            {
                _disposed = true;
                _revision++;
                _queued = 0;
                language = _language;
                _language = null;
                _catalog = null;
                foreach (var scope in _active)
                {
                    scope.Detach();
                }

                _active.Clear();
            }

            clear = !_cleared;
            _clearing = clear;
        }

        if (language is not null)
        {
            language.Changed -= OnLanguageChanged;
        }

        if (clear)
        {
            try
            {
                _present(null, IsClearing);
                lock (_gate)
                {
                    _cleared = true;
                }
            }
            catch (Exception error)
            {
                RecordFailure(error);
            }
            finally
            {
                lock (_gate)
                {
                    _clearing = false;
                }
            }
        }

        Exception[] failures;
        lock (_gate)
        {
            failures = [.. _failures];
        }

        if (failures.Length == 1)
        {
            ExceptionDispatchInfo.Throw(failures[0]);
        }

        if (failures.Length > 1)
        {
            throw new AggregateException("Window progress retirement failed.", failures);
        }
    }

    /// <summary>Borrows one window's language and owns only its progress-refresh subscription.</summary>
    /// <param name="language">The existing display language owned by the same window.</param>
    /// <remarks>
    ///     Call on the serialized presentation context. Repeating the same owner is inert; retired controllers neither
    ///     read nor subscribe to the language. Raw progress remains usable without configuration.
    /// </remarks>
    /// <exception cref="ArgumentNullException">The language is null.</exception>
    /// <exception cref="InvalidOperationException">Another language owner is already configured.</exception>
    public void ConfigureLanguage(DisplayLanguage language)
    {
        ArgumentNullException.ThrowIfNull(language);
        lock (_gate)
        {
            if (_disposed)
            {
                return;
            }

            if (_language is not null)
            {
                if (!ReferenceEquals(_language, language))
                {
                    throw new InvalidOperationException("Window progress already uses another display language.");
                }

                return;
            }

            _language = language;
            _catalog = language.Catalog;
            language.Changed += OnLanguageChanged;
        }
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
            if (_disposed)
            {
                return new WindowProgressScope(null, label, indeterminate);
            }

            scope = new WindowProgressScope(this, label, indeterminate);
            _active.Add(scope);
            _revision++;
        }

        RequestFlush();
        return scope;
    }

    /// <summary>Admits immutable raw or keyed display text without formatting it on an operation worker.</summary>
    /// <param name="label">The captured raw label or bounded resource expression.</param>
    /// <param name="indeterminate">Whether the operation starts without a measurable total.</param>
    /// <returns>The independently disposable scope; after window retirement, a detached inert scope.</returns>
    /// <remarks>Raw document text requires no language configuration. Resource resolution occurs during guarded presentation.</remarks>
    /// <exception cref="ArgumentNullException">The label is null.</exception>
    /// <exception cref="InvalidOperationException">
    ///     A resource label is admitted before the active controller configures its
    ///     language.
    /// </exception>
    public WindowProgressScope Begin(DocumentText label, bool indeterminate = false)
    {
        ArgumentNullException.ThrowIfNull(label);
        WindowProgressScope scope;
        lock (_gate)
        {
            if (_disposed)
            {
                return new WindowProgressScope(null, label.SourceValue, indeterminate);
            }

            if (label.IsResource && _catalog is null)
            {
                throw new InvalidOperationException(
                    "Localized window progress requires a configured display language.");
            }

            scope = new WindowProgressScope(this, label.IsResource ? string.Empty : label.SourceValue, indeterminate)
            {
                LabelResource = label.IsResource ? label : null
            };
            _active.Add(scope);
            _revision++;
        }

        RequestFlush();
        return scope;
    }

    /// <summary>Snapshots a resource label and admits a live localized scope without owning the original operation.</summary>
    /// <param name="key">The nonblank invariant resource key.</param>
    /// <param name="indeterminate">Whether the operation starts without a measurable total.</param>
    /// <param name="arguments">Immutable scalar values or nested document text, copied before return.</param>
    /// <returns>The independently disposable scope; after window retirement, a detached inert scope.</returns>
    /// <remarks>Catalog resolution occurs only during guarded presentation, never on an operation worker.</remarks>
    /// <exception cref="ArgumentNullException">The key or argument array is null.</exception>
    /// <exception cref="ArgumentException">The resource key or bounded immutable arguments are invalid.</exception>
    /// <exception cref="InvalidOperationException">The active controller has no configured display language.</exception>
    public WindowProgressScope BeginResource(string key, bool indeterminate = false, params object?[] arguments)
    {
        return Begin(DocumentText.Resource(key, arguments), indeterminate);
    }

    /// <summary>Updates a retained fraction; hidden scopes retain their latest value without unnecessary dispatch.</summary>
    /// <param name="scope">The original scope.</param>
    /// <param name="value">The caller's fraction, including legitimate regression after a total grows.</param>
    internal void Report(WindowProgressScope scope, double value)
    {
        var permille = double.IsNaN(value) ? 0 : (int)Math.Clamp(value * 1000.0, 0.0, 1000.0);
        lock (_gate)
        {
            if (_disposed || scope.Retired || scope.Permille == permille)
            {
                return;
            }

            scope.Permille = permille;
            if (_active.Count == 0 || !ReferenceEquals(_active[^1], scope))
            {
                return;
            }

            _revision++;
        }

        RequestFlush();
    }

    /// <summary>Retains an updated raw label and relinquishes any prior localized identity.</summary>
    /// <param name="scope">The original scope.</param>
    /// <param name="label">The new display label.</param>
    internal void SetLabel(WindowProgressScope scope, string label)
    {
        ArgumentNullException.ThrowIfNull(label);
        lock (_gate)
        {
            if (_disposed || scope.Retired)
            {
                return;
            }

            scope.Label = label;
            scope.LabelResource = null;
            _revision++;
        }

        RequestFlush();
    }

    /// <summary>Replaces only the label expression while retaining the original scope and progress state.</summary>
    /// <param name="scope">The original independently retired display scope.</param>
    /// <param name="key">The nonblank invariant resource key.</param>
    /// <param name="arguments">Immutable scalar values or nested document text, copied before return.</param>
    /// <exception cref="ArgumentNullException">The key or argument array is null.</exception>
    /// <exception cref="ArgumentException">The resource key or bounded immutable arguments are invalid.</exception>
    /// <exception cref="InvalidOperationException">The active controller has no configured display language.</exception>
    internal void SetLabelResource(WindowProgressScope scope, string key, object?[] arguments)
    {
        var resource = DocumentText.Resource(key, arguments);
        lock (_gate)
        {
            if (_disposed || scope.Retired)
            {
                return;
            }

            if (_catalog is null)
            {
                throw new InvalidOperationException(
                    "Localized window progress requires a configured display language.");
            }

            scope.Label = string.Empty;
            scope.LabelResource = resource;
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
            if (_disposed || scope.Retired)
            {
                return;
            }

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
            if (_disposed || scope.Retired)
            {
                return;
            }

            scope.Retired = true;
            scope.LabelResource = null;
            _active.Remove(scope);
            _revision++;
        }

        RequestFlush();
    }

    /// <summary>Refreshes the displayed keyed scope while retaining current catalogs for hidden keyed scopes.</summary>
    /// <param name="sender">The configured window's existing language owner.</param>
    /// <param name="args">The committed language-selection notification.</param>
    private void OnLanguageChanged(object? sender, EventArgs args)
    {
        if (sender is not DisplayLanguage language)
        {
            return;
        }

        var catalog = language.Catalog;
        lock (_gate)
        {
            if (_disposed || !ReferenceEquals(_language, language))
            {
                return;
            }

            _catalog = catalog;
            if (_active.Count == 0 || _active[^1].LabelResource is null)
            {
                return;
            }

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
            if (_disposed || _queued != 0)
            {
                return;
            }

            ticket = ++_nextQueue;
            _queued = ticket;
        }

        try
        {
            if (!_tryEnqueue(() => Flush(ticket)))
            {
                ReleaseTicket(ticket);
            }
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
        lock (_gate)
        {
            if (_queued == ticket)
            {
                _queued = 0;
            }
        }
    }

    /// <summary>Resolves a captured label outside the state lock and rejects reentrant changes before presentation.</summary>
    /// <param name="ticket">The accepted pending callback identity.</param>
    private void Flush(long ticket)
    {
        string? label;
        DocumentText? resource;
        IStringCatalog? catalog;
        double fraction;
        bool indeterminate;
        long revision;
        lock (_gate)
        {
            if (_disposed || _queued != ticket)
            {
                return;
            }

            _queued = 0;
            revision = _revision;
            var scope = _active.Count > 0 ? _active[^1] : null;
            label = scope?.Label;
            resource = scope?.LabelResource;
            catalog = _catalog;
            fraction = scope is null ? 0 : scope.Permille / 1000.0;
            indeterminate = scope?.Indeterminate ?? false;
        }

        try
        {
            if (resource is not null)
            {
                label = resource.Resolve(catalog ?? throw new InvalidOperationException(
                    "Localized window progress has no captured display catalog."));
            }

            if (!IsCurrent(revision))
            {
                return;
            }

            var snapshot = label is null ? null : new WindowProgressSnapshot(label, fraction, indeterminate);
            _present(snapshot, () => IsCurrent(revision));
        }
        catch (Exception error)
        {
            RecordFailure(error);
        }
    }

    /// <summary>Rejects remaining writes after a presentation callback reenters admission or retirement.</summary>
    /// <param name="revision">The displayed state captured before any native callback.</param>
    /// <returns>Whether that state still owns the borrowed display.</returns>
    private bool IsCurrent(long revision)
    {
        lock (_gate)
        {
            return !_disposed && revision == _revision;
        }
    }

    /// <summary>Allows only the current serialized final-clear callback to write during retirement.</summary>
    /// <returns>Whether final presentation clearing is still active.</returns>
    private bool IsClearing()
    {
        lock (_gate)
        {
            return _clearing;
        }
    }

    /// <summary>Preserves original failures and independent observer errors without throwing into operation workers.</summary>
    /// <param name="error">The original enqueue, presentation or final-clear failure.</param>
    private void RecordFailure(Exception error)
    {
        lock (_gate)
        {
            if (!_failures.Contains(error, ReferenceEqualityComparer.Instance))
            {
                _failures.Add(error);
            }
        }

        try
        {
            _reportFailure(error);
        }
        catch (Exception reportingError)
        {
            lock (_gate)
            {
                if (!_failures.Contains(reportingError, ReferenceEqualityComparer.Instance))
                {
                    _failures.Add(reportingError);
                }
            }
        }
    }
}
