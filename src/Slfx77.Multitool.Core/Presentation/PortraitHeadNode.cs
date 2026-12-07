// SPDX-License-Identifier: 0BSD

using System.Diagnostics.CodeAnalysis;
using System.Numerics;
using Slfx77.Multitool.Core.Models;

namespace Slfx77.Multitool.Core.Presentation;

/// <summary>Measures a character portrait from one head node when the source has no eye or mouth landmarks.</summary>
/// <remarks>
///     Suits a head that is one rigid part, or one bone without face bones whose vertices are weighted wholly to it,
///     such as a PlayStation 1 HIER figure. With the head alone, the region gives the face-and-upper-shoulders crop
///     that every application's character tiles share: the crown sits <see cref="CrownMargin" /> below the top edge,
///     the head is centered across the tile and takes <see cref="HeadShare" /> of its height, and the neck and upper
///     shoulders fill the rest; a head too wide for that share keeps its crown there and fills the padded width
///     instead. With further region nodes, the anchor is the center of the head's own posed geometry and the region
///     is the selected geometry measured as is. The facing is the figure's rest front turned as the pose turns the
///     head's geometry. Any positive weight on the head makes a vertex part of that geometry, so on a smoothly skinned
///     figure the neck and shoulder vertices that carry a small head weight count as head: the crop grows to hold them
///     and the real head sits smaller. Callers serialize pose evaluation with measurement; the result retains no pose
///     memory.
/// </remarks>
public static class PortraitHeadNode
{
    /// <summary>
    ///     Identifies this measurement in persistent tile keys, beside the tile style's own version. Any change to how the
    ///     anchor, facing or region is measured needs a new version.
    /// </summary>
    public const string RecipeVersion = "head-node-head-high-share-0.69-crown-0.07-bind-relative-facing-v1";

    /// <summary>The share of the tile height the head alone takes, unless its padded width sets the crop.</summary>
    public const double HeadShare = 0.69;

    /// <summary>The share of the tile height between its top edge and the crown when the head is measured alone.</summary>
    public const double CrownMargin = 0.07;

    /// <summary>The smallest share of a front direction that must remain after its component along up is removed.</summary>
    private const double MinimumFlatShare = 1e-4;

    /// <summary>The shared character recipe used for measurement and for the subsequent tile frame.</summary>
    private const PortraitFramingOrientation Orientation = PortraitFramingOrientation.CharacterFacingRight;

