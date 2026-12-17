// SPDX-License-Identifier: 0BSD

using System.Text.Json.Serialization;
using Slfx77.Multitool.Core.Models.Export;
using Slfx77.Multitool.Core.Models.Sources;

namespace Slfx77.Multitool.Media.Blender.Operations;

/// <summary>Records package publication separately from planned Blender fidelity and retirement failures.</summary>
/// <remarks>A converted package is inspection evidence, not proof of a Blender import or rendered .blend output.</remarks>
public sealed class ModelPackageResult
{
    /// <summary>Retains bounded terminal accounting without retaining the decoded document or writer plan.</summary>
    internal ModelPackageResult(ModelInputItem input, ModelItemOutcome outcome, string outputPath,
        long bytesWritten = 0, ModelFidelityReport? plannedFidelity = null, ModelSourceCoverage? coverage = null,
        ModelMemoryUsage? memoryUsage = null, TimeSpan elapsed = default, string? reason = null,
        string? cleanupFailure = null, Stream? unretiredInput = null, IModelReadCacheScope? unretiredCache = null)
    {
        Input = input;
        Outcome = outcome;
        OutputPath = outputPath;
        BytesWritten = bytesWritten;
        PlannedFidelity = plannedFidelity;
        Coverage = coverage;
        MemoryUsage = memoryUsage;
        Elapsed = elapsed;
        Reason = Bound(reason);
        CleanupFailure = Bound(cleanupFailure);
        UnretiredInput = unretiredInput;
        UnretiredCache = unretiredCache;
    }

    /// <summary>The exact borrowed input occurrence and its physical/logical mapping.</summary>
    public ModelInputItem Input { get; }

    /// <summary>The package outcome; Converted means the complete zip was published.</summary>
    public ModelItemOutcome Outcome { get; }

    /// <summary>The normalized planned destination, including when no file was published.</summary>
    public string OutputPath { get; }

    /// <summary>The committed package byte count, or zero when publication did not occur.</summary>
    public long BytesWritten { get; }

    /// <summary>The Blender plan embedded in the package; pending rows and unverified Blender behavior remain explicit.</summary>
    public ModelFidelityReport? PlannedFidelity { get; }

    /// <summary>The independent source census retained even when a later stage fails.</summary>
    public ModelSourceCoverage? Coverage { get; }

    /// <summary>The admission estimate and sampled memory evidence, absent before full-read admission.</summary>
    public ModelMemoryUsage? MemoryUsage { get; }

    /// <summary>Total recognition, admission, packaging and retirement time.</summary>
    public TimeSpan Elapsed { get; }

    /// <summary>A bounded recognition, skip, cancellation or execution explanation.</summary>
    public string? Reason { get; }

    /// <summary>Independent bounded stage, input, cache or memory-monitor retirement diagnostics.</summary>
    public string? CleanupFailure { get; }

    /// <summary>The input whose disposal failed; its source lease must remain retained until recovery.</summary>
    [JsonIgnore]
    public Stream? UnretiredInput { get; }

    /// <summary>The cache whose disposal failed; caller ownership persists until recovery.</summary>
    [JsonIgnore]
    public IModelReadCacheScope? UnretiredCache { get; }

    /// <summary>Success/skip 0, cancellation 130, or execution/cleanup failure 1; published bytes remain recorded.</summary>
    public int ExitCode => CleanupFailure is not null ? 1 :
        Outcome == ModelItemOutcome.Canceled ? 130 :
        Outcome is ModelItemOutcome.Converted or ModelItemOutcome.Skipped ? 0 : 1;

    /// <summary>Retains actionable diagnostics without unbounded exception text or exception graphs.</summary>
    internal static string? Bound(string? value)
    {
        return value is null || value.Length <= 2048 ? value : value[..2048] + " [truncated]";
    }
}
