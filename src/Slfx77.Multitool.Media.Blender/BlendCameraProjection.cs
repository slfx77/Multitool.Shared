// SPDX-License-Identifier: 0BSD

using System.Numerics;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Models.Export;
using Slfx77.Multitool.Media.Blender.Package;

namespace Slfx77.Multitool.Media.Blender;

/// <summary>Qualifies native camera carriers while retaining every original projection independently.</summary>
internal static class BlendCameraProjection
{
    // These are deliberately conservative importer carrier limits, not a claim about every Blender version.
    private const double MinimumDistance = 1e-6;
    private const double MaximumDistance = 1e30;

    /// <summary>Creates the native carrier or returns null with a concrete declaration-only reason.</summary>
    /// <param name="camera">A structurally validated source camera.</param>
    /// <param name="rootScale">The output meters-per-source-unit conversion.</param>
    /// <param name="unsupported">The failed carrier condition, empty for a supported recipe.</param>
    /// <returns>Native parameters whose intentional limits are classified separately from source metadata.</returns>
    internal static BlenderPackageNativeCameraManifest? Create(SceneCamera camera, double rootScale,
        out string unsupported)
    {
        unsupported = "";
        var perspective = camera.Perspective;
        var orthographic = camera.Orthographic;
        double? lens = null, orthographicScale = null;
        if (perspective is not null)
        {
            lens = 12 / Math.Tan(perspective.VerticalFieldOfViewRadians / 2);
            if (perspective.VerticalFieldOfViewRadians >= Math.PI || !double.IsFinite(lens.Value) || lens < 1 ||
                lens > 5000)
            {
                unsupported =
                    "The source angle cannot use this importer's 24 mm vertical sensor with focal length in [1, 5000] mm. Its full angle is retained; no substitute lens or finite image-error bound is claimed.";
            }
        }
        else if (orthographic is not null)
        {
            orthographicScale = 2 * orthographic.YMagnitude * rootScale;
            if (orthographic.XMagnitude < 0 || orthographic.YMagnitude < 0)
            {
                unsupported =
                    "The signed orthographic magnitudes require a reflected projection that this native camera carrier does not implement. Both signed extents are retained; no finite image-error bound is claimed.";
            }
            else if (!double.IsFinite(orthographicScale.Value) || orthographicScale < MinimumDistance ||
                     orthographicScale > MaximumDistance)
            {
                unsupported =
                    "The full vertical orthographic extent is outside this importer's [1e-6, 1e30] meter carrier. The exact source extents are retained; no finite image-error bound is claimed.";
            }
        }

        if (unsupported.Length != 0)
        {
            return null;
        }

        var near = (perspective?.NearPlane ?? orthographic!.NearPlane) * rootScale;
        var far = (perspective is not null ? perspective.FarPlane : orthographic!.FarPlane) * rootScale;
        if (!double.IsFinite(near) || (far is { } finiteFar && !double.IsFinite(finiteFar)))
        {
            unsupported =
                "The source clipping distances overflow after unit conversion; exact source distances remain metadata and no finite output-distance bound exists.";
            return null;
        }

        var nativeNear = Math.Clamp(near, MinimumDistance, MaximumDistance);
        var nativeFar = Math.Clamp(far ?? MaximumDistance, MinimumDistance, MaximumDistance);
        if ((float)nativeFar <= (float)nativeNear)
        {
            unsupported =
                "The clip interval collapses in the finite Float32 native carrier; the exact source interval is retained without claiming a usable replacement camera.";
            return null;
        }

        var aspect = perspective is not null
            ? perspective.AspectRatio
            : orthographic!.XMagnitude / orthographic.YMagnitude;
        if (aspect is { } ratio && (!double.IsFinite(ratio) || ratio <= 0))
        {
            unsupported =
                "The orthographic width/height ratio is not representable as a finite positive native scalar; exact source extents remain metadata.";
            return null;
        }

        return new BlenderPackageNativeCameraManifest(perspective is null ? "ORTHO" : "PERSP", lens, orthographicScale,
            nativeNear, nativeFar, aspect);
    }

