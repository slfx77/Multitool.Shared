using System.Numerics;
using Slfx77.Multitool.Core.Inspection;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Presentation;

namespace Slfx77.Multitool.WinUI.Direct3D12.Scenes;

/// <summary>Reduces raster queries with conservative placed bounds, never treating those bounds as a selectable hit.</summary>
internal static class SceneInspectionCandidates
{
    /// <summary>
    ///     Retains visible node identities whose projected bounds may cover the clicked pixel, including antialiased
    ///     edges.
    /// </summary>
    /// <param name="provider">The already bounded source/placement mapping.</param>
    /// <param name="pose">The complete borrowed pose, serialized with sampling and source retirement.</param>
    /// <param name="presentation">The current billboard/flipbook corrections used for the same camera.</param>
    /// <param name="camera">Actual acknowledged camera.</param>
    /// <param name="location">Original physical viewport and selected pixel.</param>
    /// <param name="cancellationToken">Cancellation per node and during existing bounded geometry measurement.</param>
    /// <returns>Privately owned candidates in original occurrence order, without copying vertex or image payloads.</returns>
    /// <remarks>
    ///     Time is O(nodes log instances + indexed vertices); scratch/result space is O(admitted nodes).
    ///     Boxes crossing the eye plane are conservatively retained. The GPU remains authoritative for coverage,
    ///     clipping, material sidedness and alpha; no bounds fallback is generated.
    /// </remarks>
    internal static IReadOnlyList<SceneInspectionCandidate> Create(SceneTriangleInspectionProvider provider,
        ScenePoseWorkspace pose, ScenePresentationWorkspace? presentation, CameraFrame camera,
        SceneInspectionLocation location, CancellationToken cancellationToken)
    {
        if (!ReferenceEquals(provider.Document, pose.Document) || provider.SceneIndex != pose.SceneIndex ||
            !pose.HasPose)
        {
            throw new ArgumentException("Raster candidates require the current provider's complete pose.",
                nameof(pose));
        }

        var candidates = new List<SceneInspectionCandidate>();
        var origin = camera.CreateRay(location.Center).Origin;
        var nextInstance = 0;
        for (var target = 0; target < provider.NodeIndices.Count; target++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var node = provider.NodeIndices[target];
            var first = nextInstance;
            while (nextInstance < pose.Instances.Count && pose.Instances[nextInstance].NodeIndex == node)
            {
                nextInstance++;
            }

            if (first == nextInstance)
            {
                throw new InvalidOperationException("Raster candidate layout differs from its source mapping.");
            }

            if (!SceneSelectionGeometry.TryGetBounds(pose, node, presentation, out var bounds, cancellationToken) ||
                !MayCover(bounds, camera, location))
            {
                continue;
            }

            candidates.Add(new SceneInspectionCandidate(target, node, first, nextInstance - first,
                bounds.ContainsWorldPoint(origin)));
        }

        cancellationToken.ThrowIfCancellationRequested();
        if (nextInstance != pose.Instances.Count)
        {
            throw new InvalidOperationException("Raster candidates omitted an original instance.");
        }

        return candidates.AsReadOnly();
    }

    /// <summary>
    ///     Projects eight exact placed corners with conservative retention across the eye plane and two-pixel edge
    ///     padding.
    /// </summary>
    /// <param name="bounds">Current placed geometry bounds; singular placements already use actual world bounds.</param>
    /// <param name="camera">Actual projection without a synthetic zoom.</param>
    /// <param name="location">Device-pixel center and original viewport dimensions.</param>
    /// <returns>False only when the positive-W projection proves the pixel lies outside the padded box.</returns>
    private static bool MayCover(SceneSelectionBounds bounds, CameraFrame camera, SceneInspectionLocation location)
    {
        var minimum = new Vector2(float.PositiveInfinity);
        var maximum = new Vector2(float.NegativeInfinity);
        var transform = bounds.Transform * camera.ViewProjection;
        for (var corner = 0; corner < 8; corner++)
        {
            var point = new Vector3((corner & 1) == 0 ? bounds.Bounds.Minimum.X : bounds.Bounds.Maximum.X,
                (corner & 2) == 0 ? bounds.Bounds.Minimum.Y : bounds.Bounds.Maximum.Y,
                (corner & 4) == 0 ? bounds.Bounds.Minimum.Z : bounds.Bounds.Maximum.Z);
            var clip = Vector4.Transform(new Vector4(point, 1), transform);
            // Retain uncertain projections; no invisible geometry is promoted to hit evidence.
            if (!float.IsFinite(clip.W) || clip.W <= 0)
            {
                return true;
            }

            var screen = new Vector2(clip.X / clip.W, clip.Y / clip.W);
            if (!float.IsFinite(screen.X) || !float.IsFinite(screen.Y))
            {
                return true;
            }

            minimum = Vector2.Min(minimum, screen);
            maximum = Vector2.Max(maximum, screen);
        }

        var center = location.Center;
        var x = 2 * center.X - 1;
        var y = 1 - 2 * center.Y;
        var padX = 4f / location.Width;
        var padY = 4f / location.Height;
        return x >= minimum.X - padX && x <= maximum.X + padX &&
               y >= minimum.Y - padY && y <= maximum.Y + padY;
    }
}
