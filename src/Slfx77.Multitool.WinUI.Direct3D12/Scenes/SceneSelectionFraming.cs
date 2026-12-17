using System.Numerics;
using Slfx77.Multitool.Core.Inspection;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Presentation;

namespace Slfx77.Multitool.WinUI.Direct3D12.Scenes;

/// <summary>Fits one exact visible placement through the existing geometry and camera policies.</summary>
/// <remarks>Borrowed workspaces must remain serialized by their caller. No pose, selection or source owner is created.</remarks>
internal static class SceneSelectionFraming
{
    /// <summary>Measures current selected geometry and fits its finite world envelope without changing the source pose.</summary>
    /// <param name="pose">The coherent current source pose.</param>
    /// <param name="nodeIndex">Original selected node, independent of mesh identity or label.</param>
    /// <param name="presentation">Current correction and visibility workspace when the scene requires one.</param>
    /// <param name="camera">The retained free camera whose direction, projection and limits remain authoritative.</param>
    /// <param name="aspectRatio">Actual active surface width divided by height.</param>
    /// <param name="cancellationToken">Cancellation checked throughout geometry work and before returning the candidate.</param>
    /// <returns>An immutable fitted candidate; the caller retains publication authority.</returns>
    /// <exception cref="InvalidOperationException">The selected node is hidden, sky, lacks geometry or has stale presentation.</exception>
    /// <exception cref="OperationCanceledException">The caller cancels the measurement.</exception>
    /// <remarks>Work follows the existing indexed selected-node scan plus 24 fixed edge vertices; scratch storage is constant.</remarks>
    internal static CameraNavigationState Frame(ScenePoseWorkspace pose, int nodeIndex,
        ScenePresentationWorkspace? presentation, CameraNavigationState camera, float aspectRatio,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(camera);
        cancellationToken.ThrowIfCancellationRequested();
        if (!SceneSelectionGeometry.TryGetBounds(pose, nodeIndex, presentation, out var selected,
                cancellationToken))
        {
            throw new InvalidOperationException("The selected placement has no visible geometry to frame.");
        }

        Span<Vector3> edges = stackalloc Vector3[SceneSelectionGeometry.EdgeVertexCount];
        SceneSelectionGeometry.WriteEdges(selected, edges);
        var minimum = edges[0];
        var maximum = edges[0];
        foreach (var point in edges)
        {
            minimum = Vector3.Min(minimum, point);
            maximum = Vector3.Max(maximum, point);
        }

        var candidate = CameraViewCommands.Frame(camera, new Bounds3(minimum, maximum), aspectRatio,
            camera.Limits.MinimumDistance);
        cancellationToken.ThrowIfCancellationRequested();
        return candidate;
    }
}
