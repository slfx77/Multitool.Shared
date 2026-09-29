// SPDX-License-Identifier: 0BSD
using Slfx77.Multitool.Core.Lifetime;

namespace Slfx77.Multitool.ControlGallery.Rendering;

/// <summary>Records actual native submission notifications before an optional probe callback runs.</summary>
/// <param name="observe">Optional synchronous observation or intentional failure used by the native probe.</param>
internal sealed class Direct3D12SubmissionProbeParticipant(Action<SubmissionOutcome>? observe = null) : ISubmissionParticipant
{
    /// <summary>Gets how many notifications reached this exact participant instance.</summary>
    internal int NotificationCount { get; private set; }

    /// <summary>Gets the most recently delivered outcome, or null before notification.</summary>
    internal SubmissionOutcome? LastOutcome { get; private set; }

    /// <summary>Records the outcome before invoking the probe's optional observation.</summary>
    /// <param name="outcome">Actual outcome delivered by the shared native submission owner.</param>
    /// <remarks>Intentional observation failures propagate to the production containment boundary;
    /// counters remain available so the probe can verify exactly-once delivery independently.</remarks>
    public void OnSubmissionOutcome(SubmissionOutcome outcome)
    {
        NotificationCount++;
        LastOutcome = outcome;
        observe?.Invoke(outcome);
    }
}
