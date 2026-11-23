namespace Slfx77.Multitool.Media.Processes;

/// <summary>Retains immutable output limits and completion policy for one owned media process.</summary>
public sealed class MediaProcessOptions
{
    /// <summary>The largest explicitly admitted captured stdout payload, separate from diagnostic retention.</summary>
    public const int MaximumCapturedOutputBytes = 64 * 1024 * 1024;

    /// <summary>The maximum diagnostic label length in UTF-16 characters.</summary>
    public const int MaximumDiagnosticNameCharacters = 128;

    /// <summary>Creates a process policy without starting a process or changing its arguments.</summary>
    /// <param name="maximumStandardOutputBytes">An inclusive stdout byte limit, or null for no redirected stdout.</param>
    /// <param name="completionGrace">Grace after an output pipe reaches EOF or the parent exits; null uses thirty seconds.</param>
    /// <param name="diagnosticName">A nonblank stable label of at most 128 UTF-16 characters, such as Media or Audio.</param>
    /// <exception cref="ArgumentOutOfRangeException">The byte limit or completion grace is outside the supported range.</exception>
    /// <exception cref="ArgumentException">The diagnostic label is blank or exceeds its length limit.</exception>
    public MediaProcessOptions(int? maximumStandardOutputBytes = null, TimeSpan? completionGrace = null,
        string diagnosticName = "Media")
    {
        if (maximumStandardOutputBytes is <= 0 or > MaximumCapturedOutputBytes)
        {
            throw new ArgumentOutOfRangeException(nameof(maximumStandardOutputBytes));
        }

        if (completionGrace is { } grace &&
            (grace <= TimeSpan.Zero || grace.TotalMilliseconds > uint.MaxValue - 1d))
        {
            throw new ArgumentOutOfRangeException(nameof(completionGrace));
        }

        ArgumentNullException.ThrowIfNull(diagnosticName);
        if (diagnosticName.Length > MaximumDiagnosticNameCharacters)
        {
            throw new ArgumentException("The diagnostic name exceeds its length limit.", nameof(diagnosticName));
        }

        ArgumentException.ThrowIfNullOrWhiteSpace(diagnosticName);
        MaximumStandardOutputBytes = maximumStandardOutputBytes;
        CompletionGrace = completionGrace;
        DiagnosticName = diagnosticName;
    }

    /// <summary>The inclusive captured stdout limit, or null for stderr-only operation.</summary>
    public int? MaximumStandardOutputBytes { get; }

    /// <summary>The selected completion grace, or null for the thirty-second default; it is not an encoding deadline.</summary>
    public TimeSpan? CompletionGrace { get; }

    /// <summary>The caller's stable diagnostic label; it does not select an executable or alter serialized identifiers.</summary>
    public string DiagnosticName { get; }

    /// <summary>Optional whole-run deadline and memory ownership. Null preserves the legacy streaming-friendly policy.</summary>
    public MediaProcessExecutionLimits? ExecutionLimits { get; init; }
}
