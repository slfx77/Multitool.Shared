// SPDX-License-Identifier: 0BSD

using System.Buffers;
using System.Numerics;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Models.Export;

namespace Slfx77.Multitool.Media.Blender;

/// <summary>Retains a direct-rig candidate and evaluates its stored actions into original-order deformation palettes.</summary>
/// <remarks>
/// This is a numeric point model for independent candidate checks. It does not certify whole clips,
/// Blender's cubic solver, rest inversion, native matrix rounding, modifiers or final saved output.
/// FULL inheritance, inherited rotation, local location and unconnected bones are required, as in
/// armature_actions.py. Output is source-space row-vector inverse-rest times posed-world, before the
/// document/output root. Preparation copies controls/rests once; each query rents two bounded workspaces.
/// </remarks>
internal sealed class BlendDirectRigEvaluator
{
    private readonly Matrix4x4[] _inverseRest;
    private readonly Matrix4x4[] _relativeRest;
    private readonly int[] _parents;
    private readonly int[] _order;
    private readonly float[] _rest;
    private readonly float[] _durations;
    private readonly BlendDirectRigCurveEvaluator[][] _channels;

    /// <summary>Prepares immutable Float32 storage, original palette order and constant FULL-parent rest transforms.</summary>
    internal BlendDirectRigEvaluator(BlendDirectRigActions candidate, CancellationToken token = default)
        : this(candidate, null, token) { }

    internal BlendDirectRigEvaluator(BlendDirectRigActions candidate, BlendDirectRigClockBounds? clocks, CancellationToken token)
    {
        ArgumentNullException.ThrowIfNull(candidate);
        token.ThrowIfCancellationRequested();
        Candidate = candidate;
        var count = candidate.ActualRest.Count;
        if (count is < 1 or > 4096 || candidate.ParentJoints.Count != count || candidate.RestLocal.Count != count ||
            candidate.Actions.Count > 65536 || (uint)candidate.SkinIndex >= (uint)candidate.Source.Skins.Count ||
            candidate.Source.Skins[candidate.SkinIndex].JointNodeIndices.Count != count)
        {
            throw new ArgumentException("Incomplete or unbounded direct-rig evaluation domain.", nameof(candidate));
        }
        _parents = candidate.ParentJoints.ToArray();
        _order = ParentOrder(_parents, token);
        _inverseRest = new Matrix4x4[count];
        _relativeRest = new Matrix4x4[count];
        _rest = new float[count * 10];
        for (var joint = 0; joint < count; joint++)
        {
            token.ThrowIfCancellationRequested();
            _inverseRest[joint] = InverseRest(candidate.ActualRest[joint]);
            var pose = candidate.RestLocal[joint];
            CopyRest(pose.Location, 3, _rest.AsSpan(joint * 10));
            CopyRest(pose.RotationQuaternion, 4, _rest.AsSpan(joint * 10 + 3));
            CopyRest(pose.Scale, 3, _rest.AsSpan(joint * 10 + 7));
        }
        for (var joint = 0; joint < count; joint++)
        {
            _relativeRest[joint] = _parents[joint] < 0 ? candidate.ActualRest[joint] :
                candidate.ActualRest[joint] * _inverseRest[_parents[joint]];
        }
        _durations = new float[candidate.Actions.Count];
        _channels = new BlendDirectRigCurveEvaluator[candidate.Actions.Count][];
        long keys = 0, bytes = 0;
        for (var clip = 0; clip < _channels.Length; clip++)
        {
            token.ThrowIfCancellationRequested();
            var action = candidate.Actions[clip];
            if (action.SourceClip != clip || !float.IsFinite(action.DurationSeconds) || action.DurationSeconds < 0 ||
                action.DurationSeconds > BlendAnimationAdmission.MaximumDurationSeconds || action.Channels.Count > count * 3)
            {
                throw new ArgumentException("Direct actions must retain complete ordered clip identities and finite durations.", nameof(candidate));
            }
            _durations[clip] = action.DurationSeconds;
            _channels[clip] = new BlendDirectRigCurveEvaluator[action.Channels.Count];
            var targets = new HashSet<(int Joint, string Property)>();
            for (var index = 0; index < action.Channels.Count; index++)
            {
                var channel = action.Channels[index];
                if ((uint)channel.Joint >= (uint)count || !targets.Add((channel.Joint, channel.Property)))
                {
                    throw new ArgumentException("A direct action has a missing or repeated pose property owner.", nameof(candidate));
                }
                keys += (long)channel.Times.Count * channel.Width;
                bytes += (long)channel.Times.Count * (channel.Width + 1) * sizeof(float) *
                    (channel.SegmentInterpolations.Contains("BEZIER", StringComparer.Ordinal) ? 3 : 1);
                if (keys > BlendDirectRigChannelCurves.MaximumKeys || bytes > 128L * 1024 * 1024)
                {
                    throw new ArgumentException("Direct evaluation controls exceed the importer budget.", nameof(candidate));
                }
                _channels[clip][index] = new BlendDirectRigCurveEvaluator(channel, action.DurationSeconds, token)
                {
                    MeasuredClocks = clocks
                };
            }
        }
    }

