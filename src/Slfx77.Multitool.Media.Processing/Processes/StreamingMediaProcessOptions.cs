namespace Slfx77.Multitool.Media.Processes;

/// <summary>Defines demand-driven deadlines for an owned streaming decoder without limiting paused playback.</summary>
public sealed class StreamingMediaProcessOptions
{
    /// <summary>Creates immutable process completion and active-read policies.</summary>
    /// <param name="completionGrace">
    ///     Grace after consumer-observed stdout EOF, or after parent exit or producer EOF during an active read;
    ///     null selects thirty seconds.
    /// </param>
    /// <param name="readTimeout">
    ///     Optional deadline for one outstanding stdout read. Null allows slow decoding until
    ///     cancellation; no timer runs between reads.
    /// </param>
    /// <param name="diagnosticName">A nonblank diagnostic label of at most 128 UTF-16 characters.</param>
    /// <exception cref="ArgumentException">The diagnostic label is invalid.</exception>
    /// <exception cref="ArgumentOutOfRangeException">A deadline is nonpositive or exceeds the supported timer range.</exception>
    public StreamingMediaProcessOptions(TimeSpan? completionGrace = null, TimeSpan? readTimeout = null,
        string diagnosticName = "Media")
    {
        var validated = new MediaProcessOptions(completionGrace: completionGrace, diagnosticName: diagnosticName);
        if (readTimeout is { } timeout &&
            (timeout <= TimeSpan.Zero || timeout.TotalMilliseconds > uint.MaxValue - 1d))
        {
            throw new ArgumentOutOfRangeException(nameof(readTimeout));
        }

        CompletionGrace = validated.CompletionGrace ?? TimeSpan.FromSeconds(30);
        ReadTimeout = readTimeout;
        DiagnosticName = validated.DiagnosticName;
    }

    /// <summary>The completion deadline after output EOF, or after parent exit or input EOF during a pending read.</summary>
    public TimeSpan CompletionGrace { get; }

    /// <summary>The optional active-read deadline; deliberate pauses and stdout backpressure have no idle timeout.</summary>
    public TimeSpan? ReadTimeout { get; }

    /// <summary>The stable label used in process failures without changing executable arguments.</summary>
    public string DiagnosticName { get; }

    /// <summary>Optional bounded-conversion admission, whole-run deadline and memory observation.</summary>
    /// <remarks>
    ///     Null preserves existing untimed playback and quiet conversion. Explicit limits include deliberate
    ///     pauses; callers should select them only for bounded operations. The streaming owner retains its single job.
    /// </remarks>
    public MediaProcessExecutionLimits? ExecutionLimits { get; init; }
}
