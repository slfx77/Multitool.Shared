// SPDX-License-Identifier: 0BSD

using Slfx77.Multitool.Core.Presentation;

namespace Slfx77.Multitool.Core.Tests.Presentation;

/// <summary>A synthetic screen background with an explicit clock that fills every pixel with its frame number.</summary>
/// <param name="framesPerSecond">The declared rate, possibly invalid on purpose.</param>
/// <param name="firstFrame">The declared first frame, possibly invalid on purpose.</param>
internal sealed class ScreenBackgroundTestSource(double framesPerSecond = 0, long firstFrame = 0)
    : IScreenBackgroundSource
{
    /// <inheritdoc />
    /// <summary>
    ///     Returns the constructor-supplied frame rate unchanged, including deliberately invalid values used by admission
    ///     tests.
    /// </summary>
    public double FramesPerSecond => framesPerSecond;

    /// <inheritdoc />
    /// <summary>
    ///     Returns the constructor-supplied first frame unchanged, including deliberately invalid values used by
    ///     admission tests.
    /// </summary>
    public long FirstFrame => firstFrame;

    /// <summary>Describes a 2 by 1 image keyed by the request's frame.</summary>
    /// <param name="request">The request.</param>
    /// <returns>The description.</returns>
    public ScreenBackgroundImage Describe(in ScreenBackgroundRequest request)
    {
        return new ScreenBackgroundImage(2, 1, (ulong)request.Frame);
    }

    /// <summary>Writes the request's frame into every pixel.</summary>
    /// <param name="request">The request.</param>
    /// <param name="image">The description.</param>
    /// <param name="pixels">The rows.</param>
    public void Fill(in ScreenBackgroundRequest request, in ScreenBackgroundImage image, ScreenBackgroundPixels pixels)
    {
        for (var y = 0; y < pixels.Height; y++)
        {
            pixels.Row(y).Fill((uint)request.Frame);
        }
    }
}
