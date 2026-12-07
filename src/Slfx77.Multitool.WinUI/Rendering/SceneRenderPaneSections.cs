// SPDX-License-Identifier: 0BSD

namespace Slfx77.Multitool.WinUI.Rendering;

/// <summary>Says which parts of a scene render pane show for the content its host supplied.</summary>
/// <param name="Capture">Whether the Capture section shows: its heading with the capture content or the reason.</param>
/// <param name="CaptureContent">Whether the host's capture content shows inside the Capture section.</param>
/// <param name="Unavailable">Whether the reason capture is unavailable shows inside the Capture section.</param>
/// <param name="Camera">Whether the Camera section shows.</param>
/// <param name="Output">Whether the Output section shows.</param>
/// <remarks>
///     A section shows only while it has something under its heading: content the host supplied that is itself shown.
///     A reason capture is unavailable takes the place of the capture content, also when there is none, and leaves the
///     Camera and Output sections as they are. A blank reason is no reason. This file takes plain values only and
///     names no XAML type; the portable WinUI tests link it.
/// </remarks>
internal readonly record struct SceneRenderPaneSections(
    bool Capture,
    bool CaptureContent,
    bool Unavailable,
    bool Camera,
    bool Output)
{
    /// <summary>Gets whether no section shows, so the pane is empty.</summary>
    internal bool IsEmpty => !Capture && !Camera && !Output;

    /// <summary>Decides the sections for a pane's content.</summary>
    /// <param name="hasCapture">Whether the host supplied capture content and it is shown.</param>
    /// <param name="hasCamera">Whether the host supplied camera content and it is shown.</param>
    /// <param name="hasOutput">Whether the host supplied output content and it is shown.</param>
    /// <param name="unavailableReason">Why capture is unavailable, or null or blank while it is available.</param>
    /// <returns>The sections and the parts of the Capture section that show.</returns>
    internal static SceneRenderPaneSections For(bool hasCapture, bool hasCamera, bool hasOutput,
        string? unavailableReason)
    {
        var unavailable = !string.IsNullOrWhiteSpace(unavailableReason);
        return new SceneRenderPaneSections(hasCapture || unavailable, hasCapture && !unavailable, unavailable,
            hasCamera, hasOutput);
    }
}
