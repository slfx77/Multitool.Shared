// SPDX-License-Identifier: 0BSD

using System.Text.Json;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Models.Export;

namespace Slfx77.Multitool.Media.Blender;

/// <summary>Requires Blender's measured static bind errors before a projected output can be published.</summary>
internal static class BlendBindProjectionReceipt
{
    private const string SummarySchema = "multitool.blender-import/1";

    private const string MeasuredDescription =
        " Blender's static dependency-graph world positions were compared with the original skin after import; the reported maximum is the measured output error in meters. Posed error is not established.";

    /// <summary>Replaces only projected-bind numerical evidence with the actual evaluated output error.</summary>
    /// <param name="plan">The admitted source, skin-ordered projection decisions and feature report.</param>
    /// <param name="run">The completed process's bounded retained stdout.</param>
    /// <param name="token">Cancels plan validation, log scanning and report copying.</param>
    /// <returns>The original resolved report without projections, otherwise an independent report with measured bind bounds.</returns>
    /// <exception cref="InvalidDataException">
    ///     Projection rows or the unique runtime receipt are missing, inconsistent,
    ///     malformed or outside the budget.
    /// </exception>
    /// <exception cref="OperationCanceledException">Receipt validation is canceled before publication.</exception>
    internal static ModelFidelityReport Resolve(BlendWritePlan plan, BlenderRunResult run, CancellationToken token)
    {
        ArgumentNullException.ThrowIfNull(plan);
        ArgumentNullException.ThrowIfNull(run);
        token.ThrowIfCancellationRequested();
        var report = BlendAdmission.Resolve(plan, plan.BlendEnvironment, token);
        return Resolve(plan, run, report, token);
    }

    /// <summary>Replaces only measured bind evidence while preserving the caller's already resolved report.</summary>
    /// <param name="plan">The exact source, original feature identities and skin-ordered projection decisions.</param>
    /// <param name="run">The completed process's bounded retained stdout.</param>
    /// <param name="report">The complete report used to construct this output package, with unchanged planned targets.</param>
    /// <param name="token">Cancels identity validation, receipt parsing and result publication.</param>
    /// <returns>The same report without projections; otherwise its unchanged rows plus measured projected-bind rows.</returns>
    /// <exception cref="InvalidDataException">Report identities, projection evidence or the measured receipt are inconsistent.</exception>
    internal static ModelFidelityReport Resolve(BlendWritePlan plan, BlenderRunResult run, ModelFidelityReport report,
        CancellationToken token)
    {
        ArgumentNullException.ThrowIfNull(plan);
        ArgumentNullException.ThrowIfNull(run);
        ArgumentNullException.ThrowIfNull(report);
        token.ThrowIfCancellationRequested();
        RequireResolvedIdentities(plan.Fidelity, report, token);
        var rowIndices = ValidatePlan(plan, report, token);
        if (rowIndices.All(static index => index < 0))
        {
            return report;
        }

        var errors = ReadReceipt(run.StandardOutput, plan.Recipe.BindProjections, token);
        var rows = report.Rows.ToArray();
        for (var skin = 0; skin < rowIndices.Length; skin++)
        {
            token.ThrowIfCancellationRequested();
            if (rowIndices[skin] < 0)
            {
                continue;
            }

            var row = rows[rowIndices[skin]];
            if (row.Description.Length > 8192 - MeasuredDescription.Length)
            {
                throw Invalid(
                    "The projected bind description cannot retain its measured validation within the row text budget.");
            }

            rows[rowIndices[skin]] = new ModelFidelityRow(row.Target, row.FeatureId, row.Outcome, row.ReasonCode,
                row.Description + MeasuredDescription, BlendFidelityBounds.Position(plan.Options.Scale, errors[skin]));
        }

        return new ModelFidelityReport(rows, token);
    }

