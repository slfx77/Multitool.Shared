using System.Numerics;

namespace Slfx77.Multitool.Core.Presentation;

/// <summary>
///     Creates a finite orthographic portrait using explicit subject axes, a selected orientation and an optional resolved
///     face
///     region.
/// </summary>
/// <remarks>
///     Work and auxiliary storage are constant: only fixed camera objects and eight bound corners are used.
///     The caller supplies the idle pose, resolved equipment, appearance and any fallback indication.
/// </remarks>
public static class PortraitFraming
{
    /// <summary>
    ///     Identifies the shared character and object camera recipes for persistent thumbnail keys. Include the selected
    ///     orientation as well; changes to framing semantics require a new version.
    /// </summary>
    public const string RecipeVersion = "orthographic-character-right-30-10-object-lower-left-isometric-v1";

    /// <summary>The crop height per unit of the region's farthest extent from the face, padding included.</summary>
    internal const double CropScale = 2.2;

    /// <summary>Centers a resolved face and contains its region while retaining full composed-actor depth.</summary>
    /// <param name="fullActorBounds">Bounds of the complete posed actor and resolved equipment in document coordinates.</param>
    /// <param name="facing">Nonzero direction from the actor toward its front; its length is immaterial.</param>
    /// <param name="up">Nonzero actor-up reference, orthogonalized against facing without assuming game axes.</param>
    /// <param name="aspectRatio">Positive finite output width divided by height.</param>
    /// <param name="minimumRadius">Positive finite minimum framing radius in document units.</param>
    /// <param name="region">
    ///     Optional adapter-resolved face and head-and-shoulders region, including oriented geometry bounds
    ///     when supplied.
    /// </param>
    /// <param name="orientation">Explicit character or object presentation, independent of whether a face region is available.</param>
    /// <returns>An orthographic frame, or a full-actor frame when no face region was supplied.</returns>
    /// <exception cref="ArgumentException">Bounds, axes, aspect or minimum radius are invalid.</exception>
    /// <exception cref="ArithmeticException">
    ///     Float32 cannot represent the required crop, centered anchor or complete depth
    ///     interval.
    /// </exception>
    /// <remarks>
    ///     The character eye lies at 30 degrees azimuth toward facing crossed with up and at 10 degrees elevation.
    ///     Object framing uses 45 degrees azimuth on the opposite side and atan(1 / sqrt(2)) elevation (approximately
    ///     35.264 degrees). Neither preset changes authored eye gaze or the supplied pose.
    ///     The crop has ten percent padding and is symmetric about the face, not the region's center.
    ///     Clipping includes full actor, equipment and supplied region bounds even when the crop excludes their screen area.
    ///     A null region explicitly fits the full actor; it does not invent an anatomical anchor.
    /// </remarks>
    public static CameraFrame Create(Bounds3 fullActorBounds, Vector3 facing, Vector3 up,
        float aspectRatio, double minimumRadius, PortraitRegion? region = null,
        PortraitFramingOrientation orientation = PortraitFramingOrientation.CharacterFacingRight)
    {
        ArgumentNullException.ThrowIfNull(fullActorBounds);
        var (direction, upHint) = Directions(facing, up, orientation);
        var depthBounds = region is null ? fullActorBounds : IncludeRegion(fullActorBounds, region);
        var baseline = CameraFraming.Orthographic(depthBounds, direction, upHint, aspectRatio, minimumRadius);
        if (region is null)
        {
            return baseline;
        }

        var anchor = region.FaceAnchor;
        var basis = baseline.Pose;
        var depth = RelativeDot(anchor, basis.Position, basis.Forward);
        var eye = new Vector3(CameraMath.Scalar(anchor.X - basis.Forward.X * depth),
            CameraMath.Scalar(anchor.Y - basis.Forward.Y * depth),
            CameraMath.Scalar(anchor.Z - basis.Forward.Z * depth));
        var pose = CameraPose.FromBasis(eye, basis.Forward, basis.Right, basis.Up);
        var height = CropHeight(region, pose, aspectRatio, minimumRadius);
        var frame = new CameraFrame(pose,
            CameraLens.Orthographic(height, baseline.Lens.Near, baseline.Lens.Far), aspectRatio);
        Validate(frame, region, depthBounds);
        return frame;
    }

    /// <summary>Resolves the same selected orientation for geometry measurement and final portrait framing.</summary>
    /// <param name="facing">Nonzero actor-facing reference.</param>
    /// <param name="up">Nonparallel actor-up reference.</param>
    /// <param name="orientation">Explicit character or object camera recipe.</param>
    /// <returns>The center-to-eye direction and orthogonalized actor-up hint.</returns>
    /// <exception cref="ArgumentOutOfRangeException">The orientation is unknown or the axes cannot form a camera basis.</exception>
    internal static (Vector3 EyeDirection, Vector3 UpHint) Directions(Vector3 facing, Vector3 up,
        PortraitFramingOrientation orientation)
    {
        double front;
        double side;
        double height;
        switch (orientation)
        {
            case PortraitFramingOrientation.CharacterFacingRight:
                const double azimuth = Math.PI / 6;
                const double elevation = Math.PI / 18;
                front = Math.Cos(elevation) * Math.Cos(azimuth);
                side = Math.Cos(elevation) * Math.Sin(azimuth);
                height = Math.Sin(elevation);
                break;
            case PortraitFramingOrientation.ObjectFrontLowerLeft:
                front = 1;
                side = -1;
                height = 1;
                break;
            default:
                throw new ArgumentOutOfRangeException(nameof(orientation));
        }

        var axes = new CameraPose(Vector3.Zero, facing, up);
        var direction = CameraMath.Unit(front * axes.Forward.X + side * axes.Right.X + height * axes.Up.X,
            front * axes.Forward.Y + side * axes.Right.Y + height * axes.Up.Y,
            front * axes.Forward.Z + side * axes.Right.Z + height * axes.Up.Z, nameof(facing));
        return (direction, axes.Up);
    }

