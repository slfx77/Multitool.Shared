// SPDX-License-Identifier: 0BSD

using System.Globalization;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Models.Export;

namespace Slfx77.Multitool.Media.Blender;

/// <summary>
///     Holds what the saved-pose check measured in a staged animated .blend: one scan per sampled clip, with the place
///     and Blender mesh object of the clip's worst vertex. It fills the rows the write left pending this sample.
/// </summary>
/// <remarks>
///     <para>
///         Before Blender runs, the write packages each clip's geometry/native-position row, and the world row of every
///         node whose placement moves a compared vertex, in their pending form (<see cref="BlendSavedPoseRows" />).
///         <see cref="Resolve" /> replaces exactly those rows, keeping their identities, so the registry's feature
///         census holds: a clip within the limit becomes Approximated with its measured worst distance, a clip beyond
///         it becomes Degraded with the worst vertex, time and distance, and a sampled world row states the worst
///         distance over every clip the same way. The file is published in both cases.
///     </para>
///     <para>
///         On the ordinary route each clip also has a normal row pending the sample: Approximated with the measured
///         worst angle within 0.1 degree, Degraded beyond it with the worst corner, time and angle, or Metadata
///         "Not measured" when no corner of the clip was compared, with the reason
///         (<see cref="BlendSavedNormalScan" />). Positions and normals are separate rows of the same samples.
///     </para>
///     <para>
///         Only measured scans are held: a scan that compared nothing or saw a non-finite position is refused by
///         <see cref="BlendSavedPoseAcceptance" /> before this object exists.
///     </para>
/// </remarks>
internal sealed class BlendSavedPoseMeasurement
{
    /// <summary>The reason code of a direct-route clip position row whose saved file exceeds the limit.</summary>
    internal const string ExceededReason = "direct-geometry-saved-position-exceeded";

    /// <summary>The planned per-clip position feature that the measurement fills.</summary>
    internal const string PositionFeature = BlendSavedPoseRows.PositionFeature;

    private readonly string _prefix;

    /// <summary>Retains the measured clips in request order, the option scale and the route's reason prefix.</summary>
    /// <param name="clips">One measured clip per sampled clip, in request order.</param>
    /// <param name="optionScale">The finite positive output scale; distances are metres times this scale.</param>
    /// <param name="prefix">The route's reason prefix (<see cref="BlendSavedPoseRows.Prefix" />).</param>
    /// <param name="normalCoverage">
    ///     The statement of which draws' normals are compared and why the others are not, or null when the route does
    ///     not compare normals.
    /// </param>
    /// <exception cref="ArgumentException">A clip's scan did not measure the file.</exception>
    internal BlendSavedPoseMeasurement(IReadOnlyList<Clip> clips, double optionScale, string prefix,
        string? normalCoverage = null)
    {
        ArgumentNullException.ThrowIfNull(clips);
        ArgumentException.ThrowIfNullOrWhiteSpace(prefix);
        foreach (var clip in clips)
        {
            ArgumentNullException.ThrowIfNull(clip);
            if (clip.Scan.HasNonFinite || !clip.Scan.HasWorst)
            {
                throw new ArgumentException("Only measured clip scans can be held.", nameof(clips));
            }
        }

        Clips = clips.ToArray();
        OptionScale = optionScale;
        _prefix = prefix;
        NormalCoverage = normalCoverage;
    }

    /// <summary>Which draws' normals are compared and why the others are not; null without normal comparison.</summary>
    internal string? NormalCoverage { get; }

    /// <summary>
    ///     The version and build of the Blender that sampled the file, stated in every row this measurement fills;
    ///     null when no receipt reported one.
    /// </summary>
    internal BlendRuntimeIdentity? Runtime { get; init; }

    /// <summary>Whether any clip has a compared normal farther than 0.1 degree from its source.</summary>
    internal bool NormalsExceedLimit => Clips.Any(static clip => clip.Normals is { ExceedsLimit: true });

    /// <summary>The measured clips in request order.</summary>
    internal IReadOnlyList<Clip> Clips { get; }

    /// <summary>The output scale the distances and the limit are stated in.</summary>
    internal double OptionScale { get; }

