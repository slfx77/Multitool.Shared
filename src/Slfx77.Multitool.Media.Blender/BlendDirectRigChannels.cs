// SPDX-License-Identifier: 0BSD

using System.Numerics;
using Slfx77.Multitool.Core.Models;

namespace Slfx77.Multitool.Media.Blender;

/// <summary>Builds source-knot pose actions for an explicitly selected original skin and actual Blender rest.</summary>
/// <remarks>
///     FULL parent inheritance is required. This produces a candidate, not an animation or geometry certificate.
///     Granny 2 joints carry typed frames and Granny 2 tracks; Granny 1 split-rig joints carry their static local and
///     Granny 1 tracks (<see cref="BlendDirectRigGranny1Channels" />). An identity split node between two Granny 1
///     joints is folded (<see cref="BlendDirectRigTransparentNodes" />): its constant local is composed into the child
///     joint's left operand, so the child bone parents to the joint above it.
/// </remarks>
internal static class BlendDirectRigChannels
{
    internal const long MaximumBytes = 128L * 1024 * 1024;

    /// <summary>Returns a complete candidate or an honest structural refusal; cancellation and unexpected failures propagate.</summary>
    /// <param name="source">The immutable original scene, including untouched native channels and inverse binds.</param>
    /// <param name="skinIndex">The exact original skin index.</param>
    /// <param name="requestedRest">Requested row-vector rest matrices in source skin joint order.</param>
    /// <param name="actualRest">Actual stored Blender row-vector rest matrices in that same order.</param>
    /// <param name="result">The complete candidate on success, otherwise null.</param>
    /// <param name="refusal">The structural reason for retaining the existing native matrix route.</param>
    /// <param name="token">Cancellation throughout source traversal and conversion.</param>
    /// <param name="staticDifferenceThreshold">Optional candidate-only scalar pruning threshold; actual omissions are recorded.</param>
    internal static bool TryCreate(ModelDocument source, int skinIndex, IReadOnlyList<Matrix4x4> requestedRest,
        IReadOnlyList<Matrix4x4> actualRest, out BlendDirectRigActions? result, out string? refusal,
        double staticDifferenceThreshold = 0, CancellationToken token = default)
    {
        ArgumentNullException.ThrowIfNull(source);
        ArgumentNullException.ThrowIfNull(requestedRest);
        ArgumentNullException.ThrowIfNull(actualRest);
        token.ThrowIfCancellationRequested();
        if (!double.IsFinite(staticDifferenceThreshold) || staticDifferenceThreshold < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(staticDifferenceThreshold));
        }
        if ((uint)skinIndex >= (uint)source.Skins.Count)
        {
            throw new ArgumentOutOfRangeException(nameof(skinIndex));
        }
        result = null;
        refusal = null;
        try
        {
            result = Create(source, skinIndex, requestedRest, actualRest, staticDifferenceThreshold, token);
            return true;
        }
        catch (BlendDirectRigRefusalException exception)
        {
            refusal = exception.Message;
            return false;
        }
    }

    /// <summary>Owns complete source-associated output only after every original clip has converted successfully.</summary>
    private static BlendDirectRigActions Create(ModelDocument source, int skinIndex,
        IReadOnlyList<Matrix4x4> requestedRest, IReadOnlyList<Matrix4x4> actualRest, double staticThreshold,
        CancellationToken token)
    {
        var skin = source.Skins[skinIndex];
        var count = skin.JointNodeIndices.Count;
        if (source.Nodes.Count > 65536 || count is < 1 or > 4096 || source.Animations.Count > 65536)
        {
            throw new BlendDirectRigRefusalException("Direct armature source collections exceed the bounded conversion domain.");
        }
        if (skin.BindMode != SceneSkinBindMode.InverseBind || skin.InverseBindMatrices.Count != count ||
            requestedRest.Count != count || actualRest.Count != count)
        {
            throw new BlendDirectRigRefusalException("Direct actions require complete original inverse binds and requested/actual rest palettes.");
        }
        SceneValidation.ValidateStructure(source, token);
        var requested = requestedRest.ToArray();
        var actual = actualRest.ToArray();
        foreach (var matrix in requested.Concat(actual))
        {
            if (!SceneValidation.IsFiniteAffine(matrix))
            {
                throw new ArgumentException("Direct armature rests must contain finite affine Scene matrices.", nameof(actualRest));
            }
        }
        var parents = Parents(source, token);
        var folded = Folded(source, token);
        // Each joint's rest frame: a Granny 2 typed frame or a Granny 1 split-rig local and bind.
        var slots = Enumerable.Repeat(-1, source.Nodes.Count).ToArray();
        var frames = new BlendDirectRigJointFrame[count];
        for (var joint = 0; joint < count; joint++)
        {
            var node = skin.JointNodeIndices[joint];
            if (slots[node] >= 0 || source.Nodes[node].RigidSkinBinding is not null ||
                BlendDirectRigJointFrame.Create(source, node, token) is not { } frame)
            {
                throw new BlendDirectRigRefusalException("Direct actions require unique original Granny 2 or Granny 1 split-rig joints without rigid binding overrides.");
            }
            frames[joint] = frame;
            slots[node] = joint;
        }
        var parentJoints = new int[count];
        var parentNodes = new int[count];
        var folds = new double[count][];
        var hasFold = new bool[count];
        var ancestors = new bool[source.Nodes.Count];
        for (var joint = 0; joint < count; joint++)
        {
            token.ThrowIfCancellationRequested();
            var parent = parents[skin.JointNodeIndices[joint]];
            // An identity split node between Granny 1 joints is folded: its local joins the child's left operand,
            // nearest node first (row-vector order: child local, then each folded local, then the parent world).
            while (parent >= 0 && slots[parent] < 0 && folded[parent])
            {
                ancestors[parent] = true;
                var local = BlendDirectRigMath.Row(source.Nodes[parent].LocalTransform);
                folds[joint] = hasFold[joint] ? BlendDirectRigMath.Multiply(folds[joint], local) : local;
                hasFold[joint] = true;
                parent = parents[parent];
            }
            parentNodes[joint] = parent;
            parentJoints[joint] = parent < 0 ? -1 : slots[parent];
            var cursor = parent;
            while (cursor >= 0 && slots[cursor] < 0)
            {
                ancestors[cursor] = true;
                cursor = parents[cursor];
            }
            if (cursor >= 0 && parentJoints[joint] < 0)
            {
                throw new BlendDirectRigRefusalException("An intermediate nonjoint source node separates direct armature joints.");
            }
        }
        var worlds = RestWorlds(source, parents, token);
        var helpers = new double[count][];
        var left = new double[count][];
        for (var joint = 0; joint < count; joint++)
        {
            helpers[joint] = BlendDirectRigMath.Multiply(BlendDirectRigMath.Row(actual[joint]),
                BlendDirectRigMath.Row(skin.InverseBindMatrices[joint]));
        }
        var restLocal = new BlendDirectRigPose[count];
        double projection = 0, anchored = 0, omitted = 0;
        for (var joint = 0; joint < count; joint++)
        {
            token.ThrowIfCancellationRequested();
            var parentJoint = parentJoints[joint];
            var parentNode = parentNodes[joint];
            var parentTransform = parentJoint >= 0
                ? BlendDirectRigMath.Multiply(BlendDirectRigMath.Inverse(helpers[parentJoint]), BlendDirectRigMath.Row(actual[parentJoint]))
                : BlendDirectRigMath.Row(parentNode >= 0 ? worlds[parentNode] : Matrix4x4.Identity);
            if (hasFold[joint])
            {
                parentTransform = BlendDirectRigMath.Multiply(folds[joint], parentTransform);
            }
            left[joint] = BlendDirectRigMath.Multiply(parentTransform, BlendDirectRigMath.Inverse(BlendDirectRigMath.Row(actual[joint])));
            var frame = frames[joint];
            var map = new BlendDirectRigBoneMap(left[joint], helpers[joint], frame.Effective, frame.Local,
                frame.RawRotation, frame.RawPosition, 1);
            restLocal[joint] = map.Pose;
            projection = Math.Max(projection, map.ProjectionResidual);
            anchored = Math.Max(anchored, map.AnchoredHelperTranslation);
        }
        var actions = new List<BlendDirectRigAction>();
        long keys = 0, bytes = 0;
        for (var clipIndex = 0; clipIndex < source.Animations.Count; clipIndex++)
        {
            token.ThrowIfCancellationRequested();
            var clip = source.Animations[clipIndex];
            RequireClip(clip, slots, ancestors, token);
            var duration = BlendAnimationAdmission.Duration(clip, token);
            if (duration > BlendAnimationAdmission.MaximumDurationSeconds)
            {
                throw new BlendDirectRigRefusalException("Direct bone clip duration exceeds the existing native timeline domain.");
            }
            var channels = new List<BlendDirectRigChannel>();
            var consumed = new List<int>();
            for (var trackIndex = 0; trackIndex < clip.MatrixTracks.Count; trackIndex++)
            {
                var track = clip.MatrixTracks[trackIndex];
                var joint = slots[track.NodeIndex];
                if (joint < 0)
                {
                    continue;
                }
                token.ThrowIfCancellationRequested();
                BlendDirectRigBoneMap map;
                BlendDirectRigChannel? location, rotation;
                if (track.Granny2Srt is { } native)
                {
                    RequireTrack(native, duration, token);
                    var first = native.SampleFrame(0, token);
                    var raw = native.Rotation is { } quaternion
                        ? RawAtZero(quaternion, native.SamplingPrecision, true, token) : RotationValues(Quaternion.Identity);
                    var rawPosition = native.Translation is { } translation
                        ? RawAtZero(translation, native.SamplingPrecision, false, token) : PositionValues(Vector3.Zero);
                    var sign = native.QuaternionMode == SceneGranny2QuaternionMode.Negate ? -1d : 1d;
                    if (native.QuaternionMode == SceneGranny2QuaternionMode.RestRelative)
                    {
                        var signed = SceneGranny2PoseMath.AccumulateSingleRotation(
                            new Quaternion((float)raw[0], (float)raw[1], (float)raw[2], (float)raw[3]), native.BindFrame.Rotation,
                            native.QuaternionMode, native.SamplingPrecision, token);
                        raw = RotationValues(signed);
                    }
                    var nativeMap = new BlendDirectRigBoneMap(left[joint], helpers[joint], Effective(first),
                        first.ToLocalMatrix(token), raw, rawPosition, sign);
                    map = nativeMap;
                    location = native.Translation is { ControlPointCount: > 1 } path
                        ? BlendDirectRigChannelCurves.Create(joint, "location", path, duration,
                            native.SamplingPrecision, false, nativeMap.MapPosition, token)
                        : null;
                    rotation = native.Rotation is { ControlPointCount: > 1 } curve
                        ? BlendDirectRigChannelCurves.Create(joint, "rotation_quaternion", curve, duration,
                            native.SamplingPrecision, true, nativeMap.MapRotation, token)
                        : null;
                }
                else if (track.GrannySrt is { } granny1)
                {
                    (map, location, rotation) = BlendDirectRigGranny1Channels.Create(joint, granny1, duration,
                        left[joint], helpers[joint], token);
                }
                else
                {
                    throw new BlendDirectRigRefusalException("A direct joint has a matrix track that is neither Granny 2 nor Granny 1 SRT.");
                }
                projection = Math.Max(projection, map.ProjectionResidual);
                var seed = restLocal[joint];
                Add(location, "location", map.Pose.Location, seed.Location);
                Add(rotation, "rotation_quaternion", map.Pose.RotationQuaternion, seed.RotationQuaternion);
                Add(null, "scale", map.Pose.Scale, seed.Scale);
                consumed.Add(trackIndex);

                void Add(BlendDirectRigChannel? animated, string property, IReadOnlyList<float> value,
                    IReadOnlyList<float> baseline)
                {
                    var channel = animated;
                    if (channel is null)
                    {
                        double difference = 0;
                        for (var lane = 0; lane < value.Count; lane++)
                        {
                            difference = Math.Max(difference, Math.Abs((double)value[lane] - baseline[lane]));
                        }
                        if (difference <= staticThreshold)
                        {
                            omitted = Math.Max(omitted, difference);
                            return;
                        }
                        channel = BlendDirectRigChannelCurves.Constant(joint, property, value);
                    }
                    keys += channel.Times.Count;
                    bytes += (long)channel.Times.Count * (3 + 3 * channel.Width) * sizeof(float);
                    if (keys > BlendDirectRigChannelCurves.MaximumKeys || bytes > MaximumBytes)
                    {
                        throw new BlendDirectRigRefusalException("Direct bone action data exceeds the existing native key or byte budget.");
                    }
                    channels.Add(channel);
                }
            }
            actions.Add(new BlendDirectRigAction(clipIndex, clip.Name, duration, consumed.AsReadOnly(), channels.AsReadOnly()));
        }
        token.ThrowIfCancellationRequested();
        return new BlendDirectRigActions(source, skinIndex, Array.AsReadOnly(requested), Array.AsReadOnly(actual),
            Array.AsReadOnly(parentJoints), Array.AsReadOnly(restLocal), actions.AsReadOnly(), projection, anchored,
            omitted);
    }

    /// <summary>Rejects clocks and competing local transforms rather than silently dropping their source semantics.</summary>
    private static void RequireClip(SceneAnimation clip, int[] slots, bool[] ancestors, CancellationToken token)
    {
        if (clip.Clock is not null || clip.SourcePolicy?.AccumulationRoot is not null ||
            clip.SourcePolicy?.Weight is { } weight && !weight.Equals(1f))
        {
            throw new BlendDirectRigRefusalException("Direct actions currently require original unclocked unit-weight clips without accumulation roots.");
        }
        foreach (var node in clip.TransformTracks.Select(static track => track.NodeIndex)
                     .Concat(clip.EulerRotationTracks.Select(static track => track.NodeIndex))
                     .Concat(clip.TransformBases.Select(static basis => basis.NodeIndex)))
        {
            token.ThrowIfCancellationRequested();
            if (slots[node] >= 0 || ancestors[node])
            {
                throw new BlendDirectRigRefusalException("A direct armature or its ancestor has a competing component/basis track.");
            }
        }
        var driven = new HashSet<int>();
        foreach (var track in clip.MatrixTracks)
        {
            token.ThrowIfCancellationRequested();
            if (ancestors[track.NodeIndex] || slots[track.NodeIndex] >= 0 &&
                (track.Clock is not null || !driven.Add(track.NodeIndex)))
            {
                throw new BlendDirectRigRefusalException("Direct actions cannot absorb an animated outside ancestor, track clock or duplicate bone track.");
            }
        }
    }

    /// <summary>Checks full source coverage and keeps scale/shear constant while preserving a fixed reflection.</summary>
    private static void RequireTrack(SceneGranny2SrtCurve native, float duration, CancellationToken token)
    {
        if (native.Rotation is { ControlPointCount: > 1 } && native.QuaternionMode == SceneGranny2QuaternionMode.RestRelative)
        {
            throw new BlendDirectRigRefusalException("An animated rest-relative quaternion sign requires the existing native route.");
        }
        foreach (var curve in new[] { native.Translation, native.Rotation }.Concat(native.ScaleRows))
        {
            token.ThrowIfCancellationRequested();
            if (curve is null)
            {
                continue;
            }
            if (curve is { ControlPointCount: > 1 } && (curve.Times[0] > 0 || curve.Times[^1] < duration))
            {
                throw new BlendDirectRigRefusalException("A native bone channel does not cover the complete clip in source seconds.");
            }
            for (var knot = 1; knot < curve.ControlPointCount; knot++)
            {
                token.ThrowIfCancellationRequested();
                if (curve.Times[knot] <= curve.Times[knot - 1])
                {
                    throw new BlendDirectRigRefusalException("Repeated original knots require the existing native matrix route.");
                }
            }
        }
        foreach (var row in native.ScaleRows)
        {
            if (row.ControlPointCount > 1)
            {
                throw new BlendDirectRigRefusalException("Animated scale/shear currently requires the existing native matrix route.");
            }
        }
    }

    /// <summary>Reads the ideal source value at clip zero, including curves whose original knots begin before playback.</summary>
    private static double[] RawAtZero(SceneGrannyCurve curve, SceneGranny2Precision precision, bool quaternion, CancellationToken token)
    {
        var span = SceneGranny2CurveSegments.Enumerate(curve, 0, 0, precision, quaternion, token).Single();
        Span<double> controls = stackalloc double[12];
        span.CopyQuadraticBezierControls(controls, token);
        return controls[..curve.ComponentCount].ToArray();
    }

    /// <summary>Promotes original XYZW components without changing their magnitude.</summary>
    private static double[] RotationValues(Quaternion value) => [value.X, value.Y, value.Z, value.W];

    /// <summary>Promotes original translation components.</summary>
    private static double[] PositionValues(Vector3 value) => [value.X, value.Y, value.Z];

    /// <summary>Retains the source component flags when choosing the constant linear scale/shear factor.</summary>
    private static SceneGrannySrt Effective(SceneGranny2Frame frame) => new(frame.Transform.Translation,
        frame.Transform.Rotation, (frame.Components & SceneGranny2TransformComponents.ScaleShear) != 0
            ? frame.Transform.ScaleShear : Matrix4x4.Identity);

    /// <summary>Builds exact source-parent indices after structural validation.</summary>
    private static int[] Parents(ModelDocument source, CancellationToken token)
    {
        var result = Enumerable.Repeat(-1, source.Nodes.Count).ToArray();
        for (var node = 0; node < source.Nodes.Count; node++)
        {
            token.ThrowIfCancellationRequested();
            foreach (var child in source.Nodes[node].Children)
            {
                result[child] = node;
            }
        }
        return result;
    }

    /// <summary>Marks the identity split nodes the hierarchy folds; none when the forest refuses, which leaves the
    /// existing intermediate-node refusal to name the source.</summary>
    private static bool[] Folded(ModelDocument source, CancellationToken token)
    {
        var joints = source.Skins.SelectMany(static skin => skin.JointNodeIndices).ToHashSet();
        return BlendDirectRigSourceHierarchy.TryParents(source, joints, out _, out var folded, out _, token)
            ? folded
            : new bool[source.Nodes.Count];
    }

    /// <summary>Evaluates only original rest transforms; no mesh buffers or replacement source scene are constructed.</summary>
    /// <remarks>Granny 1 nodes compose with their parent in the qualified Granny1Pc53 order and Float32 stores.</remarks>
    internal static Matrix4x4[] RestWorlds(ModelDocument source, int[] parents, CancellationToken token)
    {
        var result = new Matrix4x4[source.Nodes.Count];
        var pending = new Queue<int>();
        for (var node = 0; node < parents.Length; node++)
        {
            if (parents[node] < 0)
            {
                pending.Enqueue(node);
            }
        }
        while (pending.TryDequeue(out var index))
        {
            token.ThrowIfCancellationRequested();
            var node = source.Nodes[index];
            var parent = parents[index] < 0 ? Matrix4x4.Identity : result[parents[index]];
            if (node.WorldComposition is not (SceneWorldComposition.Standard or SceneWorldComposition.Granny1Pc53) ||
                node.RigidSkinBinding is not null || node.Presentation is not null)
            {
                throw new BlendDirectRigRefusalException("Direct armature ancestry requires ordinary, Granny 1 or typed Granny 2 transforms without presentation overrides.");
            }
            result[index] = node.Granny2Transform is { } native ? native.ComposeWorld(parent, token)
                : node.WorldComposition == SceneWorldComposition.Granny1Pc53
                    ? SceneGrannySrtMath.ComposeWorld(node.LocalTransform, parent)
                    : node.LocalTransform * parent;
            foreach (var child in node.Children)
            {
                pending.Enqueue(child);
            }
        }
        return result;
    }
}
