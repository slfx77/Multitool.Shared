using System.Diagnostics.CodeAnalysis;
using System.Numerics;
using Slfx77.Multitool.Core.Models;

namespace Slfx77.Multitool.Core.Inspection;

/// <summary>
///     Measures exact selected-node geometry and expands the Bethesda twelve-edge selection box without a rendering
///     owner.
/// </summary>
public static class SceneSelectionGeometry
{
    /// <summary>The exact number of line-list vertices required for twelve box edges.</summary>
    public const int EdgeVertexCount = 24;

    /// <summary>Bethesda box topology, indexing corners by x | y&lt;&lt;1 | z&lt;&lt;2 minimum/maximum bits.</summary>
    private static ReadOnlySpan<int> BoxEdges =>
        [0, 1, 1, 3, 3, 2, 2, 0, 4, 5, 5, 7, 7, 6, 6, 4, 0, 4, 1, 5, 3, 7, 2, 6];

    /// <summary>Measures every indexed primitive using current deformation, presented joints and the mesh's camera correction.</summary>
    /// <param name="pose">Borrowed complete pose; the caller serializes sampling and retirement with this read.</param>
    /// <param name="nodeIndex">Exact source node, independent of its label or reusable mesh identity.</param>
    /// <param name="presentation">
    ///     Optional exact current presentation; required for billboard/flipbook ancestry or
    ///     camera-affected joints.
    /// </param>
    /// <param name="bounds">Owned bounds and placement on success; otherwise null.</param>
    /// <param name="cancellationToken">
    ///     Cancellation checked per instance, every 256 referenced vertices and before
    ///     publication.
    /// </param>
    /// <returns>False for sky, inactive frames, unselected nodes or nodes without indexed geometry.</returns>
    /// <exception cref="ArgumentNullException">The pose is null.</exception>
    /// <exception cref="ArgumentOutOfRangeException">The original node index is invalid.</exception>
    /// <exception cref="InvalidOperationException">
    ///     The pose/presentation is absent, stale, mismatched or required but not
    ///     supplied.
    /// </exception>
    /// <exception cref="ArithmeticException">Source or corrected coordinates are nonfinite.</exception>
    /// <exception cref="OperationCanceledException">The read was canceled; no bounds are returned.</exception>
    /// <remarks>
    ///     Time is O(log instances + selected indices + ancestry), with constant numeric scratch space.
    ///     The oriented path maps posed world points through the sampled node inverse, then reapplies node
    ///     placement and presentation to the box. A singular or unrepresentable basis uses actual corrected
    ///     world bounds, without fabricated extent. Local versions do not replace source leases or native frame
    ///     acknowledgement.
    /// </remarks>
    public static bool TryGetBounds(ScenePoseWorkspace pose, int nodeIndex, ScenePresentationWorkspace? presentation,
        [NotNullWhen(true)] out SceneSelectionBounds? bounds, CancellationToken cancellationToken = default)
    {
        bounds = null;
        ArgumentNullException.ThrowIfNull(pose);
        if ((uint)nodeIndex >= (uint)pose.Document.Nodes.Count)
        {
            throw new ArgumentOutOfRangeException(nameof(nodeIndex));
        }

        cancellationToken.ThrowIfCancellationRequested();
        var poseVersion = pose.Version;
        var presentationVersion = presentation?.Version ?? 0;
        RequireCurrent(pose, poseVersion, presentation, presentationVersion);
        var firstInstance = FindFirstInstance(pose, nodeIndex, cancellationToken);
        if (firstInstance < 0)
        {
            return false;
        }

        if (presentation is not null)
        {
            if (presentation.IsSky(nodeIndex) || !presentation.IsVisible(nodeIndex))
            {
                return false;
            }
        }
        else if (IsSkyWithoutPresentation(pose, nodeIndex, cancellationToken))
        {
            return false;
        }

        var correction = presentation?.GetWorldCorrection(nodeIndex) ?? Matrix4x4.Identity;
        var accumulated = new SceneSelectionBoundsAccumulator(pose.WorldMatrices.Span[nodeIndex], correction);
        for (var instanceIndex = firstInstance; instanceIndex < pose.Instances.Count; instanceIndex++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var instance = pose.Instances[instanceIndex];
            if (instance.NodeIndex != nodeIndex)
            {
                break;
            }

            var indices = pose.Document.Meshes[instance.MeshIndex].Primitives[instance.PrimitiveIndex].Indices;
            var positions = (presentation?.GetWorldPositions(instanceIndex) ?? pose.GetWorldPositions(instanceIndex))
                .Span;
            for (var index = 0; index < indices.Count; index++)
            {
                if ((index & 255) == 0)
                {
                    cancellationToken.ThrowIfCancellationRequested();
                }

                accumulated.Add(positions[indices[index]]);
            }
        }

        var found = accumulated.TryBuild(out var result);
        RequireCurrent(pose, poseVersion, presentation, presentationVersion);
        cancellationToken.ThrowIfCancellationRequested();
        bounds = result;
        return found;
    }