    /// <summary>The number of vertex pairs compared over every clip.</summary>
    internal long PairCount => Clips.Sum(static clip => clip.Scan.PairCount);

    /// <summary>Whether any clip has a vertex farther than the limit.</summary>
    internal bool ExceedsLimit => Clips.Any(static clip => clip.Scan.ExceedsLimit);

    /// <summary>The clip with the largest distance, the earliest on equal distances, or null without clips.</summary>
    internal Clip? Worst
    {
        get
        {
            Clip? worst = null;
            foreach (var clip in Clips)
            {
                if (worst is null || clip.Scan.WorstDistance > worst.Scan.WorstDistance)
                {
                    worst = clip;
                }
            }

            return worst;
        }
    }

    /// <summary>
    ///     States the misses for the write result's reason: the worst clip's place and distance, its Blender mesh
    ///     object and how many clips exceed the limit, then the same for normals when they were compared. Null when
    ///     every clip is within its limits.
    /// </summary>
    internal string? Degradation
    {
        get
        {
            string? positions = null;
            if (ExceedsLimit && Worst is { } worst)
            {
                positions = string.Format(CultureInfo.InvariantCulture,
                    "{0} (Blender mesh object '{1}'). {2} of {3} clip(s) exceed the limit; the file is published " +
                    "with their position rows Degraded.", Message(worst), worst.WorstObject,
                    Clips.Count(static clip => clip.Scan.ExceedsLimit), Clips.Count);
            }

            if (!NormalsExceedLimit)
            {
                return positions;
            }

            Clip? normal = null;
            foreach (var clip in Clips)
            {
                if (clip.Normals is { HasWorst: true } scan &&
                    (normal is null || scan.WorstDegrees > normal.Normals!.WorstDegrees))
                {
                    normal = clip;
                }
            }

            var sentence = string.Format(CultureInfo.InvariantCulture,
                "{0} (Blender mesh object '{1}'). {2} of {3} clip(s) exceed the normal limit; the file is published " +
                "with their normal rows Degraded.", normal!.Normals!.Message(normal.ClipIndex, normal.Name),
                normal.NormalObject, Clips.Count(static clip => clip.Normals is { ExceedsLimit: true }), Clips.Count);
            return positions is null ? sentence : positions + " " + sentence;
        }
    }

    /// <summary>Replaces every row the write left pending this sample with the measured row.</summary>
    /// <param name="report">
    ///     The pre-sampling report the writer packaged, holding one pending position row per sampled clip and the
    ///     pending world rows.
    /// </param>
    /// <param name="token">Cancels copying the rows.</param>
    /// <returns>The same identities in the same order, with no row left pending the sample.</returns>
    /// <exception cref="InvalidDataException">
    ///     A pending position row names a clip that was not measured, a measured clip has no pending position row, or
    ///     a pending world row remains without a measured clip.
    /// </exception>
    internal ModelFidelityReport Resolve(ModelFidelityReport report, CancellationToken token)
    {
        ArgumentNullException.ThrowIfNull(report);
        var measured = new Dictionary<int, Clip>();
        foreach (var clip in Clips)
        {
            measured.Add(clip.ClipIndex, clip);
        }

        var pendingPosition = BlendSavedPoseRows.PendingPositionReason(_prefix);
        var pendingNormal = BlendSavedPoseRows.PendingNormalReason(_prefix);
        var pendingWorld = BlendSavedPoseRows.PendingWorldReason(_prefix);
        var rows = new ModelFidelityRow[report.Rows.Count];
        var replaced = 0;
        for (var index = 0; index < rows.Length; index++)
        {
            token.ThrowIfCancellationRequested();
            var row = report.Rows[index];
            if (row.ReasonCode == pendingPosition)
            {
                if (row.Target.Kind != SceneElementKind.Animation || row.Target.Index is not { } animation ||
                    !measured.TryGetValue(animation, out var clip))
                {
                    throw new InvalidDataException(
                        "A clip position row pending the saved-file sample names a clip that was not sampled.");
                }

                row = Position(row, clip);
                replaced++;
            }
            else if (row.ReasonCode == pendingNormal)
            {
                if (row.Target.Kind != SceneElementKind.Animation || row.Target.Index is not { } animation ||
                    !measured.TryGetValue(animation, out var clip) || clip.Normals is null)
                {
                    throw new InvalidDataException(
                        "A clip normal row pending the saved-file sample names a clip whose normals were not sampled.");
                }

                row = Normal(row, clip);
            }
            else if (row.ReasonCode == pendingWorld)
            {
                row = World(row, Worst ?? throw new InvalidDataException(
                    "A node world row pending the saved-file sample has no sampled clip to report."));
            }

            rows[index] = row;
        }

        // Every sampled clip has exactly one planned position row, so a mismatch is a defect, not a skip.
        if (replaced != measured.Count)
        {
            throw new InvalidDataException(
                "A sampled clip has no position row pending the saved-file sample to report it on.");
        }

        return new ModelFidelityReport(rows, token);
    }

