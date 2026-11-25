// SPDX-License-Identifier: 0BSD

using System.Globalization;
using System.Numerics;
using Slfx77.Multitool.Core.Models;

namespace Slfx77.Multitool.Media.Blender;

/// <summary>Decides purely whether a Granny 1 skinned document takes the direct editable-action route, and why not.</summary>
/// <remarks>
///     <para>
///         A candidate enters the native planning branch (<see cref="BlendNativeAdmission" />), so its plan is on the
///         direct route (<see cref="BlendExportRouteSelection" />). Every other Granny 1 document keeps the ordinary
///         route and its rows exactly as before. The direct route never falls back at write time, so this check
///         predicts every refusal the construction can make from the source alone: the scene and skin profile, the split
///         rig's joints, the hierarchy fold (<see cref="BlendDirectRigTransparentNodes" />), the geometry profile, the
///         clip and track profile, the span predicates, held scale/shear rows, seams, singular frames and the key and byte
///         budgets. It walks knots only.
///     </para>
///     <para>
///         Span predicates are the GLB writer's for the same source (degree one or two, strictly increasing knots,
///         covering the clip), and a scale/shear row is held when every control is within 1e-6 of max(1, |first|) of
///         its row's first control, the GLB writer's stored-factor rule. A held row is written as a constant pose scale;
///         its largest variation is stated (<see cref="HeldVariation" />). A row beyond the rule is not a candidate.
///     </para>
/// </remarks>
internal static class BlendDirectRigGranny1Source
{
    /// <summary>The held-row allowance relative to max(1, |first control|), the GLB writer's stored-factor rule.</summary>
    internal const double HeldTolerance = 1e-6;

    /// <summary>The per-clip statement feature of a direct Granny 1 plan: the largest held scale/shear variation.</summary>
    internal const string HeldFeature = "animation/granny-srt/held-scale-shear";

    /// <summary>The reason code of the held scale/shear statement.</summary>
    internal const string HeldReason = "direct-granny1-scale-shear-held";

    private const int MaximumJoints = 4096;
    private const int MaximumNodes = 65536;
    private const int MaximumClips = 65536;
    private const long MaximumBytes = 128L * 1024 * 1024;

