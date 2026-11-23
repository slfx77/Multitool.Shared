namespace Slfx77.Multitool.Core.Models.Export;

/// <summary>Records a writer's completed publication or skip without converting exceptions into success.</summary>
public sealed class ModelWriteResult
{
    /// <summary>Retains output evidence; a committed result cannot contain unresolved fidelity rows.</summary>
    /// <param name="outcome">Converted or Skipped; other item outcomes are supplied by batch orchestration.</param>
    /// <param name="outputPath">The absolute planned final output file.</param>
    /// <param name="bytesWritten">Positive committed bytes, or zero when skipped.</param>
    /// <param name="fidelity">Resolved feature rows for a converted result; a skip may retain pending plan rows.</param>
    /// <param name="reason">An explicit skip reason, or optional conversion explanation.</param>
    /// <param name="writerMemory">Optional external writer observations, separate from the calling process.</param>
    /// <exception cref="ArgumentException">The output, byte count, outcome, skip reason or fidelity is inconsistent.</exception>
    public ModelWriteResult(ModelItemOutcome outcome, string outputPath, long bytesWritten,
        ModelFidelityReport fidelity, string? reason = null, ModelWriterMemoryUsage? writerMemory = null)
    {
        ArgumentNullException.ThrowIfNull(fidelity);
        ArgumentException.ThrowIfNullOrWhiteSpace(outputPath);
        if (!Path.IsPathFullyQualified(outputPath) ||
            outcome is not (ModelItemOutcome.Converted or ModelItemOutcome.Skipped) ||
            (outcome == ModelItemOutcome.Converted && (bytesWritten <= 0 || fidelity.PendingCount != 0)) ||
            (outcome == ModelItemOutcome.Skipped && (bytesWritten != 0 || string.IsNullOrWhiteSpace(reason))))
        {
            throw new ArgumentException(
                "The writer result has an inconsistent output, outcome, byte count or fidelity.", nameof(outcome));
        }

        Outcome = outcome;
        OutputPath = Path.GetFullPath(outputPath);
        BytesWritten = bytesWritten;
        Fidelity = fidelity;
        Reason = reason;
        WriterMemory = writerMemory;
    }

    /// <summary>Whether output was committed or skipped.</summary>
    public ModelItemOutcome Outcome { get; }

    /// <summary>The normalized absolute planned destination.</summary>
    public string OutputPath { get; }

    /// <summary>The committed output length; zero for a skip.</summary>
    public long BytesWritten { get; }

    /// <summary>The final report, with no pending rows for committed output.</summary>
    public ModelFidelityReport Fidelity { get; }

    /// <summary>The required skip reason or optional conversion explanation.</summary>
    public string? Reason { get; }

    /// <summary>External writer observations, or null when no external invocation supplied them.</summary>
    public ModelWriterMemoryUsage? WriterMemory { get; }
}
