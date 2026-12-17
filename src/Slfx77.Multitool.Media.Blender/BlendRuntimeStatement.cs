// SPDX-License-Identifier: 0BSD

using System.Globalization;
using System.Text.Json;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Models.Export;

namespace Slfx77.Multitool.Media.Blender;

/// <summary>States which Blender writes the file: planned from the located executable, then as the import reported.</summary>
/// <remarks>
///     <para>
///         Any Blender at or above <see cref="BlenderToolDescriptor.MinimumVersion" /> is accepted. The importer refuses
///         only a Blender that lacks an API the export uses, before it creates scene data, so the runtime is stated,
///         never admitted. Every plan carries one Metadata row, <see cref="Feature" />, on the document element. A write
///         replaces it, keeping its identity, with the version and build the import summary reports; a run whose
///         summary states neither keeps the planned row.
///     </para>
///     <para>
///         Bounds this report computes for Blender 5.1.1 (destination arithmetic, key search, armature and inverse
///         arithmetic) describe the planned arithmetic, not the Blender that runs. The saved file's sampled clip rows
///         are measured in the Blender that wrote it and state that Blender too.
///     </para>
/// </remarks>
internal static class BlendRuntimeStatement
{
    /// <summary>The feature identity of the runtime row on the document element.</summary>
    internal const string Feature = "export/blender-runtime";

    /// <summary>The reason code of the planned row when Blender was located.</summary>
    internal const string LocatedReason = "blend-runtime-located";

    /// <summary>The reason code of the planned row when Blender was not located.</summary>
    internal const string NotLocatedReason = "blend-runtime-not-located";

    /// <summary>The reason code of the written row, stating what the import reported.</summary>
    internal const string ReportedReason = "blend-runtime-reported";

    private const string SummarySchema = "multitool.blender-import/1";

    private const string Planning =
        " Bounds this report computes for Blender 5.1.1 describe the planned arithmetic, not a guarantee about the " +
        "Blender that runs; the saved file's sampled clip rows are measured in the Blender that wrote it.";

    /// <summary>Builds the planned runtime row from the preflight environment, without starting Blender.</summary>
    /// <param name="environment">The plan's environment.</param>
    /// <returns>A Metadata row on the document element.</returns>
    internal static ModelFidelityRow Planned(BlendWriterEnvironment environment)
    {
        ArgumentNullException.ThrowIfNull(environment);
        var target = new SceneElementRef(SceneElementKind.Document);
        var minimum = BlenderToolDescriptor.MinimumVersion.ToString(2);
        if (environment.ExecutablePath is null)
        {
            return new ModelFidelityRow(target, Feature, ModelFidelityOutcome.Metadata, NotLocatedReason,
                string.Create(CultureInfo.InvariantCulture,
                    $"Blender was not located for this plan. Writing the .blend file needs Blender {minimum} or newer; the importer refuses only a Blender that lacks an API this export uses, before it creates scene data, and a write states the version and build the import reports.") +
                Planning);
        }

        var located = environment.ExecutableVersion is { } version
            ? string.Create(CultureInfo.InvariantCulture, $"Blender {version} is located (file metadata")
            : "Blender of unreported version is located (no file metadata";
        return new ModelFidelityRow(target, Feature, ModelFidelityOutcome.Metadata, LocatedReason,
            string.Create(CultureInfo.InvariantCulture,
                $"{located}; Blender is not started to plan). Any Blender {minimum} or newer is accepted: the importer refuses only a Blender that lacks an API this export uses, before it creates scene data. The write replaces this row with the version and build the import reports.") +
            Planning);
    }

