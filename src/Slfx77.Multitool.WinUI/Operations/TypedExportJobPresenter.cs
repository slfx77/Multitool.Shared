// SPDX-License-Identifier: 0BSD

using Microsoft.UI.Dispatching;
using Microsoft.UI.Xaml.Controls;
using Slfx77.Multitool.Core.Operations;
using Slfx77.Multitool.WinUI.Localization;

namespace Slfx77.Multitool.WinUI.Operations;

/// <summary>Presents a serialized export while retaining the adapter's unchanged per-item results.</summary>
/// <typeparam name="TInput">The application adapter's captured input and output plan type.</typeparam>
/// <typeparam name="TResult">The adapter's result, including any application-specific failure details.</typeparam>
/// <remarks>
///     Admission, cancellation and disposal belong to the window's UI thread. Processing uses the existing owned
///     sequential job; adapters still move blocking work off that thread. The native display implementation is also
///     available to application-owned parallel jobs without sharing this scheduler or transferring their ownership.
/// </remarks>
public sealed class ExportJobPresenter<TInput, TResult> : IAsyncDisposable
{
    private readonly DispatcherQueue _dispatcher;
    private readonly NativeExportJobStatus _display;
    private readonly object _gate = new();
    private readonly Func<TResult, bool> _isWritten;
    private readonly OwnedSequentialJob<TInput, TResult> _job;
    private long _admissionRevision;
    private long _countedJobId;
    private long? _displayJobId;
    private long? _displayRevision;
    private bool _disposed;
    private ExportProgressSummary? _latestProgress;
    private Task? _shutdown;
    private int _writtenCount;

    /// <summary>Borrows retained native controls and creates one independent shared job owner for this pane.</summary>
    /// <param name="handler">The borrowed executable writer; its result is retained without conversion.</param>
    /// <param name="progress">The existing determinate progress bar.</param>
    /// <param name="status">The existing wrapping status field.</param>
    /// <param name="cancel">The pane's existing cancel button; its handler calls <see cref="Cancel" />.</param>
    /// <param name="localization">The existing window display owner, retained through asynchronous disposal.</param>
    /// <param name="isWritten">A pure thread-safe classifier, called before coalescing and for default terminal counts.</param>
    /// <exception cref="ArgumentNullException">A required adapter or control is null.</exception>
    /// <exception cref="InvalidOperationException">Construction occurs outside the controls' UI thread.</exception>
    public ExportJobPresenter(IExecutableOperation<TInput, TResult> handler, ProgressBar progress,
        TextBlock status, Button cancel, LocalizationController localization, Func<TResult, bool> isWritten)
    {
        ArgumentNullException.ThrowIfNull(handler);
        ArgumentNullException.ThrowIfNull(progress);
        ArgumentNullException.ThrowIfNull(status);
        ArgumentNullException.ThrowIfNull(cancel);
        ArgumentNullException.ThrowIfNull(localization);
        ArgumentNullException.ThrowIfNull(isWritten);
        _isWritten = isWritten;
        _dispatcher = progress.DispatcherQueue;
        VerifyAccess();
        _display = new NativeExportJobStatus(progress, status, localization, cancel);
        _job = new OwnedSequentialJob<TInput, TResult>(handler);
        _job.ProgressChanged += OnProgressChanged;
    }

    /// <summary>True until all admitted work and its input cleanup have retired, including canceled replacements.</summary>
    public bool IsRunning => _job.IsRunning;

    /// <summary>Stops native updates immediately, then drains all admitted writes and input cleanup.</summary>
    /// <returns>The same retirement task on repeated calls.</returns>
    /// <exception cref="InvalidOperationException">Shutdown starts outside the UI thread.</exception>
    public ValueTask DisposeAsync()
    {
        VerifyAccess();
        if (_shutdown is not null)
        {
            return new ValueTask(_shutdown);
        }

        var completion = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        _shutdown = completion.Task;
        lock (_gate)
        {
            _disposed = true;
            _displayRevision = null;
            _latestProgress = null;
        }

        _job.ProgressChanged -= OnProgressChanged;
        Exception? presentationFailure = null;
        try
        {
            _display.Dispose();
        }
        catch (Exception error)
        {
            presentationFailure = error;
        }

        _ = DrainAsync(_job.DisposeAsync(), presentationFailure, completion);
        return new ValueTask(_shutdown);
    }

