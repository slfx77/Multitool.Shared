// SPDX-License-Identifier: 0BSD

using Slfx77.Multitool.Core.Documents;

namespace Slfx77.Multitool.Core.Operations;

/// <summary>Builds retained localized export accounting with every recoverable item's identity and failure.</summary>
public static class OperationAttemptText
{
    /// <summary>Reports confirmed writes, cancellation or a terminal fault, followed by individual failures in source order.</summary>
    /// <typeparam name="TInput">The captured input occurrence.</typeparam>
    /// <typeparam name="TResult">The original handler's unchanged result.</typeparam>
    /// <param name="result">The retired shared job, including confirmed attempts and ownership failures.</param>
    /// <param name="plannedCount">The original captured plan size.</param>
    /// <param name="isWritten">Classifies successful returns without interpreting failed attempts as writes.</param>
    /// <param name="inputName">Returns a source-relative display identity without reopening the source.</param>
    /// <returns>Immutable display text that can be resolved again after a language change.</returns>
    /// <remarks>
    ///     Runs once after retirement. Work is O(items + diagnostic characters); retained text is O(diagnostic characters).
    ///     Source names and exception messages remain raw data. This does not discard failures or change job outcomes.
    /// </remarks>
    public static DocumentText Terminal<TInput, TResult>(OperationJobResult<TInput, OperationAttempt<TResult>> result,
        int plannedCount, Func<TResult, bool> isWritten, Func<TInput, string> inputName)
    {
        ArgumentNullException.ThrowIfNull(result);
        ArgumentNullException.ThrowIfNull(isWritten);
        ArgumentNullException.ThrowIfNull(inputName);
        var written = 0;
        List<string> failures = [];
        foreach (var item in result.Results)
        {
            if (item.Result.Failure is { } failure)
            {
                failures.Add(inputName(item.Input) + ": " + failure.Message);
            }
            else if (isWritten(item.Result.Value!))
            {
                written++;
            }
        }

        var error = result.ExecutionFailure ?? result.CancellationFailure ?? result.CleanupFailure;
        var summary = error is not null && result.Outcome == OperationJobOutcome.Faulted
            ? DocumentText.Resource("Operation.Export.Failed", written, plannedCount, error.Message)
            : DocumentText.Resource(result.Outcome == OperationJobOutcome.Canceled
                ? "Operation.Export.Canceled"
                : "Operation.Export.Completed", written, plannedCount);
        return failures.Count == 0
            ? summary
            : DocumentText.Resource("Operation.Export.ItemFailures",
                summary, failures.Count, string.Join(Environment.NewLine, failures));
    }
}
