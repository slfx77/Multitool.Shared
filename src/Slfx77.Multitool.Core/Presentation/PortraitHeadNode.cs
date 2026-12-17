// SPDX-License-Identifier: 0BSD

using System.Diagnostics.CodeAnalysis;
using System.Numerics;
using Slfx77.Multitool.Core.Models;

namespace Slfx77.Multitool.Core.Presentation;

/// <summary>Measures a character portrait from one head node when the source has no eye or mouth landmarks.</summary>
/// <remarks>
///     Suits a head that is one rigid part, or one bone without face bones whose vertices are weighted wholly to it,
///     such as a PlayStation 1 HIER figure. The region gives the face-and-upper-shoulders crop that every
///     application's character tiles share: the head is centered across the tile and takes <see cref="HeadShare" /> of
///     its height, its top <see cref="CrownMargin" /> below the top edge, and the neck and upper shoulders fill the
///     rest; a head too wide for that share keeps its top there and fills the padded width instead.
///     The whole head is measured with it (<see cref="PortraitWholeHead" />): every node below the head in the
///     hierarchy, such as a jaw, a tongue or a mouth, and every sibling bound at the head's own place, such as a shell
///     over it. The whole head's top takes the margin, and the crop eases out only until the whole head also fits, with
///     the same margin under it and inside the padded width; a head with nothing attached gets the crop of the head
///     alone. When the source names no head, the head is found from the figure's bind pose
///     (<see cref="PortraitHeadFinder" />). The facing is the figure's rest front turned as the pose turns the head's
///     geometry. Any positive weight on a node makes a vertex part of its geometry, so on a smoothly skinned figure the
///     neck and shoulder vertices that carry a small head weight count as head: the crop grows to hold them and the
///     real head sits smaller. Callers serialize pose evaluation with measurement; the result retains no pose memory.
/// </remarks>
public static class PortraitHeadNode
{
    /// <summary>
    ///     Identifies this measurement in persistent tile keys, beside the tile style's own version. Any change to how the
    ///     anchor, facing or region is measured needs a new version.
    /// </summary>
    public const string RecipeVersion =
        "head-node-whole-head-eased-share-0.69-crown-0.07-found-above-limbs-bind-relative-facing-v2";

    /// <summary>The share of the tile height the head takes, unless its padded width or its whole head sets the crop.</summary>
    public const double HeadShare = 0.69;

    /// <summary>The share of the tile height between its top edge and the whole head's top, and the least below it.</summary>
    public const double CrownMargin = 0.07;

    /// <summary>The smallest share of a front direction that must remain after its component along up is removed.</summary>
    internal const double MinimumFlatShare = 1e-4;

    /// <summary>The shared character recipe used for measurement and for the subsequent tile frame.</summary>
    private const PortraitFramingOrientation Orientation = PortraitFramingOrientation.CharacterFacingRight;

