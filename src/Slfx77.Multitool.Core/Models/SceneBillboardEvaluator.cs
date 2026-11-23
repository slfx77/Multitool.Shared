// SPDX-License-Identifier: 0BSD

using System.Numerics;
using Slfx77.Multitool.Core.Presentation;

namespace Slfx77.Multitool.Core.Models;

/// <summary>Evaluates declared billboard facing using ideal normalized geometry in document coordinates.</summary>
/// <remarks>
///     This is not an engine Float32 oracle or a Blender constraint-parity certificate. The evaluator reads no raw
///     mode numbers or source-format constants. Callers supply the sampled pre-facing document transform, and compose
///     descendants with the returned transform. Camera and source orientation roundoff up to 0.00001 in normalized dot
///     products is admitted; larger shear and undefined axes fail explicitly. Source scale magnitudes are preserved, while
///     each facing rule determines whether the pre-facing orientation's handedness survives.
/// </remarks>
public static class SceneBillboardEvaluator
{
    private const double OrthogonalityTolerance = .00001;

    /// <summary>Faces one sampled node, applying its declared pivot, anchor and optional reflection.</summary>
    /// <param name="billboard">Established semantics; uninterpreted raw modes supply no inferred behavior.</param>
    /// <param name="preFacingTransform">Finite affine node-to-document transform before camera-facing presentation.</param>
    /// <param name="camera">Camera position and orthonormal directions in the same document coordinates and units.</param>
    /// <returns>
    ///     The actual row-vector document transform. Inside a declared unfaced ball the original matrix is returned
    ///     unchanged. Otherwise the local pivot maps to the sampled origin plus Anchor; zero pivot/anchor preserve
    ///     translation.
    /// </returns>
    /// <remarks>
    ///     A declared source scalar describes rest only. Direct callers must establish that the sampled path
    ///     leaves that scalar unchanged; this overload cannot recover it from the matrix. The presentation workspace
    ///     checks animation ancestry before admission. Nonpositive declared scalars remain unsupported even inside
    ///     the unfaced ball.
    /// </remarks>
    /// <exception cref="ArgumentNullException">The billboard or camera is null.</exception>
    /// <exception cref="NotSupportedException">
    ///     The declaration is unresolved, a required axis or aim is degenerate, the
    ///     transform is sheared/singular, a minimum arc is antiparallel, or the result cannot be stored finitely.
    /// </exception>
    public static Matrix4x4 Evaluate(SceneBillboard billboard, Matrix4x4 preFacingTransform, CameraPose camera)
    {
        ArgumentNullException.ThrowIfNull(billboard);
        ArgumentNullException.ThrowIfNull(camera);
        RequireSourceScale(billboard);
        if (!SceneAffineTransform.IsFiniteAffine(preFacingTransform))
        {
            throw new NotSupportedException("Billboard evaluation requires a finite affine pre-facing transform.");
        }

        var anchor = SceneBillboardVector.From(preFacingTransform.Translation)
            .Add(SceneBillboardVector.From(billboard.Anchor));
        var delta = SceneBillboardVector.From(camera.Position).Subtract(anchor);
        if (billboard.UnfacedDistanceSquared is { } radiusSquared && delta.LengthSquared < radiusSquared)
        {
            return preFacingTransform;
        }

        RequireSupported(billboard);
        var original = Orientation(preFacingTransform, out var scale);
        var front = billboard.Front is { } declaredFront
            ? SceneBillboardVector.From(declaredFront).Unit("front")
            : throw new NotSupportedException("Billboard front direction is unresolved.");
        var cameraFront = SceneBillboardVector.From(camera.Forward).Scale(-1).Unit("opposite camera forward");
        var aim = billboard.Aim switch
        {
            SceneBillboardAim.CameraPlane => cameraFront,
            SceneBillboardAim.CameraPosition => delta.Unit("camera-position aim"),
            _ => throw new NotSupportedException("Billboard aim is unresolved.")
        };
        var plane = billboard.Aim == SceneBillboardAim.CameraPlane;
        if (billboard.PlaneFallbackCosine is { } cosine && cameraFront.Dot(aim) >= cosine)
        {
            aim = cameraFront;
            plane = true;
        }

        var faced = Facing(billboard, original, front, aim, cameraFront, camera, plane);
        if (billboard.Reflection is { } reflection)
        {
            faced = faced.Reflect(SceneBillboardVector.From(reflection).Unit("reflection normal"));
        }

        return Assemble(faced, scale, SceneBillboardVector.From(billboard.Pivot), anchor);
    }

