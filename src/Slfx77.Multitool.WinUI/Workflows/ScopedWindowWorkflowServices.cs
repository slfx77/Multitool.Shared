// SPDX-License-Identifier: 0BSD

using Slfx77.Multitool.Core.Documents;
using Slfx77.Multitool.Core.Workflows;
using Slfx77.Multitool.WinUI.Localization;

namespace Slfx77.Multitool.WinUI.Workflows;

/// <summary>Preserves borrowed native window services while routing status through one captured workflow authority.</summary>
/// <remarks>
///     This adapter owns no window, localization, picker, source, cancellation or job lifetime. Capture a new adapter for
///     a new source/request rather than changing an in-flight adapter's authority. Diagnostics remain observable for
///     inactive
///     or expired requests; the separately supplied diagnostic callback must not overwrite the global status display.
/// </remarks>
public sealed class ScopedWindowWorkflowServices : IWindowWorkflowServices
{
    private readonly Func<Exception, WorkflowStatusMessage> _failureMessage;
    private readonly Action<string, Exception> _reportDiagnostic;
    private readonly WorkflowStatusReporter _status;
    private readonly IWindowWorkflowServices _window;

    /// <summary>Captures existing native services and a source/request-scoped status reporter.</summary>
    /// <param name="window">Borrowed native picker and localization services.</param>
    /// <param name="status">The reporter captured when this workflow's source or request was admitted.</param>
    /// <param name="reportDiagnostic">The existing diagnostic-only callback, independent of display authority.</param>
    /// <param name="failureMessage">Creates the application's raw or keyed error display without formatting it.</param>
    /// <exception cref="ArgumentNullException">A required borrowed service or callback is null.</exception>
    public ScopedWindowWorkflowServices(IWindowWorkflowServices window, WorkflowStatusReporter status,
        Action<string, Exception> reportDiagnostic, Func<Exception, WorkflowStatusMessage> failureMessage)
    {
        ArgumentNullException.ThrowIfNull(window);
        ArgumentNullException.ThrowIfNull(status);
        ArgumentNullException.ThrowIfNull(reportDiagnostic);
        ArgumentNullException.ThrowIfNull(failureMessage);
        _window = window;
        _status = status;
        _reportDiagnostic = reportDiagnostic;
        _failureMessage = failureMessage;
    }

    /// <summary>Delegates progress to the same window independently of status-message display authority.</summary>
    /// <param name="label">The admitted operation's original label.</param>
    /// <param name="indeterminate">Whether its total is unavailable.</param>
    /// <returns>The original window-owned display scope, retained until the operation disposes it.</returns>
    /// <remarks>Source navigation does not cancel or hide independently retained job progress.</remarks>
    public WindowProgressScope BeginProgress(string label, bool indeterminate = false)
    {
        return _window.BeginProgress(label, indeterminate);
    }

    /// <summary>Passes an already captured label through the existing window's progress admission.</summary>
    /// <param name="label">The immutable raw or resource display expression.</param>
    /// <param name="indeterminate">Whether its total is unavailable.</param>
    /// <returns>The existing window-owned scope, independent of this adapter's status authority.</returns>
    public WindowProgressScope BeginProgress(DocumentText label, bool indeterminate = false)
    {
        return _window.BeginProgress(label, indeterminate);
    }

    /// <summary>Delegates retained resource progress to the same borrowed window and language owner.</summary>
    /// <param name="key">The invariant operation or phase resource key.</param>
    /// <param name="indeterminate">Whether its total is unavailable.</param>
    /// <param name="arguments">Immutable display values captured by the underlying progress controller.</param>
    /// <returns>The existing window-owned display scope, independent of status authority and source navigation.</returns>
    public WindowProgressScope BeginProgressResource(string key, bool indeterminate = false,
        params object?[] arguments)
    {
        return _window.BeginProgressResource(key, indeterminate, arguments);
    }

    /// <summary>Gets the same borrowed localization controller without transferring ownership.</summary>
    public LocalizationController Localization => _window.Localization;

