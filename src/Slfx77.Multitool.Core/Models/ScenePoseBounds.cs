using System.Numerics;
using Slfx77.Multitool.Core.Presentation;

namespace Slfx77.Multitool.Core.Models;

/// <summary>Measures the indexed geometry of an already sampled scene without evaluating animation again.</summary>
public static class ScenePoseBounds
{
    /// <summary>Measures world positions after the existing rigid, morph and skin evaluation.</summary>
    /// <param name="pose">Borrowed complete pose; its caller must serialize measurement with evaluation.</param>
    /// <param name="cancellationToken">Cancellation checked between instances and within large index streams.</param>
    /// <returns>Owned finite bounds, or null when the selected scene has no indexed geometry.</returns>
    /// <exception cref="ArgumentNullException">The pose is null.</exception>
    /// <exception cref="InvalidOperationException">The workspace has no complete pose.</exception>
    /// <exception cref="OperationCanceledException">Measurement is canceled; no partial bounds are returned.</exception>
    /// <remarks>
    ///     Includes every selected scene instance, independent of camera, alpha and back-face culling.
    ///     Unreferenced vertices do not affect framing. Time is O(instances + indices), auxiliary space O(1).
    ///     The result owns no source buffers and remains valid after the next sample.
    /// </remarks>
    public static Bounds3? Measure(ScenePoseWorkspace pose, CancellationToken cancellationToken = default)
    {
        return Measure(pose, null, cancellationToken);
    }

    /// <summary>Measures indexed world geometry admitted by an explicit presentation-only source-node policy.</summary>
    /// <param name="pose">Borrowed complete pose; serialize it with sampling and retirement.</param>
    /// <param name="includeNode">Optional source-node admission evaluated per instance; null includes all geometry.</param>
    /// <param name="cancellationToken">Cancellation checked per instance and within index streams.</param>
    /// <returns>Finite bounds or null when no admitted indexed geometry remains.</returns>
    /// <remarks>Callback failures propagate. Ordinary export behavior uses the overload with no predicate.</remarks>
    public static Bounds3? Measure(ScenePoseWorkspace pose, Func<int, bool>? includeNode,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(pose);
        cancellationToken.ThrowIfCancellationRequested();
        if (!pose.HasPose)
        {
            throw new InvalidOperationException("Bounds require a complete scene pose.");
        }

        var minimum = new Vector3(float.PositiveInfinity);
        var maximum = new Vector3(float.NegativeInfinity);
        var found = false;
        for (var instanceIndex = 0; instanceIndex < pose.Instances.Count; instanceIndex++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var instance = pose.Instances[instanceIndex];
            if (includeNode is not null && !includeNode(instance.NodeIndex))
            {
                continue;
            }

            var indices = pose.Document.Meshes[instance.MeshIndex].Primitives[instance.PrimitiveIndex].Indices;
            var positions = pose.GetWorldPositions(instanceIndex).Span;
            for (var index = 0; index < indices.Count; index++)
            {
                if ((index & 4095) == 0)
                {
                    cancellationToken.ThrowIfCancellationRequested();
                }

                var position = positions[indices[index]];
                minimum = Vector3.Min(minimum, position);
                maximum = Vector3.Max(maximum, position);
                found = true;
            }
        }

        cancellationToken.ThrowIfCancellationRequested();
        return found ? new Bounds3(minimum, maximum) : null;
    }
}