    /// <summary>Builds the measured position row of one clip.</summary>
    /// <param name="pending">The clip's pending row, keeping its identity.</param>
    /// <param name="clip">The measured clip.</param>
    /// <returns>Approximated with the measured worst distance, or Degraded above the limit.</returns>
    private ModelFidelityRow Position(ModelFidelityRow pending, Clip clip)
    {
        var worst = clip.Worst;
        var exceeded = clip.Scan.ExceedsLimit;
        var description = string.Format(CultureInfo.InvariantCulture,
            "The saved .blend was opened in Blender before publication and every vertex was compared with its source " +
            "at every key time and at 32 equal steps between adjacent key times of this clip. {0} (Blender mesh " +
            "object '{1}'; source node {2}, mesh {3}, primitive {4}).{5} {6}",
            Message(clip), clip.WorstObject, worst.NodeIndex, worst.MeshIndex, worst.PrimitiveIndex,
            exceeded ? " The file is published as degraded, not refused." : string.Empty,
            clip.Normals is null
                ? "Only positions were compared."
                : "This row compares positions only; the normals of the same samples are this clip's normal row.");
        // A Degraded row may state an observed error above its maximum; only Approximated must lie within it.
        return new ModelFidelityRow(pending.Target, pending.FeatureId,
            exceeded ? ModelFidelityOutcome.Degraded : ModelFidelityOutcome.Approximated,
            exceeded
                ? BlendSavedPoseRows.ExceededPositionReason(_prefix)
                : BlendSavedPoseRows.SampledPositionReason(_prefix),
            description + MeasuredIn(), BlendFidelityBounds.Position(OptionScale, clip.Scan.WorstDistance));
    }

    /// <summary>Builds the measured normal row of one clip.</summary>
    /// <param name="pending">The clip's pending row, keeping its identity.</param>
    /// <param name="clip">The measured clip, with its normal scan.</param>
    /// <returns>
    ///     Approximated with the measured worst angle, Degraded above the limit, or Metadata "Not measured" when the
    ///     clip compared no corner normal.
    /// </returns>
    private ModelFidelityRow Normal(ModelFidelityRow pending, Clip clip)
    {
        var scan = clip.Normals!;
        var skipped = scan.UndefinedSourceCount == 0
            ? string.Empty
            : string.Format(CultureInfo.InvariantCulture,
                " {0} corner sample(s) were not compared because their source vertex had no direction.",
                scan.UndefinedSourceCount);
        if (!scan.HasWorst)
        {
            return new ModelFidelityRow(pending.Target, pending.FeatureId, ModelFidelityOutcome.Metadata,
                BlendSavedPoseRows.UnmeasuredNormalReason(_prefix),
                "Not measured: no saved corner normal of this clip was compared with its source. " + NormalCoverage +
                skipped + " This row states no angular bound and none is implied; nothing here is known to be " +
                "wrong." + MeasuredIn());
        }

        var exceeded = scan.ExceedsLimit;
        var description = string.Format(CultureInfo.InvariantCulture,
            "The saved .blend was opened in Blender before publication and the corner normals Blender evaluates were " +
            "compared with the source normals at every key time and at 32 equal steps between adjacent key times of " +
            "this clip, over {0} corner samples. {1} (Blender mesh object '{2}').{3} {4}{5} The source normal is " +
            "carried by the inverse transposes of its joint matrices blended by the vertex weights (a rigid draw by " +
            "its node's world inverse transpose); the saved normal is the one Blender evaluates.",
            scan.ComparedCount, scan.Message(clip.ClipIndex, clip.Name), clip.NormalObject,
            exceeded ? " The file is published as degraded, not refused." : string.Empty, NormalCoverage, skipped);
        // A Degraded row may state an observed error above its maximum; only Approximated must lie within it.
        return new ModelFidelityRow(pending.Target, pending.FeatureId,
            exceeded ? ModelFidelityOutcome.Degraded : ModelFidelityOutcome.Approximated,
            exceeded
                ? BlendSavedPoseRows.ExceededNormalReason(_prefix)
                : BlendSavedPoseRows.SampledNormalReason(_prefix),
            description + MeasuredIn(), BlendFidelityBounds.Angle(scan.WorstDegrees));
    }

