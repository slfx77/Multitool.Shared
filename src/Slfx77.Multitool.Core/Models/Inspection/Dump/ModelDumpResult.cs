// SPDX-License-Identifier: 0BSD

using System.Text.Json.Serialization;
using Slfx77.Multitool.Core.Models.Export;
using Slfx77.Multitool.Core.Models.Sources;

namespace Slfx77.Multitool.Core.Models.Inspection.Dump;

/// <summary>Separates exact JSON completion from recognition, memory and source-retirement accounting.</summary>
/// <remarks>A failed or canceled write may leave partial UTF-8 in the borrowed output. No decoded document is retained.</remarks>
public sealed class ModelDumpResult
{
    /// <summary>Retains bounded terminal evidence and failed handles without keeping a model or exception graph.</summary>
    internal ModelDumpResult(ModelInputItem input, ModelInfoStatus status, bool outputComplete = false,
        string? reason = null, ModelSourceCoverage? coverage = null, ModelMemoryUsage? memoryUsage = null,
        TimeSpan elapsed = default, string? cleanupFailure = null, Stream? unretiredInput = null,
        IModelReadCacheScope? unretiredCache = null)
    {
        Input = input;
        Status = status;
        OutputComplete = outputComplete;
        Reason = ModelInfoResult.Bound(reason);
        Coverage = coverage;
        MemoryUsage = memoryUsage;
        Elapsed = elapsed;
        CleanupFailure = ModelInfoResult.Bound(cleanupFailure);
        UnretiredInput = unretiredInput;
        UnretiredCache = unretiredCache;
    }

    /// <summary>The original borrowed source occurrence and its physical/logical mapping.</summary>
    public ModelInputItem Input { get; }

    /// <summary>The recognition or execution outcome, independent of cleanup failures.</summary>
    public ModelInfoStatus Status { get; }

    /// <summary>Whether the complete JSON envelope was written and flushed before resource retirement.</summary>
    public bool OutputComplete { get; }

    /// <summary>The bounded status explanation, absent after ordinary completion.</summary>
    public string? Reason { get; }

    /// <summary>The independently validated source census, retained even after a later write failure.</summary>
    public ModelSourceCoverage? Coverage { get; }

    /// <summary>Admission and memory observations, absent when full-read admission was not attempted.</summary>
    public ModelMemoryUsage? MemoryUsage { get; }

    /// <summary>Recognition, admission, serialization and retirement elapsed time.</summary>
    public TimeSpan Elapsed { get; }

    /// <summary>Independent bounded cleanup or late memory-monitor failure details.</summary>
    public string? CleanupFailure { get; }

    /// <summary>The input whose disposal failed; its source lease must remain retained until recovery.</summary>
    [JsonIgnore]
    public Stream? UnretiredInput { get; }

    /// <summary>The cache whose disposal failed; the caller must recover its retirement.</summary>
    [JsonIgnore]
    public IModelReadCacheScope? UnretiredCache { get; }

    /// <summary>Completion 0, ambiguity 2, cancellation 130, or execution/cleanup failure 1.</summary>
    public int ExitCode => CleanupFailure is not null
        ? 1
        : Status switch
        {
            ModelInfoStatus.Completed when OutputComplete => 0,
            ModelInfoStatus.Ambiguous => 2,
            ModelInfoStatus.Canceled => 130,
            _ => 1
        };
}
