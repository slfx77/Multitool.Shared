// SPDX-License-Identifier: 0BSD

using System.Numerics;
using Slfx77.Multitool.Core.Models;

namespace Slfx77.Multitool.Core.Presentation;

/// <summary>Resolves exact authored camera placements from the caller's current scene pose.</summary>
/// <remarks>
///     Node indices identify placements; camera definitions and display names need not be unique.
///     No clock, pose evaluation, coordinate conversion or interactive camera state is owned here.
///     Use a workspace sequentially: do not evaluate it concurrently with resolution.
/// </remarks>
public static class SceneAuthoredCamera
{
    /// <summary>Lists camera placements reachable in the selected scene, including repeated lens definitions.</summary>
    /// <param name="workspace">The exact validated document and selected scene; a published pose is not required.</param>
    /// <param name="cancellationToken">Cancellation observed while visiting roots, nodes and edges.</param>
    /// <returns>An immutable list of original node indices in source root/child traversal order.</returns>
    /// <exception cref="ArgumentNullException">The workspace is null.</exception>
    /// <exception cref="OperationCanceledException">Enumeration was canceled.</exception>
    public static IReadOnlyList<int> EnumeratePlacements(ScenePoseWorkspace workspace,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(workspace);
        cancellationToken.ThrowIfCancellationRequested();
        var document = workspace.Document;
        var pending = new Stack<int>();
        var roots = document.Scenes[workspace.SceneIndex].RootNodeIndices;
        for (var index = roots.Count - 1; index >= 0; index--)
        {
            cancellationToken.ThrowIfCancellationRequested();
            pending.Push(roots[index]);
        }

        var placements = new List<int>();
        while (pending.TryPop(out var nodeIndex))
        {
            cancellationToken.ThrowIfCancellationRequested();
            var node = document.Nodes[nodeIndex];
            if (node.CameraIndex.HasValue)
            {
                placements.Add(nodeIndex);
            }

            for (var child = node.Children.Count - 1; child >= 0; child--)
            {
                cancellationToken.ThrowIfCancellationRequested();
                pending.Push(node.Children[child]);
            }
        }

        return placements.AsReadOnly();
    }

    /// <summary>Builds an authored frame from a selected placement's current world transform and exact lens.</summary>
    /// <param name="workspace">The exact scene workspace with a successfully published rest or animation pose.</param>
    /// <param name="nodeIndex">Original node index of a camera placement reachable in the selected scene.</param>
    /// <param name="aspectRatio">Positive finite viewport width divided by height.</param>
    /// <param name="cancellationToken">Cancellation observed during membership checks and before publication.</param>
    /// <returns>An immutable frame retaining the sampled position, orientation and authored clipping policy.</returns>
    /// <exception cref="ArgumentNullException">The workspace is null.</exception>
    /// <exception cref="ArgumentOutOfRangeException">
    ///     The node index or aspect is invalid, the transform has degenerate, skewed or reflected axes,
    ///     or the authored lens cannot be represented by the presentation contract.
    /// </exception>
    /// <exception cref="ArgumentException">The node is outside the selected scene or has no camera attachment.</exception>
    /// <exception cref="InvalidOperationException">The workspace has no successfully published pose.</exception>
    /// <exception cref="ArithmeticException">The frame requires unrepresentable projection coefficients.</exception>
    /// <exception cref="OperationCanceledException">Resolution was canceled.</exception>
    /// <remarks>
    ///     Camera-local positive X is right, positive Y is up and negative Z is forward.
    ///     Independent axis lengths are removed using scaled double-precision arithmetic; orthogonality
    ///     and handedness are then validated without repairing the orientation or scaling lens distances.
    /// </remarks>
    public static CameraFrame ResolveFrame(ScenePoseWorkspace workspace, int nodeIndex, float aspectRatio,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(workspace);
        cancellationToken.ThrowIfCancellationRequested();
        if ((uint)nodeIndex >= (uint)workspace.Document.Nodes.Count)
        {
            throw new ArgumentOutOfRangeException(nameof(nodeIndex));
        }

        if (!workspace.HasPose)
        {
            throw new InvalidOperationException("An authored camera requires a successfully evaluated pose.");
        }

        RequireSceneMembership(workspace, nodeIndex, cancellationToken);
        if (workspace.Document.Nodes[nodeIndex].CameraIndex is not { } cameraIndex)
        {
            throw new ArgumentException("The selected node has no authored camera attachment.", nameof(nodeIndex));
        }

        var world = workspace.WorldMatrices.Span[nodeIndex];
        var right = CameraMath.Unit(world.M11, world.M12, world.M13, nameof(nodeIndex));
        var up = CameraMath.Unit(world.M21, world.M22, world.M23, nameof(nodeIndex));
        var forward = CameraMath.Unit(-(double)world.M31, -(double)world.M32, -(double)world.M33, nameof(nodeIndex));
        var pose = CameraPose.FromBasis(new Vector3(world.M41, world.M42, world.M43), forward, right, up);
        var camera = workspace.Document.Cameras[cameraIndex];
        var lens = camera.Perspective is { } perspective
            ? CameraLens.AuthoredPerspective(perspective.VerticalFieldOfViewRadians, perspective.NearPlane,
                perspective.FarPlane, perspective.AspectRatio)
            : OrthographicLens(camera.Orthographic!);
        var frame = new CameraFrame(pose, lens, aspectRatio);
        cancellationToken.ThrowIfCancellationRequested();
        return frame;
    }

    /// <summary>Uses the evaluator's validated parent index without allocating another hierarchy per frame.</summary>
    /// <param name="workspace">Workspace selecting exact topological roots.</param>
    /// <param name="nodeIndex">An already range-checked original node index.</param>
    /// <param name="cancellationToken">Cancellation checked along the ancestor path and selected roots.</param>
    /// <exception cref="ArgumentException">The node's root is absent from the selected scene.</exception>
    private static void RequireSceneMembership(ScenePoseWorkspace workspace, int nodeIndex,
        CancellationToken cancellationToken)
    {
        var root = nodeIndex;
        while (workspace.Owner.GetParentIndex(root) is var parent && parent >= 0)
        {
            cancellationToken.ThrowIfCancellationRequested();
            root = parent;
        }

        foreach (var selectedRoot in workspace.Document.Scenes[workspace.SceneIndex].RootNodeIndices)
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (selectedRoot == root)
            {
                return;
            }
        }

        throw new ArgumentException("The camera node is not reachable in the selected scene.", nameof(nodeIndex));
    }

    /// <summary>Retains signed orthographic half extents and the source clipping interval.</summary>
    /// <param name="camera">The orthographic lens from the already validated camera definition.</param>
    /// <returns>A presentation lens with no orbit-camera defaults or clamps.</returns>
    private static CameraLens OrthographicLens(SceneOrthographicCamera camera)
    {
        return CameraLens.AuthoredOrthographic(camera.XMagnitude, camera.YMagnitude,
            camera.NearPlane, camera.FarPlane);
    }
}