    /// <summary>Measures the face anchor, the oriented head region and the posed facing from one head node.</summary>
    /// <param name="pose">A published pose borrowed only during this call.</param>
    /// <param name="headNodeIndex">
    ///     The head joint or rigid head part the source names, or null when it names none and the head is found from the
    ///     figure's bind pose (<see cref="PortraitHeadFinder" />). A node's geometry is every indexed vertex with any
    ///     positive skin weight on it, however small, or every indexed vertex the node draws rigidly: the membership rule
    ///     of
    ///     <see cref="PortraitRegion.FromPose(ScenePoseWorkspace, Vector3, IReadOnlyCollection{int}, Vector3, Vector3, PortraitFramingOrientation, CancellationToken)" />.
    ///     Whole head weights are assumed; blended neck or shoulder weights are measured as part of the head.
    /// </param>
    /// <param name="restFront">
    ///     The figure's front in the coordinates its head geometry is authored in: the bind space of a skinned head, or
    ///     the node's own frame for a rigid head part. Its length is immaterial.
    /// </param>
    /// <param name="up">The figure's up direction in document coordinates; pass the same value to the tile frame.</param>
    /// <param name="aspectRatio">The tile's width divided by its height; pass the same value to the tile frame.</param>
    /// <param name="nodeParents">
    ///     The source's hierarchy: one parent node index per document node, minus one for a root. Pass it when the
    ///     document's skeleton is not the source's, such as one flattened for absolute part matrices; to say that no node
    ///     has relatives, pass minus one for every node. Null reads the document's own <see cref="SceneNode.Children" />,
    ///     where a node listed under two parents keeps the first. An empty list is a list of the wrong length unless the
    ///     document has no nodes.
    /// </param>
    /// <param name="region">On success, the head-high region that holds the whole head; otherwise null.</param>
    /// <param name="facing">On success, the unit posed facing, perpendicular to <paramref name="up" />; otherwise zero.</param>
    /// <param name="cancellationToken">Cancellation checked during admission and every geometry pass.</param>
    /// <returns>
    ///     False when the aspect ratio is not positive and finite, the head node is outside the document, the parents
    ///     have a count other than the document's node count or an entry outside minus one through the count, no head is
    ///     named and none is found, the head has no positively weighted or rigid indexed geometry, up or the turned
    ///     front is zero or not finite, or the turned front is parallel to up; also false when the measured region is
    ///     not representable in finite coordinates.
    /// </returns>
    /// <exception cref="ArgumentNullException">The pose is null.</exception>
    /// <exception cref="InvalidOperationException">The pose has not been published.</exception>
    /// <exception cref="OperationCanceledException">The supplied cancellation token is canceled.</exception>
    /// <remarks>
    ///     The facing is the rest front turned by the transform the pose applies to the head's geometry: for a skinned
    ///     head, the skin matrix of its first positively weighted indexed vertex (the posed rotation over the bind
    ///     rotation, not the joint's world rotation); for a head drawn only rigidly, the node's world matrix. It is then
    ///     flattened against up and normalized, so a nod does not tilt the portrait. The head is measured along the
    ///     character portrait's right, up and view axes, those of
    ///     <see cref="PortraitFramingOrientation.CharacterFacingRight" /> and the character tile frame, which turn with
    ///     the facing, so the crop stays on the head when the figure turns.
    ///     The region is a box on those axes whose height makes <see cref="PortraitFraming.Create" /> crop the largest
    ///     of three heights: the head's projected height divided by <see cref="HeadShare" />, the whole head's divided by
    ///     one less twice <see cref="CrownMargin" />, and the height the whole head's padded projected width needs at
    ///     <paramref name="aspectRatio" />, that width taken about the head's own vertical axis. The box is centered on
    ///     the face anchor, which lies on the head's vertical axis where the whole head's top lands
    ///     <see cref="CrownMargin" /> below the top edge, and holds the whole head. With nothing attached, the head takes
    ///     <see cref="HeadShare" /> of the height while its projected width is at most about 1.32 times its projected
    ///     height times the aspect; a wider head, or the same head on a narrower tile, fills the padded width.
    ///     A found head cut from a torso above its limbs is cropped by height alone: its width there is the shoulders',
    ///     which the tile cuts at the sides, and the box is narrowed to the crop.
    ///     The facing is for the tile camera: a tile light built before measurement uses the rest front, and a caller
    ///     that wants the light to follow a posed head evaluates the pose before building the light. Node visibility is
    ///     not consulted; callers name a head that is drawn in the evaluated pose.
    ///     Time is at most four passes of O(indexed vertices × skin stride) and O(nodes + skin joints) for the
    ///     hierarchy, with O(nodes) auxiliary storage.
    /// </remarks>
    public static bool TryMeasure(ScenePoseWorkspace pose, int? headNodeIndex, Vector3 restFront, Vector3 up,
        float aspectRatio, IReadOnlyList<int>? nodeParents, [NotNullWhen(true)] out PortraitRegion? region,
        out Vector3 facing, CancellationToken cancellationToken = default)
    {
        region = null;
        facing = default;
        ArgumentNullException.ThrowIfNull(pose);
        cancellationToken.ThrowIfCancellationRequested();
        if (!pose.HasPose)
        {
            throw new InvalidOperationException("Portrait measurement requires a published pose.");
        }

        var document = pose.Document;
        if (!float.IsFinite(aspectRatio) || aspectRatio <= 0 ||
            (headNodeIndex is { } named && (uint)named >= (uint)document.Nodes.Count) ||
            !TryUnit(up, out var bindUp) ||
            !PortraitWholeHead.TryReadParents(document, nodeParents, out var parents, cancellationToken))
        {
            return false;
        }

        var head = headNodeIndex.GetValueOrDefault();
        var limbTop = double.NegativeInfinity;
        if (headNodeIndex is null &&
            !PortraitHeadFinder.TryFind(pose, parents, restFront, bindUp, out head, out limbTop, cancellationToken))
        {
            return false;
        }

        if (!TryFindHeadTransform(pose, head, out var transform, cancellationToken) ||
            !TryTurn(restFront, up, transform, out var turned))
        {
            return false;
        }

        var whole = PortraitWholeHead.Collect(document, parents, head, cancellationToken);
        PortraitRegion measured;
        try
        {
            // Any finite origin yields the same oriented extent; one near the head keeps Float32 rounding small. Both
            // regions share it, so their corners compare on the same axes.
            var origin = pose.WorldMatrices.Span[head].Translation;
            var own = PortraitRegion.FromPose(pose, origin, [head], turned, up, Orientation, bindUp, limbTop,
                cancellationToken);
            var all = whole.Count == 1
                ? own
                : PortraitRegion.FromPose(pose, origin, whole, turned, up, Orientation, bindUp, limbTop,
                    cancellationToken);
            measured = HeadHigh(own, all, turned, up, aspectRatio, double.IsFinite(limbTop));
        }
        catch (ArithmeticException)
        {
            return false;
        }

        region = measured;
        facing = turned;
        return true;
    }

