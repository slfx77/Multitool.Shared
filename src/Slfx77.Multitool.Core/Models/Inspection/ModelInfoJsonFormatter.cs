using System.Text.Json;
using System.Text.Json.Serialization.Metadata;
using Slfx77.Multitool.Core.Models.Export;

namespace Slfx77.Multitool.Core.Models.Inspection;

/// <summary>Streams the invariant multitool.mesh-info/1 schema without serializing source owners or model payloads.</summary>
public static class ModelInfoJsonFormatter
{
    /// <summary>Writes one object at the caller's current JSON position and flushes bounded metadata rows.</summary>
    /// <param name="destination">The borrowed JSON writer, left open; it can also be positioned within an array.</param>
    /// <param name="result">The retired inspection with exact source identity and metadata.</param>
    /// <param name="verbose">Includes source census rows, layers, basis and every fidelity row.</param>
    /// <param name="cancellationToken">Cancels between metadata records; partial JSON is not rolled back.</param>
    /// <exception cref="OperationCanceledException">Output was canceled.</exception>
    /// <remarks>
    ///     Geometry, image bytes, writer plans and failed-disposal handles are never serialized.
    ///     Text metadata and individual rows retain their existing contract limits; collections flush incrementally.
    /// </remarks>
    public static void Write(Utf8JsonWriter destination, ModelInfoResult result, bool verbose = false,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(destination);
        ArgumentNullException.ThrowIfNull(result);
        cancellationToken.ThrowIfCancellationRequested();
        destination.WriteStartObject();
        destination.WriteString("schema", "multitool.mesh-info/1");
        destination.WriteString("file", result.File);
        destination.WriteStartObject("source");
        destination.WriteString("sourceId", result.Reference.SourceId);
        destination.WriteString("path", result.Reference.Path);
        destination.WriteString("occurrenceId", result.Reference.OccurrenceId);
        destination.WriteString("provenance", result.Provenance);
        destination.WriteEndObject();
        destination.WriteString("status", result.Status.ToString());
        destination.WriteString("reason", result.Reason);
        destination.WriteNumber("exitCode", result.ExitCode);
        destination.WriteNumber("elapsedSeconds", result.Elapsed.TotalSeconds);
        destination.WriteString("cleanupFailure", result.CleanupFailure);
        if (result.Document is { } document)
        {
            destination.WriteString("format", document.Format);
            destination.WriteString("formatEvidence", result.FormatEvidence);
            destination.WriteString("name", document.Name);
            destination.WriteString("documentIdentity", document.SourceIdentity);
            destination.WritePropertyName("units");
            if (document.Units is { } units)
            {
                Serialize(destination, units, ModelInfoJsonContext.Default.SceneUnits);
            }
            else
            {
                destination.WriteNullValue();
            }

            destination.WriteBoolean("unitsEstablished",
                document.Units is { Provenance: not SceneValueProvenance.Unknown });
            destination.WriteNumber("vertices", document.Vertices);
            destination.WriteNumber("faces", document.Faces);
            destination.WriteBoolean("isAnimated", document.IsAnimated);
            destination.WriteBoolean("hasSkeleton", document.HasSkeleton);
            destination.WriteNumber("numAnimations", document.NumAnimations);
            destination.WriteNumber("numCameras", document.NumCameras);
            destination.WriteStartArray("textures");
            foreach (var texture in document.Textures)
            {
                cancellationToken.ThrowIfCancellationRequested();
                Serialize(destination, texture, ModelInfoJsonContext.Default.ModelTextureInfo);
            }

            destination.WriteEndArray();
            if (document.MaterialPreparationRequirements.Count > 0)
            {
                destination.WriteStartArray("materialPreparation");
                foreach (var preparation in document.MaterialPreparationRequirements)
                {
                    cancellationToken.ThrowIfCancellationRequested();
                    Serialize(destination, preparation, ModelInfoJsonContext.Default.ModelMaterialPreparationInfo);
                }

                destination.WriteEndArray();
            }

            if (verbose)
            {
                WriteDocumentDetails(destination, document, cancellationToken);
            }
        }

        WriteCoverage(destination, result, verbose, cancellationToken);
        WriteWriters(destination, result, verbose, cancellationToken);
        destination.WritePropertyName("memory");
        if (result.Memory is { } memory)
        {
            Serialize(destination, memory, ModelInfoJsonContext.Default.ModelMemoryUsage);
        }
        else
        {
            destination.WriteNullValue();
        }

        cancellationToken.ThrowIfCancellationRequested();
        destination.WriteEndObject();
        destination.Flush();
    }

