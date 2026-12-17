// SPDX-License-Identifier: 0BSD

using Slfx77.Multitool.Core.Lifetime;

namespace Slfx77.Multitool.Core.Tests.Lifetime;

/// <summary>Records each delivered submission outcome before applying optional failure or reentry behavior.</summary>
internal sealed class SubmissionTestParticipant : ISubmissionParticipant
{
    private readonly Action<SubmissionOutcome>? _notification;

    /// <summary>Creates an independently observable participant with optional notification behavior.</summary>
    /// <param name="notification">Receives each outcome and may throw after delivery has been recorded.</param>
    internal SubmissionTestParticipant(Action<SubmissionOutcome>? notification = null)
    {
        _notification = notification;
    }

    /// <summary>Gets every delivered outcome, including notifications whose callback subsequently failed.</summary>
    internal List<SubmissionOutcome> Outcomes { get; } = [];

    /// <summary>Records delivery and invokes the optional callback without swallowing its failure.</summary>
    /// <param name="outcome">The classification supplied by the recording owner.</param>
    public void OnSubmissionOutcome(SubmissionOutcome outcome)
    {
        Outcomes.Add(outcome);
        _notification?.Invoke(outcome);
    }
}
