namespace Slfx77.Multitool.Core.Lifetime;

/// <summary>Retains one nonempty recording's resources and its explicit retirement classification.</summary>
/// <remarks>
///     Only SubmissionResourceRetirement mutates this owner, on its creating thread. Dependency
///     stages apply within this batch; separate batches are independently releasable.
/// </remarks>
internal sealed class SubmissionResourceBatch
{
    /// <summary>Gets the retryable owner of all release actions still retained by this batch.</summary>
    internal RetiredResourceDisposal Resources { get; } = new();

    /// <summary>Gets or sets the batch's explicit submission or retirement classification.</summary>
    internal SubmissionResourceState State { get; set; } = SubmissionResourceState.Recording;

    /// <summary>Gets or sets the successful queue signal covering a fenced batch.</summary>
    internal ulong Fence { get; set; }

    /// <summary>Gets the original registration count retained conservatively until the whole batch drains.</summary>
    internal int RegistrationCount { get; private set; }

    /// <summary>Transfers one validated resource after the enclosing bounded owner has admitted its capacity.</summary>
    /// <param name="resource">Non-null resource whose release must support retry after failure.</param>
    /// <param name="label">Non-null diagnostic ownership label.</param>
    /// <param name="stage">Nonnegative dependency stage within this batch.</param>
    /// <remarks>The registration count changes only after the retryable disposal owner accepts the resource.</remarks>
    internal void Retain(IDisposable resource, string label, int stage)
    {
        Resources.Add(resource, label, stage);
        RegistrationCount++;
    }
}