    /// <summary>Checks camera-independent interpretation before a viewer replaces a working preview.</summary>
    /// <param name="billboard">The exact source policy; provenance does not substitute for required fields.</param>
    /// <exception cref="NotSupportedException">The source lacks a required rule or perpendicular local frame.</exception>
    internal static void RequireSupported(SceneBillboard billboard)
    {
        RequireSourceScale(billboard);
        if (billboard.Aim is null || billboard.Rigid is null || billboard.Front is null)
        {
            throw new NotSupportedException(
                "Billboard aim, rotation policy or front is unresolved; establish each before presentation.");
        }

        if (billboard.LockedAxis is not null && billboard.LockedAxisFrame is null)
        {
            throw new NotSupportedException(
                "Billboard lock frame is unresolved; a sampled transform cannot establish its rest frame.");
        }

        if (billboard.LockedAxisFrame == SceneBillboardAxisFrame.Node || billboard.Rigid == false)
        {
            return;
        }

        var front = SceneBillboardVector.From(billboard.Front.Value).Unit("front");
        var up = Up(billboard);
        if (Math.Abs(front.Dot(up)) > OrthogonalityTolerance)
        {
            throw new NotSupportedException(
                "Billboard source front/up axes must be perpendicular to define a rigid facing frame.");
        }

        if (billboard.LockedAxisFrame == SceneBillboardAxisFrame.Document)
        {
            return;
        }

        if (billboard.Roll is null ||
            (billboard.Roll == SceneBillboardRoll.Camera && billboard.Aim != SceneBillboardAim.CameraPlane))
        {
            throw new NotSupportedException("Billboard roll is unresolved or requires a camera-plane aim.");
        }
    }

    /// <summary>Rejects declared nonpositive source scalars even when a matrix or near-camera branch would hide the gap.</summary>
    /// <param name="billboard">The exact declaration; no source scale is inferred when absent.</param>
    /// <exception cref="NotSupportedException">A nonpositive source scalar lacks qualified facing semantics.</exception>
    private static void RequireSourceScale(SceneBillboard billboard)
    {
        if (billboard.SourceScale is { RestWorldScale: <= 0 })
        {
            throw new NotSupportedException(
                "Billboard facing does not yet implement the separately declared nonpositive source world scale.");
        }
    }

    /// <summary>Rejects a singular or sheared sampled basis before calculating a world correction.</summary>
    /// <param name="matrix">The pre-facing node-to-document transform.</param>
    /// <exception cref="NotSupportedException">The transform is nonfinite, nonaffine, singular or sheared.</exception>
    internal static void RequireTransform(Matrix4x4 matrix)
    {
        if (!SceneAffineTransform.IsFiniteAffine(matrix))
        {
            throw new NotSupportedException("Billboard evaluation requires a finite affine pre-facing transform.");
        }

        _ = Orientation(matrix, out _);
    }

    /// <summary>Maps already-posed world geometry into the faced world without inverting small or large source scales.</summary>
    /// <param name="before">The finite orthogonal pre-facing world transform.</param>
    /// <param name="after">The faced world transform returned for the same source scale.</param>
    /// <returns>An orthogonal world correction, with translation, which may reverse handedness.</returns>
    /// <exception cref="NotSupportedException">The result is unrepresentable or changes metric lengths.</exception>
    internal static Matrix4x4 WorldCorrection(Matrix4x4 before, Matrix4x4 after)
    {
        var one = new SceneBillboardVector(1, 1, 1);
        var zero = new SceneBillboardVector(0, 0, 0);
        var source = Assemble(Orientation(before, out _), one, zero, zero);
        var target = Assemble(Orientation(after, out _), one, zero, zero);
        var result = Matrix4x4.Transpose(source) * target;
        result.Translation = after.Translation - Vector3.TransformNormal(before.Translation, result);
        SceneBillboardFacing.RequireOrthogonal(result);
        return result;
    }

