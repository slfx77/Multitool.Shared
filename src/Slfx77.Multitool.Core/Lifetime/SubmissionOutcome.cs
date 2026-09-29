namespace Slfx77.Multitool.Core.Lifetime;

/// <summary>Classifies command submission independently of execution completion and resource retirement.</summary>
public enum SubmissionOutcome
{
    /// <summary>
    ///     Execution was accepted; subsequent ordered work may use its published state, but completion is not
    ///     established.
    /// </summary>
    Submitted,

    /// <summary>The recording was never submitted and its provisional state must not be published.</summary>
    DefinitelyAbandoned,

    /// <summary>Submission might have occurred; provisional state requires conservative handling without inferring completion.</summary>
    SubmissionUncertain
}
