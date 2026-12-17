// SPDX-License-Identifier: 0BSD

namespace Slfx77.Multitool.Core.Workflows;

/// <summary>Retains one registered pane's last message together with its borrowed validity authority.</summary>
internal sealed class WorkflowStatusEntry
{
    /// <summary>Stores the accepted message and its originating reporter without taking source ownership.</summary>
    /// <param name="message">The immutable display message.</param>
    /// <param name="reporter">Its captured validity authority.</param>
    internal WorkflowStatusEntry(WorkflowStatusMessage message, WorkflowStatusReporter reporter)
    {
        Message = message;
        Reporter = reporter;
    }

    /// <summary>Gets the retained display message.</summary>
    internal WorkflowStatusMessage Message { get; }

    /// <summary>Gets the reporter used to reject expired messages when their pane is revisited.</summary>
    internal WorkflowStatusReporter Reporter { get; }
}