    /// <summary>Separates positive axis lengths from an orthogonal orientation, retaining any reflection in that orientation.</summary>
    /// <param name="matrix">Validated finite affine input.</param>
    /// <param name="scale">Sampled local axis magnitudes.</param>
    /// <returns>The untranslated pre-facing orientation.</returns>
    /// <exception cref="NotSupportedException">A scale axis is zero or the normalized rows contain shear.</exception>
    private static SceneBillboardBasis Orientation(Matrix4x4 matrix, out SceneBillboardVector scale)
    {
        var x = new SceneBillboardVector(matrix.M11, matrix.M12, matrix.M13);
        var y = new SceneBillboardVector(matrix.M21, matrix.M22, matrix.M23);
        var z = new SceneBillboardVector(matrix.M31, matrix.M32, matrix.M33);
        scale = new SceneBillboardVector(Math.Sqrt(x.LengthSquared), Math.Sqrt(y.LengthSquared),
            Math.Sqrt(z.LengthSquared));
        x = x.Unit("sampled X axis");
        y = y.Unit("sampled Y axis");
        z = z.Unit("sampled Z axis");
        if (Math.Abs(x.Dot(y)) > OrthogonalityTolerance || Math.Abs(x.Dot(z)) > OrthogonalityTolerance ||
            Math.Abs(y.Dot(z)) > OrthogonalityTolerance)
        {
            throw new NotSupportedException("Billboard pre-facing transform contains shear.");
        }

        return new SceneBillboardBasis(x, y, z);
    }

    /// <summary>Resolves one declared rotation rule without applying scale, reflection or translation.</summary>
    /// <exception cref="NotSupportedException">Required roll, lock-frame or source directions are unresolved or degenerate.</exception>
    private static SceneBillboardBasis Facing(SceneBillboard billboard, SceneBillboardBasis original,
        SceneBillboardVector front, SceneBillboardVector aim, SceneBillboardVector cameraFront, CameraPose camera,
        bool plane)
    {
        if (billboard.LockedAxis is { } locked)
        {
            var axis = SceneBillboardVector.From(locked).Unit("locked axis");
            if (billboard.LockedAxisFrame == SceneBillboardAxisFrame.Node)
            {
                axis = original.Transform(axis).Unit("transformed locked axis");
                var from = original.Transform(front).ProjectPerpendicular(axis).Unit("locked front projection");
                var to = aim.ProjectPerpendicular(axis).Unit("locked aim projection");
                return original.Rotate(axis, axis.Dot(from.Cross(to)), Math.Clamp(from.Dot(to), -1, 1));
            }

            if (billboard.LockedAxisFrame == SceneBillboardAxisFrame.Document)
            {
                return MapAxes(front, Up(billboard), aim.ProjectPerpendicular(axis).Unit("locked aim projection"),
                    axis);
            }

            throw new NotSupportedException(
                "Billboard lock frame is unresolved; a sampled transform cannot establish its rest frame.");
        }

        if (billboard.Rigid == false)
        {
            return MinimumArc(original, original.Transform(front).Unit("sampled front"), aim);
        }

        if (billboard.Rigid != true)
        {
            throw new NotSupportedException("Billboard rotation policy is unresolved.");
        }

        var up = Up(billboard);
        return billboard.Roll switch
        {
            SceneBillboardRoll.NodeUp => MapAxes(front, up, aim, original.Transform(up)),
            SceneBillboardRoll.FixedUp => MapAxes(front, up, aim, up),
            SceneBillboardRoll.Camera when plane => MapAxes(front, up, cameraFront,
                SceneBillboardVector.From(camera.Up)),
            SceneBillboardRoll.CameraSwung => MinimumArc(MapAxes(front, up, cameraFront,
                SceneBillboardVector.From(camera.Up)), cameraFront, aim),
            _ => throw new NotSupportedException("Billboard roll is unresolved or requires a camera-plane aim.")
        };
    }

    /// <summary>Reads an established source roll reference without fabricating a document up direction.</summary>
    /// <exception cref="NotSupportedException">The declaration has no up direction.</exception>
    private static SceneBillboardVector Up(SceneBillboard billboard)
    {
        return billboard.Up is { } up
            ? SceneBillboardVector.From(up).Unit("up")
            : throw new NotSupportedException("Billboard up direction is unresolved.");
    }