    /// <summary>The exact source-associated candidate whose stored controls were copied during construction.</summary>
    internal BlendDirectRigActions Candidate { get; }

    /// <summary>The complete original skin palette width, independent of hierarchy order.</summary>
    internal int JointCount => _parents.Length;

    /// <summary>Encloses one raw property over a closed original clip window, including the true sparse rest default.</summary>
    /// <remarks>Ranges precede quaternion normalization and matrix composition. The exact prepared evaluator
    /// remains their owner; this method does not qualify a whole armature or native deformation palette.</remarks>
    internal BlendDirectRigPropertyRange EncloseProperty(int sourceClip, int joint, string property,
        float startSeconds, float stopSeconds, CancellationToken token = default)
    {
        token.ThrowIfCancellationRequested();
        if ((uint)sourceClip >= (uint)_channels.Length)
        {
            throw new ArgumentOutOfRangeException(nameof(sourceClip));
        }
        if ((uint)joint >= (uint)JointCount)
        {
            throw new ArgumentOutOfRangeException(nameof(joint));
        }
        if (!float.IsFinite(startSeconds) || !float.IsFinite(stopSeconds) || startSeconds < 0 ||
            stopSeconds < startSeconds || stopSeconds > _durations[sourceClip])
        {
            throw new ArgumentOutOfRangeException(nameof(startSeconds), "The closed window must lie inside the original clip.");
        }
        var offset = PropertyOffset(property);
        var channel = _channels[sourceClip].FirstOrDefault(item => item.Joint == joint && item.Offset == offset);
        BlendDirectRigCurveRange range;
        if (channel is not null)
        {
            range = channel.Enclose(startSeconds, stopSeconds, token);
        }
        else
        {
            range = RestRange(joint, offset);
        }
        token.ThrowIfCancellationRequested();
        return new(this, sourceClip, joint, property, startSeconds, stopSeconds, range);
    }

    /// <summary>Encloses the unanimated copied rest seed without selecting a clip or evaluating its first key.</summary>
    internal BlendDirectRigPropertyRange EncloseRestProperty(int joint, string property,
        CancellationToken token = default)
    {
        token.ThrowIfCancellationRequested();
        if ((uint)joint >= (uint)JointCount)
        {
            throw new ArgumentOutOfRangeException(nameof(joint));
        }
        var range = RestRange(joint, PropertyOffset(property));
        token.ThrowIfCancellationRequested();
        return new(this, null, joint, property, 0, 0, range);
    }

    private BlendDirectRigCurveRange RestRange(int joint, int offset)
    {
        var values = new SceneClockInterval[offset == 3 ? 4 : 3];
        for (var component = 0; component < values.Length; component++)
        {
            values[component] = SceneClockInterval.Exact(_rest[joint * 10 + offset + component]);
        }
        return new(Array.AsReadOnly(values), false, false, null);
    }

    /// <summary>Builds one motion phase using the same stored curves and rest defaults as the point evaluator.</summary>
    internal SceneScalarTaylorNode[]? TryEncloseMotion(BlendDirectRigLocalWindow window, SceneClockInterval domain,
        CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        var result = new SceneScalarTaylorNode[_rest.Length];
        for (var lane = 0; lane < result.Length; lane++)
        {
            result[lane] = SceneScalarTaylorNode.Constant(_rest[lane]);
        }
        foreach (var channel in _channels[window.SourceClip!.Value])
        {
            // Pose composition uses the complete constant native basis directly. Its individual
            // controls can cross keys without changing that basis anywhere in this same window.
            if (BlendDirectRigPoseMotion.IsConstant(window.Matrices[channel.Joint]))
            {
                continue;
            }
            if (!BlendDirectRigCurveMotion.TryEnclose(channel, window.StartSeconds, window.StopSeconds, domain,
                    result.AsSpan(channel.Joint * 10 + channel.Offset, channel.Width), token))
            {
                return null;
            }
        }
        return result;
    }

    private static int PropertyOffset(string property) => property switch
    {
        "location" => 0,
        "rotation_quaternion" => 3,
        "scale" => 7,
        _ => throw new ArgumentException("Unknown direct pose property.", nameof(property))
    };