    /// <summary>Classifies declarations, native lenses, clipping limitations and scene-global aspect separately.</summary>
    /// <param name="document">The document with stable source camera indices.</param>
    /// <param name="rootScale">The same unit conversion used by the package root.</param>
    /// <param name="rows">Receives concrete per-camera fidelity rows.</param>
    /// <param name="cancellationToken">Cancels between camera declarations.</param>
    internal static void AddRows(ModelDocument document, double rootScale, List<ModelFidelityRow> rows,
        CancellationToken cancellationToken)
    {
        if (document.Cameras.Count == 0)
        {
            return;
        }

        for (var index = 0; index < document.Cameras.Count; index++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var camera = document.Cameras[index];
            var target = new SceneElementRef(SceneElementKind.Camera, index);
            rows.Add(new ModelFidelityRow(target, "declaration", ModelFidelityOutcome.Metadata, "camera-declaration",
                "The original camera index, name, lens doubles, nullable far/aspect, camera extras and lens extras remain exact package and mt_camera metadata, including unused declarations. Node camera indices retain instancing identity."));
            var native = Create(camera, rootScale, out var unsupported);
            if (native is null)
            {
                rows.Add(new ModelFidelityRow(target, "projection", ModelFidelityOutcome.Degraded,
                    "camera-projection-unsupported", unsupported));
                continue;
            }

            rows.Add(new ModelFidelityRow(target, "projection", ModelFidelityOutcome.Converted,
                "camera-native-projection",
                "A native camera data block is instanced below each original node controller, looking along local -Z with +Y up. Perspective uses a 24 mm vertical sensor and lens 12/tan(yfov/2); orthographic scale is the full vertical source extent in output meters. Native scalar storage is checked against the actual Blender RNA carrier with relative error at most 2^-22; clamping outside that bound fails conversion rather than changing the projection silently."));
            if (native.AspectRatio is not null)
            {
                rows.Add(new ModelFidelityRow(target, "aspect", ModelFidelityOutcome.Degraded, "camera-render-aspect",
                    FormattableString.Invariant(
                        $"The authored width/height ratio {native.AspectRatio:R} is retained in mt_camera_aspect_ratio. Blender render aspect is scene-global, so selecting this camera also requires applying that ratio to render dimensions/pixel aspect. The importer does not invent a source active camera or alter other cameras; until the ratio is applied no finite image-space error bound is claimed.")));
            }

            var sourceNear = (camera.Perspective?.NearPlane ?? camera.Orthographic!.NearPlane) * rootScale;
            var sourceFar =
                (camera.Perspective is { } perspective ? perspective.FarPlane : camera.Orthographic!.FarPlane) *
                rootScale;
            if (sourceFar is null)
            {
                rows.Add(new ModelFidelityRow(target, "farClip", ModelFidelityOutcome.Degraded, "camera-infinite-far",
                    "The source infinite far plane remains explicit metadata; Blender's native camera clips at 1e30 output meters. Geometry beyond that distance may disappear and there is no finite scene-visibility error bound."));
            }
            else if (sourceFar != native.FarPlane)
            {
                AddClipRow(target, "farClip", sourceFar.Value, native.FarPlane, rows);
            }

            if (sourceNear != native.NearPlane)
            {
                AddClipRow(target, "nearClip", sourceNear, native.NearPlane, rows);
            }
        }

        AddTransformQualifications(document, rows, cancellationToken);
    }

    /// <summary>Separates exact transform retention from uncertified camera-ray behavior under nonrigid ancestry.</summary>
    private static void AddTransformQualifications(ModelDocument document, List<ModelFidelityRow> rows,
        CancellationToken cancellationToken)
    {
        var parents = Enumerable.Repeat(-1, document.Nodes.Count).ToArray();
        var uncertain = new bool[document.Nodes.Count];
        for (var index = 0; index < document.Nodes.Count; index++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            uncertain[index] = !Rigid(document.Nodes[index].LocalTransform);
            foreach (var child in document.Nodes[index].Children)
            {
                parents[child] = index;
            }
        }

        foreach (var animation in document.Animations)
        {
            cancellationToken.ThrowIfCancellationRequested();
            foreach (var track in animation.TransformTracks)
            {
                if (track.Property == SceneTransformProperty.Scale)
                {
                    uncertain[track.NodeIndex] = true;
                }
            }

            foreach (var track in animation.MatrixTracks)
            {
                uncertain[track.NodeIndex] = true;
            }

            foreach (var basis in animation.TransformBases)
            {
                if (!Rigid(basis.PostTransform))
                {
                    uncertain[basis.NodeIndex] = true;
                }
            }
        }

        for (var index = 0; index < document.Nodes.Count; index++)
        {
            if (document.Nodes[index].CameraIndex is null)
            {
                continue;
            }

            for (var ancestor = index; ancestor >= 0; ancestor = parents[ancestor])
            {
                cancellationToken.ThrowIfCancellationRequested();
                if (!uncertain[ancestor])
                {
                    continue;
                }

                rows.Add(new ModelFidelityRow(new SceneElementRef(SceneElementKind.Node, index), "camera/transform",
                    ModelFidelityOutcome.Degraded,
                    "camera-nonrigid-transform",
                    "The camera instance retains its exact node hierarchy and animation, including source scale, reflection and shear metadata. Native camera-ray behavior under its nonrigid rest ancestry or scale/matrix animation has not been certified; no finite image-space error bound is claimed."));
                break;
            }
        }
    }

    /// <summary>Recognizes proper rigid rest bases within Float32 matrix storage precision, excluding scale and reflection.</summary>
    private static bool Rigid(Matrix4x4 matrix)
    {
        var x = new Vector3(matrix.M11, matrix.M12, matrix.M13);
        var y = new Vector3(matrix.M21, matrix.M22, matrix.M23);
        var z = new Vector3(matrix.M31, matrix.M32, matrix.M33);
        return Math.Abs(x.LengthSquared() - 1) <= 1e-6 && Math.Abs(y.LengthSquared() - 1) <= 1e-6 &&
               Math.Abs(z.LengthSquared() - 1) <= 1e-6 && Math.Abs(Vector3.Dot(x, y)) <= 1e-6 &&
               Math.Abs(Vector3.Dot(x, z)) <= 1e-6 && Math.Abs(Vector3.Dot(y, z)) <= 1e-6 &&
               Vector3.Dot(Vector3.Cross(x, y), z) > 0;
    }

    /// <summary>Reports the exact intentional clip-plane displacement separately from native Float32 storage.</summary>
    private static void AddClipRow(SceneElementRef target, string feature, double source, double output,
        List<ModelFidelityRow> rows)
    {
        var difference = Math.Abs(output - source);
        rows.Add(new ModelFidelityRow(target, feature, ModelFidelityOutcome.Degraded, "camera-finite-clip-limit",
            FormattableString.Invariant(
                $"The source clip plane at {source:R} output meters uses {output:R} meters in this importer's finite carrier. Visibility may differ in the depth interval between those planes; the intentional plane displacement is {difference:R} meters, before the separately checked native Float32 storage error."),
            new ModelFidelityBounds("intentional camera clip-plane displacement", "meters", difference, difference)));
    }
}
