// SPDX-License-Identifier: 0BSD

using System.Numerics;
using Slfx77.Multitool.Core.Models;

namespace Slfx77.Multitool.Core.Presentation;

/// <summary>Finds the head of a figure whose source names none, from the pose the figure was built in.</summary>
/// <remarks>
///     <para>
///         The figure is read as built: the source positions of the indexed vertices of primitives skinned in
///         <see cref="SceneSkinBindMode.InverseBind" />, a vertex belonging to every joint it weights positively. Its
///         vertical axis is the middle of that geometry along the figure's right, the rest front crossed with up. A
///         joint whose geometry spans the axis is axial, any other lateral. The head is the axial joint that reaches
///         highest along up, the lower node on a tie. When it carries lateral children, its limbs, only its geometry
///         above their highest point is the head: a chest that carries a bowl in place of a head is cut at the top of
///         its arms. A clip that bows the head or raises an arm does not change the choice.
///     </para>
///     <para>
///         Limits: a hat that is its own part above an unnamed head is found in place of the head; off-axis children of
///         an unnamed head, such as pigtails, are read as limbs and cut it; rigid and joint-local geometry is not read,
///         so a figure built only from rigid parts has no head found; and the built pose is taken to stand along up.
///     </para>
/// </remarks>
internal static class PortraitHeadFinder
{
    /// <summary>Finds the head joint and the bind height at or below which its geometry is not head.</summary>
    /// <param name="pose">A published pose; its document's source positions and its draw instances are read.</param>
    /// <param name="parents">One parent per document node, minus one for a root.</param>
    /// <param name="restFront">The figure's front in bind space; its length is immaterial.</param>
    /// <param name="up">The unit up direction in bind space, read with <see cref="PortraitRegion.BindHeight" />.</param>
    /// <param name="head">The found head joint, or minus one.</param>
    /// <param name="limbTop">
    ///     The highest bind height of the head's lateral children, or negative infinity when it has none.
    /// </param>
    /// <param name="cancellationToken">Cancellation checked per instance and every 1024 indices.</param>
    /// <returns>
    ///     False when the front is zero, not finite or parallel to up, no inverse-bind skinned geometry is read, no joint
    ///     spans the vertical axis, or the limbs reach the top of the axial joint that reaches highest.
    /// </returns>
    /// <remarks>One pass over the indexed skinned vertices, with O(nodes) auxiliary storage.</remarks>
    internal static bool TryFind(ScenePoseWorkspace pose, int[] parents, Vector3 restFront, Vector3 up,
        out int head, out double limbTop, CancellationToken cancellationToken)
    {
        head = -1;
        limbTop = double.NegativeInfinity;
        if (!TryRight(restFront, up, out var right))
        {
            return false;
        }

        // Per node: the range of its geometry along right, and its top along up.
        var count = pose.Document.Nodes.Count;
        var lefts = new double[count];
        var rights = new double[count];
        var tops = new double[count];
        Array.Fill(lefts, double.PositiveInfinity);
        Array.Fill(rights, double.NegativeInfinity);
        Array.Fill(tops, double.NegativeInfinity);
        var figureLeft = double.PositiveInfinity;
        var figureRight = double.NegativeInfinity;
        for (var instanceIndex = 0; instanceIndex < pose.Instances.Count; instanceIndex++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var instance = pose.Instances[instanceIndex];
            var primitive = pose.Document.Meshes[instance.MeshIndex].Primitives[instance.PrimitiveIndex];
            if (instance.SkinIndex is not { } skinIndex || primitive.SkinInfluences is not { } influences ||
                pose.Document.Skins[skinIndex] is not { BindMode: SceneSkinBindMode.InverseBind } skin)
            {
                continue;
            }

            var stride = influences.InfluencesPerVertex;
            for (var index = 0; index < primitive.Indices.Count; index++)
            {
                if ((index & 1023) == 0)
                {
                    cancellationToken.ThrowIfCancellationRequested();
                }

                var vertex = primitive.Indices[index];
                var position = primitive.Vertices[vertex].Position;
                var across = position.X * right.X + position.Y * right.Y + position.Z * right.Z;
                var height = PortraitRegion.BindHeight(position, up);
                var weighted = false;
                for (var slot = vertex * stride; slot < (vertex + 1) * stride; slot++)
                {
                    if (influences.Weights[slot] <= 0)
                    {
                        continue;
                    }

                    var node = skin.JointNodeIndices[influences.JointIndices[slot]];
                    lefts[node] = Math.Min(lefts[node], across);
                    rights[node] = Math.Max(rights[node], across);
                    tops[node] = Math.Max(tops[node], height);
                    weighted = true;
                }

                if (weighted)
                {
                    figureLeft = Math.Min(figureLeft, across);
                    figureRight = Math.Max(figureRight, across);
                }
            }
        }

        if (figureLeft > figureRight)
        {
            return false;
        }

        var axis = (figureLeft + figureRight) / 2;
        var candidate = -1;
        for (var node = 0; node < count; node++)
        {
            if (lefts[node] <= axis && axis <= rights[node] && (candidate < 0 || tops[node] > tops[candidate]))
            {
                candidate = node;
            }
        }

        if (candidate < 0)
        {
            return false;
        }

        var limbs = double.NegativeInfinity;
        for (var node = 0; node < count; node++)
        {
            var lateral = lefts[node] <= rights[node] && (axis < lefts[node] || rights[node] < axis);
            if (node != candidate && parents[node] == candidate && lateral)
            {
                limbs = Math.Max(limbs, tops[node]);
            }
        }

        if (limbs >= tops[candidate])
        {
            return false;
        }

        head = candidate;
        limbTop = limbs;
        return true;
    }

    /// <summary>Finds the figure's unit right in bind space: the rest front crossed with up.</summary>
    /// <param name="restFront">The figure's front.</param>
    /// <param name="up">The unit up direction.</param>
    /// <param name="right">The unit right on success.</param>
    /// <returns>False when the front is zero or not finite, or within about 0.006 degrees of up.</returns>
    private static bool TryRight(Vector3 restFront, Vector3 up, out (double X, double Y, double Z) right)
    {
        right = default;
        var length = Math.Sqrt((double)restFront.X * restFront.X + (double)restFront.Y * restFront.Y +
                               (double)restFront.Z * restFront.Z);
        if (!double.IsFinite(length) || length == 0)
        {
            return false;
        }

        var x = (double)restFront.Y * up.Z - (double)restFront.Z * up.Y;
        var y = (double)restFront.Z * up.X - (double)restFront.X * up.Z;
        var z = (double)restFront.X * up.Y - (double)restFront.Y * up.X;
        var crossLength = Math.Sqrt(x * x + y * y + z * z);
        if (!double.IsFinite(crossLength) || crossLength < length * PortraitHeadNode.MinimumFlatShare)
        {
            return false;
        }

        right = (x / crossLength, y / crossLength, z / crossLength);
        return true;
    }
}
