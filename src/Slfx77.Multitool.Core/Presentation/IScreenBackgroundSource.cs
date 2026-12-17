// SPDX-License-Identifier: 0BSD

namespace Slfx77.Multitool.Core.Presentation;

/// <summary>
///     A consumer's screen-space background: an RGBA8 image that a renderer draws first in every frame, over the whole
///     viewport and behind all geometry, before the scene draws over it.
/// </summary>
/// <remarks>
///     <para>
///         Shared knows no palette, screen mode, sky or game. The source decides what the image depicts, how large it is
///         (1 to <see cref="ScreenBackgroundImage.MaximumDimension" /> texels a side, independently of the viewport) and
///         when it changes; a renderer maps each viewport pixel to one texel through
///         <see cref="ScreenBackgroundSampling.SourceIndex" /> on each axis, with no filtering. An image of the viewport's
///         own size is therefore drawn texel for pixel.
///     </para>
///     <para>
///         Each drawn frame, before it records any command, a renderer calls <see cref="Describe" /> with the target's
///         pixel size, the camera frame it draws with and the background frame counter, and calls <see cref="Fill" />
///         only when the described size or <see cref="ScreenBackgroundImage.ContentKey" /> differs from the image it last
///         uploaded and submitted. Both must be pure functions of the request: the same request gives the same
///         description and the same pixels. A live view (on its UI thread) and an offscreen capture (on its own thread)
///         may call one source at the same time, so a source holds immutable state only. Neither method may block, wait
///         for I/O or keep the pixel buffer after it returns.
///     </para>
///     <para>
///         The frame counter is the source's clock. A host that shows the background advances it by one,
///         <see cref="FramesPerSecond" /> times a second, only while the view is shown, and never resets it while the
///         host lives; a host that never advanced it draws <see cref="FirstFrame" />. A capture names its frame
///         explicitly. A source whose image depends on no clock declares zero frames a second.
///     </para>
///     <para>
///         A source that throws, or describes an image outside the limits, fails the frame the way any other staging
///         failure does: nothing is drawn in its place. A source owns no native resource; Shared never disposes it, and
///         it lives as long as the document or appearance that names it.
///     </para>
/// </remarks>
public interface IScreenBackgroundSource
{
    /// <summary>
    ///     Gets how many times a second a host that shows the background advances
    ///     <see cref="ScreenBackgroundRequest.Frame" />: finite, 0 to
    ///     <see cref="ScreenBackgroundClock.MaximumFramesPerSecond" />,
    ///     and constant for the source's life. Zero when the image depends on no clock.
    /// </summary>
    double FramesPerSecond { get; }

    /// <summary>
    ///     Gets the frame a host that never advanced its counter draws; nonnegative and constant for the source's life.
    /// </summary>
    long FirstFrame { get; }

    /// <summary>Describes the image one frame needs: its size and a key that changes whenever its pixels do.</summary>
    /// <param name="request">The target size, camera frame and background frame of the frame being drawn.</param>
    /// <returns>The image size, 1 to <see cref="ScreenBackgroundImage.MaximumDimension" /> a side, and its content key.</returns>
    /// <remarks>Called once per drawn frame on the renderer's thread. Cheap, pure and allocation-free.</remarks>
    ScreenBackgroundImage Describe(in ScreenBackgroundRequest request);

    /// <summary>Writes every pixel of every row of the image <see cref="Describe" /> returned for the same request.</summary>
    /// <param name="request">The request the image was described for.</param>
    /// <param name="image">The description <see cref="Describe" /> returned.</param>
    /// <param name="pixels">Rows to write, borrowed for this call only; their size is the described size.</param>
    /// <remarks>
    ///     Called on the renderer's thread only when the described size or key differs from the uploaded image. Rows are
    ///     not cleared first: a pixel the source does not write keeps whatever an earlier image left there.
    /// </remarks>
    void Fill(in ScreenBackgroundRequest request, in ScreenBackgroundImage image, ScreenBackgroundPixels pixels);
}
