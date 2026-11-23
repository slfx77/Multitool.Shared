// SPDX-License-Identifier: 0BSD

using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Models.Export;

namespace Slfx77.Multitool.Media.Models;

/// <summary>Converts camera distance units explicitly while retaining indexed lenses and placement bindings.</summary>
internal static class ModelGltfCameras
{
    /// <summary>Accounts for lens storage and rejects unit conversions that overflow, underflow or collapse clip planes.</summary>
    /// <param name="source">The validated camera table in source units.</param>
    /// <param name="factor">The actual stored coordinate-parent scale, or null when coordinate admission already failed.</param>
    /// <param name="limitations">Receives unsupported camera conversion descriptions.</param>
    /// <param name="token">Cancels between camera definitions and placements.</param>
    /// <returns>Original-camera-indexed lens evidence and original-node-indexed binding evidence.</returns>
    internal static IEnumerable<ModelFidelityRow> Plan(ModelDocument source, float? factor,
        List<string> limitations, CancellationToken token)
    {
        for (var index = 0; index < source.Cameras.Count; index++)
        {
            token.ThrowIfCancellationRequested();
            var camera = source.Cameras[index];
            var converted = factor is { } scale ? Scale(camera, scale) : null;
            if (converted is null)
            {
                const string description =
                    "Camera distances have no finite, nondegenerate representation after the requested coordinate conversion.";
                limitations.Add(description);
                yield return new ModelFidelityRow(new SceneElementRef(SceneElementKind.Camera, index), "camera/lens",
                    ModelFidelityOutcome.Degraded,
                    "camera.scaled-lens-unrepresentable", description);
                continue;
            }

            var identity = factor == 1;
            yield return new ModelFidelityRow(new SceneElementRef(SceneElementKind.Camera, index), "camera/lens",
                identity ? ModelFidelityOutcome.Exact : ModelFidelityOutcome.Converted,
                identity ? "camera.lens-retained" : "camera.distance-units-converted",
                "Camera order, names, projection kind, nullable perspective aspect/far fields and camera/lens extras are retained. " +
                "Clip distances and orthographic magnitudes use the actual stored coordinate factor once; node instance scale does not alter the lens. " +
                "Field of view and aspect are unchanged. Coordinate fidelity separately records unit-factor rounding.",
                identity
                    ? null
                    : new ModelFidelityBounds("binary64 rounding of scaled camera distances",
                        "output-coordinate units", MaximumUlp(converted)));
        }

        for (var index = 0; index < source.Nodes.Count; index++)
        {
            token.ThrowIfCancellationRequested();
            if (source.Nodes[index].CameraIndex is null)
            {
                continue;
            }

            yield return new ModelFidelityRow(new SceneElementRef(SceneElementKind.Node, index), "camera/binding",
                ModelFidelityOutcome.Exact,
                "camera.indexed-placement-retained",
                "The original camera index and camera-placement extras remain on this node. Its authored transform and ancestry use the existing transform and coordinate conversion paths.");
        }
    }

    /// <summary>Scales the camera table once without interpreting instance scales or changing reusable camera identities.</summary>
    /// <param name="source">The validated source camera table.</param>
    /// <param name="factor">The positive finite coordinate-parent factor admitted by the writer.</param>
    /// <param name="token">Cancels between definitions.</param>
    /// <returns>The source-ordered camera table expressed in output-coordinate units.</returns>
    /// <exception cref="InvalidDataException">A scaled lens would overflow, underflow or collapse its clip interval.</exception>
    internal static IEnumerable<SceneCamera> Convert(ModelDocument source, float factor, CancellationToken token)
    {
        foreach (var camera in source.Cameras)
        {
            token.ThrowIfCancellationRequested();
            yield return Scale(camera, factor) ??
                         throw new InvalidDataException("The scaled camera lens is not representable.");
        }
    }

    /// <summary>Changes only spatial lens quantities and rejects any resulting invalid numeric domain.</summary>
    /// <param name="camera">One validated authored lens and its metadata.</param>
    /// <param name="factor">The exact stored geometry scale.</param>
    /// <returns>The converted camera, or null when finite output cannot preserve a valid projection.</returns>
    private static SceneCamera? Scale(SceneCamera camera, float factor)
    {
        if (factor == 1)
        {
            return camera;
        }

        if (camera.Perspective is { } perspective)
        {
            var near = perspective.NearPlane * factor;
            var far = perspective.FarPlane * factor;
            if (!double.IsFinite(near) || near <= 0 ||
                (far is { } end && (!double.IsFinite(end) || end <= near)))
            {
                return null;
            }

            return new SceneCamera(camera.Name, new ScenePerspectiveCamera(perspective.VerticalFieldOfViewRadians, near,
                far,
                perspective.AspectRatio, perspective.ExtrasJson), extrasJson: camera.ExtrasJson);
        }

        var orthographic = camera.Orthographic!;
        var x = orthographic.XMagnitude * factor;
        var y = orthographic.YMagnitude * factor;
        var start = orthographic.NearPlane * factor;
        var finish = orthographic.FarPlane * factor;
        if (!double.IsFinite(x) || x == 0 || !double.IsFinite(y) || y == 0 ||
            !double.IsFinite(start) || start < 0 || (orthographic.NearPlane != 0 && start == 0) ||
            !double.IsFinite(finish) || finish <= start)
        {
            return null;
        }

        return new SceneCamera(camera.Name,
            orthographic: new SceneOrthographicCamera(x, y, start, finish, orthographic.ExtrasJson),
            extrasJson: camera.ExtrasJson);
    }

    /// <summary>Bounds each multiplication's binary64 rounding by one adjacent representable spacing.</summary>
    /// <param name="camera">The admitted scaled lens.</param>
    /// <returns>A finite nonnegative absolute distance bound; no empirical error measurement is claimed.</returns>
    private static double MaximumUlp(SceneCamera camera)
    {
        if (camera.Perspective is { } perspective)
        {
            return Math.Max(Ulp(perspective.NearPlane), perspective.FarPlane is { } far ? Ulp(far) : 0);
        }

        var orthographic = camera.Orthographic!;
        return Math.Max(Math.Max(Ulp(orthographic.XMagnitude), Ulp(orthographic.YMagnitude)),
            Math.Max(Ulp(orthographic.NearPlane), Ulp(orthographic.FarPlane)));
    }

    /// <summary>Computes an outward binary64 spacing, using the finite neighbor at the numeric limit.</summary>
    /// <param name="value">One finite scaled distance.</param>
    /// <returns>A conservative single-operation rounding bound, with zero for an exact zero input.</returns>
    private static double Ulp(double value)
    {
        if (value == 0)
        {
            return 0;
        }

        value = Math.Abs(value);
        var next = Math.BitIncrement(value);
        return double.IsFinite(next) ? next - value : value - Math.BitDecrement(value);
    }
}