    /// <summary>Builds the head-high region: a box on the portrait axes whose center the tile frame centers.</summary>
    /// <param name="head">The head node's own region, measured on the character portrait's axes.</param>
    /// <param name="whole">
    ///     The whole head's region, measured on the same axes from the same origin; the head's own region when nothing is
    ///     attached.
    /// </param>
    /// <param name="facing">The measured unit facing.</param>
    /// <param name="up">The figure's up direction.</param>
    /// <param name="aspectRatio">The validated tile width divided by its height.</param>
    /// <param name="byHeight">Whether the width is left out of the crop, for a found head cut above its limbs.</param>
    /// <returns>A region whose anchor and height place the whole head high, as deep as the whole head.</returns>
    /// <exception cref="ArithmeticException">The anchor or a corner is not representable in Float32.</exception>
    private static PortraitRegion HeadHigh(PortraitRegion head, PortraitRegion whole, Vector3 facing, Vector3 up,
        float aspectRatio, bool byHeight)
    {
        // The axes PortraitRegion.FromPose measured the head on, which PortraitFraming.Create also crops along.
        var (direction, upHint) = PortraitFraming.Directions(facing, up, Orientation);
        var axes = new CameraPose(Vector3.Zero, -direction, upHint);
        var low = head.FramingCorner(0);
        var high = head.FramingCorner(7);
        var width = Math.Max(0, Along(low, high, axes.Right));
        var height = Math.Max(0, Along(low, high, axes.Up));
        var depth = Math.Max(0, Along(low, high, axes.Forward));
        // The whole head's extent on the same axes, from the head's lowest corner, never inside the head's own.
        var wholeLow = whole.FramingCorner(0);
        var wholeHigh = whole.FramingCorner(7);
        var left = Math.Min(0, Along(low, wholeLow, axes.Right));
        var right = Math.Max(width, Along(low, wholeHigh, axes.Right));
        var bottom = Math.Min(0, Along(low, wholeLow, axes.Up));
        var top = Math.Max(height, Along(low, wholeHigh, axes.Up));
        var back = Math.Min(0, Along(low, wholeLow, axes.Forward));
        var front = Math.Max(depth, Along(low, wholeHigh, axes.Forward));
        // Across, the crop is centered on the head's own vertical axis; the whole head reaches this far from it.
        var center = width / 2;
        var reach = Math.Max(right - center, center - left);
        // The frame centers the anchor and crops CropScale times the larger of the box's half-height and its
        // half-width over the aspect. A half-height of crop / CropScale makes that exactly crop: the head's height
        // over HeadShare, the whole head's over the share CrownMargin leaves at both ends, or the padded width's
        // height. The whole head's top must be (0.5 - CrownMargin) crops above the anchor. As the whole head is at
        // most (1 - 2 CrownMargin) crops tall, both of its ends lie within (0.5 - CrownMargin) crops of the anchor,
        // inside the box's crop / CropScale. With nothing attached the whole head's term is below the head's own.
        var crop = Math.Max(height / HeadShare, (top - bottom) / (1 - 2 * CrownMargin));
        if (!byHeight)
        {
            crop = Math.Max(crop, PortraitFraming.CropScale * reach / aspectRatio);
        }

        var drop = top - height / 2 - (0.5 - CrownMargin) * crop;
        var deeper = (back + front) / 2 - depth / 2;
        var anchor = new Vector3(
            CameraMath.Scalar(((double)low.X + high.X) / 2 + drop * axes.Up.X + deeper * axes.Forward.X),
            CameraMath.Scalar(((double)low.Y + high.Y) / 2 + drop * axes.Up.Y + deeper * axes.Forward.Y),
            CameraMath.Scalar(((double)low.Z + high.Z) / 2 + drop * axes.Up.Z + deeper * axes.Forward.Z));
        // Cropped by height, the box is narrowed so that its width does not widen the crop.
        var halfWidth = byHeight ? Math.Min(reach, aspectRatio * crop / PortraitFraming.CropScale) : reach;
        var halfHeight = crop / PortraitFraming.CropScale;
        var halfDepth = (front - back) / 2;
        var corners = new Vector3[8];
        var minimum = new Vector3(float.PositiveInfinity);
        var maximum = new Vector3(float.NegativeInfinity);
        for (var index = 0; index < corners.Length; index++)
        {
            var across = (index & 1) == 0 ? -halfWidth : halfWidth;
            var upward = (index & 2) == 0 ? -halfHeight : halfHeight;
            var forward = (index & 4) == 0 ? -halfDepth : halfDepth;
            corners[index] = new Vector3(
                CameraMath.Scalar(anchor.X + across * axes.Right.X + upward * axes.Up.X + forward * axes.Forward.X),
                CameraMath.Scalar(anchor.Y + across * axes.Right.Y + upward * axes.Up.Y + forward * axes.Forward.Y),
                CameraMath.Scalar(anchor.Z + across * axes.Right.Z + upward * axes.Up.Z + forward * axes.Forward.Z));
            minimum = Vector3.Min(minimum, corners[index]);
            maximum = Vector3.Max(maximum, corners[index]);
        }

        return new PortraitRegion(anchor, new Bounds3(minimum, maximum), corners);
    }