    /// <summary>Measures the face anchor, the oriented head region and the posed facing from one head node.</summary>
    /// <param name="pose">A published pose borrowed only during this call.</param>
    /// <param name="headNodeIndex">
    ///     The head joint or rigid head part. Its geometry is every indexed vertex with any positive skin weight on it,
    ///     however small, or every indexed vertex the node draws rigidly: the membership rule of
    ///     <see cref="PortraitRegion.FromPose(ScenePoseWorkspace, Vector3, IReadOnlyCollection{int}, Vector3, Vector3, PortraitFramingOrientation, CancellationToken)" />.
    ///     Whole head weights are assumed; blended neck or shoulder weights are measured as part of the head.
    /// </param>
    /// <param name="restFront">
    ///     The figure's front in the coordinates its head geometry is authored in: the bind space of a skinned head, or
    ///     the node's own frame for a rigid head part. Its length is immaterial.
    /// </param>
    /// <param name="up">The figure's up direction in document coordinates; pass the same value to the tile frame.</param>
    /// <param name="aspectRatio">
    ///     The tile's width divided by its height; pass the same value to the tile frame. It places the head alone and
    ///     is only checked when further region nodes are given.
    /// </param>
    /// <param name="regionNodeIndices">
    ///     Optional further region nodes measured with the head, such as a neck or upper torso part, or null for the head
    ///     alone. Descendants are not inferred; duplicates and the head itself are measured once. Null, an empty
    ///     collection or one naming only the head selects the head-high crop.
    /// </param>
    /// <param name="region">
    ///     On success, the head-high region for the head alone, or the measured region centered on the head for
    ///     further nodes; otherwise null.
    /// </param>
    /// <param name="facing">On success, the unit posed facing, perpendicular to <paramref name="up" />; otherwise zero.</param>
    /// <param name="cancellationToken">Cancellation checked during admission and every geometry pass.</param>
    /// <returns>
    ///     False when the aspect ratio is not positive and finite, a node index is outside the document, the further
    ///     nodes have more entries than the document has nodes, the head has no positively weighted or rigid indexed
    ///     geometry, up or the turned front is zero or not finite, or the turned front is parallel to up; also false
    ///     when the measured region is not representable in finite coordinates.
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
    ///     With the head alone, the region is a box on those axes, as wide and as deep as the head and centered across
    ///     it, whose height makes <see cref="PortraitFraming.Create" /> crop the larger of the head's projected height
    ///     divided by <see cref="HeadShare" /> and the height its padded projected width needs at
    ///     <paramref name="aspectRatio" />. Its center, the face anchor, lies on the head's vertical axis below the
    ///     head's center, where the crown lands <see cref="CrownMargin" /> below the top edge. The head takes
    ///     <see cref="HeadShare" /> of the height while its projected width is at most about 1.32 times its projected
    ///     height times the aspect; a wider head, or the same head on a narrower tile, fills the padded width and takes
    ///     less of the height, its crown still <see cref="CrownMargin" /> below the top edge.
    ///     With further region nodes, the anchor is the center of the head's extent on those axes and every node is
    ///     measured whole. <see cref="PortraitFraming.Create" /> fits 2.2 times the region's farthest extent from the
    ///     anchor, symmetric about it, so a rigid torso part brings in the whole torso and the same distance again
    ///     above the face.
    ///     The facing is for the tile camera: a tile light built before measurement uses the rest front, and a caller
    ///     that wants the light to follow a posed head evaluates the pose before building the light. Node visibility is
    ///     not consulted; callers pass a head and further nodes that are drawn in the evaluated pose.
    ///     Time is at most three passes of O(indexed vertices × skin stride), with O(nodes) auxiliary storage.
    /// </remarks>
    public static bool TryMeasure(ScenePoseWorkspace pose, int headNodeIndex, Vector3 restFront, Vector3 up,
        float aspectRatio, IReadOnlyCollection<int>? regionNodeIndices, [NotNullWhen(true)] out PortraitRegion? region,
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

        var nodeCount = pose.Document.Nodes.Count;
        if (!float.IsFinite(aspectRatio) || aspectRatio <= 0 || (uint)headNodeIndex >= (uint)nodeCount ||
            !TrySelect(headNodeIndex, regionNodeIndices, nodeCount, out var selected) ||
            !TryFindHeadTransform(pose, headNodeIndex, out var transform, cancellationToken) ||
            !TryTurn(restFront, up, transform, out var turned))
        {
            return false;
        }

        PortraitRegion measured;
        try
        {
            // Any finite origin yields the same oriented extent; one near the head keeps Float32 rounding small.
            var origin = pose.WorldMatrices.Span[headNodeIndex].Translation;
            var head = PortraitRegion.FromPose(pose, origin, [headNodeIndex], turned, up, Orientation,
                cancellationToken);
            if (selected.Count == 1)
            {
                measured = HeadHigh(head, turned, up, aspectRatio);
            }
            else
            {
                var low = head.FramingCorner(0);
                var high = head.FramingCorner(7);
                var anchor = new Vector3(CameraMath.Scalar(((double)low.X + high.X) / 2),
                    CameraMath.Scalar(((double)low.Y + high.Y) / 2), CameraMath.Scalar(((double)low.Z + high.Z) / 2));
                measured = PortraitRegion.FromPose(pose, anchor, selected, turned, up, Orientation, cancellationToken);
            }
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
    /// <param name="head">The head's own region, measured on the character portrait's axes.</param>
    /// <param name="facing">The measured unit facing.</param>
    /// <param name="up">The figure's up direction.</param>
    /// <param name="aspectRatio">The validated tile width divided by its height.</param>
    /// <returns>A region as wide and deep as the head, whose anchor and height place the head high.</returns>
    /// <exception cref="ArithmeticException">The anchor or a corner is not representable in Float32.</exception>
    private static PortraitRegion HeadHigh(PortraitRegion head, Vector3 facing, Vector3 up, float aspectRatio)
    {
        // The axes PortraitRegion.FromPose measured the head on, which PortraitFraming.Create also crops along.
        var (direction, upHint) = PortraitFraming.Directions(facing, up, Orientation);
        var axes = new CameraPose(Vector3.Zero, -direction, upHint);
        var low = head.FramingCorner(0);
        var high = head.FramingCorner(7);
        var width = Math.Max(0, Along(low, high, axes.Right));
        var height = Math.Max(0, Along(low, high, axes.Up));
        var depth = Math.Max(0, Along(low, high, axes.Forward));
        // The frame centers the anchor and crops CropScale times the larger of the box's half-height and its
        // half-width over the aspect. A half-height of crop / CropScale makes that exactly crop: height / HeadShare,
        // or the padded width's height when the head is wider. The crown, half the head's height above its center,
        // must be (0.5 - CrownMargin) crops above the anchor. As the head is at most HeadShare crops tall, both of its
        // ends lie within (0.5 - CrownMargin) crops of the anchor, inside the box's crop / CropScale.
        var crop = Math.Max(height / HeadShare, PortraitFraming.CropScale * width / 2 / aspectRatio);
        var drop = height / 2 - (0.5 - CrownMargin) * crop;
        var anchor = new Vector3(CameraMath.Scalar(((double)low.X + high.X) / 2 + drop * axes.Up.X),
            CameraMath.Scalar(((double)low.Y + high.Y) / 2 + drop * axes.Up.Y),
            CameraMath.Scalar(((double)low.Z + high.Z) / 2 + drop * axes.Up.Z));
        var halfWidth = width / 2;
        var halfHeight = crop / PortraitFraming.CropScale;
        var halfDepth = depth / 2;
        var corners = new Vector3[8];
        var minimum = new Vector3(float.PositiveInfinity);
        var maximum = new Vector3(float.NegativeInfinity);
        for (var index = 0; index < corners.Length; index++)
        {
            var right = (index & 1) == 0 ? -halfWidth : halfWidth;
            var upward = (index & 2) == 0 ? -halfHeight : halfHeight;
            var forward = (index & 4) == 0 ? -halfDepth : halfDepth;
            corners[index] = new Vector3(
                CameraMath.Scalar(anchor.X + right * axes.Right.X + upward * axes.Up.X + forward * axes.Forward.X),
                CameraMath.Scalar(anchor.Y + right * axes.Right.Y + upward * axes.Up.Y + forward * axes.Forward.Y),
                CameraMath.Scalar(anchor.Z + right * axes.Right.Z + upward * axes.Up.Z + forward * axes.Forward.Z));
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

    /// <summary>Copies the head and a bounded set of further region identities without inferring descendants.</summary>
    /// <param name="headNodeIndex">The validated head node.</param>
    /// <param name="regionNodeIndices">Optional further nodes supplied by the adapter.</param>
    /// <param name="nodeCount">The exact document's node count.</param>
    /// <param name="selected">The distinct region identities, including the head.</param>
    /// <returns>False when an entry is outside the document or the input has more entries than the document has nodes.</returns>
    private static bool TrySelect(int headNodeIndex, IReadOnlyCollection<int>? regionNodeIndices, int nodeCount,
        out HashSet<int> selected)
    {
        selected = new HashSet<int> { headNodeIndex };
        if (regionNodeIndices is null)
        {
            return true;
        }

        var visited = 0;
        foreach (var node in regionNodeIndices)
        {
            if (visited++ == nodeCount || (uint)node >= (uint)nodeCount)
            {
                return false;
            }

            selected.Add(node);
        }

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