    /// <summary>Writes basis and exact layer membership incrementally, preserving source defaults and ordering.</summary>
    private static void WriteDocumentDetails(Utf8JsonWriter destination, ModelInfoDocument document,
        CancellationToken cancellationToken)
    {
        destination.WriteNumber("nativeStateCount", document.NativeStateCount);
        destination.WritePropertyName("basis");
        if (document.Basis is { } basis)
        {
            Serialize(destination, basis, ModelInfoJsonContext.Default.SceneSourceBasis);
        }
        else
        {
            destination.WriteNullValue();
        }

        destination.WriteStartArray("layers");
        foreach (var layer in document.Layers)
        {
            cancellationToken.ThrowIfCancellationRequested();
            destination.WriteStartObject();
            destination.WriteString("id", layer.Id);
            destination.WriteString("label", layer.Label);
            destination.WriteBoolean("defaultOn", layer.DefaultOn);
            destination.WriteString("sourceKind", layer.SourceKind);
            destination.WriteString("exclusiveGroup", layer.ExclusiveGroup);
            destination.WriteStartArray("members");
            foreach (var member in layer.Members)
            {
                cancellationToken.ThrowIfCancellationRequested();
                destination.WriteNumberValue(member);
                FlushIfNeeded(destination);
            }

            destination.WriteEndArray();
            destination.WriteEndObject();
            FlushIfNeeded(destination);
        }

        destination.WriteEndArray();
    }

    /// <summary>Writes the independent census denominator and, when requested, every source classification.</summary>
    private static void WriteCoverage(Utf8JsonWriter destination, ModelInfoResult result, bool verbose,
        CancellationToken cancellationToken)
    {
        destination.WritePropertyName("coverage");
        if (result.Coverage is not { } coverage)
        {
            destination.WriteNullValue();
            return;
        }

        destination.WriteStartObject();
        destination.WriteNumber("total", coverage.TotalCount);
        destination.WriteNumber("typed", coverage.TypedCount);
        destination.WriteNumber("nativeOnly", coverage.NativeOnlyCount);
        destination.WriteNumber("dropped", coverage.DroppedCount);
        destination.WriteString("evidence", coverage.CensusEvidence);
        if (verbose)
        {
            destination.WriteStartArray("elements");
            foreach (var element in coverage.Elements)
            {
                cancellationToken.ThrowIfCancellationRequested();
                Serialize(destination, element, ModelInfoJsonContext.Default.ModelSourceElement);
            }

            destination.WriteEndArray();
            destination.WriteStartArray("classifications");
            foreach (var row in coverage.Classifications)
            {
                cancellationToken.ThrowIfCancellationRequested();
                Serialize(destination, row, ModelInfoJsonContext.Default.ModelSourceClassification);
            }

            destination.WriteEndArray();
        }

        destination.WriteEndObject();
    }

    /// <summary>Writes each selected writer's independent status, complete counts and optional detailed feature rows.</summary>
    private static void WriteWriters(Utf8JsonWriter destination, ModelInfoResult result, bool verbose,
        CancellationToken cancellationToken)
    {
        destination.WriteStartArray("writers");
        foreach (var writer in result.Writers)
        {
            cancellationToken.ThrowIfCancellationRequested();
            destination.WriteStartObject();
            destination.WriteString("format", writer.Format);
            destination.WriteString("failure", writer.Failure);
            destination.WriteString("executablePath", writer.ExecutablePath);
            destination.WriteString("executableVersion", writer.ExecutableVersion?.ToString());
            destination.WritePropertyName("requiresExecutable");
            if (writer.RequiresExecutable is { } required)
            {
                destination.WriteBooleanValue(required);
            }
            else
            {
                destination.WriteNullValue();
            }

            destination.WritePropertyName("executableLocated");
            if (writer.ExecutableLocated is { } located)
            {
                destination.WriteBooleanValue(located);
            }
            else
            {
                destination.WriteNullValue();
            }

            destination.WritePropertyName("fidelity");
            if (writer.Fidelity is not { } fidelity)
            {
                destination.WriteNullValue();
            }
            else
            {
                destination.WriteStartObject();
                foreach (var outcome in Enum.GetValues<ModelFidelityOutcome>())
                {
                    destination.WriteNumber(outcome.ToString().ToLowerInvariant(), fidelity.Count(outcome));
                }

                destination.WriteNumber("pending", fidelity.PendingCount);
                if (verbose)
                {
                    destination.WriteStartArray("rows");
                    foreach (var row in fidelity.Rows)
                    {
                        cancellationToken.ThrowIfCancellationRequested();
                        Serialize(destination, row, ModelInfoJsonContext.Default.ModelFidelityRow);
                    }

                    destination.WriteEndArray();
                }

                destination.WriteEndObject();
            }

            destination.WriteEndObject();
            FlushIfNeeded(destination);
        }

        destination.WriteEndArray();
    }

    /// <summary>Serializes one bounded leaf using generated metadata and drains accumulated output periodically.</summary>
    private static void Serialize<T>(Utf8JsonWriter destination, T value, JsonTypeInfo<T> metadata)
    {
        JsonSerializer.Serialize(destination, value, metadata);
        FlushIfNeeded(destination);
    }

    /// <summary>Bounds collection buffering without closing or replacing the caller's JSON writer.</summary>
    private static void FlushIfNeeded(Utf8JsonWriter destination)
    {
        if (destination.BytesPending >= 64 * 1024)
        {
            destination.Flush();
        }
    }
}