    /// <summary>Admits a captured export and presents only this pane's latest request.</summary>
    /// <param name="request">The existing immutable ordered plan and optional processing observers.</param>
    /// <param name="statusText">Optional workflow captions; null retains Shared's default export captions.</param>
    /// <param name="inputOwner">Optional exclusive input ownership transferred only after successful admission.</param>
    /// <param name="cancellationToken">Explicit job cancellation, independent of source navigation.</param>
    /// <returns>The unchanged portable terminal result and separately retained native presentation failures.</returns>
    /// <exception cref="ObjectDisposedException">Shutdown has started.</exception>
    /// <exception cref="InvalidOperationException">Admission occurs outside the UI thread.</exception>
    /// <remarks>Callers still inspect failures and retain any returned failed input owner for their cleanup policy.</remarks>
    public Task<ExportPresentationResult<TInput, TResult>> RunAsync(SequentialOperationRequest<TInput, TResult> request,
        ExportStatusText<TInput, TResult>? statusText = null, IAsyncDisposable? inputOwner = null,
        CancellationToken cancellationToken = default)
    {
        VerifyAccess();
        ObjectDisposedException.ThrowIf(_disposed, this);
        ArgumentNullException.ThrowIfNull(request);
        var previousRevision = _admissionRevision;
        var revision = checked(previousRevision + 1);
        _admissionRevision = revision;
        Task<OperationJobResult<TInput, TResult>> execution;
        try
        {
            execution = _job.RunAsync(request, inputOwner, cancellationToken);
        }
        catch
        {
            if (_admissionRevision == revision)
            {
                _admissionRevision = previousRevision;
            }

            throw;
        }

        List<Exception> failures = [];
        long? nativeRevision = null;
        if (CanPresent(revision))
        {
            lock (_gate)
            {
                _displayJobId = _job.CurrentJobId;
                _displayRevision = null;
            }

            try
            {
                nativeRevision = _display.Begin(request.Items.Count, failures.Add,
                    statusText?.Preparing, statusText?.Progress,
                    statusText is null ? null : statusText.CreateRenderer);
                if (CanPresent(revision))
                {
                    ExportProgressSummary? initial;
                    lock (_gate)
                    {
                        _displayRevision = nativeRevision;
                        initial = _countedJobId == _displayJobId ? _latestProgress : null;
                    }

                    if (initial is not null)
                    {
                        _display.Report(nativeRevision.Value, initial.ConfirmedCount, initial.WrittenCount);
                    }
                }
            }
            catch (Exception error)
            {
                // Admission has already transferred ownership; always observe execution and retirement.
                failures.Add(error);
            }
        }

        return CompleteAsync(execution, request.Items.Count, revision, nativeRevision, statusText, failures);
    }

    /// <summary>Requests cancellation without hiding progress or releasing inputs before retirement.</summary>
    /// <exception cref="InvalidOperationException">The request occurs outside the UI thread.</exception>
    public void Cancel()
    {
        VerifyAccess();
        if (!_disposed)
        {
            _job.Cancel();
        }
    }

    /// <summary>Invalidates borrowed display updates without canceling or retiring processing.</summary>
    /// <remarks>Navigation is independent of cancellation. Cleared jobs still return their original results and owners.</remarks>
    /// <exception cref="InvalidOperationException">The call occurs outside the UI thread.</exception>
    /// <exception cref="OverflowException">The presentation revision is exhausted.</exception>
    /// <exception cref="AggregateException">A native display clear failed; invalidation remains effective.</exception>
    public void ClearPresentation()
    {
        VerifyAccess();
        if (_disposed)
        {
            return;
        }

        _admissionRevision = checked(_admissionRevision + 1);
        lock (_gate)
        {
            _displayRevision = null;
            _displayJobId = null;
        }

        _display.Clear();
    }