    /// <summary>Whether any clip holds a Granny 1 track.</summary>
    /// <param name="document">The source.</param>
    /// <param name="token">Cancels the traversal.</param>
    /// <returns>True when a matrix track carries <see cref="SceneMatrixTrack.GrannySrt" />.</returns>
    internal static bool HasGranny1Tracks(ModelDocument document, CancellationToken token)
    {
        ArgumentNullException.ThrowIfNull(document);
        foreach (var clip in document.Animations)
        {
            token.ThrowIfCancellationRequested();
            if (clip.MatrixTracks.Any(static track => track.GrannySrt is not null))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>Whether the document is a direct-route Granny 1 candidate.</summary>
    /// <param name="document">The structurally validated source.</param>
    /// <param name="token">Cancels the check.</param>
    /// <returns>True when <see cref="Refusal" /> is null.</returns>
    internal static bool IsCandidate(ModelDocument document, CancellationToken token)
    {
        return Refusal(document, token) is null;
    }

    /// <summary>Names the first reason the document cannot take the direct route, or returns null for a candidate.</summary>
    /// <param name="source">The structurally validated source.</param>
    /// <param name="token">Cancels the check.</param>
    /// <returns>The refusal, or null.</returns>
    internal static string? Refusal(ModelDocument source, CancellationToken token)
    {
        ArgumentNullException.ThrowIfNull(source);
        token.ThrowIfCancellationRequested();
        if (!HasGranny1Tracks(source, token))
        {
            return "The document has no Granny 1 SRT track.";
        }

        if (source.Cameras.Count > 0 || source.LayerSets.Count > 0 || source.ReflectedFaces is not null)
        {
            return "The document has cameras, layer sets or reflected faces, which the direct route does not write.";
        }

        if (source.Nodes.Count is < 1 or > MaximumNodes || source.Animations.Count > MaximumClips)
        {
            return "The document's nodes or clips exceed the direct route's bounded domain.";
        }

        if (source.Skins.Count != 1)
        {
            return string.Format(CultureInfo.InvariantCulture,
                "The direct route takes one Granny 1 skin; the document has {0}.", source.Skins.Count);
        }

        var skin = source.Skins[0];
        if (skin.BindMode != SceneSkinBindMode.InverseBind || skin.JointNodeIndices.Count is < 1 or > MaximumJoints ||
            skin.InverseBindMatrices.Count != skin.JointNodeIndices.Count)
        {
            return "The skin needs a complete inverse-bind palette of 1 through 4,096 joints.";
        }

        var joints = new HashSet<int>();
        return JointRefusal(source, skin, joints, token) ?? NodeRefusal(source, token) ??
               HierarchyRefusal(source, skin.JointNodeIndices, joints, token) ?? GeometryRefusal(source, token) ??
               ClipRefusal(source, joints, token);
    }

    /// <summary>Names why one Granny 1 track cannot become editable Bezier channels over a clip, or returns null.</summary>
    /// <param name="source">The track.</param>
    /// <param name="duration">The clip duration in seconds.</param>
    /// <param name="token">Cancels the knot traversal.</param>
    /// <returns>The refusal, or null.</returns>
    internal static string? TrackRefusal(SceneGranny1SrtCurve source, float duration, CancellationToken token)
    {
        ArgumentNullException.ThrowIfNull(source);
        for (var row = 0; row < source.ScaleRows.Count; row++)
        {
            if (!Variation(source.ScaleRows[row], out var variation, token))
            {
                return string.Format(CultureInfo.InvariantCulture,
                    "Scale/shear row {0} varies by {1:R} from its first control, beyond 1e-6 of max(1, |first|); " +
                    "animated scale or shear has no editable pose-bone form.", row, variation);
            }
        }

        foreach (var (name, curve) in new[] { ("translation", source.Translation), ("rotation", source.Rotation) })
        {
            if (CurveRefusal(name, curve, duration, token) is { } refusal)
            {
                return refusal;
            }
        }

        try
        {
            var first = source.SampleFrame(0, token);
            if (first.Rotation == default || !Nonsingular(first.ScaleShear))
            {
                return "The frame at clip time zero has a zero rotation or a singular scale/shear.";
            }
        }
        catch (ArithmeticException error)
        {
            return "The frame at clip time zero is not finite: " + error.Message;
        }

        return null;
    }

    /// <summary>The largest held scale/shear variation over the Granny 1 tracks of one clip.</summary>
    /// <param name="clip">The clip.</param>
    /// <param name="token">Cancels the traversal.</param>
    /// <returns>The largest |control - first control| over every scale/shear row, its track and row, or -1 without rows.</returns>
    internal static (double Variation, int Track, int Row) HeldVariation(SceneAnimation clip, CancellationToken token)
    {
        ArgumentNullException.ThrowIfNull(clip);
        var result = (Variation: 0d, Track: -1, Row: -1);
        for (var track = 0; track < clip.MatrixTracks.Count; track++)
        {
            if (clip.MatrixTracks[track].GrannySrt is not { } source)
            {
                continue;
            }

            for (var row = 0; row < source.ScaleRows.Count; row++)
            {
                _ = Variation(source.ScaleRows[row], out var variation, token);
                if (result.Track < 0 || variation > result.Variation)
                {
                    result = (variation, track, row);
                }
            }
        }

        return result;
    }

    /// <summary>Requires unique Granny 1 split-rig joints with invertible binds and usable rest frames.</summary>
    private static string? JointRefusal(ModelDocument source, SceneSkin skin, HashSet<int> joints,
        CancellationToken token)
    {
        for (var joint = 0; joint < skin.JointNodeIndices.Count; joint++)
        {
            token.ThrowIfCancellationRequested();
            var node = skin.JointNodeIndices[joint];
            if ((uint)node >= (uint)source.Nodes.Count || !joints.Add(node))
            {
                return "The skin palette names an absent or repeated joint node.";
            }

            var declaration = source.Nodes[node];
            if (declaration.WorldComposition != SceneWorldComposition.Granny1Pc53 ||
                declaration.Granny2Transform is not null || declaration.RigidSkinBinding is not null)
            {
                return string.Format(CultureInfo.InvariantCulture,
                    "Joint node {0} is not a Granny 1 split-rig node (Granny1Pc53, no Granny 2 frame or rigid binding).",
                    node);
            }

            if (!SceneAffineTransform.TryInvert(skin.InverseBindMatrices[joint], out _) ||
                !Nonsingular(skin.InverseBindMatrices[joint]))
            {
                return string.Format(CultureInfo.InvariantCulture, "The inverse bind of joint {0} is singular.", joint);
            }

            var frame = BlendDirectRigJointFrame.Create(source, node, token)!;
            if (frame.Effective.Rotation == default || !Nonsingular(frame.Effective.ScaleShear))
            {
                return string.Format(CultureInfo.InvariantCulture,
                    "The rest frame of joint node {0} has a zero rotation or a singular scale/shear.", node);
            }
        }

        return null;
    }

    /// <summary>Requires every node to be one the direct importer writes.</summary>
    private static string? NodeRefusal(ModelDocument source, CancellationToken token)
    {
        for (var index = 0; index < source.Nodes.Count; index++)
        {
            token.ThrowIfCancellationRequested();
            var node = source.Nodes[index];
            if (!node.Visible || node.CameraIndex.HasValue || node.Presentation is not null ||
                node.Billboard is not null || node.RigidSkinBinding is not null || node.Granny2Transform is not null ||
                !Enum.IsDefined(node.WorldComposition) || (node.MeshIndex.HasValue && !node.SkinIndex.HasValue))
            {
                return string.Format(CultureInfo.InvariantCulture,
                    "Node {0} has a hidden rest, a camera, presentation, a billboard, a rigid binding, a Granny 2 " +
                    "frame or an unskinned mesh, which the direct route does not write.", index);
            }
        }

        return null;
    }

    /// <summary>Requires an unambiguous forest whose only nonjoint nodes below joints fold, and usable root worlds.</summary>
    private static string? HierarchyRefusal(ModelDocument source, IReadOnlyList<int> palette, HashSet<int> joints,
        CancellationToken token)
    {
        if (!BlendDirectRigSourceHierarchy.TryParents(source, joints, out var parents, out _, out var refusal, token))
        {
            return refusal ?? "The source nodes do not form an unambiguous forest.";
        }

        Matrix4x4[] worlds;
        try
        {
            worlds = BlendDirectRigChannels.RestWorlds(source, parents, token);
        }
        catch (Exception error) when (error is ArithmeticException or ArgumentException or
                                          BlendDirectRigRefusalException)
        {
            return "The source rest worlds cannot be composed: " + error.Message;
        }

        foreach (var joint in palette)
        {
            token.ThrowIfCancellationRequested();
            var parent = parents[joint];
            while (parent >= 0 && !joints.Contains(parent))
            {
                parent = parents[parent];
            }

            if (parent < 0 && parents[joint] >= 0 && !Nonsingular(worlds[parents[joint]]))
            {
                return string.Format(CultureInfo.InvariantCulture,
                    "The rest world above root joint node {0} is singular.", joint);
            }
        }

        return null;
    }

    /// <summary>Requires complete native skinned geometry with ordinary float weights of one through four slots.</summary>
    private static string? GeometryRefusal(ModelDocument source, CancellationToken token)
    {
        for (var mesh = 0; mesh < source.Meshes.Count; mesh++)
        {
            for (var primitive = 0; primitive < source.Meshes[mesh].Primitives.Count; primitive++)
            {
                token.ThrowIfCancellationRequested();
                var value = source.Meshes[mesh].Primitives[primitive];
                if (value.MorphTargets.Count != 0 || value.SkinInfluences is not { } influences ||
                    value.NormalMode != SceneNormalMode.Vertex || value.PointIndices is not null ||
                    influences.Granny2FourWeightBytes is not null || influences.InfluencesPerVertex is < 1 or > 4)
                {
                    return string.Format(CultureInfo.InvariantCulture,
                        "Mesh {0} primitive {1} has morph targets, no skin, flat normals, point remapping, raw " +
                        "Granny 2 weights or more than four slots.", mesh, primitive);
                }
            }
        }

        return null;
    }

    /// <summary>Requires unclocked unit-weight clips of Granny 1 joint tracks within the key and byte budgets.</summary>
    private static string? ClipRefusal(ModelDocument source, HashSet<int> joints, CancellationToken token)
    {
        long keys = 0, bytes = 0, scalars = 0, stream = 0;
        for (var index = 0; index < source.Animations.Count; index++)
        {
            token.ThrowIfCancellationRequested();
            var clip = source.Animations[index];
            if (clip.Clock is not null || clip.SourcePolicy?.AccumulationRoot is not null ||
                clip.SourcePolicy?.Weight is { } weight && !weight.Equals(1f))
            {
                return string.Format(CultureInfo.InvariantCulture,
                    "Clip {0} has a clock, an accumulation root or a partial weight.", index);
            }

            if (clip.TransformTracks.Count != 0 || clip.TransformBases.Count != 0 ||
                clip.EulerRotationTracks.Count != 0 || clip.MorphTracks.Count != 0 ||
                clip.MorphTargetTracks.Count != 0 || clip.PropertyTracks.Count != 0)
            {
                return string.Format(CultureInfo.InvariantCulture,
                    "Clip {0} has channels other than Granny 1 matrix tracks.", index);
            }

            var duration = BlendAnimationAdmission.Duration(clip, token);
            if (!float.IsFinite(duration) || duration > BlendAnimationAdmission.MaximumDurationSeconds)
            {
                return string.Format(CultureInfo.InvariantCulture,
                    "Clip {0} exceeds the native timeline domain.", index);
            }

            var driven = new HashSet<int>();
            for (var track = 0; track < clip.MatrixTracks.Count; track++)
            {
                var value = clip.MatrixTracks[track];
                if (value.Clock is not null || value.GrannySrt is not { } granny1 || !joints.Contains(value.NodeIndex) ||
                    !driven.Add(value.NodeIndex))
                {
                    return string.Format(CultureInfo.InvariantCulture,
                        "Clip {0} track {1} has a clock, is not a Granny 1 SRT track, does not drive a joint of the " +
                        "skin or repeats one.", index, track);
                }

                if (TrackRefusal(granny1, duration, token) is { } refusal)
                {
                    return string.Format(CultureInfo.InvariantCulture, "Clip {0} track {1}: {2}", index, track,
                        refusal);
                }

                Charge(Keys(granny1.Translation, duration, token), 3, granny1.Translation);
                Charge(Keys(granny1.Rotation, duration, token), 4, granny1.Rotation);
                Charge(1, 3, null);
            }

            if (keys > BlendDirectRigChannelCurves.MaximumKeys || bytes > BlendDirectRigChannels.MaximumBytes ||
                scalars > BlendDirectRigChannelCurves.MaximumKeys || stream > MaximumBytes)
            {
                return "The editable channels exceed the direct route's key or byte budget.";
            }
        }

        return null;

        // The same charges the construction makes per channel (BlendDirectRigChannels) and per rig
        // (BlendDirectRigSet); a constant channel is charged even when the construction omits it.
        void Charge(long count, int width, SceneGrannyCurve? curve)
        {
            var bezier = curve is { ControlPointCount: > 1, Degree: 2 };
            keys += count;
            bytes += count * (3 + 3 * width) * sizeof(float);
            scalars += count * width;
            stream += count * (width + 1) * sizeof(float) * (bezier ? 3 : 1);
        }
    }

    /// <summary>Names why one translation or rotation curve cannot be written as knot-span segments, or returns null.</summary>
    private static string? CurveRefusal(string name, SceneGrannyCurve? curve, float duration, CancellationToken token)
    {
        if (curve is not { ControlPointCount: > 1 })
        {
            return null;
        }

        if (curve.Degree is not (1 or 2))
        {
            return "The " + name + " curve holds each control until the next knot (degree 0).";
        }

        for (var index = 1; index < curve.ControlPointCount; index++)
        {
            token.ThrowIfCancellationRequested();
            if (!(curve.Times[index] > curve.Times[index - 1]))
            {
                return "The " + name + " curve has repeated knots.";
            }
        }

        if (!(duration > 0) || curve.Times[0] > 0 || curve.Times[^1] < duration)
        {
            return string.Format(CultureInfo.InvariantCulture,
                "The {0} curve does not cover the clip [0, {1:R}] s.", name, duration);
        }

        var seam = BlendDirectRigGranny1Channels.SeamRefusal(
            SceneGranny1CurveSpans.Enumerate(curve, 0, duration, token), curve.ComponentCount, token);
        return seam is null ? null : "The " + name + " curve: " + seam;
    }

    /// <summary>The key count of one written channel: a span count plus one, or one for a constant.</summary>
    private static long Keys(SceneGrannyCurve? curve, float duration, CancellationToken token)
    {
        return curve is { ControlPointCount: > 1 }
            ? SceneGranny1CurveSpans.Enumerate(curve, 0, duration, token).Count + 1L
            : 1;
    }

    /// <summary>Measures how far a scale/shear row's controls move from its first, and whether it is held.</summary>
    private static bool Variation(SceneGrannyCurve row, out double variation, CancellationToken token)
    {
        variation = 0;
        var held = true;
        var width = row.ComponentCount;
        for (var control = 1; control < row.ControlPointCount; control++)
        {
            token.ThrowIfCancellationRequested();
            for (var lane = 0; lane < width; lane++)
            {
                double first = row.ControlPoints[lane];
                double value = row.ControlPoints[control * width + lane];
                var difference = Math.Abs(value - first);
                variation = Math.Max(variation, difference);
                held &= difference <= HeldTolerance * Math.Max(1, Math.Abs(first));
            }
        }

        return held;
    }

    /// <summary>Whether the three-by-three linear part has a finite nonzero determinant.</summary>
    private static bool Nonsingular(Matrix4x4 m)
    {
        var determinant = (double)m.M11 * ((double)m.M22 * m.M33 - (double)m.M23 * m.M32) -
                          (double)m.M12 * ((double)m.M21 * m.M33 - (double)m.M23 * m.M31) +
                          (double)m.M13 * ((double)m.M21 * m.M32 - (double)m.M22 * m.M31);
        return double.IsFinite(determinant) && determinant != 0;
    }
}