    /// <summary>Preserves the registry's feature-identity contract and the plan's already validated source targets.</summary>
    /// <param name="planned">The complete original feature identities.</param>
    /// <param name="report">The completed report to publish or package.</param>
    /// <param name="token">Cancels bounded identity comparisons.</param>
    /// <exception cref="InvalidDataException">Features are missing, substituted or still pending.</exception>
    internal static void RequireResolvedIdentities(ModelFidelityReport planned, ModelFidelityReport report,
        CancellationToken token)
    {
        if (report.PendingCount != 0 || report.Rows.Count != planned.Rows.Count)
        {
            throw Invalid("The resolved bind report must account for every planned feature without pending rows.");
        }

        if (ReferenceEquals(planned, report))
        {
            return;
        }

        var identities = new HashSet<(SceneElementRef Target, string Feature)>();
        foreach (var row in planned.Rows)
        {
            token.ThrowIfCancellationRequested();
            identities.Add((row.Target, row.FeatureId));
        }

        foreach (var row in report.Rows)
        {
            token.ThrowIfCancellationRequested();
            if (!identities.Remove((row.Target, row.FeatureId)))
            {
                throw Invalid("The resolved bind report changes a planned source target or feature identity.");
            }
        }
    }

    /// <summary>Maps every projection to its exact approximated bind row and rejects stale recipe lengths or bounds.</summary>
    private static int[] ValidatePlan(BlendWritePlan plan, ModelFidelityReport report, CancellationToken token)
    {
        var projections = plan.Recipe.BindProjections;
        if (projections.Count != plan.Document.Skins.Count || projections.Count > ModelFidelityReport.MaximumRows)
        {
            throw Invalid(
                "The projection vector must match the complete document skin count within the fidelity row budget.");
        }

        var rows = new int[projections.Count];
        Array.Fill(rows, -1);
        var bounds = BlendFidelityBounds.Position(plan.Options.Scale);
        for (var index = 0; index < report.Rows.Count; index++)
        {
            token.ThrowIfCancellationRequested();
            var row = report.Rows[index];
            var projectedReason = row.ReasonCode == BlendReasonCodes.BindProjected;
            if (row.Target.Kind != SceneElementKind.Skin || row.FeatureId != "bind")
            {
                if (projectedReason)
                {
                    throw Invalid("A projected-bind reason belongs to a different feature or target.");
                }

                continue;
            }

            if (row.Target.Index is not { } skin || (uint)skin >= (uint)projections.Count)
            {
                throw Invalid("A bind row must retain a valid original skin identity.");
            }

            if (projections[skin] is not { } projection)
            {
                if (projectedReason)
                {
                    throw Invalid("A projected bind row has no corresponding projection.");
                }

                continue;
            }

            if (rows[skin] >= 0 || row.Outcome != ModelFidelityOutcome.Approximated || !projectedReason ||
                row.Bounds is not { Domain: "position", Unit: "m" } rowBounds ||
                !double.IsFinite(projection.MaximumErrorMeters) || projection.MaximumErrorMeters < 0 ||
                projection.MaximumAllowedErrorMeters != bounds.MaximumError ||
                rowBounds.MaximumError != projection.MaximumAllowedErrorMeters ||
                rowBounds.ObservedError != projection.MaximumErrorMeters)
            {
                throw Invalid(
                    "A projection does not match its approximated bind row, analytic admission error or position budget.");
            }

            rows[skin] = index;
        }

        for (var skin = 0; skin < projections.Count; skin++)
        {
            token.ThrowIfCancellationRequested();
            if (projections[skin] is not null && rows[skin] < 0)
            {
                throw Invalid("A projected skin is missing its approximated bind row.");
            }
        }

        return rows;
    }

    /// <summary>Reads one object-shaped JSON summary line among ordinary logs without retaining a JSON document.</summary>
    private static double[] ReadReceipt(string output, IReadOnlyList<BlendBindProjection?> projections,
        CancellationToken token)
    {
        if (output is null || output.Length > BlenderRun.MaximumStandardOutputBytes)
        {
            throw Invalid("The retained stdout exceeds the bounded receipt text allowance.");
        }

        double[]? errors = null;
        foreach (var rawLine in output.AsSpan().EnumerateLines())
        {
            token.ThrowIfCancellationRequested();
            var line = rawLine.Trim();
            if (line.IsEmpty || line[0] != '{')
            {
                continue;
            }

            using var json = ParseLine(line);
            if (json is null || !IsSummary(json.RootElement, token))
            {
                continue;
            }

            if (errors is not null)
            {
                throw Invalid("Blender emitted more than one import summary.");
            }

            errors = ReadErrors(json.RootElement, projections, token);
        }

        token.ThrowIfCancellationRequested();
        return errors ?? throw Invalid("Blender did not emit the required import summary with measured bind errors.");
    }

