// SPDX-License-Identifier: 0BSD

using Slfx77.Multitool.Core.Documents;
using Slfx77.Multitool.Core.Operations;

namespace Slfx77.Multitool.WinUI.Operations;

/// <summary>Uses the existing native job presenter for exports that retain expected per-item failures and continue.</summary>
public static class RecoverableExportStatus
{
    /// <summary>Retains presentation-only policies without creating another job, source or localization owner.</summary>
    /// <typeparam name="TInput">The captured input occurrence.</typeparam>
    /// <typeparam name="TResult">The original handler's successful result.</typeparam>
    /// <param name="isWritten">Classifies successful results for terminal accounting.</param>
    /// <param name="inputName">Returns the original source-relative identity shown beside a failure.</param>
    /// <returns>Shared preparing/progress captions and retained per-item terminal diagnostics.</returns>
    public static ExportStatusText<TInput, OperationAttempt<TResult>> Create<TInput, TResult>(
        Func<TResult, bool> isWritten, Func<TInput, string> inputName)
    {
        ArgumentNullException.ThrowIfNull(isWritten);
        ArgumentNullException.ThrowIfNull(inputName);
        return new ExportStatusText<TInput, OperationAttempt<TResult>>(
            count => DocumentText.Resource("Operation.Export.Preparing", count),
            progress => DocumentText.Resource("Operation.Export.Progress", progress.ConfirmedCount,
                progress.PlannedCount),
            (result, count) => OperationAttemptText.Terminal(result, count, isWritten, inputName))
        {
            UseSharedCatalog = true
        };
    }
}
