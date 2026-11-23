// SPDX-License-Identifier: 0BSD

using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Models.Export;

namespace Slfx77.Multitool.Media.Models;

/// <summary>Preserves a selected clip's output interval when its longest morph channel belongs to an omitted alternative.</summary>
internal static class ModelGltfExclusiveMorphTimeline
{
    /// <summary>Appends one held terminal key only when exclusive morph omission would shorten actual playback.</summary>
    /// <param name="source">Original clip identities and complete clock windows, including omitted alternatives.</param>
    /// <param name="layers">The source-bound static exclusive selection.</param>
    /// <param name="prepared">Already lowered geometry and pointer channels; none are modified in place.</param>
    /// <param name="token">Cancels clip traversal and numeric copying before output publication.</param>
    /// <returns>The original preparation when unchanged, or a preparation with one extended channel per shortened clip.</returns>
    /// <exception cref="InvalidDataException">Source and lowered clip identities disagree or a numeric payload is malformed.</exception>
    /// <exception cref="NotSupportedException">The terminal key exceeds the existing numeric storage budget.</exception>
    /// <remarks>
    ///     All previous segments remain identical. A cubic curve's former terminal outgoing derivative is unused
    ///     by its previous segment and becomes zero; the new held segment has zero derivatives and equal endpoint values.
    ///     This also preserves quaternion direction because normalization of a constant nonzero quaternion is constant.
    ///     Only independently owned lowered arrays are replaced; the original document remains available to other writers.
    /// </remarks>
    internal static ModelGltfLoweringResult Apply(ModelDocument source, ModelGltfLayerPlan layers,
        ModelGltfLoweringResult prepared, CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        prepared.AnimationMap.RequireCounts(source.Animations.Count, prepared.Document.Animations.Count);
        var affected = false;
        foreach (var clip in source.Animations)
        {
            token.ThrowIfCancellationRequested();
            if (!ModelGltfExclusiveMorphs.Affects(clip, layers, token))
            {
                continue;
            }

            affected = true;
            break;
        }

        if (!affected)
        {
            return prepared;
        }

        var clips = prepared.Document.Animations.ToArray();
        var properties = prepared.PropertyChannels.ToArray();
        var visibility = prepared.VisibilityChannels.ToArray();
        var propertyIndices =
            Enumerable.Range(0, properties.Length).ToLookup(index => properties[index].SourceAnimation);
        var visibilityIndices =
            Enumerable.Range(0, visibility.Length).ToLookup(index => visibility[index].SourceAnimation);
        var changed = false;
        var geometryChanged = false;
        for (var index = 0; index < source.Animations.Count; index++)
        {
            token.ThrowIfCancellationRequested();
            var original = source.Animations[index];
            var selected = ModelGltfExclusiveMorphs.Filter(original, layers, token);
            var clipIndex = prepared.AnimationMap.PreparedIndex(index) ?? -1;
            var standard = clipIndex >= 0;
            if (clipIndex >= clips.Length)
            {
                throw new InvalidDataException("The exclusive morph timeline has no corresponding lowered clip.");
            }

            if (ReferenceEquals(original, selected) || prepared.AnimationMap.OutputIndex(index) is null)
            {
                continue;
            }

            var window = ModelGltfClockLowering.Window(original, token);
            if (SceneClockConversion.PlaybackWindowFailure(window) is { } failure)
            {
                throw new InvalidDataException(failure);
            }

            var end = (float)window.Seconds;
            var current = standard ? LastKey(clips[clipIndex], token) : 0;
            foreach (var channel in propertyIndices[index])
            {
                current = Math.Max(current, LastKey(properties[channel].Curve));
            }

            foreach (var channel in visibilityIndices[index])
            {
                current = Math.Max(current, LastKey(visibility[channel].Curve));
            }

            if (current >= end)
            {
                continue;
            }

            if (standard)
            {
                clips[clipIndex] = Extend(clips[clipIndex], end, token);
                geometryChanged = true;
            }
            else if (propertyIndices[index].FirstOrDefault(-1) is var property && property >= 0)
            {
                properties[property] = properties[property] with
                {
                    Curve = Extend(properties[property].Curve, end, token)
                };
            }
            else if (visibilityIndices[index].FirstOrDefault(-1) is var visible && visible >= 0)
            {
                visibility[visible] = visibility[visible] with
                {
                    Curve = Extend(visibility[visible].Curve, end, token)
                };
            }
            else
            {
                throw new InvalidDataException(
                    "A selected playing clip has no lowered channel to retain its interval.");
            }

            changed = true;
        }

        if (!changed)
        {
            return prepared;
        }

        var document = geometryChanged ? WithAnimations(prepared.Document, clips) : prepared.Document;
        return prepared with { Document = document, PropertyChannels = properties, VisibilityChannels = visibility };
    }

