// SPDX-License-Identifier: 0BSD

using Slfx77.Multitool.Core.Media;

namespace Slfx77.Multitool.Media.Images;

/// <summary>Converts original straight RGBA into one selected premultiplied BGRA display buffer.</summary>
/// <remarks>
///     Channel inspection never changes source pixels or export behavior. Each call owns exactly
///     one equally sized output; no channel variants or complete source copies are cached here.
/// </remarks>
public static class ImageChannelConverter
{
    /// <summary>Shows original transparency, opaque RGB or one opaque grayscale component.</summary>
    /// <param name="rgba">Complete straight RGBA pixels borrowed unchanged until the call returns.</param>
    /// <param name="channel">The display interpretation; RGBA preserves the existing floor-rounded premultiplication.</param>
    /// <param name="cancellationToken">Checked before allocation, at most every 1024 pixels and before publication.</param>
    /// <returns>A separate premultiplied BGRA array with the same byte length as the input.</returns>
    /// <exception cref="ArgumentException">The source ends with an incomplete RGBA pixel.</exception>
    /// <exception cref="ArgumentOutOfRangeException">The selected channel is not defined.</exception>
    /// <exception cref="OperationCanceledException">The caller canceled conversion; no partial buffer is returned.</exception>
    public static byte[] ToPremultipliedBgra(ReadOnlySpan<byte> rgba, ImageChannel channel,
        CancellationToken cancellationToken = default)
    {
        if (!Enum.IsDefined(channel))
        {
            throw new ArgumentOutOfRangeException(nameof(channel));
        }

        if ((rgba.Length & 3) != 0)
        {
            throw new ArgumentException("Channel display requires complete RGBA pixels.", nameof(rgba));
        }

        if (channel == ImageChannel.Rgba)
        {
            return PixelBuffers.PremultiplyRgba(rgba, cancellationToken);
        }

        cancellationToken.ThrowIfCancellationRequested();
        var result = new byte[rgba.Length];
        var component = channel switch
        {
            ImageChannel.Red => 0,
            ImageChannel.Green => 1,
            ImageChannel.Blue => 2,
            ImageChannel.Alpha => 3,
            _ => -1
        };
        for (var offset = 0; offset < rgba.Length; offset += 4)
        {
            if ((offset & 4095) == 0)
            {
                cancellationToken.ThrowIfCancellationRequested();
            }

            if (component < 0)
            {
                result[offset] = rgba[offset + 2];
                result[offset + 1] = rgba[offset + 1];
                result[offset + 2] = rgba[offset];
            }
            else
            {
                var value = rgba[offset + component];
                result[offset] = value;
                result[offset + 1] = value;
                result[offset + 2] = value;
            }

            result[offset + 3] = byte.MaxValue;
        }

        cancellationToken.ThrowIfCancellationRequested();
        return result;
    }
}
