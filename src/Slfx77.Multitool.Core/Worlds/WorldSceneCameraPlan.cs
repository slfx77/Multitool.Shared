// SPDX-License-Identifier: 0BSD

using System.Numerics;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Presentation;

namespace Slfx77.Multitool.Core.Worlds;

/// <summary>The start camera, movement scale and framing of a world scene in the shared default 3D view.</summary>
/// <remarks>
///     <see cref="CameraMotionOptions" />' defaults are the World tab's flythrough constants in Bethesda units (eye height
///     112, fly speed 4,096, walk speed 100, at 128 units per 6 feet). A document whose units carry provenance is
///     scaled so those constants keep their physical size: unit scale = units per meter /
///     <see cref="ReferenceUnitsPerMeter" />,
///     exactly 1 for a Bethesda document. A document whose units are unknown is scaled by its size instead, as the shared
///     scene preview does (eye height 3.4 percent of the bounds radius). The lens uses the document's vertical field
///     of view, otherwise 60 degrees, and a near plane of 16 scaled units; the far plane reaches twice past the scene from
///     the
///     camera. Cameras face their pivot with the given world up, as <see cref="CameraNavigationState" /> requires, and
///     keep
///     their view direction at least <see cref="PolarMargin" /> radians from either pole so camera input admits them.
/// </remarks>
public static class WorldSceneCameraPlan
{
    /// <summary>Bethesda's units per meter, 128 units per 6 feet: the scale of the default motion constants.</summary>
    public const double ReferenceUnitsPerMeter = 128 / 1.8288;

    /// <summary>The World tab's default vertical field of view, 60 degrees.</summary>
    public const float FieldOfViewRadians = (float)(Math.PI / 3);

    /// <summary>The smallest angle between a start camera's view direction and either world-up pole.</summary>
    public const double PolarMargin = .005;

    /// <summary>The elevation of the fallback framing camera above the ground plane, 35 degrees.</summary>
    private const double FramingElevation = 35 * Math.PI / 180;

    /// <summary>The largest far-to-near ratio of a start lens.</summary>
    private const double MaximumDepthRatio = 1e6;

    /// <summary>Resolves the factor that scales the default motion constants into the document's units.</summary>
    /// <param name="document">The scene document.</param>
    /// <returns>A positive finite scale; 1 for Bethesda units.</returns>
    /// <exception cref="ArgumentNullException">The document is null.</exception>
    public static float ResolveUnitScale(WorldSceneDocument document)
    {
        ArgumentNullException.ThrowIfNull(document);
        var scale = document.Units.Provenance == SceneValueProvenance.Unknown
            ? Math.Max(document.Bounds.Radius, 1e-3) * .034 / 112
            : document.UnitsPerMeter / ReferenceUnitsPerMeter;
        return (float)Math.Clamp(scale, 1e-6, 1e6);
    }

    /// <summary>
    ///     Creates the motion options of a document: its own <see cref="WorldSceneDocument.MotionOptions" /> when it
    ///     states them, else the default constants at the document's unit scale.
    /// </summary>
    /// <param name="document">The scene document.</param>
    /// <param name="worldUp">The normalized world up shared with camera input.</param>
    /// <returns>The options.</returns>
    /// <exception cref="ArgumentNullException">The document is null.</exception>
    /// <exception cref="ArgumentOutOfRangeException">World up is zero or not finite.</exception>
    public static CameraMotionOptions CreateMotionOptions(WorldSceneDocument document, Vector3 worldUp)
    {
        ArgumentNullException.ThrowIfNull(document);
        return document.MotionOptions ?? new CameraMotionOptions(worldUp, ResolveUnitScale(document));
    }

    /// <summary>Creates navigation limits generous enough for flying across the whole scene.</summary>
    /// <param name="document">The scene document.</param>
    /// <param name="motion">The document's motion options.</param>
    /// <returns>Distance and orthographic height limits from a hundredth of the eye height to 64 scene radii.</returns>
    /// <exception cref="ArgumentNullException">An argument is null.</exception>
    public static CameraNavigationLimits CreateLimits(WorldSceneDocument document, CameraMotionOptions motion)
    {
        ArgumentNullException.ThrowIfNull(document);
        ArgumentNullException.ThrowIfNull(motion);
        var minimum = motion.EyeHeight * .01;
        var maximum = Math.Max(document.Bounds.Radius * 64, motion.EyeHeight * 1024d);
        return new CameraNavigationLimits(minimum, maximum, (float)minimum, (float)maximum);
    }

