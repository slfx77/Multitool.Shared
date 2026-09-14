// SPDX-License-Identifier: 0BSD
using Microsoft.UI.Dispatching;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Slfx77.Multitool.Core.Localization;
using Slfx77.Multitool.Core.Operations;
using Slfx77.Multitool.WinUI.Localization;

namespace Slfx77.Multitool.WinUI.Operations;

/// <summary>Presents a serialized export whose item adapter returns true for a written output and false for a skipped item.</summary>
/// <typeparam name="TInput">The application adapter's captured input and output plan.</typeparam>
/// <remarks>
/// Admission, cancellation and disposal belong to the window's UI thread. Processing uses the shared owned job;
/// adapters must move blocking work off that thread. Controls and localization are borrowed. Navigation is independent
/// of export cancellation. Pending progress uses one replaceable slot and one native dispatch, not one delegate per item.
/// </remarks>
public sealed class ExportJobPresenter<TInput> : IAsyncDisposable
{
    private readonly object _gate = new();
    private readonly OwnedSequentialJob<TInput, bool> _job;
    private readonly ProgressBar _progress;
    private readonly TextBlock _status;
    private readonly Button _cancel;
    private readonly LocalizationController _localization;
    private readonly DispatcherQueue _dispatcher;
    private OperationJobProgress<bool>? _pending;
    private bool _dispatchQueued;
    private bool _disposed;
    private bool _terminal;
    private long? _displayJobId;
    private long _admissionRevision;
    private List<Exception> _presentationFailures = [];
    private Task? _shutdown;

    /// <summary>Borrows retained native controls and creates one independent shared job owner for this pane.</summary>
    /// <param name="handler">The borrowed executable writer; false means a known skipped or failed item.</param>
    /// <param name="progress">The existing determinate progress bar.</param>
    /// <param name="status">The existing wrapping status field.</param>
    /// <param name="cancel">The pane's existing cancel button; its click handler calls <see cref="Cancel"/>.</param>
    /// <param name="localization">The existing window display owner, retained through asynchronous disposal.</param>
    /// <exception cref="ArgumentNullException">A required adapter or control is null.</exception>
    /// <exception cref="InvalidOperationException">Construction occurs outside the controls' UI thread.</exception>
    public ExportJobPresenter(IExecutableOperation<TInput, bool> handler, ProgressBar progress,
        TextBlock status, Button cancel, LocalizationController localization)
    {
        ArgumentNullException.ThrowIfNull(handler);
        ArgumentNullException.ThrowIfNull(progress);
        ArgumentNullException.ThrowIfNull(status);
        ArgumentNullException.ThrowIfNull(cancel);
        ArgumentNullException.ThrowIfNull(localization);
        _progress = progress;
        _status = status;
        _cancel = cancel;
        _localization = localization;
        _dispatcher = progress.DispatcherQueue;
        VerifyAccess();
        _job = new OwnedSequentialJob<TInput, bool>(handler);
        _job.ProgressChanged += OnProgressChanged;
    }

    /// <summary>True until all admitted work and its input cleanup have retired, including canceled replacements.</summary>
    public bool IsRunning => _job.IsRunning;

    /// <summary>Admits a captured export and presents only this pane's latest request.</summary>
    /// <param name="request">The existing immutable ordered plan and optional processing observers.</param>
    /// <param name="inputOwner">Optional exclusive input ownership transferred only after successful admission.</param>
    /// <param name="cancellationToken">Explicit job cancellation, independent of preview or source navigation.</param>
    /// <returns>The unchanged portable terminal result plus any native presentation failures; admitted ownership is always observable.</returns>
    /// <exception cref="ObjectDisposedException">Shutdown has started.</exception>
    /// <exception cref="InvalidOperationException">Admission occurs outside the UI thread.</exception>
    /// <remarks>Callers must inspect failures in the returned result. A newer job or disposal suppresses only stale presentation.</remarks>
    public Task<ExportPresentationResult<TInput>> RunAsync(SequentialOperationRequest<TInput, bool> request,
        IAsyncDisposable? inputOwner = null, CancellationToken cancellationToken = default)
    {
        VerifyAccess();
        ObjectDisposedException.ThrowIf(_disposed, this);
        ArgumentNullException.ThrowIfNull(request);
        var previousRevision = _admissionRevision;
        var revision = checked(previousRevision + 1);
        _admissionRevision = revision;
        Task<OperationJobResult<TInput, bool>> execution;
        try { execution = _job.RunAsync(request, inputOwner, cancellationToken); }
        catch
        {
            if (_admissionRevision == revision) _admissionRevision = previousRevision;
            throw;
        }
        List<Exception> failures = [];
        if (CanPresent(revision))
        {
            _presentationFailures = failures;
            _displayJobId = _job.CurrentJobId;
            _terminal = false;
            try
            {
                _progress.Maximum = Math.Max(request.Items.Count, 1);
                if (CanPresent(revision)) _progress.Value = 0;
                if (CanPresent(revision)) _progress.Visibility = Visibility.Visible;
                if (CanPresent(revision)) _cancel.Visibility = Visibility.Visible;
                if (CanPresent(revision)) BindStatus("Operation.Export.Preparing", request.Items.Count);
            }
            catch (Exception exception) { failures.Add(exception); }
        }
        return CompleteAsync(execution, request.Items.Count, revision, failures);
    }

