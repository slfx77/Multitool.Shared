// SPDX-License-Identifier: 0BSD

using System.Globalization;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Models.Export;

namespace Slfx77.Multitool.Media.Models;

/// <summary>
///     Builds the document's saved-pose normal row: planned at admission beside the saved-pose position row
///     (<see cref="ModelGlbSavedPoseFidelity" />) and replaced at write time by the worst normal angle measured in the
///     saved file, or stated unmeasured.
/// </summary>
/// <remarks>
///     <para>
///         The limit is 0.1 degree, the angular limit of the static normal row and of the removed animated proof rows.
///         Planned, the row is Approximated with the limit as the target of the measurement, not as a measurement.
///         Measured within the limit it stays Approximated; beyond it the row is Degraded, its observed error exceeds
///         its maximum and its description names the worst vertex, clip and time. A Degraded file is published.
///     </para>
///     <para>
///         The row states the reader rule it measures (<see cref="ModelGlbSavedPoseNormals" />), because glTF 2.0 does
///         not define how a normal is carried through a blended skin matrix, and it also states the worst angle of the
///         rule that inverts each vertex's blended matrix instead.
///     </para>
///     <para>
///         Unmeasured, the row is Metadata with no bounds: no clip is sampled, or no emitted draw has a defined vertex
///         normal to compare. The file's own multitoolFidelity carrier holds the planned row, as for positions.
///     </para>
/// </remarks>
internal static class ModelGlbSavedNormalFidelity
{
    /// <summary>The feature identity of the saved-pose normal row on the document.</summary>
    internal const string FeatureId = "animation/saved-pose-normal";

    /// <summary>The reason code of the row as planned.</summary>
    internal const string PlannedReason = "animation.saved-pose-normal-planned";

    /// <summary>The reason code of the row measured within the limit.</summary>
    internal const string MeasuredReason = "animation.saved-pose-normal-measured";

    /// <summary>The reason code of the row measured beyond the limit.</summary>
    internal const string ExceededReason = "animation.saved-pose-normal-exceeded";

    /// <summary>The reason code of the row when no normal is compared.</summary>
    internal const string UnmeasuredReason = "animation.saved-pose-normal-unmeasured";

    /// <summary>The largest accepted angle between a saved normal and its source, in degrees.</summary>
    internal const double LimitDegrees = .1;

    private const string Domain = "largest saved-file vertex normal angle from the source over the sampled clip times";
    private const string Unit = "degrees";

    private const string Method =
        "Before publication the writer reads the staged file back through its standard glTF channels and compares " +
        "the direction of every vertex normal of the emitted draws in the default scene with its source at the same " +
        "sampled times as the saved-pose position row: every key time of the source and saved clips and 32 equal " +
        "steps between adjacent ones. glTF 2.0 adds morph normal displacements before skinning and defines the " +
        "skinned transform as the weighted sum of the joint matrices, but does not say how a normal is carried " +
        "through that sum; this row reads the saved normal, with its morph displacements at the sampled weights, " +
        "through the inverse transpose of each joint matrix blended by the vertex weights, and through the inverse " +
        "transpose of the world matrix for a rigid draw. For rotations with uniform scale that is also the blended " +
        "skin matrix applied to the normal. A Granny 2 four-byte skin is compared with its native forward direction " +
        "arithmetic on the authored normal; any other source draw is transported by the same rule as the saved file. " +
        "Only directions are compared: normal length is not, and a vertex whose source direction is zero or not " +
        "finite at a sampled time is not compared and is counted. A saved normal that is zero or not finite where " +
        "the source is defined counts as 180 degrees.";

    /// <summary>The element the row describes: the whole document.</summary>
    internal static SceneElementRef Target => new(SceneElementKind.Document);

    /// <summary>Plans the row by the same clip selection as the position row.</summary>
    /// <param name="selection">The selection admission made, the same one the write makes.</param>
    /// <returns>
    ///     The planned row when a clip is sampled, the unmeasured row when clips are written and none is sampled, or
    ///     null when no clip is written as a standard animation.
    /// </returns>
    internal static ModelFidelityRow? Plan(ModelGlbSavedPoseSelection selection)
    {
        ArgumentNullException.ThrowIfNull(selection);
        if (selection.WrittenClips.Count == 0)
        {
            return null;
        }

        return selection.IsUnmeasured
            ? Unmeasured("No written clip is sampled. " + selection.Unsampled)
            : Planned(selection.Unsampled);
    }

