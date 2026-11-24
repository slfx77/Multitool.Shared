// SPDX-License-Identifier: 0BSD

using System.Globalization;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Models.Export;

namespace Slfx77.Multitool.Media.Models;

/// <summary>
///     Builds the document's saved rest-pose rows, one for positions and one for normals: planned at admission when the
///     hierarchy proof leaves a node unproved at rest, and replaced at write time by the worst case measured in the
///     saved file, or stated unmeasured.
/// </summary>
/// <remarks>
///     <para>
///         The rows follow the saved-pose rows of the clips (<see cref="ModelGlbSavedPoseFidelity" /> and
///         <see cref="ModelGlbSavedNormalFidelity" />): the same limits (0.5 mm times the export scale, 0.1 degree),
///         the same reread through standard glTF channels, the same pairs of emitted draws and the same normal reader
///         rule, at the one pose where no clip plays. Planned, a row is Approximated with its limit as the target of the
///         measurement. Measured within its limit it stays Approximated; beyond it the row is Degraded and the file is
///         published. Unmeasured, a row is Metadata with no bounds and says why.
///     </para>
///     <para>
///         They exist only when <see cref="ModelGltfHierarchyProof.IsRestProved" /> is false: a proved rest pose needs
///         no measurement, and its node rows already bound it. The saved-pose check measures the rest pose beside the
///         clips it samples, so a document with no sampled clip states both rows unmeasured with the selection's reason.
///     </para>
/// </remarks>
internal static class ModelGlbSavedRestFidelity
{
    /// <summary>The feature identity of the rest position row on the document.</summary>
    internal const string PositionFeatureId = "geometry/saved-rest-position";

    /// <summary>The feature identity of the rest normal row on the document.</summary>
    internal const string NormalFeatureId = "geometry/saved-rest-normal";

    /// <summary>The reason code of the position row as planned.</summary>
    internal const string PlannedReason = "geometry.saved-rest-planned";

    /// <summary>The reason code of the position row measured within the limit.</summary>
    internal const string MeasuredReason = "geometry.saved-rest-measured";

    /// <summary>The reason code of the position row measured beyond the limit.</summary>
    internal const string ExceededReason = "geometry.saved-rest-exceeded";

    /// <summary>The reason code of the position row when the rest pose is not compared.</summary>
    internal const string UnmeasuredReason = "geometry.saved-rest-unmeasured";

    /// <summary>The reason code of the normal row as planned.</summary>
    internal const string NormalPlannedReason = "geometry.saved-rest-normal-planned";

    /// <summary>The reason code of the normal row measured within the limit.</summary>
    internal const string NormalMeasuredReason = "geometry.saved-rest-normal-measured";

    /// <summary>The reason code of the normal row measured beyond the limit.</summary>
    internal const string NormalExceededReason = "geometry.saved-rest-normal-exceeded";

    /// <summary>The reason code of the normal row when no rest normal is compared.</summary>
    internal const string NormalUnmeasuredReason = "geometry.saved-rest-normal-unmeasured";

    private const string PositionDomain = "largest saved-file vertex distance from the source in the rest pose";
    private const string NormalDomain = "largest saved-file vertex normal angle from the source in the rest pose";

    private const string Method =
        "The hierarchy proof does not bound every node within its allowances at rest; the node rows that it cannot " +
        "prove say so. Before publication the writer therefore reads the staged file back through its standard glTF " +
        "channels only, poses it and the source with no clip playing, from their node transforms alone, and " +
        "compares every vertex it emits in the default scene with its source. ";

    private const string PositionMethod =
        Method + "This row compares positions against 0.5 mm times the export scale; the normals of the same pose " +
        "are compared in " + NormalFeatureId + ". A file with a vertex farther than the limit is still published, " +
        "with this row Degraded.";

    private const string NormalMethod =
        Method + "This row compares vertex normal directions against 0.1 degree, by the reader rule stated in " +
        ModelGlbSavedNormalFidelity.FeatureId + "; the positions of the same pose are compared in " +
        PositionFeatureId + ". A file beyond the limit is still published, with this row Degraded.";

    private const string Carrier =
        " The saved file's own multitoolFidelity carrier holds the planned row, written before this measurement " +
        "existed.";