    /// <summary>Requests cancellation without hiding progress or releasing inputs before retirement.</summary>
    /// <exception cref="InvalidOperationException">The request occurs outside the UI thread.</exception>
    public void Cancel()
    {
        VerifyAccess();
        if (!_disposed) _job.Cancel();
    }

    /// <summary>Clears borrowed export controls and invalidates old display updates without canceling or retiring processing.</summary>
    /// <remarks>
    /// Call on the UI thread when a workflow replaces its displayed catalog. Cancellation remains a separate
    /// choice; call <see cref="Cancel"/> first when both actions are required. Existing jobs still return their
    /// original results and input ownership. Queued progress and terminal updates from the cleared admission
    /// cannot restore its controls, including after language changes. A later or reentrant admission owns its
    /// own display normally. Calls after disposal do nothing. Native failures leave invalidation in effect and
    /// do not prevent attempts to clear the other controls while this revision still owns them.
    /// </remarks>
    /// <exception cref="InvalidOperationException">The call occurs outside the controls' UI thread.</exception>
    /// <exception cref="OverflowException">The presentation revision is exhausted before any state changes.</exception>
    /// <exception cref="AggregateException">At least one native clear operation failed; original failures are retained.</exception>
    public void ClearPresentation()
    {
        VerifyAccess();
        if (_disposed) return;
        var revision = checked(_admissionRevision + 1);
        _admissionRevision = revision;
        _terminal = true;
        _displayJobId = null;
        lock (_gate) _pending = null;
        // An already queued callback still owns its dispatch marker and can service a later admission.
        List<Exception> failures = [];
        try { _progress.Visibility = Visibility.Collapsed; }
        catch (Exception exception) { failures.Add(exception); }
        if (CanPresent(revision))
        {
            try { _cancel.Visibility = Visibility.Collapsed; }
            catch (Exception exception) { failures.Add(exception); }
        }
        if (CanPresent(revision))
        {
            try { _progress.Value = 0; }
            catch (Exception exception) { failures.Add(exception); }
        }
        if (CanPresent(revision))
        {
            try { _progress.Maximum = 1; }
            catch (Exception exception) { failures.Add(exception); }
        }
        if (CanPresent(revision))
        {
            try { _localization.SetRaw(_status, TextBlock.TextProperty, ""); }
            catch (Exception exception) { failures.Add(exception); }
        }
        if (failures.Count != 0) throw new AggregateException("Export presentation could not be cleared.", failures);
    }

    /// <summary>Stops native updates immediately, then drains all admitted writes and input cleanup.</summary>
    /// <returns>The same retirement task on repeated calls.</returns>
    /// <exception cref="InvalidOperationException">Shutdown starts outside the UI thread.</exception>
    public ValueTask DisposeAsync()
    {
        VerifyAccess();
        if (_shutdown is not null) return new ValueTask(_shutdown);
        var completion = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        _shutdown = completion.Task;
        lock (_gate)
        {
            _disposed = true;
            _pending = null;
        }
        _job.ProgressChanged -= OnProgressChanged;
        Exception? presentationFailure = null;
        try
        {
            _progress.Visibility = Visibility.Collapsed;
            _cancel.Visibility = Visibility.Collapsed;
            // Retire this formatter before its borrowed controller is released by the window.
            _localization.SetRaw(_status, TextBlock.TextProperty, _status.Text);
        }
        catch (Exception exception) { presentationFailure = exception; }
        _ = DrainAsync(_job.DisposeAsync(), presentationFailure, completion);
        return new ValueTask(_shutdown);
    }

    /// <summary>Applies the immutable terminal result on the caller's UI context after owned input retirement.</summary>
    /// <param name="execution">The admitted shared job.</param>
    /// <param name="plannedCount">The captured plan length, unchanged by browser filtering.</param>
    /// <param name="revision">The original native admission, retained even through callback reentry.</param>
    /// <param name="failures">This admission's native failures, independent of later presentations.</param>
    /// <returns>The original result and recorded native errors even when presentation was superseded.</returns>
    private async Task<ExportPresentationResult<TInput>> CompleteAsync(
        Task<OperationJobResult<TInput, bool>> execution, int plannedCount, long revision, List<Exception> failures)
    {
        var result = await execution;
        if (CanPresent(revision) && result.JobId == _displayJobId)
        {
            try { PresentTerminal(result, plannedCount, revision); }
            catch (Exception exception) { failures.Add(exception); }
        }
        return new ExportPresentationResult<TInput>(result, failures);
    }

