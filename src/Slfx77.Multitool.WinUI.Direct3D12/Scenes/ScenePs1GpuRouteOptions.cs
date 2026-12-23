// SPDX-License-Identifier: 0BSD

namespace Slfx77.Multitool.WinUI.Direct3D12.Scenes;

/// <summary>Choices an application makes for a PS1 GPU route; the defaults draw what the console draws.</summary>
public sealed record ScenePs1GpuRouteOptions
{
    /// <summary>Gets the defaults.</summary>
    public static ScenePs1GpuRouteOptions Default { get; } = new();

    /// <summary>
    ///     Gets whether the colour pass adds NeversoftMultitool's inspection fill (O8, open with the owner): a light in
    ///     proportion to how squarely a face meets the camera, by its geometric normal, scaled by the surface colour and
    ///     the headroom of the brightest channel. Off by default; the console does not draw it. Inspection is unchanged.
    ///     A document of Display programs (revision-6 surfaces) refuses it by name, as NeversoftMultitool draws the fill
    ///     on revision-4 packets only.
    /// </summary>
    public bool InspectionFill { get; init; }

    /// <summary>
    ///     Gets the viewer's live packet settings. Null leaves the original program intact for reference renders.
    ///     Display surfaces already use perspective interpolation and full colour and ignore these settings.
    /// </summary>
    public ScenePs1GpuViewerSettings? ViewerSettings { get; init; }
}
