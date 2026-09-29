// SPDX-License-Identifier: 0BSD

using Slfx77.Multitool.Core.Operations;

namespace Slfx77.Multitool.WinUI.Operations;

/// <summary>Retains an admitted boolean export's portable outcome even if native presentation fails.</summary>
/// <typeparam name="TInput">The application adapter's captured input and output plan.</typeparam>
/// <remarks>
///     Input ownership follows <see cref="Operation" />. Failure reporting delegates to the typed result without
///     changing accounting.
/// </remarks>
public sealed class ExportPresentationResult<TInput>
{
    private readonly ExportPresentationResult<TInput, bool> _result;

    /// <summary>Retains the typed result without copying or replacing its operation and frozen failures.</summary>
    /// <param name="result">The original typed result after processing, native presentation and input retirement.</param>
    internal ExportPresentationResult(ExportPresentationResult<TInput, bool> result)
    {
        _result = result;
    }

    /// <summary>The original shared terminal result, including ownership returned after any failed release.</summary>
    public OperationJobResult<TInput, bool> Operation => _result.Operation;

    /// <summary>Native display failures in observation order, separate from processing or input retirement.</summary>
    public IReadOnlyList<Exception> PresentationFailures => _result.PresentationFailures;

    /// <summary>Reports failures that cannot be left solely in the workflow's terminal status.</summary>
    /// <param name="isExpectedExecutionFailure">
    ///     Optional application policy for execution errors already displayed by the
    ///     presenter.
    /// </param>
    /// <remarks>
    ///     Expected execution errors are suppressed only when presentation, cancellation and input cleanup
    ///     succeeded. Cooperative cancellation is not an execution fault. Callers retain responsibility for
    ///     the operation's failed input owner; this method never retries it.
    /// </remarks>
    /// <exception cref="AggregateException">Several original failures require reporting.</exception>
    /// <exception cref="Exception">A single original failure is rethrown with its existing stack.</exception>
    public void ThrowIfUnreportedFailure(Func<Exception, bool>? isExpectedExecutionFailure = null)
    {
        _result.ThrowIfUnreportedFailure(isExpectedExecutionFailure);
    }
}