    private const string Planned =
        " The value is measured in the saved file at write time; until then the observed error is the limit the " +
        "measurement is held to, not a measurement, and a write that measures more reports this row as Degraded. " +
        "The saved file's own multitoolFidelity carrier holds this planned row.";

    /// <summary>The element the rows describe: the whole document.</summary>
    internal static SceneElementRef Target => new(SceneElementKind.Document);

    /// <summary>Plans both rest rows from the clip selection the saved-pose check uses.</summary>
    /// <param name="selection">The selection admission made, the same one the write makes.</param>
    /// <param name="scale">The export scale applied to the 0.5 mm limit.</param>
    /// <returns>The position row, then the normal row.</returns>
    internal static IEnumerable<ModelFidelityRow> Plan(ModelGlbSavedPoseSelection selection, double scale)
    {
        ArgumentNullException.ThrowIfNull(selection);
        if (selection.SampledClips.Count != 0)
        {
            var limit = ModelGlbSavedPoseAcceptance.LimitMetres * scale;
            return
            [
                new ModelFidelityRow(Target, PositionFeatureId, ModelFidelityOutcome.Approximated, PlannedReason,
                    PositionMethod + Planned, new ModelFidelityBounds(PositionDomain, "output-coordinate units",
                        limit, limit)),
                new ModelFidelityRow(Target, NormalFeatureId, ModelFidelityOutcome.Approximated,
                    NormalPlannedReason, NormalMethod + Planned, new ModelFidelityBounds(NormalDomain, "degrees",
                        ModelGlbSavedNormalFidelity.LimitDegrees, ModelGlbSavedNormalFidelity.LimitDegrees))
            ];
        }

        var reason = "The saved-pose check compares the rest pose beside the clips it samples, and it samples none. " +
                     (selection.Unsampled ?? "No clip is written as a standard animation.");
        return [UnmeasuredPosition(reason), UnmeasuredNormal(reason)];
    }

    /// <summary>Creates the measured position row from a rest scan that measured the file.</summary>
    /// <param name="scan">The rest scan, with no non-finite position and at least one compared vertex.</param>
    /// <param name="worst">The source draw of the worst vertex.</param>
    /// <param name="scale">The export scale applied to the 0.5 mm limit.</param>
    /// <returns>Approximated within the limit, Degraded beyond it.</returns>
    /// <exception cref="ArgumentException">The scan saw a non-finite position or compared nothing.</exception>
    internal static ModelFidelityRow MeasuredPosition(SceneVertexDeviationScan scan, ScenePoseInstance worst,
        double scale)
    {
        ArgumentNullException.ThrowIfNull(scan);
        if (scan.HasNonFinite || !scan.HasWorst)
        {
            throw new ArgumentException("Only a scan that measured the rest pose has a row.", nameof(scan));
        }

        var limit = ModelGlbSavedPoseAcceptance.LimitMetres * scale;
        var exceeded = scan.ExceedsLimit;
        var description = string.Format(CultureInfo.InvariantCulture,
            "{0} Measured in the saved file at write time over {1} vertex samples: the worst vertex is {2:R} mm from " +
            "its source ({3} the limit of {4:R} mm), instance {5} (node {6}, mesh {7}, primitive {8}), vertex {9}.",
            PositionMethod, scan.PairCount, scan.WorstDistance / scale * 1000, exceeded ? "beyond" : "within",
            limit / scale * 1000, scan.WorstInstanceIndex, worst.NodeIndex, worst.MeshIndex, worst.PrimitiveIndex,
            scan.WorstVertexIndex) + Carrier;
        return new ModelFidelityRow(Target, PositionFeatureId,
            exceeded ? ModelFidelityOutcome.Degraded : ModelFidelityOutcome.Approximated,
            exceeded ? ExceededReason : MeasuredReason, description,
            new ModelFidelityBounds(PositionDomain, "output-coordinate units", limit, scan.WorstDistance));
    }