    /// <summary>Replaces the planned runtime row with the version and build the import summary reports.</summary>
    /// <param name="report">The write's report, holding the planned runtime row.</param>
    /// <param name="run">The completed import run, whose stdout carries the summary line.</param>
    /// <param name="lease">The pinned measured executable, or null when none was pinned for this write.</param>
    /// <param name="token">Cancels scanning and copying.</param>
    /// <returns>The same identities, with the runtime row stating the reported Blender; unchanged without a report.</returns>
    internal static ModelFidelityReport Resolve(ModelFidelityReport report, BlenderRunResult run,
        BlendExecutableLease? lease, CancellationToken token)
    {
        ArgumentNullException.ThrowIfNull(report);
        ArgumentNullException.ThrowIfNull(run);
        token.ThrowIfCancellationRequested();
        var index = -1;
        for (var row = 0; row < report.Rows.Count; row++)
        {
            if (report.Rows[row].Target.Kind == SceneElementKind.Document && report.Rows[row].FeatureId == Feature)
            {
                index = row;
                break;
            }
        }

        if (index < 0 || ReadSummary(run.StandardOutput, token) is not { } runtime)
        {
            return report;
        }

        var rows = report.Rows.ToArray();
        var planned = rows[index];
        rows[index] = new ModelFidelityRow(planned.Target, planned.FeatureId, ModelFidelityOutcome.Metadata,
            ReportedReason, Describe(runtime, lease));
        return new ModelFidelityReport(rows, token);
    }

    /// <summary>States the reported runtime and whether its executable is one of the measured images.</summary>
    /// <param name="runtime">The version and build the import reported.</param>
    /// <param name="lease">The pinned measured executable, or null.</param>
    /// <returns>The written row's description.</returns>
    internal static string Describe(BlendRuntimeIdentity runtime, BlendExecutableLease? lease)
    {
        ArgumentNullException.ThrowIfNull(runtime);
        string image;
        if (lease is not null)
        {
            image = string.Create(CultureInfo.InvariantCulture,
                $"Its executable is a measured image (SHA-256 {lease.Profile.ExecutableSha256}), held unchanged for this write.");
        }
        else if (BlendRuntimeQualification.Measured.Any(entry =>
                     entry.Version == runtime.Version.ToString(3) && entry.BuildHash == runtime.BuildHash))
        {
            image = "Its version and build are those of the measured 5.1.1 images; its executable was not compared " +
                    "with them, which only a skinned native layout does.";
        }
        else
        {
            image = "It is not one of the measured 5.1.1 images.";
        }

        return string.Create(CultureInfo.InvariantCulture,
            $"{runtime} wrote this file; the import reported this version and build. {image} Any Blender {BlenderToolDescriptor.MinimumVersion.ToString(2)} or newer is accepted, and the importer checked the Blender API this export uses before it created scene data.") +
               Planning;
    }

    /// <summary>Reads the version and build from the one import summary line among ordinary logs.</summary>
    /// <param name="output">The run's bounded stdout.</param>
    /// <param name="token">Cancels the line scan.</param>
    /// <returns>The reported identity, or null when no single well-formed summary states one.</returns>
    internal static BlendRuntimeIdentity? ReadSummary(string? output, CancellationToken token)
    {
        if (string.IsNullOrEmpty(output) || output.Length > BlenderRun.MaximumStandardOutputBytes)
        {
            return null;
        }

        BlendRuntimeIdentity? found = null;
        var summaries = 0;
        foreach (var rawLine in output.AsSpan().EnumerateLines())
        {
            token.ThrowIfCancellationRequested();
            var line = rawLine.Trim();
            if (line.IsEmpty || line[0] != '{' || !line.Contains(SummarySchema, StringComparison.Ordinal))
            {
                continue;
            }

            summaries++;
            found = ReadLine(line);
        }

        return summaries == 1 ? found : null;
    }

    /// <summary>Reads one summary line's version and build, or null when the line states neither exactly once.</summary>
    private static BlendRuntimeIdentity? ReadLine(ReadOnlySpan<char> line)
    {
        try
        {
            using var json = JsonDocument.Parse(line.ToString(),
                new JsonDocumentOptions { MaxDepth = 16, AllowDuplicateProperties = false });
            var root = json.RootElement;
            if (root.ValueKind != JsonValueKind.Object ||
                !root.TryGetProperty("schema", out var schema) || schema.ValueKind != JsonValueKind.String ||
                schema.GetString() != SummarySchema ||
                !root.TryGetProperty("blenderVersion", out var version) ||
                !root.TryGetProperty("buildHash", out var build))
            {
                return null;
            }

            return BlendRuntimeIdentity.Read(version, build);
        }
        catch (Exception error) when (error is JsonException or InvalidDataException)
        {
            return null;
        }
    }
}
