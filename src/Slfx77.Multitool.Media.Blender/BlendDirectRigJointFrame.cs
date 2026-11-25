// SPDX-License-Identifier: 0BSD

using System.Numerics;
using System.Text;
using System.Text.Json;
using Slfx77.Multitool.Core.Models;

namespace Slfx77.Multitool.Media.Blender;

/// <summary>
///     The rest frame of one direct joint for either Granny version: the SRT whose scale/shear the bone map factors,
///     the local matrix the rest pose is built from, and the raw rotation and position controls of that rest.
/// </summary>
/// <remarks>
///     <para>
///         Granny 2: the node's typed frame, its scale/shear only when its component flags declare one, its public
///         composite local matrix, and its raw quaternion and position.
///     </para>
///     <para>
///         Granny 1 (a <see cref="SceneWorldComposition.Granny1Pc53" /> split-rig joint): the node's static local matrix,
///         which the reader built from the bind SRT and from which the inverse binds were derived. A joint some clip
///         drives also carries its bind frame on that track (<see cref="SceneGranny1SrtCurve.BindFrame" />, the first in
///         clip order); its quaternion, position and scale/shear are the rest controls. A joint no clip drives has only
///         its local matrix: the rotation is the identity and the complete linear part is the scale/shear factor, so the
///         bone map's existing first-pose projection splits it into the pose rotation and scale.
///     </para>
/// </remarks>
internal sealed class BlendDirectRigJointFrame
{
    private BlendDirectRigJointFrame(SceneGrannySrt effective, Matrix4x4 local, double[] rotation, double[] position,
        SceneGrannySrt? granny1Bind)
    {
        Effective = effective;
        Local = local;
        RawRotation = Array.AsReadOnly(rotation);
        RawPosition = Array.AsReadOnly(position);
        Granny1Bind = granny1Bind;
    }

    /// <summary>The rest SRT; the bone map factors its scale/shear into the constant right rotation.</summary>
    internal SceneGrannySrt Effective { get; }

    /// <summary>The row-vector rest local matrix of the joint.</summary>
    internal Matrix4x4 Local { get; }

    /// <summary>The raw XYZW rest quaternion, amplitude retained.</summary>
    internal IReadOnlyList<double> RawRotation { get; }

    /// <summary>The raw rest position.</summary>
    internal IReadOnlyList<double> RawPosition { get; }

    /// <summary>The Granny 1 bind frame the rest was read from; null for a Granny 2 frame or an undriven Granny 1 joint.</summary>
    internal SceneGrannySrt? Granny1Bind { get; }

    /// <summary>Reads the rest frame of a joint node, or returns null for a node that is neither Granny version's joint.</summary>
    /// <param name="source">The structurally validated source.</param>
    /// <param name="node">The joint's node index.</param>
    /// <param name="token">Cancels the clip traversal and the Granny 2 matrix construction.</param>
    /// <returns>The frame, or null.</returns>
    internal static BlendDirectRigJointFrame? Create(ModelDocument source, int node, CancellationToken token)
    {
        ArgumentNullException.ThrowIfNull(source);
        token.ThrowIfCancellationRequested();
        var declaration = source.Nodes[node];
        if (declaration.Granny2Transform is { } frame)
        {
            var transform = frame.Transform;
            var effective = new SceneGrannySrt(transform.Translation, transform.Rotation,
                (frame.Components & SceneGranny2TransformComponents.ScaleShear) != 0
                    ? transform.ScaleShear
                    : Matrix4x4.Identity);
            return new BlendDirectRigJointFrame(effective, frame.ToLocalMatrix(token), Rotation(transform.Rotation),
                Position(transform.Translation), null);
        }

        if (declaration.WorldComposition != SceneWorldComposition.Granny1Pc53)
        {
            return null;
        }

        var local = declaration.LocalTransform;
        if (Bind(source, node, token) is { } bind)
        {
            return new BlendDirectRigJointFrame(bind, local, Rotation(bind.Rotation), Position(bind.Translation), bind);
        }

        var linear = local;
        linear.M41 = 0;
        linear.M42 = 0;
        linear.M43 = 0;
        return new BlendDirectRigJointFrame(new SceneGrannySrt(local.Translation, Quaternion.Identity, linear), local,
            Rotation(Quaternion.Identity), Position(local.Translation), null);
    }

    /// <summary>Encodes a Granny 1 bind frame as source metadata, without normalization or Float32 number conversion.</summary>
    /// <param name="bind">The bind frame of a joint.</param>
    /// <param name="token">Cancels before encoding.</param>
    /// <returns>A JSON object under one KiB: policy, convention and the sixteen component bit patterns.</returns>
    /// <exception cref="InvalidDataException">A component is not finite.</exception>
    internal static string Metadata(SceneGrannySrt bind, CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        var p = bind.Translation;
        var q = bind.Rotation;
        var s = bind.ScaleShear;
        ReadOnlySpan<float> values =
        [
            p.X, p.Y, p.Z, q.X, q.Y, q.Z, q.W,
            s.M11, s.M12, s.M13, s.M21, s.M22, s.M23, s.M31, s.M32, s.M33
        ];
        using var stream = new MemoryStream(512);
        using var writer = new Utf8JsonWriter(stream);
        writer.WriteStartObject();
        writer.WriteNumber("version", 1);
        writer.WriteString("policy", "GRANNY1_1_2B_PC53_BIND");
        writer.WriteString("execution", "sourceMetadataOnly");
        writer.WriteString("matrixConvention", "RowVector");
        writer.WriteString("scalarEncoding", "Float32Int32Bits");
        writer.WriteStartArray("frameBits");
        foreach (var value in values)
        {
            if (!float.IsFinite(value))
            {
                throw new InvalidDataException("A Granny 1 bind component must be finite.");
            }

            writer.WriteNumberValue(BitConverter.SingleToInt32Bits(value));
        }

        writer.WriteEndArray();
        writer.WriteEndObject();
        writer.Flush();
        return Encoding.UTF8.GetString(stream.GetBuffer(), 0, (int)stream.Length);
    }

    /// <summary>The bind frame of the first Granny 1 track, in clip order, that drives the node.</summary>
    private static SceneGrannySrt? Bind(ModelDocument source, int node, CancellationToken token)
    {
        foreach (var clip in source.Animations)
        {
            token.ThrowIfCancellationRequested();
            foreach (var track in clip.MatrixTracks)
            {
                if (track.NodeIndex == node && track.GrannySrt is { } granny1)
                {
                    return granny1.BindFrame;
                }
            }
        }

        return null;
    }

    /// <summary>Promotes raw XYZW quaternion components without changing their magnitude.</summary>
    private static double[] Rotation(Quaternion value) => [value.X, value.Y, value.Z, value.W];

    /// <summary>Promotes raw position components.</summary>
    private static double[] Position(Vector3 value) => [value.X, value.Y, value.Z];
}