    /// <summary>Parses bounded single-line JSON, allowing unrelated non-JSON logs but rejecting malformed import receipts.</summary>
    private static JsonDocument? ParseLine(ReadOnlySpan<char> line)
    {
        try
        {
            return JsonDocument.Parse(line.ToString(), new JsonDocumentOptions { MaxDepth = 16 });
        }
        catch (JsonException error)
        {
            if (line.Contains("multitool.blender-import", StringComparison.Ordinal))
            {
                throw new InvalidDataException("Blender emitted a malformed bind-projection summary.", error);
            }

            return null;
        }
    }

    /// <summary>Recognizes the supported import schema while rejecting duplicate schema properties and unexpected revisions.</summary>
    private static bool IsSummary(JsonElement root, CancellationToken token)
    {
        var schemaCount = 0;
        var recognized = false;
        var unexpectedRevision = false;
        foreach (var property in root.EnumerateObject())
        {
            token.ThrowIfCancellationRequested();
            if (!property.NameEquals("schema"))
            {
                continue;
            }

            schemaCount++;
            if (property.Value.ValueKind != JsonValueKind.String)
            {
                continue;
            }

            var schema = property.Value.GetString()!;
            recognized |= schema == SummarySchema;
            unexpectedRevision |= schema.StartsWith("multitool.blender-import/", StringComparison.Ordinal) &&
                                  schema != SummarySchema;
        }

        if (unexpectedRevision || (recognized && schemaCount != 1))
        {
            throw Invalid("Blender's import summary has a duplicate schema or unsupported schema revision.");
        }

        return recognized;
    }

    /// <summary>Requires one finite, nonnegative measured error per projected skin and no other records.</summary>
    private static double[] ReadErrors(JsonElement summary, IReadOnlyList<BlendBindProjection?> projections,
        CancellationToken token)
    {
        var records = RequiredProperty(summary, "bindProjectionErrors", token);
        if (records.ValueKind != JsonValueKind.Array || records.GetArrayLength() > projections.Count)
        {
            throw Invalid("The bind-projection errors must be a bounded array of projected skin records.");
        }

        var errors = new double[projections.Count];
        Array.Fill(errors, double.NaN);
        foreach (var record in records.EnumerateArray())
        {
            token.ThrowIfCancellationRequested();
            if (record.ValueKind != JsonValueKind.Object)
            {
                throw Invalid("A bind-projection error record is not an object.");
            }

            var index = RequiredProperty(record, "skinIndex", token);
            var error = RequiredProperty(record, "maximumErrorMeters", token);
            if (index.ValueKind != JsonValueKind.Number || !index.TryGetInt32(out var skin) ||
                (uint)skin >= (uint)projections.Count || projections[skin] is not { } projection)
            {
                throw Invalid("A bind-projection receipt identifies an invalid or unprojected skin.");
            }

            if (!double.IsNaN(errors[skin]))
            {
                throw Invalid("Blender reported the same projected skin more than once.");
            }

            if (error.ValueKind != JsonValueKind.Number || !error.TryGetDouble(out var measured) ||
                !double.IsFinite(measured) || measured < 0 || measured > projection.MaximumAllowedErrorMeters)
            {
                throw Invalid("A measured bind-projection error is invalid or exceeds its admitted position budget.");
            }

            errors[skin] = measured;
        }

        for (var skin = 0; skin < projections.Count; skin++)
        {
            token.ThrowIfCancellationRequested();
            if (projections[skin] is not null && double.IsNaN(errors[skin]))
            {
                throw Invalid("Blender omitted a projected skin's measured error.");
            }
        }

        return errors;
    }

    /// <summary>Finds exactly one required property, rejecting JSON's otherwise ambiguous duplicate-key behavior.</summary>
    private static JsonElement RequiredProperty(JsonElement value, string name, CancellationToken token)
    {
        JsonElement result = default;
        var found = false;
        foreach (var property in value.EnumerateObject())
        {
            token.ThrowIfCancellationRequested();
            if (!property.NameEquals(name))
            {
                continue;
            }

            if (found)
            {
                throw Invalid("A bind-projection summary or record contains a duplicate required property.");
            }

            result = property.Value;
            found = true;
        }

        return found ? result : throw Invalid("A bind-projection summary or record is missing a required property.");
    }

    /// <summary>Creates a bounded failure message without echoing process-controlled stdout.</summary>
    private static InvalidDataException Invalid(string detail)
    {
        return new InvalidDataException("Blender bind-projection validation failed: " + detail);
    }
}