    /// <summary>Builds the measured world row of one node from the worst clip of the file.</summary>
    /// <param name="pending">The node's pending row, keeping its identity.</param>
    /// <param name="worst">The clip with the largest distance.</param>
    /// <returns>Approximated with the file's worst distance, or Degraded above the limit.</returns>
    private ModelFidelityRow World(ModelFidelityRow pending, Clip worst)
    {
        var exceeded = worst.Scan.ExceedsLimit;
        var description = string.Format(CultureInfo.InvariantCulture,
            "This node's world placement moves compared vertices; its world matrix is not compared on its own. Over " +
            "every sampled clip of the saved file the largest distance of any compared vertex from its source is " +
            "{0:R} mm (clip {1} '{2}', Blender mesh object '{3}'). This bounds what the node's composition does to " +
            "the surface, not its matrix components.{4}",
            worst.Scan.WorstDistance / OptionScale * 1000, worst.ClipIndex, worst.Name, worst.WorstObject,
            exceeded ? " The file is published as degraded, not refused." : string.Empty);
        return new ModelFidelityRow(pending.Target, pending.FeatureId,
            exceeded ? ModelFidelityOutcome.Degraded : ModelFidelityOutcome.Approximated,
            exceeded
                ? BlendSavedPoseRows.ExceededWorldReason(_prefix)
                : BlendSavedPoseRows.SampledWorldReason(_prefix),
            description + MeasuredIn(), BlendFidelityBounds.Position(OptionScale, worst.Scan.WorstDistance));
    }

    /// <summary>The sentence naming the Blender that sampled the file, or empty when no receipt reported one.</summary>
    private string MeasuredIn()
    {
        return Runtime is null
            ? string.Empty
            : string.Create(CultureInfo.InvariantCulture, $" Measured in {Runtime}.");
    }

    /// <summary>States one clip's worst place, naming the clip by index and display name.</summary>
    private static string Message(Clip clip)
    {
        return clip.Scan.ExceedsLimit
            ? clip.Scan.ExceedanceMessage(_ => clip.Name)
            : string.Format(CultureInfo.InvariantCulture,
                "Within 0.5 mm: the worst vertex is instance {0}, vertex {1} at t = {2:R} s, {3:R} mm from its source",
                clip.Scan.WorstInstanceIndex, clip.Scan.WorstVertexIndex, clip.Scan.WorstTimeSeconds,
                clip.Scan.WorstDistance / clip.Scan.UnitsPerMetre * 1000);
    }

    /// <summary>One sampled clip's measurement.</summary>
    /// <param name="ClipIndex">The document's animation index.</param>
    /// <param name="Name">The clip's display name, bounded in length.</param>
    /// <param name="Scan">The clip's measured scan, holding its worst distance and place.</param>
    /// <param name="Worst">The source draw (node, mesh and primitive) of the clip's worst vertex.</param>
    /// <param name="WorstObject">The Blender mesh object that holds the clip's worst vertex, bounded in length.</param>
    /// <param name="Normals">The clip's normal scan, or null when the route does not compare normals.</param>
    /// <param name="NormalObject">The Blender mesh object of the clip's worst normal, or null without one.</param>
    internal sealed record Clip(int ClipIndex, string Name, SceneVertexDeviationScan Scan, ScenePoseInstance Worst,
        string WorstObject, BlendSavedNormalScan? Normals = null, string? NormalObject = null);
}