    /// <summary>Measures the signed extent from one corner to another along a unit axis in double precision.</summary>
    /// <param name="low">The minimum corner.</param>
    /// <param name="high">The maximum corner.</param>
    /// <param name="axis">A unit portrait axis.</param>
    /// <returns>The extent along the axis.</returns>
    private static double Along(Vector3 low, Vector3 high, Vector3 axis)
    {
        return ((double)high.X - low.X) * axis.X + ((double)high.Y - low.Y) * axis.Y +
               ((double)high.Z - low.Z) * axis.Z;
    }

    /// <summary>Normalizes a direction in double precision.</summary>
    /// <param name="direction">The direction.</param>
    /// <param name="unit">The unit direction on success.</param>
    /// <returns>False when the direction is zero or not finite.</returns>
    private static bool TryUnit(Vector3 direction, out Vector3 unit)
    {
        unit = default;
        var length = Math.Sqrt((double)direction.X * direction.X + (double)direction.Y * direction.Y +
                               (double)direction.Z * direction.Z);
        if (!double.IsFinite(length) || length == 0)
        {
            return false;
        }

        unit = new Vector3((float)(direction.X / length), (float)(direction.Y / length),
            (float)(direction.Z / length));
        return true;
    }

    /// <summary>Finds the matrix the published pose applies to the head's own geometry, preferring skinned vertices.</summary>
    /// <param name="pose">The published pose.</param>
    /// <param name="headNodeIndex">The validated head node.</param>
    /// <param name="transform">The skin matrix of the first positively weighted head vertex, or the rigid head's world.</param>
    /// <param name="cancellationToken">Cancellation checked per instance and every 1024 indices.</param>
    /// <returns>Whether any indexed geometry belongs to the head under the region membership rule.</returns>
    private static bool TryFindHeadTransform(ScenePoseWorkspace pose, int headNodeIndex, out Matrix4x4 transform,
        CancellationToken cancellationToken)
    {
        transform = default;
        var rigid = false;
        for (var instanceIndex = 0; instanceIndex < pose.Instances.Count; instanceIndex++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var instance = pose.Instances[instanceIndex];
            var primitive = pose.Document.Meshes[instance.MeshIndex].Primitives[instance.PrimitiveIndex];
            if (instance.SkinIndex is not { } skinIndex)
            {
                if (!rigid && instance.NodeIndex == headNodeIndex && primitive.Indices.Count != 0)
                {
                    rigid = true;
                    transform = pose.WorldMatrices.Span[headNodeIndex];
                }

                continue;
            }

            var joint = FirstWeightedJoint(primitive, pose.Document.Skins[skinIndex], headNodeIndex, cancellationToken);
            if (joint >= 0)
            {
                transform = pose.GetSkinMatrices(skinIndex).Span[joint];
                return true;
            }
        }

        return rigid;
    }