    /// <summary>Writes exactly twelve oriented box edges into caller-owned line-list storage.</summary>
    /// <param name="bounds">The immutable local/world box and placement.</param>
    /// <param name="destination">At least 24 vertices; any trailing elements are unchanged.</param>
    /// <exception cref="ArgumentNullException">Bounds are null.</exception>
    /// <exception cref="ArgumentException">The destination is too short.</exception>
    /// <exception cref="ArithmeticException">A manually supplied box has unrepresentable transformed corners.</exception>
    /// <remarks>Eight corners use fixed stack storage. All coordinates are checked before the caller's destination is changed.</remarks>
    public static void WriteEdges(SceneSelectionBounds bounds, Span<Vector3> destination)
    {
        ArgumentNullException.ThrowIfNull(bounds);
        if (destination.Length < EdgeVertexCount)
        {
            throw new ArgumentException("Selection edges require 24 vertices.", nameof(destination));
        }

        Span<Vector3> corners = stackalloc Vector3[8];
        for (var index = 0; index < corners.Length; index++)
        {
            corners[index] = Vector3.Transform(Corner(bounds.Bounds.Minimum, bounds.Bounds.Maximum, index),
                bounds.Transform);
            if (!SceneSelectionBounds.IsFinite(corners[index]))
            {
                throw new ArithmeticException("Selection box corners are not representable.");
            }
        }

        for (var index = 0; index < EdgeVertexCount; index++)
        {
            destination[index] = corners[BoxEdges[index]];
        }
    }

    /// <summary>Checks the finite eight-corner envelope before publishing an oriented selection result.</summary>
    /// <param name="minimum">Local lower bounds.</param>
    /// <param name="maximum">Local upper bounds.</param>
    /// <param name="transform">The exact local-to-world matrix.</param>
    /// <returns>Whether all corners are finite.</returns>
    internal static bool CanTransformCorners(Vector3 minimum, Vector3 maximum, Matrix4x4 transform)
    {
        for (var index = 0; index < 8; index++)
        {
            if (!SceneSelectionBounds.IsFinite(Vector3.Transform(Corner(minimum, maximum, index), transform)))
            {
                return false;
            }
        }

        return true;
    }

    /// <summary>Builds one Bethesda min/max-bit corner without allocating an intermediate box mesh.</summary>
    /// <param name="minimum">Local minimum.</param>
    /// <param name="maximum">Local maximum.</param>
    /// <param name="index">Three min/max selector bits.</param>
    /// <returns>The selected corner.</returns>
    private static Vector3 Corner(Vector3 minimum, Vector3 maximum, int index)
    {
        return new Vector3(
            (index & 1) == 0 ? minimum.X : maximum.X,
            (index & 2) == 0 ? minimum.Y : maximum.Y,
            (index & 4) == 0 ? minimum.Z : maximum.Z);
    }

