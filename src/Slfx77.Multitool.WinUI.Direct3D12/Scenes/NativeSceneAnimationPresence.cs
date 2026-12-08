// SPDX-License-Identifier: 0BSD

using Slfx77.Multitool.Core.Models;

namespace Slfx77.Multitool.WinUI.Direct3D12.Scenes;

/// <summary>Decides whether an adopted scene offers the shared animation strip, so a still scene shows none.</summary>
/// <remarks>
///     The presentation clock changes a drawn frame through two things only: the clips the timeline samples and the
///     flipbook frames <see cref="ScenePresentationWorkspace" /> pages by presentation time. A timeline with no clip over
///     a scene with no flipbook node changes nothing as its clock runs, so its elapsed time and Stop and Play buttons
///     would control nothing. Hosts that offer single clips keep their rule: the strip shows when the document has a
///     clip.
/// </remarks>
internal static class NativeSceneAnimationPresence
{
    /// <summary>Answers whether the animation strip has something to control for this scene.</summary>
    /// <param name="document">The exact adopted document.</param>
    /// <param name="timeline">The adopted simultaneous timeline, or null when the host offers single clips.</param>
    /// <returns>True when the timeline samples a clip or the document pages a flipbook; for single clips, any clip.</returns>
    internal static bool OffersControls(ModelDocument document, SceneAnimationTimeline? timeline)
    {
        ArgumentNullException.ThrowIfNull(document);
        if (timeline is null)
        {
            return document.Animations.Count != 0;
        }

        if (timeline.Clips.Count != 0)
        {
            return true;
        }

        foreach (var node in document.Nodes)
        {
            if (node.Presentation?.Flipbook is not null)
            {
                return true;
            }
        }

        return false;
    }
}
