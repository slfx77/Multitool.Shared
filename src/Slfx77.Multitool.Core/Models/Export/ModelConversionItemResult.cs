using System.Text.Json.Serialization;
using Slfx77.Multitool.Core.Models.Sources;

namespace Slfx77.Multitool.Core.Models.Export;

/// <summary>Retains one terminal item result without retaining its model, decoded images or detailed feature tables.</summary>
public sealed class ModelConversionItemResult
{
    /// <summary>Stores one bounded terminal result assembled by the shared executor.</summary>
    internal ModelConversionItemResult(ModelOutputItem item, ModelItemOutcome outcome, string? reason,
        long bytesWritten = 0, ModelCoverageSummary? coverage = null, ModelFidelitySummary? fidelity = null,
        ModelMemoryUsage? memory = null, TimeSpan elapsed = default, string? cleanupFailure = null,
        Stream? unretiredInput = null, IModelReadCacheScope? unretiredCache = null,
        ModelWriterMemoryUsage? writerMemory = null, ModelSourceDiagnosticSnapshot? sourceDiagnostics = null)
    {
        Item = item;
        Outcome = outcome;
        Reason = Limit(reason);
        BytesWritten = bytesWritten;
        Coverage = coverage;
        Fidelity = fidelity;
        Memory = memory;
        Elapsed = elapsed;
        CleanupFailure = Limit(cleanupFailure);
        UnretiredInput = unretiredInput;
        UnretiredCache = unretiredCache;
        WriterMemory = writerMemory;
        DiagnosticSnapshot = sourceDiagnostics ?? ModelSourceDiagnosticSnapshot.Empty;
    }

    /// <summary>The original planned occurrence and destination.</summary>
    public ModelOutputItem Item { get; }

    /// <summary>The terminal outcome, preserving committed output even when later retirement fails.</summary>
    public ModelItemOutcome Outcome { get; }

    /// <summary>The bounded current failure or skip reason.</summary>
    public string? Reason { get; }

    /// <summary>The complete committed output length, zero for non-conversions.</summary>
    public long BytesWritten { get; }

    /// <summary>The independent source coverage totals, when reading completed.</summary>
    public ModelCoverageSummary? Coverage { get; }

    /// <summary>The writer fidelity totals, when admission completed.</summary>
    public ModelFidelitySummary? Fidelity { get; }

    /// <summary>The item's admission and observed process-memory evidence.</summary>
    public ModelMemoryUsage? Memory { get; }

    /// <summary>The external writer's memory evidence, distinct from host observations and admission estimates.</summary>
    public ModelWriterMemoryUsage? WriterMemory { get; }

    /// <summary>The elapsed item time, including memory admission and retirement.</summary>
    public TimeSpan Elapsed { get; }

    /// <summary>Any retirement failure reported separately from an already committed output.</summary>
    public string? CleanupFailure { get; }

    /// <summary>Bounded original source warnings retained after model retirement for deferred display localization.</summary>
    /// <remarks>Presentation-only data; the compact result JSON and outcome accounting remain unchanged.</remarks>
    [JsonIgnore]
    public IReadOnlyList<SceneDiagnostic> SourceDiagnostics => DiagnosticSnapshot.Rows;

    /// <summary>The exact number of source warnings excluded by bounded snapshot limits, including oversized rows.</summary>
    [JsonIgnore]
    public int OmittedSourceDiagnosticCount => DiagnosticSnapshot.OmittedCount;

    /// <summary>The immutable bounded owner reused by terminal-result reconstruction.</summary>
    internal ModelSourceDiagnosticSnapshot DiagnosticSnapshot { get; }

    /// <summary>A stream whose disposal failed; the caller must retain source ownership until it has been retired.</summary>
    [JsonIgnore]
    public Stream? UnretiredInput { get; }

    /// <summary>A cache whose disposal failed; returned to the caller without automatic disposal retries.</summary>
    [JsonIgnore]
    public IModelReadCacheScope? UnretiredCache { get; }

    /// <summary>Bounds application diagnostics retained across the complete batch.</summary>
    private static string? Limit(string? text)
    {
        return text is null || text.Length <= 2048 ? text : text[..2048] + " [truncated]";
    }
}