    /// <summary>Creates the start lens for a camera at an eye position.</summary>
    /// <param name="document">The scene document.</param>
    /// <param name="motion">The document's motion options.</param>
    /// <param name="eye">The camera position.</param>
    /// <returns>
    ///     A perspective lens using the document's vertical field of view or the 60-degree default,
    ///     near 16 scaled units, far twice the farthest scene distance.
    /// </returns>
    /// <exception cref="ArgumentNullException">An argument is null.</exception>
    public static CameraLens CreateLens(WorldSceneDocument document, CameraMotionOptions motion, Vector3 eye)
    {
        ArgumentNullException.ThrowIfNull(document);
        ArgumentNullException.ThrowIfNull(motion);
        var near = 16d * motion.UnitScale;
        var center = document.Bounds.Center;
        var reach = Math.Sqrt(CameraMath.Dot(eye - center, eye - center)) + document.Bounds.Radius;
        var far = Math.Max(reach * 2, near * 1024);
        near = Math.Max(near, far / MaximumDepthRatio);
        return CameraLens.Perspective(document.VerticalFieldOfViewRadians ?? FieldOfViewRadians, (float)near,
            (float)far);
    }

    /// <summary>Creates the camera a scene opens with.</summary>
    /// <param name="document">The scene document.</param>
    /// <param name="worldUp">The normalized world up shared with camera input; the camera's basis uses it exactly.</param>
    /// <param name="motion">The document's motion options.</param>
    /// <param name="aspectRatio">The viewport width divided by its height, used only by the fallback framing.</param>
    /// <returns>
    ///     At the document's <see cref="WorldSceneDocument.StartPose" />, looking the same way (kept off the poles), with
    ///     its pivot four eye heights ahead; without a start pose, a view of the whole scene from 35 degrees above its
    ///     south side (the map's +Y direction), pivoting on the scene center.
    /// </returns>
    /// <exception cref="ArgumentNullException">An argument is null.</exception>
    /// <exception cref="ArgumentOutOfRangeException">The aspect ratio or world up is invalid.</exception>
    /// <exception cref="ArithmeticException">The scene cannot be framed by a finite camera.</exception>
    public static CameraNavigationState CreateStartCamera(WorldSceneDocument document, Vector3 worldUp,
        CameraMotionOptions motion, float aspectRatio)
    {
        ArgumentNullException.ThrowIfNull(document);
        ArgumentNullException.ThrowIfNull(motion);
        if (!float.IsFinite(aspectRatio) || aspectRatio <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(aspectRatio));
        }

        var up = CameraMath.Unit(worldUp.X, worldUp.Y, worldUp.Z, nameof(worldUp));
        var limits = CreateLimits(document, motion);
        Vector3 eye;
        Vector3 pivot;
        if (document.StartPose is { } pose)
        {
            var forward = ClampForward(pose.Forward, up, ResolveFront(document, up), PolarMargin);
            var distance = Math.Max(motion.EyeHeight * 4d, limits.MinimumDistance * 2);
            eye = pose.Position;
            pivot = new Vector3(CameraMath.Scalar(eye.X + forward.X * distance),
                CameraMath.Scalar(eye.Y + forward.Y * distance), CameraMath.Scalar(eye.Z + forward.Z * distance));
        }
        else
        {
            var south = -ResolveFront(document, up);
            var direction = Vector3.Normalize(south * (float)Math.Cos(FramingElevation) +
                                              up * (float)Math.Sin(FramingElevation));
            var frame = CameraFraming.Perspective(document.Bounds, direction, up,
                document.VerticalFieldOfViewRadians ?? FieldOfViewRadians, aspectRatio, motion.EyeHeight);
            eye = frame.Pose.Position;
            pivot = document.Bounds.Center;
        }