    /// <summary>Finds the actual lowered standard interval without using metadata duration as playback evidence.</summary>
    /// <param name="clip">Strict output geometry channels.</param>
    /// <param name="token">Cancels channel traversal.</param>
    /// <returns>The latest real input key, or zero.</returns>
    private static float LastKey(SceneAnimation clip, CancellationToken token)
    {
        var end = 0f;
        foreach (var track in clip.MorphTracks)
        {
            token.ThrowIfCancellationRequested();
            if (track.Times.Count != 0)
            {
                end = Math.Max(end, track.Times[^1]);
            }
        }

        foreach (var track in clip.TransformTracks)
        {
            token.ThrowIfCancellationRequested();
            if (track.Times.Count != 0)
            {
                end = Math.Max(end, track.Times[^1]);
            }
        }

        return end;
    }

    /// <summary>Reads a numeric pointer channel's real terminal time.</summary>
    /// <param name="curve">Already lowered pointer curve.</param>
    /// <returns>The last key, or zero for no keys.</returns>
    private static float LastKey(ModelGltfNumericCurve curve)
    {
        return curve.Times.Count == 0 ? 0 : curve.Times[^1];
    }

    /// <summary>Replaces one exact-node geometry channel while retaining all other lowered clip data.</summary>
    /// <param name="clip">The immutable lowered clip.</param>
    /// <param name="end">Required later endpoint.</param>
    /// <param name="token">Cancels numeric copying.</param>
    /// <returns>A new clip retaining one held terminal key.</returns>
    private static SceneAnimation Extend(SceneAnimation clip, float end, CancellationToken token)
    {
        var morphs = clip.MorphTracks.ToArray();
        var transforms = clip.TransformTracks.ToArray();
        if (morphs.Length != 0)
        {
            var track = morphs[0];
            var curve = Extend(
                new ModelGltfNumericCurve(track.Times, track.Weights, track.TargetCount, track.Interpolation), end,
                token);
            morphs[0] = new SceneMorphTrack(track.NodeIndex, track.TargetCount, curve.Times, curve.Values,
                track.Interpolation,
                track.Clock, track.TbcParameters, track.TbcEndpoints, track.SourcePolicy);
        }
        else if (transforms.Length != 0)
        {
            var track = transforms[0];
            var width = track.Property == SceneTransformProperty.Rotation ? 4 : 3;
            var curve = Extend(new ModelGltfNumericCurve(track.Times, track.Values, width, track.Interpolation), end,
                token);
            transforms[0] = new SceneTransformTrack(track.NodeIndex, track.Property, curve.Times, curve.Values,
                track.Interpolation,
                track.Clock, track.State, track.StaticValue, track.Spline, track.TbcParameters, track.TbcEndpoints,
                track.SourcePolicy, track.GamebryoSquadPolicy, track.GrannyCurve);
        }
        else
        {
            throw new InvalidDataException("A lowered standard clip has no geometry channel.");
        }

        return new SceneAnimation(clip.Name, morphs, clip.ExtrasJson, transforms, clip.MatrixTracks,
            clip.DurationSeconds,
            clip.TransformBases, clip.Clock, clip.Timing, clip.Events, clip.SourcePolicy, clip.EulerRotationTracks,
            clip.PropertyTracks, clip.MorphTargetTracks);
    }

