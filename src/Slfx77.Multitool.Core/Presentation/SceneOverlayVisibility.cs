// SPDX-License-Identifier: 0BSD

namespace Slfx77.Multitool.Core.Presentation;

/// <summary>
///     Which overlay strips a scene preview shows over its viewport: the statistics at the top, the controls help at
///     the bottom.
/// </summary>
/// <param name="ShowStatistics">Whether the top strip with the document name and its drawn counts is shown.</param>
/// <param name="ShowControlsHelp">
///     Whether the bottom strip with the text explaining the camera controls is shown.
/// </param>
/// <remarks>
///     A viewer preference on one code path, never a feature switch: hiding a strip changes nothing drawn and never
///     resizes the viewport. <see cref="Default" /> shows both. <c>default(SceneOverlayVisibility)</c> hides both; it
///     is not <see cref="Default" />.
/// </remarks>
public readonly record struct SceneOverlayVisibility(bool ShowStatistics, bool ShowControlsHelp)
{
    /// <summary>Gets the initial state: both strips shown.</summary>
    public static SceneOverlayVisibility Default => new(true, true);

    /// <summary>Gets the state one toggle of both strips (the H key in the viewport) leads to.</summary>
    /// <returns>Both hidden when both are shown; otherwise both shown, so one press always brings everything back.</returns>
    public SceneOverlayVisibility Toggled()
    {
        return ShowStatistics && ShowControlsHelp ? new SceneOverlayVisibility(false, false) : Default;
    }
}
