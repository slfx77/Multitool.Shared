// SPDX-License-Identifier: 0BSD

using System.Globalization;
using System.Text;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Models.Export;

namespace Slfx77.Multitool.Media.Models;

/// <summary>
///     Decides which written clips of a GLB export the saved-pose check samples, names every written clip it does not
///     sample with the reason, and holds the evaluator that poses the source for the comparison.
/// </summary>
/// <remarks>
///     <para>
///         A clip is written as a standard animation when it has standard playback after the exclusive-layer
///         selection, the same test <see cref="ModelGltfLowering" /> uses. Every written clip is either sampled or
///         named in <see cref="Unsampled" />, so an export never leaves a written clip unmeasured without saying so.
///     </para>
///     <para>
///         A written clip is not sampled when a clip or track clock other than an identity clamp maps its clip time,
///         when its schedule needs more times than <see cref="SceneDenseSampleSchedule.MaximumTimes" />, when the
///         source cannot be posed in the form the writer writes (<see cref="ModelGlbSavedPoseComparison" /> builds
///         that form and the source-space evaluator admits it, and its refusal is quoted), or when the default scene
///         emits no draw to compare. Admission and the write make this same selection, so the planned row and the
///         write agree.
///     </para>
///     <para>
///         A clock of frequency 1, phase 0 and the clamp cycle maps every clip time t to t clamped to its source
///         interval (<see cref="SceneAnimationClock.Map" />), so every key the clip plays falls at its own key time and
///         the raw key times are clip times. Any other clock can loop, reverse, shift or scale time, and its key times
///         are not the instants the schedule must hold.
///     </para>
/// </remarks>
internal sealed class ModelGlbSavedPoseSelection
{
    /// <summary>The longest clip name quoted in a message or row.</summary>
    internal const int MaximumNameLength = 256;

    private const int MaximumNamedClips = 8;
    private const int MaximumQuotedReasonLength = 1024;

    private static readonly ModelGlbSavedPoseSelection None = new([], [], null, null);

    /// <summary>Retains the selection.</summary>
    /// <param name="written">The original indices of the clips written as standard animations.</param>
    /// <param name="sampled">The original indices of the written clips the check samples.</param>
    /// <param name="unsampled">The statement naming the written clips not sampled, or null when none.</param>
    /// <param name="source">The evaluator posing the comparison source, or null when no clip is sampled.</param>
    private ModelGlbSavedPoseSelection(int[] written, int[] sampled, string? unsampled, ScenePoseEvaluator? source)
    {
        WrittenClips = Array.AsReadOnly(written);
        SampledClips = Array.AsReadOnly(sampled);
        Unsampled = unsampled;
        Source = source;
    }

    /// <summary>The original indices of the clips written as standard animations, in order.</summary>
    internal IReadOnlyList<int> WrittenClips { get; }

    /// <summary>The original indices of the written clips that the check samples, in order.</summary>
    internal IReadOnlyList<int> SampledClips { get; }

    /// <summary>
    ///     One or more sentences naming the written clips that are not sampled and why, or null when every written clip
    ///     is sampled. It is never null when clips are written and none is sampled.
    /// </summary>
    internal string? Unsampled { get; }

    /// <summary>The evaluator that poses the comparison source, or null when no clip is sampled.</summary>
    internal ScenePoseEvaluator? Source { get; }

    /// <summary>Whether clips are written and none of them is sampled.</summary>
    internal bool IsUnmeasured => WrittenClips.Count != 0 && SampledClips.Count == 0;

