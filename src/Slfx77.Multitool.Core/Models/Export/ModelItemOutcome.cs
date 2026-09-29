namespace Slfx77.Multitool.Core.Models.Export;

/// <summary>Records the outcome of one batch item independently of the job's overall completion state.</summary>
public enum ModelItemOutcome
{
    /// <summary>A complete model was committed.</summary>
    Converted,

    /// <summary>The destination existed before reading or appeared before commit.</summary>
    Skipped,

    /// <summary>No registered reader recognized model content.</summary>
    NotAModel,

    /// <summary>Model content was recognized but its revision or required features were unsupported.</summary>
    Unsupported,

    /// <summary>The item failed with an explicit reason.</summary>
    Failed,

    /// <summary>The item was not attempted after batch admission failed.</summary>
    NotAttempted,

    /// <summary>Cancellation prevented completion.</summary>
    Canceled
}