        // The caller's world up is passed through unchanged: camera input rebuilds the basis from its own world up and
        // compares it bit for bit, so a renormalized copy could differ in the last place.
        return new CameraNavigationState(eye, pivot, worldUp, CreateLens(document, motion, eye), limits);
    }

    /// <summary>Resolves the ground-plane direction toward the map's top (north on a north-up map).</summary>
    /// <param name="document">The scene document.</param>
    /// <param name="worldUp">The normalized world up.</param>
    /// <returns>
    ///     The map's -Y axis projected onto the plane perpendicular to world up; without a world mapping, the world X
    ///     or Y axis least aligned with world up, projected the same way.
    /// </returns>
    /// <exception cref="ArgumentNullException">The document is null.</exception>
    public static Vector3 ResolveFront(WorldSceneDocument document, Vector3 worldUp)
    {
        ArgumentNullException.ThrowIfNull(document);
        var up = CameraMath.Unit(worldUp.X, worldUp.Y, worldUp.Z, nameof(worldUp));
        if (document.Coordinates.VerticalAxis is { } vertical && TryFlatten(-vertical, up, out var north))
        {
            return north;
        }

        var axis = Math.Abs(up.Y) < Math.Abs(up.X) ? Vector3.UnitY : Vector3.UnitX;
        return TryFlatten(axis, up, out var front) ? front : Vector3.Normalize(Vector3.Cross(up, Vector3.UnitZ));
    }

    /// <summary>Resolves the default light direction: mostly from above, slightly from the front and the left.</summary>
    /// <param name="worldUp">The normalized world up.</param>
    /// <param name="front">A unit ground-plane direction perpendicular to world up.</param>
    /// <returns>
    ///     The unit direction toward the light: up 0.8, front -0.6, and -0.4 along up x front, which is the shared scene
    ///     preview's (-0.4, 0.8, -0.6) for +Y up and a +Z front.
    /// </returns>
    public static Vector3 ResolveLightDirection(Vector3 worldUp, Vector3 front)
    {
        var side = Vector3.Cross(worldUp, front);
        return Vector3.Normalize(worldUp * .8f - side * .4f - front * .6f);
    }

    /// <summary>Keeps a view direction at least a margin away from both world-up poles.</summary>
    /// <param name="forward">The view direction.</param>
    /// <param name="worldUp">The normalized world up.</param>
    /// <param name="fallbackFront">The ground-plane direction used when the view points straight up or down.</param>
    /// <param name="margin">The smallest angle from either pole, in radians, below pi over two.</param>
    /// <returns>The direction itself when it is far enough from both poles; otherwise its tilt toward the horizon.</returns>
    /// <exception cref="ArgumentOutOfRangeException">
    ///     The margin is not between zero and pi over two, or a direction is zero or not finite.
    /// </exception>
    /// <exception cref="ArgumentException">The view is clamped and the fallback front is parallel to world up.</exception>
    public static Vector3 ClampForward(Vector3 forward, Vector3 worldUp, Vector3 fallbackFront, double margin)
    {
        if (!double.IsFinite(margin) || margin <= 0 || margin >= Math.PI / 2)
        {
            throw new ArgumentOutOfRangeException(nameof(margin));
        }

        var direction = CameraMath.Unit(forward.X, forward.Y, forward.Z, nameof(forward));
        var up = CameraMath.Unit(worldUp.X, worldUp.Y, worldUp.Z, nameof(worldUp));
        var angle = Math.Acos(Math.Clamp(CameraMath.Dot(direction, up), -1, 1));
        if (angle >= margin && angle <= Math.PI - margin)
        {
            return direction;
        }

        var clamped = Math.Clamp(angle, margin, Math.PI - margin);
        if (!TryFlatten(direction, up, out var horizontal) && !TryFlatten(fallbackFront, up, out horizontal))
        {
            throw new ArgumentException("The fallback front must not be parallel to world up.", nameof(fallbackFront));
        }

        return CameraMath.Unit(up.X * Math.Cos(clamped) + horizontal.X * Math.Sin(clamped),
            up.Y * Math.Cos(clamped) + horizontal.Y * Math.Sin(clamped),
            up.Z * Math.Cos(clamped) + horizontal.Z * Math.Sin(clamped), nameof(forward));
    }

    /// <summary>Resolves the document-space box a camera frames when navigating to an element.</summary>
    /// <param name="instance">The element's placed instance.</param>
    /// <param name="unitScale">The document's motion unit scale.</param>
    /// <returns>
    ///     The axis-aligned box around the transformed corners of the instance's local bounds; without local bounds, a
    ///     cube of one eye height around its origin.
    /// </returns>
    /// <exception cref="ArgumentException">The instance is the uninitialized default value.</exception>
    /// <exception cref="ArgumentOutOfRangeException">The scale is not positive and finite.</exception>
    public static Bounds3 ResolveElementBounds(WorldSceneInstance instance, float unitScale)
    {
        if (!instance.IsInitialized)
        {
            throw new ArgumentException("The instance is uninitialized.", nameof(instance));
        }

        if (!float.IsFinite(unitScale) || unitScale <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(unitScale));
        }

        if (instance.LocalBounds is not { } local)
        {
            var origin = instance.Transform.Translation;
            var half = new Vector3(56 * unitScale);
            return new Bounds3(origin - half, origin + half);
        }

        var minimum = new Vector3(float.PositiveInfinity);
        var maximum = new Vector3(float.NegativeInfinity);
        for (var corner = 0; corner < 8; corner++)
        {
            var point = Vector3.Transform(new Vector3((corner & 1) == 0 ? local.Minimum.X : local.Maximum.X,
                (corner & 2) == 0 ? local.Minimum.Y : local.Maximum.Y,
                (corner & 4) == 0 ? local.Minimum.Z : local.Maximum.Z), instance.Transform);
            minimum = Vector3.Min(minimum, point);
            maximum = Vector3.Max(maximum, point);
        }

        return new Bounds3(minimum, maximum);
    }

    /// <summary>Projects a direction onto the plane perpendicular to world up and normalizes it.</summary>
    /// <param name="direction">The direction.</param>
    /// <param name="worldUp">The normalized world up.</param>
    /// <param name="flat">The unit projection on success.</param>
    /// <returns>False when the direction is (nearly) parallel to world up.</returns>
    private static bool TryFlatten(Vector3 direction, Vector3 worldUp, out Vector3 flat)
    {
        var along = CameraMath.Dot(direction, worldUp);
        var x = direction.X - along * worldUp.X;
        var y = direction.Y - along * worldUp.Y;
        var z = direction.Z - along * worldUp.Z;
        var length = Math.Sqrt(x * x + y * y + z * z);
        flat = length > 1e-6 ? new Vector3((float)(x / length), (float)(y / length), (float)(z / length)) : default;
        return length > 1e-6;
    }
}
