// SPDX-License-Identifier: 0BSD

namespace Slfx77.Multitool.Core.Workflows;

/// <summary>Reports one pane's messages under the source or request authority captured when its work was admitted.</summary>
/// <remarks>
///     This reporter owns no source, lease, cancellation source, job or activation state. Its predicate must remain
///     a pure validity check on the controller's serialized context. A completed job's temporary token must not be
///     used if canceling that token would incorrectly invalidate its retained result. Prefer stable source/request
///     identity.
/// </remarks>
public sealed class WorkflowStatusReporter
{
    private readonly WorkflowStatusController _controller;
    private readonly Func<bool> _isCurrent;
    private readonly CancellationToken _token;

    /// <summary>Captures already validated pane identity and borrowed authority without evaluating it.</summary>
    /// <param name="controller">The existing status owner.</param>
    /// <param name="paneId">The registered pane identity.</param>
    /// <param name="isCurrent">The captured source or request validity check.</param>
    /// <param name="token">Optional cancellation for the entire retained-message authority lifetime.</param>
    internal WorkflowStatusReporter(WorkflowStatusController controller, string paneId, Func<bool> isCurrent,
        CancellationToken token)
    {
        _controller = controller;
        PaneId = paneId;
        _isCurrent = isCurrent;
        _token = token;
    }

    /// <summary>Gets the registered pane identity, independent of its current navigation or visibility.</summary>
    public string PaneId { get; }

    /// <summary>Checks the captured authority without acquiring, canceling or disposing its owner.</summary>
    /// <returns>True only while its optional token and source/request predicate remain valid.</returns>
    internal bool IsCurrent()
    {
        return !_token.IsCancellationRequested && _isCurrent();
    }

    /// <summary>Narrows this captured source authority with an additional immutable request-validity check.</summary>
    /// <param name="isCurrent">A pure additional request predicate; it cannot replace or bypass the original authority.</param>
    /// <param name="token">Optional cancellation for the additional retained-message authority lifetime.</param>
    /// <returns>A new reporter requiring both parent and additional authority, without mutating this reporter.</returns>
    /// <exception cref="ArgumentNullException">The additional predicate is null.</exception>
    /// <remarks>The predicate is evaluated on the existing serialized context. Do not use a completion-canceled job token.</remarks>
    public WorkflowStatusReporter WithAuthority(Func<bool> isCurrent, CancellationToken token = default)
    {
        ArgumentNullException.ThrowIfNull(isCurrent);
        return new WorkflowStatusReporter(_controller, PaneId, () => IsCurrent() && isCurrent(), token);
    }

    /// <summary>Schedules a message whose authority is checked when its serialized publication executes.</summary>
    /// <param name="message">The already captured raw or keyed message.</param>
    /// <exception cref="ArgumentNullException">The message is null.</exception>
    /// <remarks>Dispatcher, predicate and display callback failures follow the injected execution policy.</remarks>
    public void SetMessage(WorkflowStatusMessage message)
    {
        ArgumentNullException.ThrowIfNull(message);
        _controller.Report(this, message);
    }

    /// <summary>Captures exact text before scheduling its source-checked publication.</summary>
    /// <param name="text">Raw display text; an empty string is permitted.</param>
    /// <exception cref="ArgumentNullException">The text is null.</exception>
    public void SetStatus(string text)
    {
        SetMessage(WorkflowStatusMessage.Raw(text));
    }

    /// <summary>Copies resource arguments before scheduling a message that remains localizable on navigation.</summary>
    /// <param name="key">The invariant nonblank resource key.</param>
    /// <param name="arguments">Immutable display values.</param>
    /// <exception cref="ArgumentNullException">The key or argument array is null.</exception>
    /// <exception cref="ArgumentException">The key is blank.</exception>
    public void SetStatusResource(string key, params object?[] arguments)
    {
        SetMessage(WorkflowStatusMessage.Resource(key, arguments));
    }
}
