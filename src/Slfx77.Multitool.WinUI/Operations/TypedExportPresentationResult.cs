// SPDX-License-Identifier: 0BSD

using System.Runtime.ExceptionServices;
using Slfx77.Multitool.Core.Operations;

namespace Slfx77.Multitool.WinUI.Operations;

/// <summary>Retains an admitted export's portable outcome even if native progress or terminal presentation fails.</summary>
/// <typeparam name="TInput">The application adapter's captured input and output plan.</typeparam>
/// <typeparam name="TResult">The unchanged per-item result, including application-specific failure details.</typeparam>
/// <remarks>
///     Input ownership follows <see cref="Operation" />. Native display errors do not change confirmed writes or hide
///     a returned failed input owner.
/// </remarks>
public sealed class ExportPresentationResult<TInput, TResult>
{
    /// <summary>Freezes native display failures without replacing the original shared terminal result.</summary>
    /// <param name="operation">The original result after complete processing and input retirement.</param>
    /// <param name="presentationFailures">Native errors observed while this admission owned the display.</param>
    internal ExportPresentationResult(OperationJobResult<TInput, TResult> operation,
        IReadOnlyList<Exception> presentationFailures)
    {
        Operation = operation;
        PresentationFailures = Array.AsReadOnly(presentationFailures.ToArray());
    }

    /// <summary>The original shared terminal result, including ownership returned after any failed release.</summary>
    public OperationJobResult<TInput, TResult> Operation { get; }

    /// <summary>Native display failures in observation order, separate from processing or input retirement.</summary>
    public IReadOnlyList<Exception> PresentationFailures { get; }

    /// <summary>Reports failures that cannot be left solely in the workflow's terminal status.</summary>
    /// <param name="isExpectedExecutionFailure">
    ///     Optional application policy for execution errors already displayed by the
    ///     presenter.
    /// </param>
    /// <remarks>
    ///     Expected execution errors are suppressed only when presentation, cancellation and input cleanup
    ///     succeeded. A missing predicate reports every execution fault. Cooperative cancellation is not
    ///     an execution fault. This method neither changes results nor retries a returned failed input owner;
    ///     callers retain responsibility for <see cref="Operation" /> and its ownership information.
    /// </remarks>
    /// <exception cref="AggregateException">Several original failures require reporting.</exception>
    /// <exception cref="Exception">A single original failure is rethrown with its existing stack.</exception>
    public void ThrowIfUnreportedFailure(Func<Exception, bool>? isExpectedExecutionFailure = null)
    {
        List<Exception> failures = [.. PresentationFailures, .. Operation.PresentationFailures];
        if (Operation.CancellationFailure is { } cancellationFailure)
        {
            failures.Add(cancellationFailure);
        }

        if (Operation.CleanupFailure is { } cleanupFailure)
        {
            failures.Add(cleanupFailure);
        }

        if (Operation.ExecutionFailure is { } executionFailure && Operation.Outcome == OperationJobOutcome.Faulted &&
            (failures.Count != 0 || isExpectedExecutionFailure?.Invoke(executionFailure) != true))
        {
            failures.Add(executionFailure);
        }

        if (failures.Count == 1)
        {
            ExceptionDispatchInfo.Capture(failures[0]).Throw();
        }

        if (failures.Count > 1)
        {
            throw new AggregateException("Export failed.", failures);
        }
    }
}
