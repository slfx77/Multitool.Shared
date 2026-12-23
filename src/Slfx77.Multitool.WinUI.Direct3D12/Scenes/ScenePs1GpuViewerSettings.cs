// SPDX-License-Identifier: 0BSD

namespace Slfx77.Multitool.WinUI.Direct3D12.Scenes;

/// <summary>Live PS1 packet display choices for one viewer. Both hardware effects start off.</summary>
/// <remarks>
///     Share one instance between the viewer's normal and inspection routes. After a change request a redraw.
///     Each route reads both choices together once per recording, without replacing the scene or its programs.
/// </remarks>
public sealed class ScenePs1GpuViewerSettings
{
    private volatile uint _flags = ScenePs1GpuConstants.PerspectiveTexels | ScenePs1GpuConstants.FullColor;

    /// <summary>Sets the hardware effects for subsequent draws, including captures using these settings.</summary>
    /// <param name="warpedTextures">Allow screen-linear sampling on programs that specify it.</param>
    /// <param name="reducedColors">Apply the program's dither and the console's final five-bit channel cut.</param>
    public void SetOriginalHardware(bool warpedTextures, bool reducedColors)
    {
        _flags = (warpedTextures ? 0u : ScenePs1GpuConstants.PerspectiveTexels) |
                 (reducedColors ? 0u : ScenePs1GpuConstants.FullColor);
    }

    /// <summary>Both overrides in a single atomic read. Zero leaves the packet program unchanged.</summary>
    internal uint Flags => _flags;
}
