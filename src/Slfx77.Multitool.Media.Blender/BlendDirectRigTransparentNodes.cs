// SPDX-License-Identifier: 0BSD

using System.Globalization;
using System.Numerics;
using Slfx77.Multitool.Core.Models;

namespace Slfx77.Multitool.Media.Blender;

/// <summary>Finds the identity split nodes a Granny 1 rig places between its joints, which the direct route folds.</summary>
/// <remarks>
///     <para>
///         A Granny 1 split rig puts an identity bone node between a parent joint and its child joint (joint B+p,
///         bone node b, joint B+b). Such a node is folded: it is not written as an object of its own, and its constant
///         local matrix is composed into the child bone's parenting operand (<see cref="BlendDirectRigChannels" />).
///     </para>
///     <para>
///         A node folds when its parent is a joint or a folded node, the nearest joint above it uses the Granny 1
///         parent arithmetic (<see cref="SceneWorldComposition.Granny1Pc53" />), and it is transparent: an exact
///         identity local matrix, Standard or Granny1Pc53 composition, no mesh, skin, camera, presentation, billboard,
///         rigid binding, Granny 2 frame, morph weights or hidden rest, and no track of any clip. Any other nonjoint
///         node below a joint refuses the direct route with the first such reason. Joints of a Granny 2 rig use Standard
///         composition, so nothing folds below them and their refusal is unchanged.
///     </para>
/// </remarks>
internal static class BlendDirectRigTransparentNodes
{
    /// <summary>Marks every folded node, or names the first nonjoint node below a joint that cannot fold.</summary>
    /// <param name="source">The structurally validated source.</param>
    /// <param name="joints">Every skin joint of the source.</param>
    /// <param name="parents">The source parent of every node, -1 for a root.</param>
    /// <param name="order">Every node, each after its parent (a breadth-first order from the roots).</param>
    /// <param name="refusal">Null when the result is returned, otherwise why a node below a joint cannot fold.</param>
    /// <param name="token">Cancels the traversal.</param>
    /// <returns>For each node, whether it is folded; null with a refusal.</returns>
    internal static bool[]? Find(ModelDocument source, IReadOnlySet<int> joints, IReadOnlyList<int> parents,
        IReadOnlyList<int> order, out string? refusal, CancellationToken token)
    {
        ArgumentNullException.ThrowIfNull(source);
        ArgumentNullException.ThrowIfNull(joints);
        ArgumentNullException.ThrowIfNull(parents);
        ArgumentNullException.ThrowIfNull(order);
        refusal = null;
        var count = source.Nodes.Count;
        var folded = new bool[count];
        var owners = new int[count];
        Array.Fill(owners, -1);
        bool[]? tracked = null;
        foreach (var index in order)
        {
            token.ThrowIfCancellationRequested();
            var parent = parents[index];
            if (joints.Contains(index) || parent < 0)
            {
                continue;
            }

            var joint = joints.Contains(parent) ? parent : folded[parent] ? owners[parent] : -1;
            if (joint < 0)
            {
                // A helper outside the joint hierarchy stays an inspectable source object.
                continue;
            }

            tracked ??= Tracked(source, token);
            refusal = Opaque(source, index, joint, tracked);
            if (refusal is not null)
            {
                return null;
            }

            folded[index] = true;
            owners[index] = joint;
        }

        return folded;
    }

    /// <summary>Names why a nonjoint node below a joint cannot fold, or returns null for a transparent node.</summary>
    private static string? Opaque(ModelDocument source, int index, int joint, bool[] tracked)
    {
        var node = source.Nodes[index];
        if (node.MeshIndex is not null || node.SkinIndex is not null)
        {
            return string.Format(CultureInfo.InvariantCulture,
                "Node {0} below joint node {1} draws a mesh; an editable armature cannot carry it.", index, joint);
        }

        if (source.Nodes[joint].WorldComposition != SceneWorldComposition.Granny1Pc53)
        {
            return string.Format(CultureInfo.InvariantCulture,
                "Node {0} sits below joint node {1}, which is not a Granny 1 split-rig joint, so it cannot be folded.",
                index, joint);
        }

        if (node.WorldComposition is not (SceneWorldComposition.Standard or SceneWorldComposition.Granny1Pc53) ||
            node.LocalTransform != Matrix4x4.Identity)
        {
            return string.Format(CultureInfo.InvariantCulture,
                "Node {0} between joints has a non-identity local matrix, so it cannot be folded into the child bone.",
                index);
        }

        if (!node.Visible || node.CameraIndex is not null || node.Presentation is not null ||
            node.Billboard is not null || node.RigidSkinBinding is not null || node.Granny2Transform is not null ||
            node.MorphWeights is not null)
        {
            return string.Format(CultureInfo.InvariantCulture,
                "Node {0} between joints carries a camera, presentation, billboard, rigid binding, Granny 2 frame, " +
                "morph weights or hidden rest, so it cannot be folded.", index);
        }

        return tracked[index]
            ? string.Format(CultureInfo.InvariantCulture,
                "Node {0} between joints is driven by a track, so it cannot be folded.", index)
            : null;
    }

    /// <summary>Marks every node a track of any clip targets.</summary>
    private static bool[] Tracked(ModelDocument source, CancellationToken token)
    {
        var result = new bool[source.Nodes.Count];
        foreach (var clip in source.Animations)
        {
            token.ThrowIfCancellationRequested();
            var nodes = clip.TransformTracks.Select(static track => track.NodeIndex)
                .Concat(clip.EulerRotationTracks.Select(static track => track.NodeIndex))
                .Concat(clip.TransformBases.Select(static basis => basis.NodeIndex))
                .Concat(clip.MatrixTracks.Select(static track => track.NodeIndex))
                .Concat(clip.MorphTracks.Select(static track => track.NodeIndex))
                .Concat(clip.MorphTargetTracks.Select(static track => track.NodeIndex))
                .Concat(clip.PropertyTracks.Where(static track => track.Target.Kind == ScenePropertyKind.NodeVisibility)
                    .Select(static track => track.Target.Index));
            foreach (var node in nodes)
            {
                if ((uint)node < (uint)result.Length)
                {
                    result[node] = true;
                }
            }
        }

        return result;
    }
}
