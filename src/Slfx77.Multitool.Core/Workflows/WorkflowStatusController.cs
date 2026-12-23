// SPDX-License-Identifier: 0BSD

namespace Slfx77.Multitool.Core.Workflows;

/// <summary>Projects one active pane's retained valid status while preserving independent inactive-pane messages.</summary>
/// <remarks>
///     The application supplies its existing serialized dispatcher, settled presentation identity and closing predicate.
///     This controller owns only one message slot per registered pane and one explicit window message. It does not select
///     navigation, create a source session, cancel work, format strings or modify operation progress. The injected
///     dispatcher
///     must serialize callbacks and retain their order; its queue, rejection and exception policy remain
///     application-owned.
///     Authority predicates must be pure, inexpensive checks on that context and must not mutate this controller.
/// </remarks>
public sealed class WorkflowStatusController
{
    private readonly Action<Action> _dispatch;
    private readonly Dictionary<string, WorkflowStatusEntry?> _entries;
    private readonly Func<bool> _isClosing;
    private readonly HashSet<string> _paneIds;
    private readonly Action<WorkflowStatusMessage?> _publish;
    private string? _activePane;
    private bool _hasPublished;
    private long _publicationRevision;
    private WorkflowStatusMessage? _published;
    private WorkflowStatusMessage? _windowMessage;
    private bool _transient;

    /// <summary>Captures registered pane identities and borrowed execution/display callbacks.</summary>
    /// <param name="registeredPaneIds">Unique nonblank invariant pane IDs; copied once to bound retained status slots.</param>
    /// <param name="dispatch">Executes or queues callbacks on the existing serialized presentation context.</param>
    /// <param name="publish">Displays a captured message, or clears pane status for null, without changing operation progress.</param>
    /// <param name="isClosing">Reads the existing window lifetime; true suppresses late display work.</param>
    /// <exception cref="ArgumentNullException">A required argument or pane ID is null.</exception>
    /// <exception cref="ArgumentException">A pane ID is blank or duplicated.</exception>
    public WorkflowStatusController(IEnumerable<string> registeredPaneIds, Action<Action> dispatch,
        Action<WorkflowStatusMessage?> publish, Func<bool> isClosing)
    {
        ArgumentNullException.ThrowIfNull(registeredPaneIds);
        ArgumentNullException.ThrowIfNull(dispatch);
        ArgumentNullException.ThrowIfNull(publish);
        ArgumentNullException.ThrowIfNull(isClosing);
        _paneIds = new HashSet<string>(StringComparer.Ordinal);
        _entries = new Dictionary<string, WorkflowStatusEntry?>(StringComparer.Ordinal);
        foreach (var paneId in registeredPaneIds)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(paneId);
            if (!_paneIds.Add(paneId))
            {
                throw new ArgumentException("The workflow pane is already registered.", nameof(registeredPaneIds));
            }

            _entries.Add(paneId, null);
        }

