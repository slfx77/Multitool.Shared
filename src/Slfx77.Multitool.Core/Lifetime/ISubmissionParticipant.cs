namespace Slfx77.Multitool.Core.Lifetime;

/// <summary>Receives the final submission classification for one recording without owning resource retirement.</summary>
/// <remarks>
///     A participant is invoked once per recording, outside recording and on the retirement owner's
///     creating thread. It must not mutate that owner from the callback. Successful submission is not a fence
///     completion proof. Resource ownership must be registered separately with the retirement owner.
/// </remarks>
public interface ISubmissionParticipant
{
    /// <summary>Publishes or invalidates provisional state according to the recording's submission outcome.</summary>
    /// <param name="outcome">Final classification; no later callback revises it for this recording.</param>
    /// <remarks>
    ///     Exceptions do not prevent independent participants from receiving their outcomes. A failed
    ///     callback is detached and is never retried automatically; the participant must preserve its own invariants.
    /// </remarks>
    void OnSubmissionOutcome(SubmissionOutcome outcome);
}
