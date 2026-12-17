// SPDX-License-Identifier: 0BSD

using Slfx77.Multitool.Core.Lifetime;

namespace Slfx77.Multitool.Core.Tests.Lifetime;

/// <summary>Detects accidental use of participant-defined equality during reference-based enlistment.</summary>
internal sealed class SubmissionHostileEqualityParticipant : ISubmissionParticipant
{
    /// <summary>Gets the outcomes delivered to this exact participant instance.</summary>
    internal List<SubmissionOutcome> Outcomes { get; } = [];

    /// <summary>Records one delivered outcome without performing external work.</summary>
    /// <param name="outcome">The classification supplied by the recording owner.</param>
    public void OnSubmissionOutcome(SubmissionOutcome outcome)
    {
        Outcomes.Add(outcome);
    }

    /// <summary>Fails if enlistment calls user-defined equality instead of comparing references.</summary>
    /// <param name="obj">The object that an incorrect equality implementation would compare.</param>
    /// <returns>No result; reference-based registration must never call this method.</returns>
    /// <exception cref="InvalidOperationException">This participant does not permit value equality.</exception>
    public override bool Equals(object? obj)
    {
        throw new InvalidOperationException("Participant equality must not run during enlistment.");
    }

    /// <summary>Fails if enlistment calls a participant-defined hash instead of using reference identity.</summary>
    /// <returns>No result; reference-based registration must never call this method.</returns>
    /// <exception cref="InvalidOperationException">This participant does not permit user-defined hashing.</exception>
    public override int GetHashCode()
    {
        throw new InvalidOperationException("Participant hashing must not run during enlistment.");
    }
}