    /// <summary>Locates the exact selected node in the evaluator's source-node-ordered primitive layout.</summary>
    /// <param name="pose">The validated original instance order.</param>
    /// <param name="nodeIndex">The exact source node.</param>
    /// <param name="token">Cancellation checked during binary search.</param>
    /// <returns>The first instance, or minus one when unselected or meshless.</returns>
    private static int FindFirstInstance(ScenePoseWorkspace pose, int nodeIndex, CancellationToken token)
    {
        var low = 0;
        var high = pose.Instances.Count;
        while (low < high)
        {
            token.ThrowIfCancellationRequested();
            var middle = low + (high - low) / 2;
            if (pose.Instances[middle].NodeIndex < nodeIndex)
            {
                low = middle + 1;
            }
            else
            {
                high = middle;
            }
        }

        return low < pose.Instances.Count && pose.Instances[low].NodeIndex == nodeIndex ? low : -1;
    }

    /// <summary>Checks exact borrowed publications without introducing another pose, camera or source owner.</summary>
    /// <param name="pose">The original borrowed pose.</param>
    /// <param name="poseVersion">Its captured local version.</param>
    /// <param name="presentation">Optional borrowed correction/visibility workspace.</param>
    /// <param name="presentationVersion">Its captured camera-and-pose publication version.</param>
    private static void RequireCurrent(ScenePoseWorkspace pose, long poseVersion,
        ScenePresentationWorkspace? presentation,
        long presentationVersion)
    {
        if (!pose.HasPose || pose.Version != poseVersion)
        {
            throw new InvalidOperationException("Selection bounds require a complete unchanged pose.");
        }

        if (presentation is null)
        {
            return;
        }

        presentation.RequireCurrent();
        if (!ReferenceEquals(presentation.Pose, pose) || presentation.PoseVersion != poseVersion ||
            presentation.Version != presentationVersion)
        {
            throw new InvalidOperationException(
                "Selection bounds require the exact current pose and camera presentation.");
        }
    }

    /// <summary>
    ///     Finds inherited mesh sky without allocating masks; mesh and joint camera ancestry require existing
    ///     presentation.
    /// </summary>
    /// <param name="pose">The exact validated hierarchy owner.</param>
    /// <param name="nodeIndex">The selected node.</param>
    /// <param name="token">Cancellation checked per ancestor.</param>
    /// <returns>Whether sky ancestry suppresses the outline.</returns>
    private static bool IsSkyWithoutPresentation(ScenePoseWorkspace pose, int nodeIndex, CancellationToken token)
    {
        var requiresPresentation = false;
        for (var index = nodeIndex; index >= 0; index = pose.Owner.GetParentIndex(index))
        {
            token.ThrowIfCancellationRequested();
            var flags = pose.Document.Nodes[index].Presentation;
            if (flags?.IsSky == true)
            {
                return true;
            }

            requiresPresentation |= pose.Document.Nodes[index].Billboard is not null || flags?.Flipbook is not null ||
                                    flags?.Billboard is SceneBillboardMode.AxialY or SceneBillboardMode.CameraPlane;
        }

        if (pose.Document.Nodes[nodeIndex].SkinIndex is { } skin)
        {
            foreach (var joint in pose.Document.Skins[skin].JointNodeIndices)
            {
                for (var index = joint; index >= 0; index = pose.Owner.GetParentIndex(index))
                {
                    token.ThrowIfCancellationRequested();
                    var node = pose.Document.Nodes[index];
                    requiresPresentation |= node.Billboard is not null || (node.Presentation is { } effect &&
                                                                           (effect.IsSky || effect.Billboard !=
                                                                               SceneBillboardMode.None));
                }
            }
        }

        if (requiresPresentation)
        {
            throw new InvalidOperationException(
                "Camera-dependent selection bounds require the current presentation workspace.");
        }

        return false;
    }
}
