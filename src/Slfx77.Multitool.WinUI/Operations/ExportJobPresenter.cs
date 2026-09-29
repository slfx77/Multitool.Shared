// SPDX-License-Identifier: 0BSD

using Microsoft.UI.Xaml.Controls;
using Slfx77.Multitool.Core.Operations;
using Slfx77.Multitool.WinUI.Localization;

namespace Slfx77.Multitool.WinUI.Operations;

/// <summary>
///     Presents a serialized export whose item adapter returns true for a written output and false for a skipped
///     item.
/// </summary>
/// <typeparam name="TInput">The application adapter's captured input and output plan.</typeparam>
/// <remarks>
///     This compatibility facade delegates all admission, cancellation, coalesced native progress, localization
///     and retirement to the typed presenter. Controls remain borrowed and navigation does not cancel exports.
/// </remarks>
public sealed class ExportJobPresenter<TInput> : IAsyncDisposable
{
    private readonly ExportJobPresenter<TInput, bool> _presenter;

    /// <summary>Borrows retained native controls and creates one independent shared job owner for this pane.</summary>
    /// <param name="handler">The borrowed executable writer; false means a known skipped or failed item.</param>
    /// <param name="progress">The existing determinate progress bar.</param>
    /// <param name="status">The existing wrapping status field.</param>
    /// <param name="cancel">The pane's existing cancel button; its click handler calls <see cref="Cancel" />.</param>
    /// <param name="localization">The existing window display owner, retained through asynchronous disposal.</param>
    /// <exception cref="ArgumentNullException">A required adapter or control is null.</exception>
    /// <exception cref="InvalidOperationException">Construction occurs outside the controls' UI thread.</exception>
    public ExportJobPresenter(IExecutableOperation<TInput, bool> handler, ProgressBar progress,
        TextBlock status, Button cancel, LocalizationController localization)
    {
        _presenter = new ExportJobPresenter<TInput, bool>(handler, progress, status, cancel, localization,
            static result => result);
    }

    /// <summary>True until all admitted work and its input cleanup have retired, including canceled replacements.</summary>
    public bool IsRunning => _presenter.IsRunning;

    /// <summary>Stops native updates immediately, then drains all admitted writes and input cleanup.</summary>
    /// <returns>The same retirement task on repeated calls.</returns>
    /// <exception cref="InvalidOperationException">Shutdown starts outside the UI thread.</exception>
    public ValueTask DisposeAsync()
    {
        return _presenter.DisposeAsync();
    }

    /// <summary>Admits a captured export and presents only this pane's latest request.</summary>
    /// <param name="request">The existing immutable ordered plan and optional processing observers.</param>
    /// <param name="inputOwner">Optional exclusive input ownership transferred only after successful admission.</param>
    /// <param name="cancellationToken">Explicit job cancellation, independent of preview or source navigation.</param>
    /// <returns>
    ///     The unchanged portable terminal result plus any native presentation failures; admitted ownership is always
    ///     observable.
    /// </returns>
    /// <exception cref="ObjectDisposedException">Shutdown has started.</exception>
    /// <exception cref="InvalidOperationException">Admission occurs outside the UI thread.</exception>
    /// <remarks>
    ///     Callers must inspect failures in the returned result. A newer job or disposal suppresses only stale
    ///     presentation.
    /// </remarks>
    public Task<ExportPresentationResult<TInput>> RunAsync(SequentialOperationRequest<TInput, bool> request,
        IAsyncDisposable? inputOwner = null, CancellationToken cancellationToken = default)
    {
        return WrapAsync(_presenter.RunAsync(request, inputOwner: inputOwner, cancellationToken: cancellationToken));
    }

    /// <summary>Requests cancellation without hiding progress or releasing inputs before retirement.</summary>
    /// <exception cref="InvalidOperationException">The request occurs outside the UI thread.</exception>
    public void Cancel()
    {
        _presenter.Cancel();
    }

    /// <summary>Clears borrowed export controls and invalidates old display updates without canceling processing.</summary>
    /// <remarks>
    ///     Later or reentrant admissions own presentation normally. Native failures do not prevent attempts to clear
    ///     other controls.
    /// </remarks>
    /// <exception cref="InvalidOperationException">The call occurs outside the controls' UI thread.</exception>
    /// <exception cref="OverflowException">The presentation revision is exhausted before any state changes.</exception>
    /// <exception cref="AggregateException">At least one native clear operation failed; original failures are retained.</exception>
    public void ClearPresentation()
    {
        _presenter.ClearPresentation();
    }

    /// <summary>Adapts only the result facade after synchronous admission has already transferred ownership.</summary>
    /// <param name="execution">The original typed admission, including native presentation and input retirement.</param>
    /// <returns>A compatibility result with the same operation and failures.</returns>
    private static async Task<ExportPresentationResult<TInput>> WrapAsync(
        Task<ExportPresentationResult<TInput, bool>> execution)
    {
        return new ExportPresentationResult<TInput>(await execution.ConfigureAwait(false));
    }
}
