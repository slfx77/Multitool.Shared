// SPDX-License-Identifier: 0BSD

namespace Slfx77.Multitool.Core.Workflows;

/// <summary>Supplies application wording for retained-action admission and cleanup failures.</summary>
/// <param name="NoAction">The message when a failure receiver is requested without an admitted action.</param>
/// <param name="Drained">The message when a captured failure receiver is invoked after its action drains.</param>
/// <param name="InputPreparation">The aggregate message for several projected prerequisite failures.</param>
/// <param name="ActionAndCleanup">The aggregate message when the action and its source release both fail.</param>
/// <param name="CleanupReporting">The aggregate message when reporting a source-release failure also fails.</param>
/// <param name="InputRetirementRetry">
///     The aggregate message retaining an original input failure and its failed cleanup
///     retry.
/// </param>
/// <param name="Retirement">The aggregate message for a failed explicit retirement attempt.</param>
public sealed record RetainedWorkflowOperationMessages(
    string NoAction,
    string Drained,
    string InputPreparation,
    string ActionAndCleanup,
    string CleanupReporting,
    string InputRetirementRetry,
    string Retirement);
