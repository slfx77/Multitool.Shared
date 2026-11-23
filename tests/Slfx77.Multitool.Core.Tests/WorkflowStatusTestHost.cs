// SPDX-License-Identifier: 0BSD

using Slfx77.Multitool.Core.Workflows;

namespace Slfx77.Multitool.Core.Tests;

/// <summary>Executes the production controller through a deterministic serialized queue without native controls or sleeps.</summary>
internal sealed class WorkflowStatusTestHost
{
    private static readonly string[] PaneIds = ["Models", "Audio", "Textures", "Archive"];
    private readonly Queue<Action> _queue = new();

    /// <summary>Creates the actual status controller with observable display calls and explicit queue admission.</summary>
    internal WorkflowStatusTestHost()
    {
        Controller = new WorkflowStatusController(PaneIds, _queue.Enqueue, Published.Add, () => Closing);
    }

    /// <summary>Gets the production controller under test.</summary>
    internal WorkflowStatusController Controller { get; }

    /// <summary>Gets the display callback values in their actual execution order.</summary>
    internal List<WorkflowStatusMessage?> Published { get; } = new();

    /// <summary>Gets or sets the existing host lifetime state observed only when queued work executes.</summary>
    internal bool Closing { get; set; }

    /// <summary>Gets the most recent display value, or null before the first publication.</summary>
    internal WorkflowStatusMessage? Last => Published.Count == 0 ? null : Published[^1];

    /// <summary>Runs all queued commands with a finite guard against unintended recursive scheduling.</summary>
    /// <exception cref="InvalidOperationException">A test unexpectedly schedules more than 1,000 callbacks.</exception>
    internal void Drain()
    {
        var count = 0;
        while (_queue.TryDequeue(out var action))
        {
            if (++count > 1000)
            {
                throw new InvalidOperationException("The status test did not reach a settled queue.");
            }

            action();
        }
    }
}