    /// <summary>Retains the complete supplied actor, region and face in the depth-framing volume.</summary>
    /// <param name="actor">Complete composed-actor bounds.</param>
    /// <param name="region">Explicit anatomical region and its face point.</param>
    /// <returns>The finite union, without requiring an adapter's padded region to lie inside tight mesh bounds.</returns>
    private static Bounds3 IncludeRegion(Bounds3 actor, PortraitRegion region)
    {
        return new Bounds3(
            Vector3.Min(Vector3.Min(actor.Minimum, region.HeadAndShouldersBounds.Minimum), region.FaceAnchor),
            Vector3.Max(Vector3.Max(actor.Maximum, region.HeadAndShouldersBounds.Maximum), region.FaceAnchor));
    }

    /// <summary>Fits every projected region corner symmetrically about the face using the actual retained camera basis.</summary>
    /// <param name="region">Resolved face and region to fit.</param>
    /// <param name="pose">Actual camera orientation used for rendering.</param>
    /// <param name="aspect">Width divided by height.</param>
    /// <param name="minimumRadius">Minimum extent on both screen axes before padding.</param>
    /// <returns>The padded full orthographic height, or an exception when unrepresentable.</returns>
    private static float CropHeight(PortraitRegion region, CameraPose pose, float aspect, double minimumRadius)
    {
        var halfWidth = minimumRadius;
        var halfHeight = minimumRadius;
        for (var index = 0; index < 8; index++)
        {
            var corner = region.FramingCorner(index);
            halfWidth = Math.Max(halfWidth, Math.Abs(RelativeDot(corner, region.FaceAnchor, pose.Right)));
            halfHeight = Math.Max(halfHeight, Math.Abs(RelativeDot(corner, region.FaceAnchor, pose.Up)));
        }

        return CameraMath.Scalar(CropScale * Math.Max(halfHeight, halfWidth / aspect));
    }

    /// <summary>Checks the actual Float32 drawing transform rather than accepting only analytic fitting arithmetic.</summary>
    /// <param name="frame">Complete candidate portrait camera.</param>
    /// <param name="region">Face point and eight framing corners required within the image.</param>
    /// <param name="depthBounds">Complete actor and region bounds required between the clipping planes.</param>
    /// <exception cref="ArithmeticException">Centering, crop containment or full-depth containment is unrepresentable.</exception>
    private static void Validate(CameraFrame frame, PortraitRegion region, Bounds3 depthBounds)
    {
        var face = Project(frame, region.FaceAnchor);
        if (Math.Abs(face.X) > .00001 || Math.Abs(face.Y) > .00001)
        {
            throw new ArithmeticException("The portrait face cannot remain centered in the finite Float32 transform.");
        }

        for (var index = 0; index < 8; index++)
        {
            var clip = Project(frame, region.FramingCorner(index));
            if (Math.Abs(clip.X) > 1 || Math.Abs(clip.Y) > 1)
            {
                throw new ArithmeticException(
                    "The finite portrait transform cannot contain the requested face region.");
            }

            var depth = Project(frame, Corner(depthBounds, index));
            if (depth.Z < 0 || depth.Z > 1)
            {
                throw new ArithmeticException(
                    "The finite portrait clipping interval cannot contain the complete actor.");
            }
        }
    }

    /// <summary>Projects one finite point with the exact orthographic drawing matrix and rejects arithmetic overflow.</summary>
    /// <param name="frame">Candidate orthographic frame.</param>
    /// <param name="point">Point in document coordinates.</param>
    /// <returns>Finite normalized clip coordinates with homogeneous W equal to one.</returns>
    private static Vector4 Project(CameraFrame frame, Vector3 point)
    {
        var clip = Vector4.Transform(new Vector4(point, 1), frame.ViewProjection);
        if (!float.IsFinite(clip.X) || !float.IsFinite(clip.Y) || !float.IsFinite(clip.Z) || clip.W != 1)
        {
            throw new ArithmeticException("The portrait projection exceeds the finite Float32 domain.");
        }

        return clip;
    }

    /// <summary>Measures a point relative to an origin along one camera axis without Float32 subtraction overflow.</summary>
    /// <param name="point">Finite document point.</param>
    /// <param name="origin">Finite reference point.</param>
    /// <param name="axis">Unit projection direction.</param>
    /// <returns>The double-precision signed component.</returns>
    private static double RelativeDot(Vector3 point, Vector3 origin, Vector3 axis)
    {
        return ((double)point.X - origin.X) * axis.X + ((double)point.Y - origin.Y) * axis.Y +
               ((double)point.Z - origin.Z) * axis.Z;
    }

    /// <summary>Reads one of eight corners without allocating a corner array.</summary>
    /// <param name="bounds">Immutable finite bounds.</param>
    /// <param name="index">Corner bit mask from zero through seven.</param>
    /// <returns>The corner selected by the X, Y and Z mask bits.</returns>
    private static Vector3 Corner(Bounds3 bounds, int index)
    {
        return new Vector3((index & 1) == 0 ? bounds.Minimum.X : bounds.Maximum.X,
            (index & 2) == 0 ? bounds.Minimum.Y : bounds.Maximum.Y,
            (index & 4) == 0 ? bounds.Minimum.Z : bounds.Maximum.Z);
    }
}
