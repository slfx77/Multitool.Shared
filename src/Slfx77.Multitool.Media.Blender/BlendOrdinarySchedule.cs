// SPDX-License-Identifier: 0BSD

using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Models.Export;

namespace Slfx77.Multitool.Media.Blender;

/// <summary>
///     Builds the ordinary route's saved-pose schedule of one clip: every source knot and every written key time as a
///     span point, with each channel's degree declared, so spans that only low-degree channels bracket get
///     <see cref="SceneDenseSampleSchedule.LowDegreeStepsPerSpan" /> steps (the argument and its condition are in the
///     remarks of <see cref="SceneDenseSampleSchedule" />).
/// </summary>
/// <remarks>
///     <para>
///         Channels: the source key times of every unclocked transform, matrix, Euler and morph track, and the written
///         key times of every driven curve the package writes (<see cref="BlendAnimationCurves.Lower" /> with the
///         plan's candidate owner), except property tracks, which move no vertex and no normal.
///     </para>
///     <para>
///         Low-degree: a source channel stored as Step or Linear translation, scale, Euler or morph values, a Granny
///         curve of degree at most 2 (a transform track's Granny curve, or a Granny 1 or Granny 2 SRT track whose every
///         curve is of degree at most 2), a step or linear matrix track or a quadratic Granny 2 matrix track; a written
///         curve whose interpolation and every segment interpolation are Linear or Step. Not low-degree: a rotation
///         track other than Step (its interpolation is not polynomial in its stored components), cubic and Gamebryo
///         interpolations, a B-spline payload (its interior knots are not given), and every clocked track or clip,
///         whose knots are not clip times; a clocked one brackets the whole clip.
///     </para>
///     <para>
///         The Granny 1 sampled lowering writes linear keys on a 4,096-step lattice of the clip over quadratic source
///         curves, so every span of such a clip is low-degree: about 4,129 span points and 16,513 times for the AWE
///         idles instead of 132,097 at full count.
///     </para>
/// </remarks>
internal static class BlendOrdinarySchedule
{
    /// <summary>Builds the schedule of one written clip.</summary>
    /// <param name="animation">The source clip.</param>
    /// <param name="preparation">The plan's candidate owner, whose keys the package writes.</param>
    /// <param name="token">Cancels the traversal and key lowering.</param>
    /// <returns>The clip's schedule.</returns>
    /// <exception cref="NotSupportedException">A channel cannot be lowered or the schedule is too large.</exception>
    internal static SceneDenseSampleSchedule Create(SceneAnimation animation, BlendGrannySrtPreparation preparation,
        CancellationToken token)
    {
        ArgumentNullException.ThrowIfNull(animation);
        ArgumentNullException.ThrowIfNull(preparation);
        var keys = new List<IReadOnlyList<float>>();
        var low = new List<bool>();
        var end = BlendAnimationAdmission.Duration(animation, token);
        AddSource(keys, low, animation, end);
        foreach (var curve in BlendAnimationCurves.Enumerate(animation))
        {
            token.ThrowIfCancellationRequested();
            if (curve.State == SceneAnimationChannelState.NotDriven || curve.SourceDomain == "property-tracks")
            {
                continue;
            }

            var lowered = BlendAnimationCurves.Lower(curve, token, preparation);
            keys.Add(lowered.Times);
            low.Add(IsLinear(lowered.Interpolation) &&
                    (lowered.SegmentInterpolations?.All(IsLinear) ?? true));
        }

        return new SceneDenseSampleSchedule(keys, low, end);
    }

