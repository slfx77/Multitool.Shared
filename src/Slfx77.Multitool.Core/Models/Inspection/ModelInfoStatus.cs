namespace Slfx77.Multitool.Core.Models.Inspection;

/// <summary>Distinguishes completed model inspection from recognition, admission and execution failures.</summary>
public enum ModelInfoStatus
{
    /// <summary>Complete geometry and metadata were inspected; writer and retirement failures remain independent.</summary>
    Completed,

    /// <summary>No reader recognized the bounded input prefix.</summary>
    NotAModel,

    /// <summary>Recognized content or pixel-free inspection is not supported by the reader.</summary>
    Unsupported,

    /// <summary>Several readers recognized the content; no reader was selected.</summary>
    Ambiguous,

    /// <summary>Reading, validation or memory observation failed.</summary>
    Failed,

    /// <summary>The memory admission requirement was not met before its deadline.</summary>
    NotAttempted,

    /// <summary>Caller cancellation stopped inspection.</summary>
    Canceled
}
