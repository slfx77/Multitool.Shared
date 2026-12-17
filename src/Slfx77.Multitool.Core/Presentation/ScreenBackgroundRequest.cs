// SPDX-License-Identifier: 0BSD

namespace Slfx77.Multitool.Core.Presentation;

/// <summary>What a renderer asks a screen background source for in one frame.</summary>
/// <remarks>
///     <c>default</c> is not a valid request; renderers always construct one. Two requests are equal when their sizes and
///     frames are equal and they name the same camera frame instance.
/// </remarks>
public readonly record struct ScreenBackgroundRequest
{
    /// <summary>The largest viewport width or height, the Direct3D 12 two-dimensional texture limit.</summary>
    public const int MaximumViewportDimension = 16384;

    /// <summary>Validates and retains one frame's request.</summary>
    /// <param name="viewportWidth">The target's width in pixels, 1 to <see cref="MaximumViewportDimension" />.</param>
    /// <param name="viewportHeight">The target's height in pixels, 1 to <see cref="MaximumViewportDimension" />.</param>
    /// <param name="camera">The camera frame the renderer draws this frame with, in document coordinates.</param>
    /// <param name="frame">The background frame counter, nonnegative.</param>
    /// <exception cref="ArgumentOutOfRangeException">A size is outside its range or the frame is negative.</exception>
    /// <exception cref="ArgumentNullException">The camera frame is null.</exception>
    public ScreenBackgroundRequest(int viewportWidth, int viewportHeight, CameraFrame camera, long frame)
    {
        if (viewportWidth is < 1 or > MaximumViewportDimension)
        {
            throw new ArgumentOutOfRangeException(nameof(viewportWidth));
        }

        if (viewportHeight is < 1 or > MaximumViewportDimension)
        {
            throw new ArgumentOutOfRangeException(nameof(viewportHeight));
        }

        ArgumentNullException.ThrowIfNull(camera);
        ArgumentOutOfRangeException.ThrowIfNegative(frame);
        ViewportWidth = viewportWidth;
        ViewportHeight = viewportHeight;
        Camera = camera;
        Frame = frame;
    }

    /// <summary>Gets the target's width in pixels.</summary>
    public int ViewportWidth { get; }

    /// <summary>Gets the target's height in pixels.</summary>
    public int ViewportHeight { get; }

    /// <summary>Gets the camera frame the renderer draws this frame with, in document coordinates.</summary>
    public CameraFrame Camera { get; }

    /// <summary>
    ///     Gets the background frame counter: the host's count of <see cref="IScreenBackgroundSource.FramesPerSecond" />
    ///     ticks while the view was shown, starting at <see cref="IScreenBackgroundSource.FirstFrame" />, or a capture's
    ///     explicit frame.
    /// </summary>
    public long Frame { get; }
}
