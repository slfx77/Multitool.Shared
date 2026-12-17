using System.Text.Json;
using Slfx77.Multitool.Core.Assets;
using Slfx77.Multitool.Core.Concurrency;
using Slfx77.Multitool.Core.Models.Sources;

namespace Slfx77.Multitool.Core.Models.Export;

/// <summary>Streams one run's complete item evidence without retaining models or accumulating feature rows.</summary>
/// <remarks>The caller owns the destination and invokes this writer serially. Report publication remains separate.</remarks>
internal sealed class ModelConvertReportWriter : IAsyncDisposable
{
    private const int FlushThresholdBytes = 64 * 1024;
    private readonly Utf8JsonWriter _json;
    private readonly long[] _totals = new long[Enum.GetValues<ModelItemOutcome>().Length];
    private bool _completed;
    private bool _disposed;
    private bool _faulted;
    private long _itemsWritten;
    private bool _writing;

    /// <summary>Starts the versioned report and its item array without taking ownership of the stream or plan.</summary>
    /// <param name="output">The borrowed writable staging stream.</param>
    /// <param name="plan">The complete plan whose bounded options and diagnostics are copied to JSON immediately.</param>
    /// <exception cref="ArgumentException">The stream is not writable.</exception>
    internal ModelConvertReportWriter(Stream output, ModelOutputPlan plan)
    {
        ArgumentNullException.ThrowIfNull(output);
        ArgumentNullException.ThrowIfNull(plan);
        if (!output.CanWrite)
        {
            throw new ArgumentException("The report stream must be writable.", nameof(output));
        }

        _json = new Utf8JsonWriter(output);
        try
        {
            _json.WriteStartObject();
            _json.WriteNumber("version", 1);
            _json.WriteNumber("plannedItems", plan.Items.Count);
            _json.WriteString("outputPath", plan.Request.OutputPath);
            _json.WriteString("requestedReportPath", plan.Request.ReportPath);
            WriteOptions(plan.Request.Options);
            WriteIssues("planWarnings", plan.Warnings);
            WriteIssues("planErrors", plan.Errors);
            _json.WriteStartArray("items");
        }
        catch
        {
            // Header diagnostics can flush during construction, before a caller can own this writer.
            // Discard pending JSON and release its buffer without writing to or closing the failed stream.
            _json.Reset(Stream.Null);
            _json.Dispose();
            throw;
        }
    }

    /// <summary>Releases the JSON buffer; failed reports discard pending bytes without retrying the borrowed stream.</summary>
    /// <returns>Completion of the writer's remaining buffered output.</returns>
    public async ValueTask DisposeAsync()
    {
        if (_disposed)
        {
            return;
        }

        if (_writing)
        {
            throw new InvalidOperationException("A report write must finish before disposal.");
        }

        _disposed = true;
        if (_faulted)
        {
            _json.Reset(Stream.Null);
        }

        await _json.DisposeAsync().ConfigureAwait(false);
    }

    /// <summary>Writes and flushes a terminal item, including every census and fidelity row, before returning.</summary>
    /// <param name="detail">The current item's compact outcome and optional complete evidence.</param>
    /// <returns>Completion after all current item bytes have reached the borrowed stream.</returns>
    /// <exception cref="InvalidOperationException">Completion, a prior write failure, or another write prohibits use.</exception>
    internal async ValueTask WriteItemAsync(ModelConversionDetail detail)
    {
        ArgumentNullException.ThrowIfNull(detail);
        BeginWrite();
        try
        {
            var result = detail.Result;
            var input = result.Item.Input;
            _json.WriteStartObject();
            WriteReference("source", input.Source.Reference);
            _json.WriteString("provenance", input.Source.Entry.Provenance);
            _json.WriteString("inputOrigin", input.Origin.ToString());
            _json.WriteBoolean("explicitlyNamed", input.ExplicitlyNamed);
            _json.WriteString("relativePath", input.RelativePath);
            _json.WriteString("physicalInputPath", input.PhysicalInputPath);
            _json.WriteString("inputDirectory", input.InputDirectory);
            WriteNullableNumber("sourceBytes", input.Source.Length);
            _json.WriteString("mediaType", input.Source.Entry.MediaType);
            _json.WriteString("outputPath", result.Item.OutputPath);
            _json.WriteString("outcome", result.Outcome.ToString());
            _json.WriteString("reason", result.Reason);
            _json.WriteNumber("bytesWritten", result.BytesWritten);
            _json.WriteNumber("elapsedSeconds", result.Elapsed.TotalSeconds);
            _json.WriteString("cleanupFailure", result.CleanupFailure);
            await WriteCoverageAsync(detail.Coverage, result.Coverage).ConfigureAwait(false);
            await WriteFidelityAsync(detail.Fidelity, result.Fidelity).ConfigureAwait(false);
            WriteMemory(result.Memory);
            WriteWriterMemory(result.WriterMemory);
            _json.WriteEndObject();
            await _json.FlushAsync().ConfigureAwait(false);
            _totals[(int)result.Outcome]++;
            _itemsWritten++;
        }
        catch
        {
            _faulted = true;
            throw;
        }
        finally
        {
            _writing = false;
        }
    }

