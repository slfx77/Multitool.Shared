// SPDX-License-Identifier: 0BSD

using Slfx77.Multitool.Core.Models;

namespace Slfx77.Multitool.WinUI.Direct3D12.Scenes;

/// <summary>Lists the steps of one whole-frame inspection pass: the color pass's draws, in its order, as inspection draws.</summary>
/// <remarks>
///     <para>
///         The color pass draws <see cref="SceneDrawOrder.Indices" /> in order and, for a scene with a declared background
///         phase, clears depth once before the first world draw (<see cref="SceneDrawOrder.TakeBackgroundDepthClear" />).
///         The list keeps that clear, as <see cref="DepthClear" />, at the same place. Sky nodes and hidden nodes are left
///         out, as the click pass leaves them out.
///     </para>
///     <para>
///         Nothing else clears depth: every draw shares one depth buffer, so each pixel names the nearest surface drawn
///         there. The click pass instead clears depth for each candidate node, so that nodes behind others stay
///         selectable; used over a whole frame, that would name the last node drawn at a pixel rather than the nearest.
///     </para>
/// </remarks>
internal static class SceneInspectionFrameOrder
{
    /// <summary>The step that clears depth, and stencil when the format has it, without clearing identities.</summary>
    internal const int DepthClear = -1;

    /// <summary>Lists the steps for the order's current sorted draws.</summary>
    /// <param name="order">The draw order after the color frame's update, unchanged since.</param>
    /// <param name="pose">The pose the order sorted, whose instance table names each draw's node.</param>
    /// <param name="presentation">The view layout of the same frame, or null when the scene has none.</param>
    /// <param name="cancellationToken">Checked before each draw.</param>
    /// <returns>A new array of original draw-instance indices, with <see cref="DepthClear" /> steps between them.</returns>
    /// <exception cref="ArgumentNullException">The order or the pose is null.</exception>
    /// <exception cref="OperationCanceledException">Cancellation was requested.</exception>
    internal static int[] Create(SceneDrawOrder order, ScenePoseWorkspace pose,
        ScenePresentationWorkspace? presentation, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(order);
        ArgumentNullException.ThrowIfNull(pose);
        var indices = order.Indices;
        var steps = new List<int>(indices.Length + 1);
        var backgroundDepthPending = order.HasBackgroundPhase;
        foreach (var instance in indices)
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (order.TakeBackgroundDepthClear(instance, ref backgroundDepthPending))
            {
                steps.Add(DepthClear);
            }

            var node = pose.Instances[instance].NodeIndex;
            if (presentation is not null && (presentation.IsSky(node) || !presentation.IsVisible(node)))
            {
                continue;
            }

            steps.Add(instance);
        }

        return [.. steps];
    }
}
