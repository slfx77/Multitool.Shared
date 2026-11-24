// SPDX-License-Identifier: 0BSD

using System.Globalization;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Models.Export;

namespace Slfx77.Multitool.Media.Models;

/// <summary>
///     Builds the document's saved-pose fidelity row: planned at admission for every document the saved-pose check
///     measures and replaced at write time by the worst case measured in the saved file, or stated unmeasured when
///     clips are written and none is sampled.
/// </summary>
/// <remarks>
///     <para>
///         The row keeps one identity from planning to the result, so the registry's feature census holds. The limit
///         is 0.5 mm times the export scale. Planned, the row is Approximated and its observed error states that
///         limit as the target of the measurement, not as a measurement. Measured, the observed error is the worst
///         distance: within the limit the row stays Approximated; beyond it the row is Degraded, its observed error
///         exceeds its maximum, and its description names the worst vertex, clip and time. A Degraded file is
///         published, not refused. A planned or measured row also names every written clip that was not sampled.
///     </para>
///     <para>
///         Unmeasured, the row is Metadata with no bounds: no measurement exists to be Approximated within a bound,
///         and nothing is known to be wrong to call it Degraded, so it neither claims nor denies a position bound and
///         says why the clips were not sampled. The same row is planned and written, so the file's carrier, the
///         resolved plan and the conversion result agree.
///     </para>
///     <para>
///         The file's own multitoolFidelity carrier is written before the file is staged, so it holds the planned row
///         even when the measurement degrades the file. Only the conversion result holds the measured row, and both
///         descriptions say so.
///     </para>
/// </remarks>
internal static class ModelGlbSavedPoseFidelity
{
    /// <summary>The feature identity of the saved-pose row on the document.</summary>
    internal const string FeatureId = "animation/saved-pose-position";

    /// <summary>The reason code of the row as planned, before the saved file exists.</summary>
    internal const string PlannedReason = "animation.saved-pose-planned";

    /// <summary>The reason code of the row after the saved file was measured within the limit.</summary>
    internal const string MeasuredReason = "animation.saved-pose-measured";

    /// <summary>The reason code of the row after the saved file was measured beyond the limit.</summary>
    internal const string ExceededReason = "animation.saved-pose-exceeded";

    /// <summary>The reason code of the row when clips are written and none of them is sampled.</summary>
    internal const string UnmeasuredReason = "animation.saved-pose-unmeasured";

    private const string Domain = "largest saved-file vertex distance from the source over the sampled clip times";
    private const string Unit = "output-coordinate units";

    private const string Method =
        "Before publication the writer reads the staged file back through its standard glTF channels only and " +
        "compares every vertex it emits in the default scene with the source at every key time and at 32 equal " +
        "steps between adjacent key times of each sampled clip; both are posed before any camera-facing " +
        "presentation, which the file does not store. A file with a vertex farther than the limit is still " +
        "published, with this row Degraded and naming the worst vertex, clip and time. A file is refused only when " +
        "it cannot be measured: the reread or the draw correspondence fails, no vertex is compared, or a position " +
        "is not finite in the source or the saved file. Only positions are compared: clip normals are not checked, " +
        "so a clip whose transform becomes singular between keys, leaving its normals undefined there, is " +
        "published when its positions match.";

    /// <summary>The element the row describes: the whole document.</summary>
    internal static SceneElementRef Target => new(SceneElementKind.Document);

    /// <summary>Plans the document's saved-pose row from the clip selection.</summary>
    /// <param name="selection">The selection admission made, the same one the write makes.</param>
    /// <param name="scale">The export scale applied to the 0.5 mm limit.</param>
    /// <returns>
    ///     The planned row when a clip is sampled, the unmeasured row when clips are written and none is sampled, or
    ///     null when no clip is written as a standard animation.
    /// </returns>
    internal static ModelFidelityRow? Plan(ModelGlbSavedPoseSelection selection, double scale)
    {
        ArgumentNullException.ThrowIfNull(selection);
        if (selection.WrittenClips.Count == 0)
        {
            return null;
        }

        return selection.IsUnmeasured ? Unmeasured(selection.Unsampled!) : Planned(scale, selection.Unsampled);
    }

    /// <summary>Creates the row reserved at planning, before any file exists.</summary>
    /// <param name="scale">The export scale applied to the 0.5 mm limit.</param>
    /// <param name="unsampled">The statement naming the written clips not sampled, or null when none.</param>
    /// <returns>An Approximated row whose observed error states the limit the measurement is held to.</returns>
    internal static ModelFidelityRow Planned(double scale, string? unsampled = null)
    {
        var limit = ModelGlbSavedPoseAcceptance.LimitMetres * scale;
        return new ModelFidelityRow(Target, FeatureId, ModelFidelityOutcome.Approximated, PlannedReason,
            Method + Note(unsampled) + " The value is measured in the saved file at write time; until then the " +
            "observed error is the limit the measurement is held to, not a measurement, and a write that measures " +
            "more reports this row as Degraded. The saved file's own multitoolFidelity carrier holds this planned " +
            "row, because it is written before the measurement exists, so it cannot show a Degraded measurement; the " +
            "conversion result carries the measured row.",
            new ModelFidelityBounds(Domain, Unit, limit, limit));
    }