    /// <summary>Copies a standard numeric curve and appends its exact terminal value with a constant continuation.</summary>
    /// <param name="curve">The complete lowered scalar/vector curve, including cubic derivatives.</param>
    /// <param name="end">A finite endpoint strictly later than the final key.</param>
    /// <param name="token">Cancels each bounded numeric copy.</param>
    /// <returns>New immutable-by-ownership numeric buffers; earlier polynomial segments are unchanged.</returns>
    /// <exception cref="InvalidDataException">The curve is empty, nonstandard or inconsistent.</exception>
    /// <exception cref="NotSupportedException">The expanded curve exceeds the common numeric budget.</exception>
    private static ModelGltfNumericCurve Extend(ModelGltfNumericCurve curve, float end, CancellationToken token)
    {
        var cubic = curve.Interpolation == SceneInterpolation.CubicSpline;
        var stride = checked(curve.Width * (cubic ? 3 : 1));
        if (curve.Times.Count == 0 || curve.Values.Count != (long)curve.Times.Count * stride ||
            !float.IsFinite(end) || end <= curve.Times[^1] ||
            curve.Interpolation is not (SceneInterpolation.Linear or SceneInterpolation.Step
                or SceneInterpolation.CubicSpline))
        {
            throw new InvalidDataException(
                "A held terminal key requires a nonempty strict numeric channel and a later finite endpoint.");
        }

        var count = checked(curve.Times.Count + 1);
        // A geometry-track constructor copies both arrays once more; reserve both complete copies.
        if (count > SceneClockConversion.MaximumKeys ||
            2L * count * (stride + 1L) * sizeof(float) > SceneClockConversion.MaximumNumericBytes)
        {
            throw new NotSupportedException("The exclusive morph timeline exceeds the numeric channel budget.");
        }

        var times = new float[count];
        var values = new float[checked(count * stride)];
        for (var key = 0; key < curve.Times.Count; key++)
        {
            token.ThrowIfCancellationRequested();
            times[key] = curve.Times[key];
        }

        for (var value = 0; value < curve.Values.Count; value++)
        {
            if ((value & 1023) == 0)
            {
                token.ThrowIfCancellationRequested();
            }

            values[value] = curve.Values[value];
        }

        times[^1] = end;
        var oldStart = (curve.Times.Count - 1) * stride;
        var newStart = curve.Times.Count * stride;
        for (var component = 0; component < curve.Width; component++)
        {
            if ((component & 1023) == 0)
            {
                token.ThrowIfCancellationRequested();
            }

            if (cubic)
            {
                values[oldStart + 2 * curve.Width + component] = 0;
                values[newStart + curve.Width + component] = values[oldStart + curve.Width + component];
            }
            else
            {
                values[newStart + component] = values[oldStart + component];
            }
        }

        return new ModelGltfNumericCurve(times, values, curve.Width, curve.Interpolation);
    }

    /// <summary>Replaces only the derived animation collection without discarding any prepared document declaration.</summary>
    /// <param name="source">The prepared graph whose non-animation children remain shared immutable objects.</param>
    /// <param name="animations">The new strict clip domain.</param>
    /// <returns>An independent root with every original prepared field preserved.</returns>
    private static ModelDocument WithAnimations(ModelDocument source, IEnumerable<SceneAnimation> animations)
    {
        return new ModelDocument(source.SourceFormat, source.Name, source.Scenes, source.Nodes, source.Meshes,
                source.Materials,
                source.Images, source.Samplers, animations, source.DefaultSceneIndex, source.SourceIdentity,
                source.ExtrasJson, source.Skins, source.Diagnostics, source.Units, source.SourceBasis,
                source.NativeStates, source.LayerSets, source.Palettes, source.Cameras)
            { SourceProvenance = source.SourceProvenance, ReflectedFaces = source.ReflectedFaces };
    }
}