    /// <summary>Evaluates one point in an original clip; failures/cancellation leave the output span unchanged.</summary>
    internal void Evaluate(int sourceClip, float seconds, Span<Matrix4x4> destination, CancellationToken token = default)
    {
        token.ThrowIfCancellationRequested();
        if ((uint)sourceClip >= (uint)_channels.Length)
        {
            throw new ArgumentOutOfRangeException(nameof(sourceClip));
        }
        if (!float.IsFinite(seconds) || seconds < 0 || seconds > _durations[sourceClip])
        {
            throw new ArgumentOutOfRangeException(nameof(seconds), "The point must lie inside the selected original clip.");
        }
        if (destination.Length < JointCount)
        {
            throw new ArgumentException("The destination must hold the complete original joint palette.", nameof(destination));
        }
        var frame = seconds * BlendDirectRigCurveEvaluator.FramesPerSecond;
        var poses = ArrayPool<float>.Shared.Rent(_rest.Length);
        Matrix4x4[]? worlds = null;
        try
        {
            worlds = ArrayPool<Matrix4x4>.Shared.Rent(JointCount);
            _rest.CopyTo(poses, 0);
            foreach (var channel in _channels[sourceClip])
            {
                token.ThrowIfCancellationRequested();
                channel.Evaluate(frame, poses.AsSpan(channel.Joint * 10 + channel.Offset, channel.Width));
            }
            foreach (var joint in _order)
            {
                token.ThrowIfCancellationRequested();
                var local = BlendDirectRigPoseEvaluation.Compose(poses.AsSpan(joint * 10, 10));
                var world = local * _relativeRest[joint];
                worlds[joint] = _parents[joint] < 0 ? world : world * worlds[_parents[joint]];
            }
            for (var joint = 0; joint < JointCount; joint++)
            {
                token.ThrowIfCancellationRequested();
                worlds[joint] = _inverseRest[joint] * worlds[joint];
                if (!SceneValidation.IsFiniteAffine(worlds[joint]))
                {
                    throw new ArithmeticException("Direct action evaluation produced a nonfinite deformation matrix.");
                }
            }
            token.ThrowIfCancellationRequested();
            worlds.AsSpan(0, JointCount).CopyTo(destination);
        }
        finally
        {
            if (worlds is not null)
            {
                ArrayPool<Matrix4x4>.Shared.Return(worlds);
            }
            ArrayPool<float>.Shared.Return(poses);
        }
    }

    /// <summary>Inverts an affine rest while retaining its exact homogeneous column.</summary>
    /// <remarks>The general four-by-four inverse can round its otherwise exact final diagonal below one.
    /// The admitted input is affine, so that homogeneous value is structurally one, not a fitted transform.</remarks>
    private static Matrix4x4 InverseRest(Matrix4x4 matrix)
    {
        if (!SceneValidation.IsFiniteAffine(matrix) || !Matrix4x4.Invert(matrix, out var result) ||
            !float.IsFinite(result.M14) || !float.IsFinite(result.M24) ||
            !float.IsFinite(result.M34) || !float.IsFinite(result.M44))
        {
            throw new ArgumentException("A direct bone rest has no finite affine inverse.", nameof(matrix));
        }
        result.M14 = result.M24 = result.M34 = 0;
        result.M44 = 1;
        if (!SceneValidation.IsFiniteAffine(result))
        {
            throw new ArgumentException("A direct bone rest has no finite affine inverse.", nameof(matrix));
        }
        return result;
    }

    /// <summary>Copies exact rest properties, used even when a clip omits every channel for this bone.</summary>
    private static void CopyRest(IReadOnlyList<float> values, int width, Span<float> destination)
    {
        if (values.Count != width)
        {
            throw new ArgumentException("A direct rest property has the wrong component count.", nameof(values));
        }
        for (var index = 0; index < width; index++)
        {
            if (!float.IsFinite(values[index]))
            {
                throw new ArgumentException("A direct rest property is nonfinite.", nameof(values));
            }
            destination[index] = values[index];
        }
    }

    /// <summary>Builds a linear-time parent-first ordering without assuming skin joint order is topological.</summary>
    private static int[] ParentOrder(int[] parents, CancellationToken token)
    {
        var states = new byte[parents.Length];
        var path = new int[parents.Length];
        var order = new int[parents.Length];
        var written = 0;
        for (var first = 0; first < parents.Length; first++)
        {
            token.ThrowIfCancellationRequested();
            var current = first;
            var depth = 0;
            while (current >= 0 && states[current] != 2)
            {
                token.ThrowIfCancellationRequested();
                if (states[current] == 1 || parents[current] < -1 || parents[current] >= parents.Length)
                {
                    throw new ArgumentException("Direct bone parents are invalid or cyclic.", nameof(parents));
                }
                states[current] = 1;
                path[depth++] = current;
                current = parents[current];
            }
            while (depth > 0)
            {
                current = path[--depth];
                states[current] = 2;
                order[written++] = current;
            }
        }
        return order;
    }
}