        _dispatch = dispatch;
        _publish = publish;
        _isClosing = isClosing;
    }

    /// <summary>Captures a pane's current source or request authority before asynchronous work starts.</summary>
    /// <param name="paneId">An exact registered pane identity, independent of current activation.</param>
    /// <param name="isCurrent">
    ///     A pure check of the captured source/session or request identity, evaluated on the serialized
    ///     context.
    /// </param>
    /// <param name="token">
    ///     Optional lifetime cancellation; do not pass a job token canceled merely because successful work
    ///     finishes.
    /// </param>
    /// <returns>A reporter that never changes its captured pane or authority.</returns>
    /// <exception cref="ArgumentNullException">The pane ID or validity predicate is null.</exception>
    /// <exception cref="ArgumentException">The pane ID is blank or unregistered.</exception>
    public WorkflowStatusReporter CreateReporter(string paneId, Func<bool> isCurrent, CancellationToken token = default)
    {
        ValidatePane(paneId);
        ArgumentNullException.ThrowIfNull(isCurrent);
        return new WorkflowStatusReporter(this, paneId, isCurrent, token);
    }

    /// <summary>Projects the pane supplied by the existing settled presentation owner, or hides pane status for null.</summary>
    /// <param name="paneId">The successfully presented pane, or null for Settings, no presentation, or failed activation.</param>
    /// <exception cref="ArgumentException">A supplied pane ID is blank or unregistered.</exception>
    /// <remarks>Inactive valid slots are retained. Repeated identical projection does not reissue the display callback.</remarks>
    public void SetActivePane(string? paneId)
    {
        if (paneId is not null)
        {
            ValidatePane(paneId);
        }

        _dispatch(() =>
        {
            if (StopForClosure())
            {
                return;
            }

            if (_transient && _activePane != paneId)
            {
                _windowMessage = null;
                _transient = false;
            }
            _activePane = paneId;
            PruneExpired();
            PublishCurrent();
        });
    }

    /// <summary>Discards expired source/request messages without erasing messages already published by a new source listener.</summary>
    /// <remarks>Call after source publication and other existing authority changes; this method never changes their owners.</remarks>
    public void RefreshValidity()
    {
        _dispatch(() =>
        {
            if (StopForClosure())
            {
                return;
            }

            PruneExpired();
            PublishCurrent();
        });
    }

    /// <summary>Shows or clears an explicit window-owned message independently of pane validity and activation.</summary>
    /// <param name="message">A captured window message; null clears the override and reveals the current valid pane status.</param>
    /// <remarks>
    ///     The window explicitly clears its message when appropriate. Navigation, source refresh and pane updates do not
    ///     erase it.
    /// </remarks>
    public void SetWindowMessage(WorkflowStatusMessage? message) => SetMessage(message, transient: false);

    /// <summary>
    /// Shows a brief window status until the active pane reports more detail or navigation changes.
    /// Clearing it leaves a newer explicit window message intact.
    /// </summary>
    public void SetTransientMessage(WorkflowStatusMessage? message) => SetMessage(message, transient: true);

    private void SetMessage(WorkflowStatusMessage? message, bool transient)
    {
        _dispatch(() =>
        {
            if (StopForClosure())
            {
                return;
            }

            if (transient && message is null && !_transient)
            {
                return;
            }

            _transient = transient && message is not null;
            _windowMessage = message;
            PublishCurrent();
        });
    }

    /// <summary>Schedules a message and validates its captured authority after reaching the serialized presentation context.</summary>
    /// <param name="reporter">An existing reporter created by this controller.</param>
    /// <param name="message">Its captured message.</param>
    internal void Report(WorkflowStatusReporter reporter, WorkflowStatusMessage message)
    {
        _dispatch(() =>
        {
            if (StopForClosure() || !reporter.IsCurrent())
            {
                return;
            }

            if (_transient && _activePane == reporter.PaneId)
            {
                _windowMessage = null;
                _transient = false;
            }
            _entries[reporter.PaneId] = new WorkflowStatusEntry(message, reporter);
            PublishCurrent();
        });
    }

    /// <summary>Rejects foreign pane IDs before scheduling any mutation or allocating an unbounded slot.</summary>
    /// <param name="paneId">The exact pane registration identity.</param>
    /// <exception cref="ArgumentNullException">The pane ID is null.</exception>
    /// <exception cref="ArgumentException">The pane ID is blank or unknown.</exception>
    private void ValidatePane(string paneId)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(paneId);
        if (!_paneIds.Contains(paneId))
        {
            throw new ArgumentException("The workflow pane is not registered.", nameof(paneId));
        }
    }

    /// <summary>
    ///     Releases retained display references and suppresses native publication after the existing window starts
    ///     closing.
    /// </summary>
    /// <returns>True when the caller must stop without evaluating source authority or touching display controls.</returns>
    private bool StopForClosure()
    {
        if (!_isClosing())
        {
            return false;
        }

        foreach (var paneId in _paneIds)
        {
            _entries[paneId] = null;
        }

        _activePane = null;
        _windowMessage = null;
        _published = null;
        _hasPublished = false;
        return true;
    }

    /// <summary>Removes only messages whose captured authority has expired, including inactive panes.</summary>
    private void PruneExpired()
    {
        foreach (var paneId in _paneIds)
        {
            if (_entries[paneId] is { } entry && !entry.Reporter.IsCurrent())
            {
                _entries[paneId] = null;
            }
        }
    }

    /// <summary>Displays the explicit window message or the current pane's valid message without replaying equal projections.</summary>
    /// <remarks>
    ///     Publication state precedes callbacks for reentry; a failed latest callback can be retried by refreshing
    ///     validity.
    /// </remarks>
    private void PublishCurrent()
    {
        var message = _windowMessage;
        if (message is null && _activePane is not null && _entries[_activePane] is { } entry)
        {
            if (entry.Reporter.IsCurrent())
            {
                message = entry.Message;
            }
            else
            {
                _entries[_activePane] = null;
            }
        }

        if (_hasPublished && ReferenceEquals(message, _published))
        {
            return;
        }

        _published = message;
        _hasPublished = true;
        var revision = ++_publicationRevision;
        try
        {
            _publish(message);
        }
        catch
        {
            if (revision == _publicationRevision)
            {
                _hasPublished = false;
            }

            throw;
        }
    }
}