    /// <summary>Publishes immutable terminal accounting after the existing owner completes input retirement.</summary>
    /// <param name="execution">The already-admitted job and cleanup.</param>
    /// <param name="plannedCount">The original captured plan length.</param>
    /// <param name="revision">The adapter's admission identity, including setup reentry.</param>
    /// <param name="nativeRevision">The corresponding native display, if this admission reached it.</param>
    /// <param name="statusText">The original optional caption factories.</param>
    /// <param name="failures">This admission's independent native failure collector.</param>
    /// <returns>The unchanged operation result even when native display was cleared or replaced.</returns>
    private async Task<ExportPresentationResult<TInput, TResult>> CompleteAsync(
        Task<OperationJobResult<TInput, TResult>> execution, int plannedCount, long revision, long? nativeRevision,
        ExportStatusText<TInput, TResult>? statusText, List<Exception> failures)
    {
        var result = await execution;
        if (CanPresent(revision) && nativeRevision is { } display && result.JobId == _displayJobId)
        {
            try
            {
                // Native completion fences progress before invoking either existing terminal policy.
                // Custom captions retain their policy without invoking the default result classifier.
                var error = result.ExecutionFailure ?? result.CancellationFailure ?? result.CleanupFailure;
                _display.Complete(display, result.Results.Count, 0, result.Outcome, error?.Message,
                    statusText is null ? null : () => statusText.Terminal(result, plannedCount),
                    statusText is null ? () => result.Results.Count(item => _isWritten(item.Result)) : null);
            }
            catch (Exception error)
            {
                failures.Add(error);
            }
        }

        return new ExportPresentationResult<TInput, TResult>(result, failures);
    }

    /// <summary>Retains typed accounting while delegating all native dispatch and coalescing to the common display.</summary>
    /// <param name="sender">The original job owner.</param>
    /// <param name="update">The confirmed result or initial execution update.</param>
    private void OnProgressChanged(object? sender, OperationJobProgress<TResult> update)
    {
        lock (_gate)
        {
            if (_disposed || update.JobId < _countedJobId)
            {
                return;
            }
        }

        var written = update.HasResult && _isWritten(update.Result!);
        long? displayRevision;
        ExportProgressSummary summary;
        lock (_gate)
        {
            if (_disposed || update.JobId < _countedJobId)
            {
                return;
            }

            if (update.JobId != _countedJobId)
            {
                _countedJobId = update.JobId;
                _writtenCount = 0;
            }

            if (written)
            {
                _writtenCount++;
            }

            summary = new ExportProgressSummary(update.PlannedCount, update.ConfirmedCount, _writtenCount);
            _latestProgress = summary;
            displayRevision = update.JobId == _displayJobId ? _displayRevision : null;
        }

        if (displayRevision is { } display)
        {
            _display.Report(display, summary.ConfirmedCount, summary.WrittenCount);
        }
    }

    /// <summary>Rejects adapter setup or completion superseded by callback reentry or shutdown.</summary>
    /// <param name="revision">The originating adapter admission.</param>
    /// <returns>Whether this adapter admission still owns native presentation.</returns>
    private bool CanPresent(long revision)
    {
        return !_disposed && revision == _admissionRevision;
    }

    /// <summary>Drains the existing job owner even when native detachment failed.</summary>
    /// <param name="retirement">The already-started owned-job shutdown.</param>
    /// <param name="presentationFailure">Any earlier native detach failure.</param>
    /// <param name="completion">The shutdown marker published before callback reentry.</param>
    /// <returns>Completion after job drainage and failure publication.</returns>
    private static async Task DrainAsync(ValueTask retirement, Exception? presentationFailure,
        TaskCompletionSource completion)
    {
        var failure = presentationFailure;
        try
        {
            await retirement.ConfigureAwait(false);
        }
        catch (Exception error)
        {
            failure = failure is null ? error : new AggregateException(failure, error);
        }

        if (failure is null)
        {
            completion.TrySetResult();
        }
        else
        {
            completion.TrySetException(failure);
        }
    }

    /// <summary>Rejects admission and ownership mutations outside the controls' native context.</summary>
    private void VerifyAccess()
    {
        if (!_dispatcher.HasThreadAccess)
        {
            throw new InvalidOperationException("Export presentation requires the owning UI thread.");
        }
    }
}