    /// <summary>Creates the measured normal row from a rest normal scan.</summary>
    /// <param name="scan">The completed rest normal scan.</param>
    /// <param name="worst">The source draw of the worst normal; ignored when nothing was compared.</param>
    /// <returns>Approximated within the limit, Degraded beyond it, or unmeasured when no normal was compared.</returns>
    internal static ModelFidelityRow MeasuredNormal(ModelGlbSavedNormalScan scan, ScenePoseInstance worst)
    {
        ArgumentNullException.ThrowIfNull(scan);
        if (!scan.HasWorst)
        {
            return UnmeasuredNormal(string.Format(CultureInfo.InvariantCulture,
                "The rest positions were measured, but no emitted draw has a vertex normal that is defined in the " +
                "source at rest ({0} vertex samples had no source direction).", scan.UndefinedSourceCount));
        }

        var exceeded = scan.ExceedsLimit;
        var description = string.Format(CultureInfo.InvariantCulture,
            "{0} Measured in the saved file at write time over {1} vertex normal samples: the worst vertex normal is " +
            "{2:R} degrees from its source ({3} the limit of {4:R} degrees), instance {5} (node {6}, mesh {7}, " +
            "primitive {8}), vertex {9}. {10} vertex samples had no source direction and were not compared. A reader " +
            "that instead inverts the blended joint matrix of each vertex measures {11:R} degrees at worst.",
            NormalMethod, scan.PairCount, scan.WorstDegrees, exceeded ? "beyond" : "within",
            ModelGlbSavedNormalFidelity.LimitDegrees, scan.WorstInstanceIndex, worst.NodeIndex, worst.MeshIndex,
            worst.PrimitiveIndex, scan.WorstVertexIndex, scan.UndefinedSourceCount, scan.AlternativeWorstDegrees) +
            Carrier;
        return new ModelFidelityRow(Target, NormalFeatureId,
            exceeded ? ModelFidelityOutcome.Degraded : ModelFidelityOutcome.Approximated,
            exceeded ? NormalExceededReason : NormalMeasuredReason, description,
            new ModelFidelityBounds(NormalDomain, "degrees", ModelGlbSavedNormalFidelity.LimitDegrees,
                scan.WorstDegrees));
    }

    /// <summary>Replaces both planned rest rows of a report by their measured rows, keeping every other row.</summary>
    /// <param name="report">The report holding both planned rest rows.</param>
    /// <param name="position">The measured position row.</param>
    /// <param name="normal">The measured normal row.</param>
    /// <param name="cancellationToken">Cancels copying the rows.</param>
    /// <returns>A report with the same identities in the same order.</returns>
    /// <exception cref="InvalidDataException">The report lacks a planned rest row.</exception>
    internal static ModelFidelityReport Replace(ModelFidelityReport report, ModelFidelityRow position,
        ModelFidelityRow normal, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(report);
        ArgumentNullException.ThrowIfNull(position);
        ArgumentNullException.ThrowIfNull(normal);
        var target = Target;
        var found = 0;
        var rows = new ModelFidelityRow[report.Rows.Count];
        for (var index = 0; index < rows.Length; index++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var row = report.Rows[index];
            if (row.Target == target && row.FeatureId == PositionFeatureId)
            {
                found++;
                row = position;
            }
            else if (row.Target == target && row.FeatureId == NormalFeatureId)
            {
                found++;
                row = normal;
            }

            rows[index] = row;
        }

        // Admission plans both rows by the same proof and selection as the check, so a missing row is a defect.
        if (found != 2)
        {
            throw new InvalidDataException("The planned report lacks a saved rest-pose row to complete.");
        }

        return new ModelFidelityReport(rows, cancellationToken);
    }

    /// <summary>Creates the unmeasured position row.</summary>
    private static ModelFidelityRow UnmeasuredPosition(string reason)
    {
        return new ModelFidelityRow(Target, PositionFeatureId, ModelFidelityOutcome.Metadata, UnmeasuredReason,
            "Not measured: the hierarchy proof does not bound every node within its allowances at rest, and the " +
            "writer does not compare this file's rest positions with the source, so this row states no position " +
            "bound and none is implied. " + reason + " Nothing here is known to be wrong; the row is Metadata " +
            "because no measurement exists that could be Approximated or Degraded.");
    }

    /// <summary>Creates the unmeasured normal row.</summary>
    private static ModelFidelityRow UnmeasuredNormal(string reason)
    {
        return new ModelFidelityRow(Target, NormalFeatureId, ModelFidelityOutcome.Metadata, NormalUnmeasuredReason,
            "Not measured: the writer does not compare this file's rest normals with the source, so this row states " +
            "no normal bound and none is implied. " + reason + " Nothing here is known to be wrong; the row is " +
            "Metadata because no measurement exists that could be Approximated or Degraded.");
    }
}
