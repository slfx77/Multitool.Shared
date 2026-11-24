// SPDX-License-Identifier: 0BSD

using System.Globalization;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Models.Export;

namespace Slfx77.Multitool.Media.Blender;

/// <summary>
///     Holds what the saved-pose check measured in a staged direct-rig .blend: one scan per sampled clip, with the
///     place and Blender mesh object of the clip's worst vertex. A clip beyond the limit turns its position row into a
///     Degraded row, and the file is still published.
/// </summary>
/// <remarks>
///     <para>
///         Every clip of a direct-rig plan already has a planned geometry/native-position row on its animation
///         element, reserved by native admission for every native layout and completed from the direct preparation.
///         A miss replaces exactly those rows of the clips beyond the limit, so the feature identities stay the
///         planned ones and the registry's census holds. Clips within the limit keep their prepared rows unchanged.
///     </para>
///     <para>
///         Only measured scans are held: a scan that compared nothing or saw a non-finite position is refused by
///         <see cref="BlendSavedPoseAcceptance" /> before this object exists.
///     </para>
/// </remarks>
internal sealed class BlendSavedPoseMeasurement
{
    /// <summary>The reason code of a clip's position row whose saved file exceeds the limit.</summary>
    internal const string ExceededReason = "direct-geometry-saved-position-exceeded";

    /// <summary>The planned per-clip position feature that a miss degrades.</summary>
    internal const string PositionFeature = "geometry/native-position";

    /// <summary>Retains the measured clips in request order and the option scale of their distances.</summary>
    /// <param name="clips">One measured clip per sampled clip, in request order.</param>
    /// <param name="optionScale">The finite positive output scale; distances are metres times this scale.</param>
    /// <exception cref="ArgumentException">A clip's scan did not measure the file.</exception>
    internal BlendSavedPoseMeasurement(IReadOnlyList<Clip> clips, double optionScale)
    {
        ArgumentNullException.ThrowIfNull(clips);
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
    }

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
    ///     States the miss for the write result's reason: the worst clip's place and distance, its Blender mesh
    ///     object, and how many clips exceed the limit. Null when every clip is within the limit.
    /// </summary>
    internal string? Degradation
    {
        get
        {
            if (!ExceedsLimit || Worst is not { } worst)
            {
                return null;
            }

            return string.Format(CultureInfo.InvariantCulture,
                "{0} (Blender mesh object '{1}'). {2} of {3} clip(s) exceed the limit; the file is published with " +
                "their position rows Degraded.", Message(worst), worst.WorstObject,
                Clips.Count(static clip => clip.Scan.ExceedsLimit), Clips.Count);
        }
    }

    /// <summary>
    ///     Replaces the position row of every clip beyond the limit by a Degraded row naming the worst place.
    /// </summary>
    /// <param name="report">The resolved report the writer will commit, holding one position row per clip.</param>
    /// <param name="token">Cancels copying the rows.</param>
    /// <returns>
    ///     The same identities in the same order; unchanged when every clip is within the limit.
    /// </returns>
    /// <exception cref="InvalidDataException">A clip beyond the limit has no position row to degrade.</exception>
    internal ModelFidelityReport Degrade(ModelFidelityReport report, CancellationToken token)
    {
        ArgumentNullException.ThrowIfNull(report);
        if (!ExceedsLimit)
        {
            return report;
        }

        var exceeded = new Dictionary<int, Clip>();
        foreach (var clip in Clips)
        {
            if (clip.Scan.ExceedsLimit)
            {
                exceeded.Add(clip.ClipIndex, clip);
            }
        }

        var rows = new ModelFidelityRow[report.Rows.Count];
        var replaced = 0;
        for (var index = 0; index < rows.Length; index++)
        {
            token.ThrowIfCancellationRequested();
            var row = report.Rows[index];
            if (row.Target.Kind == SceneElementKind.Animation && row.FeatureId == PositionFeature &&
                row.Target.Index is { } animation && exceeded.TryGetValue(animation, out var clip))
            {
                row = Row(row, clip);
                replaced++;
            }

            rows[index] = row;
        }

        // Native admission reserves a position row for every clip, so a missing one is a defect, not a skip.
        if (replaced != exceeded.Count)
        {
            throw new InvalidDataException(
                "A clip beyond the saved-pose limit has no planned position row to report it on.");
        }

        return new ModelFidelityReport(rows, token);
    }

    /// <summary>Builds the Degraded position row of one clip beyond the limit.</summary>
    /// <param name="prepared">The clip's resolved position row, keeping its identity.</param>
    /// <param name="clip">The measured clip.</param>
    /// <returns>A Degraded row whose observed error is the measured worst distance, above its maximum.</returns>
    private ModelFidelityRow Row(ModelFidelityRow prepared, Clip clip)
    {
        var worst = clip.Worst;
        var preparation = prepared.Bounds?.ObservedError is { } bound
            ? string.Format(CultureInfo.InvariantCulture,
                " Write-time preparation bounded this clip at {0:R} mm, so the saved file disagrees with its " +
                "preparation.", bound / OptionScale * 1000)
            : string.Empty;
        var description = string.Format(CultureInfo.InvariantCulture,
            "The saved .blend was opened in Blender before publication and every vertex was compared with its source " +
            "at every key time and at 32 equal steps between adjacent key times of this clip. {0} (Blender mesh " +
            "object '{1}'; source node {2}, mesh {3}, primitive {4}).{5} The file is published as degraded, not " +
            "refused. Only positions were compared.", Message(clip), clip.WorstObject, worst.NodeIndex,
            worst.MeshIndex, worst.PrimitiveIndex, preparation);
        // A Degraded row may state an observed error above its maximum; only Approximated must lie within it.
        return new ModelFidelityRow(prepared.Target, prepared.FeatureId, ModelFidelityOutcome.Degraded, ExceededReason,
            description, BlendFidelityBounds.Position(OptionScale, clip.Scan.WorstDistance));
    }

    /// <summary>States one clip's miss with its place, naming the clip by index and display name.</summary>
    private static string Message(Clip clip)
    {
        return clip.Scan.ExceedanceMessage(_ => clip.Name);
    }

    /// <summary>One sampled clip's measurement.</summary>
    /// <param name="ClipIndex">The document's animation index.</param>
    /// <param name="Name">The clip's display name, bounded in length.</param>
    /// <param name="Scan">The clip's measured scan, holding its worst distance and place.</param>
    /// <param name="Worst">The source draw (node, mesh and primitive) of the clip's worst vertex.</param>
    /// <param name="WorstObject">The Blender mesh object that holds the clip's worst vertex, bounded in length.</param>
    internal sealed record Clip(int ClipIndex, string Name, SceneVertexDeviationScan Scan, ScenePoseInstance Worst,
        string WorstObject);
}