    /// <summary>Adds the source channels of a clip with their degree.</summary>
    private static void AddSource(List<IReadOnlyList<float>> keys, List<bool> low, SceneAnimation animation,
        float end)
    {
        float[] whole = [0f, end];
        if (animation.Clock is not null)
        {
            // No source knot is a clip time, so no span is known to be low-degree.
            Add(keys, low, whole, false);
            return;
        }

        foreach (var track in animation.TransformTracks)
        {
            if (track.Clock is not null)
            {
                Add(keys, low, whole, false);
            }
            else if (track.Spline is { } spline)
            {
                Add(keys, low, [spline.StartSeconds, spline.StopSeconds], false);
            }
            else if (track.GrannyCurve is { } curve)
            {
                Add(keys, low, curve.Times, curve.Degree <= 2);
            }
            else
            {
                Add(keys, low, track.Times, IsLinear(track.Interpolation) &&
                                            (track.Property != SceneTransformProperty.Rotation ||
                                             track.Interpolation == SceneInterpolation.Step));
            }
        }

        foreach (var track in animation.MatrixTracks)
        {
            if (track.Clock is not null)
            {
                Add(keys, low, whole, false);
            }
            else if (track.Granny2Srt is { } granny2)
            {
                AddGranny(keys, low, granny2.Translation, granny2.Rotation, granny2.ScaleRows);
            }
            else if (track.GrannySrt is { } granny1)
            {
                var quadratic = AddGranny(keys, low, granny1.Translation, granny1.Rotation, granny1.ScaleRows);
                Add(keys, low, [granny1.StartSeconds, granny1.StopSeconds], quadratic);
            }
            else
            {
                Add(keys, low, track.Times, track.Interpolation is SceneMatrixInterpolation.PreviousKey or
                    SceneMatrixInterpolation.NextKey or SceneMatrixInterpolation.LinearClamped or
                    SceneMatrixInterpolation.LinearExtrapolatedEnd or SceneMatrixInterpolation.QuadraticGranny2);
            }
        }

        foreach (var track in animation.EulerRotationTracks)
        {
            if (track.Clock is not null)
            {
                Add(keys, low, whole, false);
                continue;
            }

            AddCurve(keys, low, track.X);
            AddCurve(keys, low, track.Y);
            AddCurve(keys, low, track.Z);
        }

        foreach (var track in animation.MorphTracks)
        {
            Add(keys, low, track.Clock is null ? track.Times : whole,
                track.Clock is null && IsLinear(track.Interpolation));
        }

        foreach (var track in animation.MorphTargetTracks)
        {
            if (track.Clock is null)
            {
                AddCurve(keys, low, track.Weight);
            }
            else
            {
                Add(keys, low, whole, false);
            }
        }
    }

    /// <summary>Adds the knot times of a Granny transform's present curves.</summary>
    /// <returns>Whether every present curve is of degree at most 2.</returns>
    private static bool AddGranny(List<IReadOnlyList<float>> keys, List<bool> low, SceneGrannyCurve? translation,
        SceneGrannyCurve? rotation, IReadOnlyList<SceneGrannyCurve> scaleRows)
    {
        var quadratic = (translation?.Degree ?? 0) <= 2 && (rotation?.Degree ?? 0) <= 2 &&
                        scaleRows.All(static row => row.Degree <= 2);
        if (translation is not null)
        {
            Add(keys, low, translation.Times, quadratic);
        }

        if (rotation is not null)
        {
            Add(keys, low, rotation.Times, quadratic);
        }

        foreach (var row in scaleRows)
        {
            Add(keys, low, row.Times, quadratic);
        }

        return quadratic;
    }

    /// <summary>Adds one scalar curve; a B-spline exposes only its start and stop and is not low-degree.</summary>
    private static void AddCurve(List<IReadOnlyList<float>> keys, List<bool> low, SceneCurve curve)
    {
        if (curve.Spline is { } spline)
        {
            Add(keys, low, [spline.StartSeconds, spline.StopSeconds], false);
        }
        else
        {
            Add(keys, low, curve.Times, IsLinear(curve.Interpolation));
        }
    }

    /// <summary>Adds one channel's key times and its degree flag.</summary>
    private static void Add(List<IReadOnlyList<float>> keys, List<bool> low, IReadOnlyList<float> times,
        bool lowDegree)
    {
        keys.Add(times);
        low.Add(lowDegree);
    }

    /// <summary>Whether an interpolation is linear or constant between keys.</summary>
    private static bool IsLinear(SceneInterpolation interpolation)
    {
        return interpolation is SceneInterpolation.Linear or SceneInterpolation.Step;
    }
}