    /// <summary>Creates the row of a document whose written clips are none of them sampled.</summary>
    /// <param name="unsampled">The statement naming the written clips and why they are not sampled.</param>
    /// <returns>A Metadata row with no bounds, the same at planning and in the conversion result.</returns>
    /// <exception cref="ArgumentException">The statement is null, empty or blank.</exception>
    internal static ModelFidelityRow Unmeasured(string unsampled)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(unsampled);
        return new ModelFidelityRow(Target, FeatureId, ModelFidelityOutcome.Metadata, UnmeasuredReason,
            "Not measured: the writer does not compare this file's clip positions with the source, so this row " +
            "states no position bound and none is implied. " + unsampled + " The clips are still written, as their " +
            "animation rows describe; nothing here is known to be wrong, and the row is Metadata because no " +
            "measurement exists that could be Approximated or Degraded. The saved file's own multitoolFidelity " +
            "carrier holds this same row.");
    }

    /// <summary>Creates the measured row from a scan that measured the file, within the limit or beyond it.</summary>
    /// <param name="scan">The measured scan of the staged file, with no non-finite position.</param>
    /// <param name="worst">The source draw of the worst vertex.</param>
    /// <param name="clipCount">The number of clips that were sampled.</param>
    /// <param name="clipName">The worst clip's display name, already bounded in length.</param>
    /// <param name="scale">The export scale applied to the 0.5 mm limit.</param>
    /// <param name="unsampled">The statement naming the written clips not sampled, or null when none.</param>
    /// <returns>
    ///     An Approximated row within the limit, or a Degraded row beyond it; either way the observed error is the
    ///     measured worst distance and the description names the worst vertex, clip and time.
    /// </returns>
    /// <exception cref="ArgumentException">The scan saw a non-finite position or compared nothing.</exception>
    internal static ModelFidelityRow Measured(SceneVertexDeviationScan scan, ScenePoseInstance worst, int clipCount,
        string clipName, double scale, string? unsampled = null)
    {
        ArgumentNullException.ThrowIfNull(scan);
        ArgumentNullException.ThrowIfNull(clipName);
        if (scan.HasNonFinite || !scan.HasWorst)
        {
            throw new ArgumentException("Only a scan that measured the file has a row.", nameof(scan));
        }

        var limit = ModelGlbSavedPoseAcceptance.LimitMetres * scale;
        var exceeded = scan.ExceedsLimit;
        var finding = exceeded
            ? "the worst vertex is {3:R} mm from its source, beyond the limit of {4:R} mm,"
            : "the worst vertex is {3:R} mm from its source (limit {4:R} mm)";
        var outcome = exceeded
            ? " The file exceeds the limit and is published as degraded, not refused."
            : string.Empty;
        var description = string.Format(CultureInfo.InvariantCulture,
            "{0} Measured in the saved file at write time over {1} sampled clip(s) and {2} vertex samples: " + finding +
            " in clip {5} '{6}' at t = {7:R} s, instance {8} (node {9}, mesh {10}, primitive {11}), vertex {12}." +
            outcome + " The saved file's own multitoolFidelity carrier holds the planned row, written before this " +
            "measurement existed.",
            Method, clipCount, scan.PairCount, scan.WorstDistance / scale * 1000, limit / scale * 1000,
            scan.WorstClipIndex, clipName, scan.WorstTimeSeconds, scan.WorstInstanceIndex, worst.NodeIndex,
            worst.MeshIndex, worst.PrimitiveIndex, scan.WorstVertexIndex) + Note(unsampled);
        // A Degraded row may state an observed error above its maximum; only Approximated must lie within it.
        return new ModelFidelityRow(Target, FeatureId,
            exceeded ? ModelFidelityOutcome.Degraded : ModelFidelityOutcome.Approximated,
            exceeded ? ExceededReason : MeasuredReason, description,
            new ModelFidelityBounds(Domain, Unit, limit, scan.WorstDistance));
    }

    /// <summary>Replaces the planned saved-pose row of a report by the measured row, keeping every other row.</summary>
    /// <param name="report">The report holding exactly one planned saved-pose row.</param>
    /// <param name="measured">The measured row with the same identity.</param>
    /// <param name="cancellationToken">Cancels copying the rows.</param>
    /// <returns>A report with the same identities in the same order.</returns>
    /// <exception cref="InvalidDataException">The report has no planned saved-pose row.</exception>
    internal static ModelFidelityReport Replace(ModelFidelityReport report, ModelFidelityRow measured,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(report);
        ArgumentNullException.ThrowIfNull(measured);
        var target = Target;
        var found = false;
        var rows = new ModelFidelityRow[report.Rows.Count];
        for (var index = 0; index < rows.Length; index++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var row = report.Rows[index];
            if (row.Target == target && row.FeatureId == FeatureId)
            {
                found = true;
                row = measured;
            }

            rows[index] = row;
        }

        // Admission plans the row by the same clip selection as the check, so a missing row is a defect.
        if (!found)
        {
            throw new InvalidDataException("The planned report has no saved-pose row to complete.");
        }

        return new ModelFidelityReport(rows, cancellationToken);
    }

    /// <summary>Formats the statement naming the written clips not sampled as a sentence to append.</summary>
    /// <param name="unsampled">The statement, or null when every written clip is sampled.</param>
    /// <returns>The statement after one space, or an empty string.</returns>
    private static string Note(string? unsampled)
    {
        return unsampled is null ? string.Empty : " " + unsampled;
    }
}