    /// <summary>Returns the palette slot of the first indexed vertex weighted positively to the head.</summary>
    /// <param name="primitive">A skinned primitive with validated influences.</param>
    /// <param name="skin">The instance's exact joint palette.</param>
    /// <param name="headNodeIndex">The head node identity.</param>
    /// <param name="cancellationToken">Cancellation checked every 1024 indices.</param>
    /// <returns>The palette ordinal, or minus one when no indexed vertex is weighted to the head.</returns>
    private static int FirstWeightedJoint(ScenePrimitive primitive, SceneSkin skin, int headNodeIndex,
        CancellationToken cancellationToken)
    {
        if (!skin.JointNodeIndices.Contains(headNodeIndex))
        {
            return -1;
        }

        var influences = primitive.SkinInfluences!;
        var stride = influences.InfluencesPerVertex;
        for (var index = 0; index < primitive.Indices.Count; index++)
        {
            if ((index & 1023) == 0)
            {
                cancellationToken.ThrowIfCancellationRequested();
            }

            var offset = primitive.Indices[index] * stride;
            for (var slot = 0; slot < stride; slot++)
            {
                var joint = influences.JointIndices[offset + slot];
                if (influences.Weights[offset + slot] > 0 && skin.JointNodeIndices[joint] == headNodeIndex)
                {
                    return joint;
                }
            }
        }

        return -1;
    }

    /// <summary>Turns the rest front by the head's linear transform and flattens it against up.</summary>
    /// <param name="restFront">Front in the head geometry's authored coordinates.</param>
    /// <param name="up">Figure up in document coordinates.</param>
    /// <param name="transform">Row-vector matrix the pose applies to the head's geometry.</param>
    /// <param name="facing">The unit flattened facing on success.</param>
    /// <returns>False when up or the turned front is zero or not finite, or the turned front is parallel to up.</returns>
    private static bool TryTurn(Vector3 restFront, Vector3 up, Matrix4x4 transform, out Vector3 facing)
    {
        facing = default;
        var upLength = Math.Sqrt((double)up.X * up.X + (double)up.Y * up.Y + (double)up.Z * up.Z);
        if (!double.IsFinite(upLength) || upLength == 0)
        {
            return false;
        }

        // Only the turned front is in document coordinates; a rigid part's rest front may be in a rotated node frame.
        // Row vectors: a direction d maps to d multiplied by the matrix's linear part.
        var upUnit = (X: up.X / upLength, Y: up.Y / upLength, Z: up.Z / upLength);
        return TryFlatten(
            (double)restFront.X * transform.M11 + (double)restFront.Y * transform.M21 +
            (double)restFront.Z * transform.M31,
            (double)restFront.X * transform.M12 + (double)restFront.Y * transform.M22 +
            (double)restFront.Z * transform.M32,
            (double)restFront.X * transform.M13 + (double)restFront.Y * transform.M23 +
            (double)restFront.Z * transform.M33, upUnit, out facing);
    }

    /// <summary>Removes a direction's component along up and normalizes the remainder.</summary>
    /// <param name="x">First direction component.</param>
    /// <param name="y">Second direction component.</param>
    /// <param name="z">Third direction component.</param>
    /// <param name="up">Unit up direction.</param>
    /// <param name="flat">The unit flattened direction on success.</param>
    /// <returns>False when the direction is zero, not finite or within about 0.006 degrees of up.</returns>
    private static bool TryFlatten(double x, double y, double z, (double X, double Y, double Z) up, out Vector3 flat)
    {
        flat = default;
        var length = Math.Sqrt(x * x + y * y + z * z);
        if (!double.IsFinite(length) || length == 0)
        {
            return false;
        }

        var along = x * up.X + y * up.Y + z * up.Z;
        x -= along * up.X;
        y -= along * up.Y;
        z -= along * up.Z;
        var flatLength = Math.Sqrt(x * x + y * y + z * z);
        if (!double.IsFinite(flatLength) || flatLength < length * MinimumFlatShare)
        {
            return false;
        }

        flat = new Vector3((float)(x / flatLength), (float)(y / flatLength), (float)(z / flatLength));
        return true;
    }
}
