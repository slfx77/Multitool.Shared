// SPDX-License-Identifier: 0BSD

using Slfx77.Multitool.Core.Presentation;

namespace Slfx77.Multitool.ControlGallery.Rendering;

/// <summary>Supplies literal opaque blue while requiring the renderer's contained dimensions and camera.</summary>
internal sealed class SceneFramingProbeBackground : IScreenBackgroundSource
{
    private static readonly ScreenBackgroundImage Image = new(1, 1, 0xF4A60001);

    /// <summary>Declares one static background.</summary>
    public double FramesPerSecond => 0;

    /// <summary>Names the only background frame.</summary>
    public long FirstFrame => 0;

    /// <summary>Refuses a full-target request or a camera with a second aspect interpretation.</summary>
    /// <param name="request">The production renderer's request for the square content.</param>
    /// <returns>The fixed one-pixel source image.</returns>
    public ScreenBackgroundImage Describe(in ScreenBackgroundRequest request)
    {
        if (request.ViewportWidth != 64 || request.ViewportHeight != 64 || request.Camera.AspectRatio != 1)
        {
            throw new InvalidOperationException("The contained background must receive the 64-by-64 camera and content rectangle.");
        }
        return Image;
    }

    /// <summary>Fills the exact described pixel with opaque blue independently of the renderer's clear color.</summary>
    /// <param name="request">The production request, checked again without mutable source state.</param>
    /// <param name="image">The exact described image.</param>
    /// <param name="pixels">One writable pixel.</param>
    public void Fill(in ScreenBackgroundRequest request, in ScreenBackgroundImage image, ScreenBackgroundPixels pixels)
    {
        if (Describe(in request) != image || pixels.Width != 1 || pixels.Height != 1)
        {
            throw new InvalidOperationException("The contained background requires its exact described pixel.");
        }
        pixels.Row(0)[0] = ScreenBackgroundPixels.Pack(0, 0, 255);
    }
}