    /// <summary>Delegates folder selection to the existing native window owner.</summary>
    /// <returns>The original picker task, retaining its dismissal and exception behavior.</returns>
    public Task<string?> PickFolderAsync()
    {
        return _window.PickFolderAsync();
    }

    /// <summary>Delegates file selection with the caller's unchanged native extension filters.</summary>
    /// <param name="extensions">The original nonempty filter list; the borrowed service validates it.</param>
    /// <returns>The original picker task without replacement or extra source opening.</returns>
    public Task<string?> PickFileAsync(IReadOnlyList<string> extensions)
    {
        return _window.PickFileAsync(extensions);
    }

    /// <summary>Preserves the underlying window's actual save-picker capability.</summary>
    public bool SupportsSaveFilePicker => _window.SupportsSaveFilePicker;

    /// <summary>Delegates destination selection and cancellation to the captured window.</summary>
    /// <param name="suggestedName">The initial file name.</param>
    /// <param name="fileTypeDescription">The localized format label.</param>
    /// <param name="extensions">The unchanged native extension filters.</param>
    /// <param name="cancellationToken">The requesting workflow's lifetime.</param>
    /// <returns>The original picker task, with its cancellation and failure behavior.</returns>
    public Task<string?> PickSaveFileAsync(string suggestedName, string fileTypeDescription,
        IReadOnlyList<string> extensions, CancellationToken cancellationToken = default)
    {
        return _window.PickSaveFileAsync(suggestedName, fileTypeDescription, extensions, cancellationToken);
    }

    /// <summary>Captures raw text for this workflow instead of writing through the unrestricted window callback.</summary>
    /// <param name="text">The untranslated display value.</param>
    /// <exception cref="ArgumentNullException">The text is null.</exception>
    public void SetStatus(string text)
    {
        _status.SetStatus(text);
    }

    /// <summary>Captures the key and copied arguments for this workflow's live localized message.</summary>
    /// <param name="key">The nonblank invariant resource key.</param>
    /// <param name="arguments">Immutable display values.</param>
    /// <exception cref="ArgumentNullException">The key or argument array is null.</exception>
    /// <exception cref="ArgumentException">The key is blank.</exception>
    public void SetStatusResource(string key, params object?[] arguments)
    {
        _status.SetStatusResource(key, arguments);
    }

    /// <summary>Reports the original failure independently of activation, then schedules its authority-checked display.</summary>
    /// <param name="workflow">The existing nonblank diagnostic workflow identifier.</param>
    /// <param name="exception">The original failure, passed unchanged to the diagnostic and display callbacks.</param>
    /// <exception cref="ArgumentNullException">The workflow or exception is null.</exception>
    /// <exception cref="ArgumentException">The workflow identifier is blank.</exception>
    /// <remarks>Diagnostic callback failures propagate; they are not swallowed or replaced by a display attempt.</remarks>
    public void ReportFailure(string workflow, Exception exception)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(workflow);
        ArgumentNullException.ThrowIfNull(exception);
        _reportDiagnostic(workflow, exception);
        _status.SetMessage(_failureMessage(exception));
    }

    /// <summary>
    ///     Narrows existing source authority to an additional request while preserving every borrowed service and
    ///     diagnostic callback.
    /// </summary>
    /// <param name="isCurrent">
    ///     The captured request-validity check, evaluated with the original authority on the serialized
    ///     context.
    /// </param>
    /// <param name="token">Optional cancellation for the additional retained-message lifetime, not merely job completion.</param>
    /// <returns>A new immutable decorator with the same picker, localization, diagnostic and error-message providers.</returns>
    /// <exception cref="ArgumentNullException">The additional predicate is null.</exception>
    public ScopedWindowWorkflowServices WithStatusAuthority(Func<bool> isCurrent, CancellationToken token = default)
    {
        return new ScopedWindowWorkflowServices(_window, _status.WithAuthority(isCurrent, token), _reportDiagnostic,
            _failureMessage);
    }
}
