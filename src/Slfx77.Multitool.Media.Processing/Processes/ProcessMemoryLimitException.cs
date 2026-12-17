namespace Slfx77.Multitool.Media.Processes;

/// <summary>Reports a measured system or process memory threshold violation.</summary>
public sealed class ProcessMemoryLimitException : InvalidOperationException
{
    /// <summary>Creates a memory-watchdog failure without a retained observation.</summary>
    public ProcessMemoryLimitException() : base("The process memory watchdog detected a memory limit violation.")
    {
    }

    /// <summary>Creates a failure with diagnostic text.</summary>
    /// <param name="message">The failed threshold description.</param>
    public ProcessMemoryLimitException(string message) : base(message)
    {
    }

    /// <summary>Creates a failure with diagnostic text and its underlying error.</summary>
    /// <param name="message">The failed threshold description.</param>
    /// <param name="innerException">The underlying error.</param>
    public ProcessMemoryLimitException(string message, Exception innerException) : base(message, innerException)
    {
    }

    /// <summary>Creates a threshold failure retaining the observation that triggered it.</summary>
    /// <param name="message">The failed threshold description.</param>
    /// <param name="snapshot">The failing observation.</param>
    public ProcessMemoryLimitException(string message, ProcessMemorySnapshot snapshot) : base(message)
    {
        Snapshot = snapshot;
    }

    /// <summary>Gets the triggering observation when supplied.</summary>
    public ProcessMemorySnapshot? Snapshot { get; }
}
