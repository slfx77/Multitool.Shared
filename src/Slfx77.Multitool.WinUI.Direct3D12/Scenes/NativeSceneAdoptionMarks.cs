// SPDX-License-Identifier: 0BSD

namespace Slfx77.Multitool.WinUI.Direct3D12.Scenes;

/// <summary>The Stopwatch timestamps one scene adoption passes on its way to the first presented frame.</summary>
/// <param name="requested">The host's request, which a presenter takes before its own admission work.</param>
/// <param name="viewRequested">The view's request, when the view registered the scene request.</param>
/// <remarks>Written and read only on the view's UI thread. A zero mark was not reached on this adoption's path.</remarks>
internal sealed class NativeSceneAdoptionMarks(long requested, long viewRequested)
{
    /// <summary>Gets the host's request.</summary>
    internal long Requested => requested;

    /// <summary>Gets the view's request.</summary>
    internal long ViewRequested => viewRequested;

    /// <summary>Gets or sets the start of CPU preparation, after earlier work drained.</summary>
    internal long PreparationStarted { get; set; }

    /// <summary>Gets or sets the end of CPU preparation, back on the UI thread.</summary>
    internal long Prepared { get; set; }

    /// <summary>Gets or sets the start of a presenter's commit; a direct replacement has none.</summary>
    internal long CommitStarted { get; set; }

    /// <summary>Gets or sets the creation and mounting of the native viewport, after the previous scene retired.</summary>
    internal long Mounted { get; set; }

    /// <summary>Turns the marks into consecutive phases.</summary>
    /// <param name="requestIdentity">The view's request identity.</param>
    /// <param name="ordinal">The 1-based order of this completed adoption in its view.</param>
    /// <param name="resourcesStarted">The start of renderer initialization on the device.</param>
    /// <param name="resourcesCompleted">The end of renderer initialization on the device.</param>
    /// <param name="presented">The first present.</param>
    /// <param name="millisecondsPerTick">Stopwatch tick length in milliseconds.</param>
    /// <returns>The adoption's phases, which add up to its total.</returns>
    /// <remarks>
    ///     Each mark is raised to the one before it, so a mark this path did not reach yields an empty phase and the
    ///     phases stay non-negative and contiguous.
    /// </remarks>
    internal NativeSceneAdoptionTiming ToTiming(long requestIdentity, long ordinal, long resourcesStarted,
        long resourcesCompleted, long presented, double millisecondsPerTick)
    {
        long[] marks =
        [
            Requested, ViewRequested, PreparationStarted, Prepared, CommitStarted, Mounted, resourcesStarted,
            resourcesCompleted, presented
        ];
        for (var index = 1; index < marks.Length; index++)
        {
            marks[index] = Math.Max(marks[index], marks[index - 1]);
        }

        return new NativeSceneAdoptionTiming(requestIdentity, ordinal, marks[0], marks[8],
            (marks[1] - marks[0]) * millisecondsPerTick,
            (marks[2] - marks[1] + marks[5] - marks[4]) * millisecondsPerTick,
            (marks[3] - marks[2]) * millisecondsPerTick,
            (marks[4] - marks[3]) * millisecondsPerTick,
            (marks[6] - marks[5]) * millisecondsPerTick,
            (marks[7] - marks[6]) * millisecondsPerTick,
            (marks[8] - marks[7]) * millisecondsPerTick);
    }
}