    /// <summary>Creates the row reserved at planning, before any file exists.</summary>
    /// <param name="unsampled">The statement naming the written clips not sampled, or null when none.</param>
    /// <returns>An Approximated row whose observed error states the limit the measurement is held to.</returns>
    internal static ModelFidelityRow Planned(string? unsampled = null)
    {
        return new ModelFidelityRow(Target, FeatureId, ModelFidelityOutcome.Approximated, PlannedReason,
            Method + Note(unsampled) + " The value is measured in the saved file at write time; until then the " +
            "observed error is the limit the measurement is held to, not a measurement, and a write that measures " +
            "more reports this row as Degraded. The saved file's own multitoolFidelity carrier holds this planned row.",
            new ModelFidelityBounds(Domain, Unit, LimitDegrees, LimitDegrees));
    }

    /// <summary>Creates the row of a document whose clip normals are not compared.</summary>
    /// <param name="reason">The sentences saying why.</param>
    /// <returns>A Metadata row with no bounds.</returns>
    /// <exception cref="ArgumentException">The reason is null, empty or blank.</exception>
    internal static ModelFidelityRow Unmeasured(string reason)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(reason);
        return new ModelFidelityRow(Target, FeatureId, ModelFidelityOutcome.Metadata, UnmeasuredReason,
            "Not measured: the writer does not compare this file's clip normals with the source, so this row states " +
            "no normal bound and none is implied. " + reason + " Nothing here is known to be wrong; the row is " +
            "Metadata because no measurement exists that could be Approximated or Degraded.");
    }

    /// <summary>Creates the measured row from a normal scan of the saved file.</summary>
    /// <param name="scan">The completed normal scan.</param>
    /// <param name="worst">The source draw of the worst vertex; ignored when nothing was compared.</param>
    /// <param name="clipCount">The number of sampled clips.</param>
    /// <param name="clipName">The display name of a source clip index.</param>
    /// <param name="unsampled">The statement naming the written clips not sampled, or null when none.</param>
    /// <returns>
    ///     Approximated within the limit, Degraded beyond it, or the unmeasured row when no normal was compared.
    /// </returns>
    internal static ModelFidelityRow Measured(ModelGlbSavedNormalScan scan, ScenePoseInstance worst, int clipCount,
        Func<int, string> clipName, string? unsampled = null)
    {
        ArgumentNullException.ThrowIfNull(scan);
        ArgumentNullException.ThrowIfNull(clipName);
        if (!scan.HasWorst)
        {
            return Unmeasured(string.Format(CultureInfo.InvariantCulture,
                "The {0} sampled clip(s) were measured for positions, but no emitted draw has a vertex normal that " +
                "is defined in the source at a sampled time ({1} vertex samples had no source direction).", clipCount,
                scan.UndefinedSourceCount) + Note(unsampled));
        }

        var exceeded = scan.ExceedsLimit;
        var finding = exceeded
            ? "the worst vertex normal is {2:R} degrees from its source, beyond the limit of {3:R} degrees,"
            : "the worst vertex normal is {2:R} degrees from its source (limit {3:R} degrees)";
        var outcome = exceeded
            ? " The file exceeds the limit and is published as degraded, not refused."
            : string.Empty;
        var description = string.Format(CultureInfo.InvariantCulture,
            "{0} Measured in the saved file at write time over {1} sampled clip(s) and {4} vertex normal samples: " +
            finding + " in clip {5} '{6}' at t = {7:R} s, instance {8} (node {9}, mesh {10}, primitive {11}), " +
            "vertex {12}. {13} vertex samples had no source direction and were not compared. A reader that instead " +
            "inverts the blended joint matrix of each vertex measures {14:R} degrees at worst on these samples." +
            outcome + " The saved file's own multitoolFidelity carrier holds the planned row, written before this " +
            "measurement existed.",
            Method, clipCount, scan.WorstDegrees, LimitDegrees, scan.PairCount, scan.WorstClipIndex,
            clipName(scan.WorstClipIndex), scan.WorstTimeSeconds, scan.WorstInstanceIndex, worst.NodeIndex,
            worst.MeshIndex, worst.PrimitiveIndex, scan.WorstVertexIndex, scan.UndefinedSourceCount,
            scan.AlternativeWorstDegrees) + Note(unsampled);
        return new ModelFidelityRow(Target, FeatureId,
            exceeded ? ModelFidelityOutcome.Degraded : ModelFidelityOutcome.Approximated,
            exceeded ? ExceededReason : MeasuredReason, description,
            new ModelFidelityBounds(Domain, Unit, LimitDegrees, scan.WorstDegrees));
    }

    /// <summary>Replaces the planned normal row of a report by the measured row, keeping every other row.</summary>
    /// <param name="report">The report holding exactly one planned normal row.</param>
    /// <param name="measured">The measured row with the same identity.</param>
    /// <param name="cancellationToken">Cancels copying the rows.</param>
    /// <returns>A report with the same identities in the same order.</returns>
    /// <exception cref="InvalidDataException">The report has no planned normal row.</exception>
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

        // Admission plans this row by the same clip selection as the check, so a missing row is a defect.
        if (!found)
        {
            throw new InvalidDataException("The planned report has no saved-pose normal row to complete.");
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
