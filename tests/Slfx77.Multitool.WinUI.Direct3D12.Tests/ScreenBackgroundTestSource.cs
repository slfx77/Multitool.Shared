// SPDX-License-Identifier: 0BSD

using Slfx77.Multitool.Core.Presentation;

namespace Slfx77.Multitool.WinUI.Direct3D12.Tests;

/// <summary>A synthetic screen background with an explicit clock; its image is one opaque texel keyed by the frame.</summary>
/// <param name="framesPerSecond">The declared rate, possibly invalid on purpose.</param>
/// <param name="firstFrame">The declared first frame, possibly invalid on purpose.</param>
internal sealed class ScreenBackgroundTestSource(double framesPerSecond = 0, long firstFrame = 0)
    : IScreenBackgroundSource
{
    /// <inheritdoc />
    /// <summary>
    ///     Returns the captured declared frame rate unchanged, including values intentionally invalid for admission
    ///     tests.
    /// </summary>
    public double FramesPerSecond => framesPerSecond;

    /// <inheritdoc />
    /// <summary>Returns the captured initial frame unchanged, including values intentionally invalid for admission tests.</summary>
    public long FirstFrame => firstFrame;

    /// <summary>Describes a 1 by 1 image keyed by the request's frame.</summary>
    /// <param name="request">The request.</param>
    /// <returns>The description.</returns>
    public ScreenBackgroundImage Describe(in ScreenBackgroundRequest request)
    {
        return new ScreenBackgroundImage(1, 1, (ulong)request.Frame);
    }

    /// <summary>Writes one opaque mid-gray texel.</summary>
    /// <param name="request">The request.</param>
    /// <param name="image">The description.</param>
    /// <param name="pixels">The rows.</param>
    public void Fill(in ScreenBackgroundRequest request, in ScreenBackgroundImage image, ScreenBackgroundPixels pixels)
    {
        pixels.Row(0)[0] = ScreenBackgroundPixels.Pack(128, 128, 128);
    }
}