    /// <summary>Selects the clips the saved-pose check samples, for admission and for the write alike.</summary>
    /// <param name="source">The original source document.</param>
    /// <param name="layers">The planned layer selection bound to that document.</param>
    /// <param name="draw">The planned draw selection, which decides the emitted draws.</param>
    /// <param name="cancellationToken">Cancels the clip traversal, the comparison build and its admission.</param>
    /// <returns>The selection; empty when no clip is written as a standard animation.</returns>
    /// <remarks>
    ///     A source the comparison cannot pose is reported through <see cref="Unsampled" />, never thrown, so a source
    ///     the check cannot measure is published with that statement rather than refused.
    /// </remarks>
    internal static ModelGlbSavedPoseSelection Select(ModelDocument source, ModelGltfLayerPlan layers,
        ModelGltfDrawPlan draw, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(source);
        ArgumentNullException.ThrowIfNull(layers);
        ArgumentNullException.ThrowIfNull(draw);
        cancellationToken.ThrowIfCancellationRequested();
        var written = new List<int>();
        var schedulable = new List<int>();
        var clocked = new List<int>();
        var unbounded = new List<int>();
        for (var clip = 0; clip < source.Animations.Count; clip++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var selected = ModelGltfExclusiveMorphs.Filter(source.Animations[clip], layers, cancellationToken);
            if (!ModelGltfTransformChannels.HasStandardPlayback(selected, cancellationToken))
            {
                continue;
            }

            written.Add(clip);
            if (!HasClipTimeKeys(selected))
            {
                clocked.Add(clip);
            }
            else if (!IsBounded(selected))
            {
                unbounded.Add(clip);
            }
            else
            {
                schedulable.Add(clip);
            }
        }

        if (written.Count == 0)
        {
            return None;
        }

        var unsampled = new StringBuilder();
        if (clocked.Count != 0)
        {
            Append(unsampled, Names(source, clocked) + ", because each maps clip time through a clip or track " +
                              "clock other than an identity clamp (frequency 1, phase 0, clamp cycle), so its key " +
                              "times are not clip times and the check cannot place its samples.");
        }

        if (unbounded.Count != 0)
        {
            Append(unsampled, Names(source, unbounded) + string.Format(CultureInfo.InvariantCulture,
                ", because each needs more sample times than the dense-sampling bound of {0}.",
                SceneDenseSampleSchedule.MaximumTimes));
        }

        if (schedulable.Count == 0)
        {
            return new ModelGlbSavedPoseSelection(written.ToArray(), [], unsampled.ToString(), null);
        }

        var (refusal, evaluator) = Admit(source, layers, draw, cancellationToken);
        if (refusal is not null)
        {
            // The comparison poses the whole document, so a refusal leaves every written clip unsampled.
            return new ModelGlbSavedPoseSelection(written.ToArray(), [],
                "Not sampled: " + Names(source, written) + ", because " + refusal, null);
        }

        return new ModelGlbSavedPoseSelection(written.ToArray(), schedulable.ToArray(),
            unsampled.Length == 0 ? null : unsampled.ToString(), evaluator);
    }

    /// <summary>Lists the key times of every geometry channel of a clip whose key times are clip times.</summary>
    /// <param name="animation">One source clip without a clock, or with identity clamp clocks only.</param>
    /// <returns>One key-time list per channel or curve, sharing the source's immutable time lists.</returns>
    /// <remarks>
    ///     A B-spline payload exposes only its start and stop, so its interior knots are reached by the equal steps
    ///     between those times, not sampled exactly.
    /// </remarks>
    internal static List<IReadOnlyList<float>> KeyTimes(SceneAnimation animation)
    {
        ArgumentNullException.ThrowIfNull(animation);
        var keys = new List<IReadOnlyList<float>>();
        foreach (var track in animation.TransformTracks)
        {
            if (track.Spline is { } spline)
            {
                keys.Add([spline.StartSeconds, spline.StopSeconds]);
            }
            else if (track.GrannyCurve is { } curve)
            {
                keys.Add(curve.Times);
            }
            else
            {
                keys.Add(track.Times);
            }
        }

        foreach (var track in animation.EulerRotationTracks)
        {
            keys.Add(Times(track.X));
            keys.Add(Times(track.Y));
            keys.Add(Times(track.Z));
        }

        foreach (var track in animation.MatrixTracks)
        {
            if (track.Granny2Srt is { } granny2)
            {
                AddGranny(keys, granny2.Translation, granny2.Rotation, granny2.ScaleRows);
            }
            else if (track.GrannySrt is { } granny1)
            {
                AddGranny(keys, granny1.Translation, granny1.Rotation, granny1.ScaleRows);
                keys.Add([granny1.StartSeconds, granny1.StopSeconds]);
            }
            else
            {
                keys.Add(track.Times);
            }
        }

        foreach (var track in animation.MorphTracks)
        {
            keys.Add(track.Times);
        }

        foreach (var track in animation.MorphTargetTracks)
        {
            keys.Add(Times(track.Weight));
        }

        return keys;
    }