    /// <summary>Closes the item array and flushes the final accounting using an independent, uncanceled write.</summary>
    /// <param name="result">The completed run; its eventual publication path is deliberately not serialized.</param>
    /// <returns>Completion after the complete JSON document reaches the borrowed stream.</returns>
    /// <exception cref="InvalidOperationException">The stream is complete, faulted, or already writing.</exception>
    internal async Task CompleteAsync(ModelConvertResult result)
    {
        ArgumentNullException.ThrowIfNull(result);
        BeginWrite();
        _completed = true;
        try
        {
            _json.WriteEndArray();
            _json.WriteStartObject("totals");
            _json.WriteNumber("items", _itemsWritten);
            foreach (var outcome in Enum.GetValues<ModelItemOutcome>())
            {
                _json.WriteNumber(outcome.ToString(), _totals[(int)outcome]);
            }

            _json.WriteEndObject();
            _json.WriteNumber("exitCode", result.ExitCode);
            _json.WriteBoolean("canceled", result.Canceled);
            _json.WriteBoolean("memoryStopped", result.MemoryStopped);
            _json.WriteNumber("elapsedSeconds", result.Elapsed.TotalSeconds);
            _json.WriteString("reportFailure", result.ReportFailure);
            _json.WriteString("observerFailure", result.ObserverFailure);
            _json.WriteEndObject();
            await _json.FlushAsync().ConfigureAwait(false);
        }
        catch
        {
            _faulted = true;
            throw;
        }
        finally
        {
            _writing = false;
        }
    }

    /// <summary>Rejects concurrent, completed, faulted, or disposed writes before altering JSON state.</summary>
    private void BeginWrite()
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        if (_completed || _faulted || _writing)
        {
            throw new InvalidOperationException("The report is complete, faulted, or already writing.");
        }