    /// <summary>Applies the latest terminal counts while rejecting reentrant native updates between property writes.</summary>
    /// <param name="result">The fully retired operation.</param>
    /// <param name="plannedCount">The captured plan length.</param>
    /// <param name="revision">The native admission that still owns this result.</param>
    private void PresentTerminal(OperationJobResult<TInput, bool> result, int plannedCount, long revision)
    {
        _terminal = true;
        _progress.Visibility = Visibility.Collapsed;
        if (!CanPresent(revision)) return;
        _cancel.Visibility = Visibility.Collapsed;
        if (!CanPresent(revision)) return;
        var written = result.Results.Count(item => item.Result);
        var error = result.ExecutionFailure ?? result.CancellationFailure ?? result.CleanupFailure;
        if (error is not null && result.Outcome == OperationJobOutcome.Faulted)
            BindStatus("Operation.Export.Failed", written, plannedCount, error.Message);
        else if (result.Outcome == OperationJobOutcome.Canceled)
            BindStatus("Operation.Export.Canceled", written, plannedCount);
        else
            BindStatus("Operation.Export.Completed", written, plannedCount);
    }

    /// <summary>Coalesces worker updates without reading or retaining another generation's native control state.</summary>
    /// <param name="sender">The private shared job owner.</param>
    /// <param name="update">A constant-size immutable progress value.</param>
    private void OnProgressChanged(object? sender, OperationJobProgress<bool> update)
    {
        lock (_gate)
        {
            if (_disposed) return;
            _pending = update;
            if (_dispatchQueued) return;
            _dispatchQueued = true;
        }
        if (_dispatcher.TryEnqueue(FlushProgress)) return;
        lock (_gate)
        {
            _pending = null;
            _dispatchQueued = false;
        }
    }

    /// <summary>Checks the current admission and terminal state when the native queue actually executes.</summary>
    private void FlushProgress()
    {
        OperationJobProgress<bool>? update;
        lock (_gate)
        {
            update = _pending;
            _pending = null;
            _dispatchQueued = false;
            if (_disposed) return;
        }
        if (update is null || _terminal || update.JobId != _displayJobId) return;
        var revision = _admissionRevision;
        var failures = _presentationFailures;
        try
        {
            _progress.Value = update.ConfirmedCount;
            if (CanPresent(revision) && !_terminal)
                BindStatus("Operation.Export.Progress", update.ConfirmedCount, update.PlannedCount);
        }
        catch (Exception exception) { failures.Add(exception); }
    }

    /// <summary>Retains display values for immediate language changes without restarting processing.</summary>
    /// <param name="key">The shared export-status resource key.</param>
    /// <param name="arguments">Captured counts or original error text, never interpreted as resource identifiers.</param>
    private void BindStatus(string key, params object?[] arguments)
    {
        var language = _localization.Language;
        _localization.Bind(_status, TextBlock.TextProperty, catalog =>
            SharedStrings.Create(catalog.Culture, language.IsPseudoLocalized).Format(key, arguments));
    }

    /// <summary>Rejects a native update superseded by callback reentry or shutdown.</summary>
    /// <param name="revision">The native admission that requested the update.</param>
    /// <returns>Whether this admission still owns the retained controls.</returns>
    private bool CanPresent(long revision) => !_disposed && revision == _admissionRevision;

    /// <summary>Drains the shared owner even when detaching native presentation failed.</summary>
    /// <param name="retirement">The already-started shared shutdown.</param>
    /// <param name="presentationFailure">Any earlier native detachment failure.</param>
    /// <param name="completion">The shutdown marker published before native callbacks could reenter.</param>
    /// <returns>Completion after every borrowed input retires or reports a retained cleanup failure.</returns>
    private static async Task DrainAsync(ValueTask retirement, Exception? presentationFailure, TaskCompletionSource completion)
    {
        Exception? failure = presentationFailure;
        try { await retirement.ConfigureAwait(false); }
        catch (Exception exception) { failure = failure is null ? exception : new AggregateException(failure, exception); }
        if (failure is null) completion.TrySetResult();
        else completion.TrySetException(failure);
    }

    /// <summary>Rejects control access outside the native dispatch context.</summary>
    /// <exception cref="InvalidOperationException">The current thread does not own the supplied controls.</exception>
    private void VerifyAccess()
    {
        if (!_dispatcher.HasThreadAccess)
            throw new InvalidOperationException("Export presentation requires the owning UI thread.");
    }
}