    /// <summary>Bounds a clip name quoted in a message or row.</summary>
    /// <param name="name">The source clip name.</param>
    /// <returns>The name, cut to a fixed length.</returns>
    internal static string Shorten(string name)
    {
        ArgumentNullException.ThrowIfNull(name);
        return name.Length <= MaximumNameLength ? name : name[..MaximumNameLength] + "...";
    }

    /// <summary>Builds the comparison source, admits it to the source-space evaluator and finds a draw.</summary>
    /// <param name="source">The original source document.</param>
    /// <param name="layers">The planned layer selection.</param>
    /// <param name="draw">The planned draw selection.</param>
    /// <param name="cancellationToken">Cancels the build and the admission.</param>
    /// <returns>
    ///     The admitted evaluator and no refusal when the comparison can be sampled; otherwise no evaluator and the
    ///     reason, worded as the end of a sentence.
    /// </returns>
    private static (string? Refusal, ScenePoseEvaluator? Evaluator) Admit(ModelDocument source,
        ModelGltfLayerPlan layers, ModelGltfDrawPlan draw, CancellationToken cancellationToken)
    {
        ScenePoseEvaluator admitted;
        try
        {
            admitted = ScenePoseEvaluator.CreateSourceSpace(
                ModelGlbSavedPoseComparison.Create(source, layers, cancellationToken), cancellationToken);
        }
        catch (InvalidDataException error)
        {
            return ("the source cannot be posed for the comparison: " + Quote(error.Message), null);
        }
        catch (NotSupportedException error)
        {
            return ("the source cannot be posed for the comparison: " + Quote(error.Message), null);
        }

        return HasEmittedDraw(admitted.Document, draw, cancellationToken)
            ? (null, admitted)
            : ("the default scene emits no draw whose vertices could be compared.", null);
    }

    /// <summary>Whether the comparison's default scene reaches a node whose mesh the writer emits.</summary>
    /// <param name="comparison">The admitted comparison document, with the source's node indices.</param>
    /// <param name="draw">The planned draw selection.</param>
    /// <param name="cancellationToken">Cancels the traversal.</param>
    /// <returns>True when at least one emitted draw can be compared.</returns>
    private static bool HasEmittedDraw(ModelDocument comparison, ModelGltfDrawPlan draw,
        CancellationToken cancellationToken)
    {
        var pending = new Stack<int>(comparison.Scenes[comparison.DefaultSceneIndex].RootNodeIndices);
        while (pending.TryPop(out var node))
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (comparison.Nodes[node].MeshIndex is not null && draw.NodeMeshIndices[node] is not null)
            {
                return true;
            }

            foreach (var child in comparison.Nodes[node].Children)
            {
                pending.Push(child);
            }
        }

