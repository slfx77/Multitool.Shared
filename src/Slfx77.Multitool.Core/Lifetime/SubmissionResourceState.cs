namespace Slfx77.Multitool.Core.Lifetime;

/// <summary>Classifies one owned resource batch without inferring execution completion.</summary>
internal enum SubmissionResourceState
{
    /// <summary>The active recording owns the batch and might still be submitted.</summary>
    Recording,

    /// <summary>Submission may have occurred, but no successful queue signal covers the batch yet.</summary>
    Unfenced,

    /// <summary>A successful queue signal identifies the completion value covering the batch.</summary>
    Fenced,

    /// <summary>The recording was abandoned or the caller supplied sufficient retirement proof.</summary>
    Ready
}
