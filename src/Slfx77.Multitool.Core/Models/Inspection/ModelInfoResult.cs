using System.Text.Json.Serialization;
using Slfx77.Multitool.Core.Assets;
using Slfx77.Multitool.Core.Models.Export;
using Slfx77.Multitool.Core.Models.Sources;

namespace Slfx77.Multitool.Core.Models.Inspection;

/// <summary>Returns one retired inspection with independent recognition, writer, memory and cleanup accounting.</summary>
/// <remarks>Callers retain existing source leases until execution and any returned unretired handles finish.</remarks>
public sealed class ModelInfoResult
{
    /// <summary>Freezes metadata and bounded failures without retaining the read document or writer plans.</summary>
    internal ModelInfoResult(ModelInputItem input, ModelInfoStatus status, string? reason = null,
        ModelInfoDocument? document = null, string? formatEvidence = null, ModelSourceCoverage? coverage = null,
        IReadOnlyList<ModelInfoWriterResult>? writers = null, ModelMemoryUsage? memory = null,
        TimeSpan elapsed = default, string? cleanupFailure = null, Stream? unretiredInput = null,
        IModelReadCacheScope? unretiredCache = null)
    {
        File = input.RelativePath;
        Reference = input.Source.Reference;
        ExplicitlyNamed = input.ExplicitlyNamed;
        Provenance = input.Source.Entry.Provenance;
        Status = status;
        Reason = Bound(reason);
        Document = document;
        FormatEvidence = formatEvidence;
        Coverage = coverage;
        Writers = writers ?? Array.Empty<ModelInfoWriterResult>();
        Memory = memory;
        Elapsed = elapsed;
        CleanupFailure = Bound(cleanupFailure);
        UnretiredInput = unretiredInput;
        UnretiredCache = unretiredCache;
    }

    /// <summary>The caller's relative display path.</summary>
    public string File { get; }

    /// <summary>The complete immutable source/entry/occurrence/provenance identity.</summary>
    public AssetReference Reference { get; }

    /// <summary>The original source entry's provenance, separate from identity.</summary>
    public string? Provenance { get; }

    /// <summary>Whether an unsupported/non-model result concerns an explicitly requested input.</summary>
    public bool ExplicitlyNamed { get; }

    /// <summary>The recognition or execution status, independent of optional writer failures.</summary>
    public ModelInfoStatus Status { get; }

    /// <summary>The bounded status explanation.</summary>
    public string? Reason { get; }

    /// <summary>The payload-free summary of the full document, when completed.</summary>
    public ModelInfoDocument? Document { get; }

    /// <summary>The selected reader's content recognition evidence, not an inferred revision description.</summary>
    public string? FormatEvidence { get; }

    /// <summary>The independent bounded source census, even when a later step fails.</summary>
    public ModelSourceCoverage? Coverage { get; }

    /// <summary>Each requested writer's pure plan or explicit failure.</summary>
    public IReadOnlyList<ModelInfoWriterResult> Writers { get; }

    /// <summary>The admission estimate and sampled usage, absent when no full-read admission occurred.</summary>
    public ModelMemoryUsage? Memory { get; }

    /// <summary>Total inspection and retirement time.</summary>
    public TimeSpan Elapsed { get; }

    /// <summary>An independent bounded input/cache/monitor retirement failure.</summary>
    public string? CleanupFailure { get; }

    /// <summary>The input whose disposal failed; caller ownership persists until it is retired.</summary>
    [JsonIgnore]
    public Stream? UnretiredInput { get; }

    /// <summary>The cache whose disposal failed; caller ownership persists until it is retired.</summary>
    [JsonIgnore]
    public IModelReadCacheScope? UnretiredCache { get; }

    /// <summary>Success 0, execution/writer/retirement failure 1, ambiguous input 2, or caller cancellation 130.</summary>
    public int ExitCode => Status == ModelInfoStatus.Canceled ? 130 :
        Status == ModelInfoStatus.Ambiguous ? 2 :
        CleanupFailure is not null || Writers.Any(writer => writer.Failure is not null) ? 1 :
        Status == ModelInfoStatus.Completed ||
        (!ExplicitlyNamed && Status is ModelInfoStatus.NotAModel or ModelInfoStatus.Unsupported) ? 0 : 1;

    /// <summary>Limits diagnostic retention without keeping exception graphs alive.</summary>
    internal static string? Bound(string? value)
    {
        return value is null || value.Length <= 2048 ? value : value[..2048] + " [truncated]";
    }
}
