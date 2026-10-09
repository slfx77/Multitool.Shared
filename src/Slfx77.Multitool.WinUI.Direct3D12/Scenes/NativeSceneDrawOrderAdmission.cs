using Slfx77.Multitool.Core.Models;

namespace Slfx77.Multitool.WinUI.Direct3D12.Scenes;

/// <summary>Admits authored ordering only where the native draw pass can execute its complete meaning.</summary>
internal static class NativeSceneDrawOrderAdmission
{
    /// <summary>Checks selected world priorities and a single sorting rule for each equal-priority group.</summary>
    /// <param name="document">The structurally validated immutable source.</param>
    /// <param name="sceneIndex">The selected scene whose reachable draws will be presented.</param>
    /// <param name="cancellationToken">Cancels traversal before any native resources are allocated.</param>
    /// <exception cref="NotSupportedException">Ordering crosses an unsupported pass or equal-priority rules conflict.</exception>
    /// <exception cref="OperationCanceledException">Admission was canceled.</exception>
    /// <remarks>
    /// Unspecified opaque/masked ordering means priority zero and authored order. Sky and nonopaque passes retain
    /// their existing policy and cannot declare ordering yet. Time is linear in source materials and reachable
    /// nodes/edges/primitives; auxiliary space is bounded by reachable nodes and distinct selected priorities.
    /// </remarks>
    internal static void Validate(ModelDocument document, int sceneIndex, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (!document.Materials.Any(static material => material.RenderState?.DrawOrder is not null ||
                material.RenderState?.ViewDepthOffset is not null))
        {
            return;
        }
        var sorts = new Dictionary<int, SceneDrawSort>();
        var pending = new Stack<(int Node, bool Sky)>();
        foreach (var root in document.Scenes[sceneIndex].RootNodeIndices)
        {
            pending.Push((root, false));
        }
        while (pending.TryPop(out var item))
        {
            cancellationToken.ThrowIfCancellationRequested();
            var node = document.Nodes[item.Node];
            var sky = item.Sky || node.Presentation?.IsSky == true;
            if (node.MeshIndex is { } meshIndex)
            {
                foreach (var primitive in document.Meshes[meshIndex].Primitives)
                {
                    cancellationToken.ThrowIfCancellationRequested();
                    var material = primitive.MaterialIndex is { } index ? document.Materials[index] : null;
                    var order = material?.RenderState?.DrawOrder;
                    var offset = material?.RenderState?.ViewDepthOffset;
                    if (sky || material?.AlphaMode is SceneAlphaMode.Blend or SceneAlphaMode.Additive ||
                        material?.TransmissionFactor > 0)
                    {
                        if (order is not null || offset is not null)
                        {
                            throw new NotSupportedException(
                                $"Native node {item.Node} declares ordering or view-depth adjustment outside the opaque/masked world pass.");
                        }
                        continue;
                    }

                    var priority = order?.Priority ?? 0;
                    var sort = order?.Sort ?? SceneDrawSort.Authored;
                    if (sorts.TryGetValue(priority, out var prior) && prior != sort)
                    {
                        throw new NotSupportedException(
                            $"Native world draw priority {priority} has conflicting sorting rules {prior} and {sort}.");
                    }
                    sorts[priority] = sort;
                }
            }

            foreach (var child in node.Children)
            {
                pending.Push((child, sky));
            }
        }
    }
}