    /// <summary>Maps perpendicular local front/up axes to a proper document frame, projecting the target up against the aim.</summary>
    /// <exception cref="NotSupportedException">Source axes are not perpendicular or the target up is parallel to the aim.</exception>
    private static SceneBillboardBasis MapAxes(SceneBillboardVector front, SceneBillboardVector up,
        SceneBillboardVector targetFront, SceneBillboardVector targetUp)
    {
        if (Math.Abs(front.Dot(up)) > OrthogonalityTolerance)
        {
            throw new NotSupportedException(
                "Billboard source front/up axes must be perpendicular to define a rigid facing frame.");
        }

        up = up.ProjectPerpendicular(front).Unit("source up projection");
        var right = up.Cross(front).Unit("source right");
        targetFront = targetFront.Unit("target front");
        targetUp = targetUp.ProjectPerpendicular(targetFront).Unit("target up projection");
        var target = new SceneBillboardBasis(targetUp.Cross(targetFront).Unit("target right"), targetUp, targetFront);
        return new SceneBillboardBasis(target.Transform(new SceneBillboardVector(right.X, up.X, front.X)),
            target.Transform(new SceneBillboardVector(right.Y, up.Y, front.Y)),
            target.Transform(new SceneBillboardVector(right.Z, up.Z, front.Z)));
    }

    /// <summary>Applies the unique shortest arc between unit directions; an antiparallel pair has no unique axis.</summary>
    /// <exception cref="NotSupportedException">The directions are antiparallel.</exception>
    private static SceneBillboardBasis MinimumArc(SceneBillboardBasis basis, SceneBillboardVector from,
        SceneBillboardVector to)
    {
        var cross = from.Cross(to);
        var sine = Math.Sqrt(cross.LengthSquared);
        var cosine = Math.Clamp(from.Dot(to), -1, 1);
        if (sine == 0)
        {
            if (cosine > 0)
            {
                return basis;
            }

            throw new NotSupportedException(
                "Billboard minimum-arc aim is antiparallel; no unique rotation axis is declared.");
        }

        var length = Math.Sqrt(sine * sine + cosine * cosine);
        return basis.Rotate(cross.Scale(1 / sine), sine / length, cosine / length);
    }

    /// <summary>Restores axis scale and places the declared local pivot at the facing anchor.</summary>
    /// <exception cref="NotSupportedException">The resulting transform overflows Float32 or loses a complete scale axis.</exception>
    private static Matrix4x4 Assemble(SceneBillboardBasis basis, SceneBillboardVector scale,
        SceneBillboardVector pivot, SceneBillboardVector anchor)
    {
        var scaled = new SceneBillboardBasis(basis.X.Scale(scale.X), basis.Y.Scale(scale.Y), basis.Z.Scale(scale.Z));
        var translation = anchor.Subtract(scaled.Transform(pivot));
        var result = new Matrix4x4(
            Scalar(scaled.X.X), Scalar(scaled.X.Y), Scalar(scaled.X.Z), 0,
            Scalar(scaled.Y.X), Scalar(scaled.Y.Y), Scalar(scaled.Y.Z), 0,
            Scalar(scaled.Z.X), Scalar(scaled.Z.Y), Scalar(scaled.Z.Z), 0,
            Scalar(translation.X), Scalar(translation.Y), Scalar(translation.Z), 1);
        if ((result.M11 == 0 && result.M12 == 0 && result.M13 == 0) ||
            (result.M21 == 0 && result.M22 == 0 && result.M23 == 0) ||
            (result.M31 == 0 && result.M32 == 0 && result.M33 == 0))
        {
            throw new NotSupportedException("Billboard output loses a scale axis in Float32 storage.");
        }

        return result;
    }

    /// <summary>Rounds one output component and refuses nonfinite storage.</summary>
    /// <exception cref="NotSupportedException">The component exceeds finite Float32 storage.</exception>
    private static float Scalar(double value)
    {
        var result = (float)value;
        return float.IsFinite(result)
            ? result
            : throw new NotSupportedException("Billboard output exceeds finite Float32 storage.");
    }
}
