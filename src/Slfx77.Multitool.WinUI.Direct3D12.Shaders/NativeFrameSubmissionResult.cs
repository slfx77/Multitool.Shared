// SPDX-License-Identifier: 0BSD

using Slfx77.Multitool.Core.Lifetime;

namespace Slfx77.Multitool.WinUI.Direct3D12.Shaders;

/// <summary>Separates native submission facts from independent notification and retired-release failures.</summary>
/// <param name="Outcome">Whether execution was accepted, definitely absent, or uncertain.</param>
/// <param name="FenceValue">Successful signal covering this submission, or zero when no signal was established.</param>
/// <param name="SubmissionFailure">Original native or pre-execution admission failure.</param>
/// <param name="NotificationFailure">Independent participant errors after every participant was notified once.</param>
/// <param name="CleanupFailure">Failed abandoned-resource cleanup, still owned for retry.</param>
/// <remarks>Notification or cleanup errors never change whether native execution occurred.</remarks>
public readonly record struct NativeFrameSubmissionResult(
    SubmissionOutcome Outcome,
    ulong FenceValue,
    Exception? SubmissionFailure,
    Exception? NotificationFailure,
    Exception? CleanupFailure)
{
    /// <summary>Gets whether execution and its completion signal succeeded, independently of callbacks.</summary>
    public bool Succeeded => Outcome == SubmissionOutcome.Submitted && FenceValue != 0 && SubmissionFailure is null;

    /// <summary>Gets whether releasing resources requires GPU retirement rather than only definite abandonment.</summary>
    public bool CommandListMayHaveReachedQueue => Outcome != SubmissionOutcome.DefinitelyAbandoned;
}