        _writing = true;
    }

    /// <summary>Copies immutable common policy, preserving exact application option keys and values.</summary>
    private void WriteOptions(ModelConvertOptions options)
    {
        _json.WriteStartObject("options");
        _json.WriteString("format", options.Format);
        _json.WriteNumber("scale", options.Scale);
        _json.WriteBoolean("overwrite", options.Overwrite);
        _json.WriteStartObject("layers");
        _json.WriteString("mode", options.Layers.Mode.ToString());
        _json.WriteStartArray("ids");
        foreach (var id in options.Layers.Ids)
        {
            _json.WriteStringValue(id);
        }

        _json.WriteEndArray();
        _json.WriteEndObject();
        _json.WriteStartObject("writerOptions");
        foreach (var option in options.WriterOptions.OrderBy(pair => pair.Key, StringComparer.Ordinal))
        {
            _json.WriteString(option.Key, option.Value);
        }

        _json.WriteEndObject();
        _json.WriteEndObject();
    }

    /// <summary>Writes the planner's bounded diagnostics without retaining their source collection.</summary>
    private void WriteIssues(string name, IReadOnlyList<ModelPlanIssue> issues)
    {
        _json.WriteStartArray(name);
        foreach (var issue in issues)
        {
            _json.WriteStartObject();
            _json.WriteString("code", issue.Code);
            _json.WriteString("message", issue.Message);
            WriteNullableNumber("itemIndex", issue.ItemIndex);
            _json.WriteEndObject();
            if (_json.BytesPending >= FlushThresholdBytes)
            {
                _json.Flush();
            }
        }

        _json.WriteEndArray();
    }

    /// <summary>Preserves the exact occurrence token explicitly, including null for legacy path identities.</summary>
    private void WriteReference(string name, AssetReference reference)
    {
        _json.WriteStartObject(name);
        _json.WriteString("sourceId", reference.SourceId);
        _json.WriteString("path", reference.Path);
        _json.WriteString("occurrenceId", reference.OccurrenceId);
        _json.WriteEndObject();
    }

    /// <summary>Streams the independent census and its classifications with bounded intermediate JSON buffering.</summary>
    private async ValueTask WriteCoverageAsync(ModelSourceCoverage? coverage, ModelCoverageSummary? summary)
    {
        if (coverage is null && summary is null)
        {
            _json.WriteNull("coverage");
            return;
        }

        var counts = coverage is null ? summary! : new ModelCoverageSummary(coverage);
        _json.WriteStartObject("coverage");
        _json.WriteNumber("total", counts.Total);
        _json.WriteNumber("typed", counts.Typed);
        _json.WriteNumber("nativeOnly", counts.NativeOnly);
        _json.WriteNumber("dropped", counts.Dropped);
        _json.WriteString("evidence", counts.Evidence);
        if (coverage is null)
        {
            _json.WriteNull("source");
            _json.WriteNull("elements");
            _json.WriteNull("classifications");
        }
        else
        {
            WriteReference("source", coverage.Source);
            _json.WriteStartArray("elements");
            foreach (var element in coverage.Elements)
            {
                _json.WriteStartObject();
                _json.WriteString("identity", element.Identity);
                _json.WriteString("kind", element.Kind);
                _json.WriteEndObject();
                await FlushBoundedAsync().ConfigureAwait(false);
            }

            _json.WriteEndArray();
            _json.WriteStartArray("classifications");
            foreach (var row in coverage.Classifications)
            {
                _json.WriteStartObject();
                _json.WriteString("elementIdentity", row.ElementIdentity);
                _json.WriteString("kind", row.Kind.ToString());
                _json.WriteString("reason", row.Reason);
                _json.WriteEndObject();
                await FlushBoundedAsync().ConfigureAwait(false);
            }

            _json.WriteEndArray();
        }

        _json.WriteEndObject();
    }

    /// <summary>Streams every exact indexed feature target, pending classification and numerical bound.</summary>
    private async ValueTask WriteFidelityAsync(ModelFidelityReport? fidelity, ModelFidelitySummary? summary)
    {
        if (fidelity is null && summary is null)
        {
            _json.WriteNull("fidelity");
            return;
        }

        var counts = fidelity is null ? summary! : new ModelFidelitySummary(fidelity);
        _json.WriteStartObject("fidelity");
        _json.WriteNumber("total", counts.Total);
        _json.WriteNumber("pending", counts.Pending);
        _json.WriteStartObject("counts");
        foreach (var outcome in Enum.GetValues<ModelFidelityOutcome>())
        {
            _json.WriteNumber(outcome.ToString(), counts.Count(outcome));
        }

        _json.WriteEndObject();
        if (fidelity is null)
        {
            _json.WriteNull("rows");
        }
        else
        {
            _json.WriteStartArray("rows");
            foreach (var row in fidelity.Rows)
            {
                _json.WriteStartObject();
                _json.WriteStartObject("target");
                _json.WriteString("kind", row.Target.Kind.ToString());
                WriteNullableNumber("index", row.Target.Index);
                WriteNullableNumber("primitiveIndex", row.Target.PrimitiveIndex);
                WriteNullableNumber("morphTargetIndex", row.Target.MorphTargetIndex);
                _json.WriteEndObject();
                _json.WriteString("featureId", row.FeatureId);
                _json.WriteString("outcome", row.Outcome?.ToString());
                _json.WriteString("reasonCode", row.ReasonCode);
                _json.WriteString("description", row.Description);
                WriteBounds(row.Bounds);
                _json.WriteEndObject();
                await FlushBoundedAsync().ConfigureAwait(false);
            }

            _json.WriteEndArray();
        }

        _json.WriteEndObject();
    }

    /// <summary>Writes established approximation evidence without treating unknown measurements as zero.</summary>
    private void WriteBounds(ModelFidelityBounds? bounds)
    {
        if (bounds is null)
        {
            _json.WriteNull("bounds");
            return;
        }

        _json.WriteStartObject("bounds");
        _json.WriteString("domain", bounds.Domain);
        _json.WriteString("unit", bounds.Unit);
        _json.WriteNumber("maximumError", bounds.MaximumError);
        if (bounds.ObservedError is { } observed)
        {
            _json.WriteNumber("observedError", observed);
        }
        else
        {
            _json.WriteNull("observedError");
        }

        _json.WriteBoolean("isWithinLimit", bounds.IsWithinLimit);
        _json.WriteEndObject();
    }

    /// <summary>Writes admission assumptions and observed memory counters with explicit unknown values.</summary>
    private void WriteMemory(ModelMemoryUsage? memory)
    {
        if (memory is null)
        {
            _json.WriteNull("memory");
            return;
        }

        _json.WriteStartObject("memory");
        _json.WriteStartObject("estimate");
        _json.WriteNumber("sourceBytes", memory.Estimate.SourceBytes);
        _json.WriteNumber("companionBytes", memory.Estimate.CompanionBytes);
        _json.WriteNumber("requiredAvailableBytes", memory.Estimate.RequiredAvailableBytes);
        _json.WriteString("evidence", memory.Estimate.Evidence);
        _json.WriteEndObject();
        WriteNullableNumber("peakPrivateBytes", memory.PeakPrivateBytes);
        WriteNullableNumber("peakWorkingSetBytes", memory.PeakWorkingSetBytes);
        WriteNullableNumber("minimumAvailableBytes", memory.MinimumAvailableBytes);
        _json.WriteNumber("admissionWaitSeconds", memory.AdmissionWait.TotalSeconds);
        _json.WriteString("policyId", memory.PolicyId);
        WriteNullableNumber("requiredPhysicalBytes", memory.RequiredPhysicalBytes);
        WriteNullableNumber("requiredCommitBytes", memory.RequiredCommitBytes);
        WriteNullableNumber("minimumAvailableCommitBytes", memory.MinimumAvailableCommitBytes);
        WriteCapacity("admissionCapacity", memory.AdmissionCapacity);
        WriteCapacity("lastCapacity", memory.LastCapacity);
        _json.WriteEndObject();
    }

    /// <summary>Writes external process and job counters without conflating them with host memory.</summary>
    private void WriteWriterMemory(ModelWriterMemoryUsage? memory)
    {
        if (memory is null)
        {
            _json.WriteNull("writerMemory");
            return;
        }

        _json.WriteStartObject("writerMemory");
        WriteNullableNumber("peakPrivateBytes", memory.PeakPrivateBytes);
        WriteNullableNumber("peakWorkingSetBytes", memory.PeakWorkingSetBytes);
        WriteNullableNumber("minimumAvailableBytes", memory.MinimumAvailableBytes);
        WriteNullableNumber("peakJobBytes", memory.PeakJobBytes);
        _json.WriteString("policyId", memory.PolicyId);
        WriteNullableNumber("requiredAvailableCapacityBytes", memory.RequiredAvailableCapacityBytes);
        WriteNullableNumber("requiredPhysicalBytes", memory.RequiredPhysicalBytes);
        WriteNullableNumber("requiredCommitBytes", memory.RequiredCommitBytes);
        WriteNullableNumber("minimumAvailableCommitBytes", memory.MinimumAvailableCommitBytes);
        WriteCapacity("admissionCapacity", memory.AdmissionCapacity);
        WriteCapacity("lastCapacity", memory.LastCapacity);
        _json.WriteEndObject();
    }

    /// <summary>Writes one actual system-capacity tuple without combining independently observed minima.</summary>
    /// <param name="name">The bounded report field identifying admission or the last observation.</param>
    /// <param name="capacity">The complete measured tuple, or null when no such observation is known.</param>
    private void WriteCapacity(string name, SystemMemoryCapacity? capacity)
    {
        if (capacity is null)
        {
            _json.WriteNull(name);
            return;
        }

        _json.WriteStartObject(name);
        _json.WriteString("policyId", capacity.PolicyId);
        _json.WriteBoolean("usesCommitHeadroom", capacity.UsesCommitHeadroom);
        _json.WriteNumber("availablePhysicalBytes", capacity.AvailablePhysicalBytes);
        WriteNullableNumber("committedBytes", capacity.CommittedBytes);
        WriteNullableNumber("commitLimitBytes", capacity.CommitLimitBytes);
        WriteNullableNumber("availableCommitBytes", capacity.AvailableCommitBytes);
        _json.WriteEndObject();
    }

    /// <summary>Preserves missing integer measurements and indices as JSON null.</summary>
    private void WriteNullableNumber(string name, long? value)
    {
        if (value is { } number)
        {
            _json.WriteNumber(name, number);
        }
        else
        {
            _json.WriteNull(name);
        }
    }

    /// <summary>Flushes after a bounded row threshold instead of accumulating an entire large feature table.</summary>
    private ValueTask FlushBoundedAsync()
    {
        return _json.BytesPending >= FlushThresholdBytes
            ? new ValueTask(_json.FlushAsync())
            : ValueTask.CompletedTask;
    }
}
