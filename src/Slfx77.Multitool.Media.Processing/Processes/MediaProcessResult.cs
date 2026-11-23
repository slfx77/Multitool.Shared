namespace Slfx77.Multitool.Media.Processes;

/// <summary>Reports a completed process and its bounded captured output without interpreting that output as media.</summary>
public sealed class MediaProcessResult
{
    /// <summary>Retains the completed process status and independently allocated captured stdout bytes.</summary>
    /// <param name="exitCode">The process exit code, including nonzero codes.</param>
    /// <param name="standardError">Bounded head/tail diagnostic text.</param>
    /// <param name="standardOutput">An exclusively owned output array, or an empty array when capture was disabled.</param>
    internal MediaProcessResult(int exitCode, string standardError, byte[] standardOutput)
    {
        ExitCode = exitCode;
        StandardError = standardError;
        StandardOutput = standardOutput;
    }

    /// <summary>The original process exit code. A nonzero code is returned for the caller to interpret.</summary>
    public int ExitCode { get; }

    /// <summary>The retained diagnostic prefix and suffix, with an omission marker when truncation occurred.</summary>
    public string StandardError { get; }

    /// <summary>Owned captured binary bytes exposed read-only; callers must validate exit status and content before use.</summary>
    public ReadOnlyMemory<byte> StandardOutput { get; }

    /// <summary>
    ///     Bounded stdout diagnostic text from the owning stdin/stdout conversion profile, or empty for existing
    ///     binary-capture and stderr-only profiles. An omission marker names stdout when the retention budget is exceeded.
    /// </summary>
    public string StandardOutputText { get; internal init; } = string.Empty;

    /// <summary>Observed memory when execution limits were selected, otherwise null. Samples do not establish an exact peak.</summary>
    public MediaProcessMemoryUsage? MemoryUsage { get; internal init; }
}