        return false;
    }

    /// <summary>Whether every clock of a clip's geometry channels keeps key times as clip times.</summary>
    /// <param name="animation">One clip after the exclusive-layer selection.</param>
    /// <returns>True when the clip and each geometry track has no clock or an identity clamp.</returns>
    private static bool HasClipTimeKeys(SceneAnimation animation)
    {
        return IsIdentityClamp(animation.Clock) &&
               animation.TransformTracks.All(static track => IsIdentityClamp(track.Clock)) &&
               animation.EulerRotationTracks.All(static track => IsIdentityClamp(track.Clock)) &&
               animation.MatrixTracks.All(static track => IsIdentityClamp(track.Clock)) &&
               animation.MorphTracks.All(static track => IsIdentityClamp(track.Clock)) &&
               animation.MorphTargetTracks.All(static track => IsIdentityClamp(track.Clock));
    }

    /// <summary>Whether a clock is absent or maps clip time t to t clamped to its source interval.</summary>
    /// <param name="clock">One optional clip or track clock.</param>
    /// <returns>True for no clock, or frequency 1, phase 0 and the clamp cycle.</returns>
    private static bool IsIdentityClamp(SceneAnimationClock? clock)
    {
        return clock is null || (clock.Frequency == 1f && clock.PhaseSeconds == 0f &&
                                 clock.Cycle == SceneAnimationCycle.Clamp);
    }

    /// <summary>Whether a clip's dense schedule stays within the sampling bound.</summary>
    /// <param name="animation">One clip whose key times are clip times.</param>
    /// <returns>False when the schedule would exceed its time or input-key bound.</returns>
    private static bool IsBounded(SceneAnimation animation)
    {
        try
        {
            _ = new SceneDenseSampleSchedule(KeyTimes(animation), animation.DurationSeconds);
            return true;
        }
        catch (NotSupportedException)
        {
            return false;
        }
    }

    /// <summary>Adds the knot times of a Granny transform's present curves.</summary>
    /// <param name="keys">The clip's key-time lists.</param>
    /// <param name="translation">The optional translation curve.</param>
    /// <param name="rotation">The optional rotation curve.</param>
    /// <param name="scaleRows">The scale/shear row curves, possibly empty.</param>
    private static void AddGranny(List<IReadOnlyList<float>> keys, SceneGrannyCurve? translation,
        SceneGrannyCurve? rotation, IReadOnlyList<SceneGrannyCurve> scaleRows)
    {
        if (translation is not null)
        {
            keys.Add(translation.Times);
        }

        if (rotation is not null)
        {
            keys.Add(rotation.Times);
        }

        foreach (var row in scaleRows)
        {
            keys.Add(row.Times);
        }
    }

    /// <summary>Returns a scalar curve's key times, or its start and stop for a B-spline payload.</summary>
    /// <param name="curve">One scalar or vector curve.</param>
    /// <returns>The curve's key times.</returns>
    private static IReadOnlyList<float> Times(SceneCurve curve)
    {
        if (curve.Spline is { } spline)
        {
            return [spline.StartSeconds, spline.StopSeconds];
        }

        return curve.Times;
    }

    /// <summary>Names clips for a statement, at most a fixed number of them.</summary>
    /// <param name="source">The source document whose clip names are quoted.</param>
    /// <param name="clips">The original clip indices, in order.</param>
    /// <returns>For example "clip 1 'walk', clip 2 'run' and 3 more clips".</returns>
    private static string Names(ModelDocument source, IReadOnlyList<int> clips)
    {
        var text = new StringBuilder();
        var named = Math.Min(clips.Count, MaximumNamedClips);
        for (var index = 0; index < named; index++)
        {
            if (index != 0)
            {
                text.Append(index == named - 1 && named == clips.Count ? " and " : ", ");
            }

            text.Append(CultureInfo.InvariantCulture,
                $"clip {clips[index]} '{Shorten(source.Animations[clips[index]].Name)}'");
        }

        if (clips.Count > named)
        {
            text.Append(CultureInfo.InvariantCulture, $" and {clips.Count - named} more clips");
        }

        return text.ToString();
    }

    /// <summary>Appends one "Not sampled" sentence to a statement.</summary>
    /// <param name="statement">The statement being built.</param>
    /// <param name="sentence">The sentence after "Not sampled: ".</param>
    private static void Append(StringBuilder statement, string sentence)
    {
        if (statement.Length != 0)
        {
            statement.Append(' ');
        }

        statement.Append("Not sampled: ").Append(sentence);
    }

    /// <summary>Bounds a quoted refusal message.</summary>
    /// <param name="message">The refusal's own message.</param>
    /// <returns>The message, cut to a fixed length.</returns>
    private static string Quote(string message)
    {
        return message.Length <= MaximumQuotedReasonLength
            ? message
            : message[..MaximumQuotedReasonLength] + "...";
    }
}
