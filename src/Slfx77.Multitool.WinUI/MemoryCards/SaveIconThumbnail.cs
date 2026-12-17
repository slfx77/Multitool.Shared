// SPDX-License-Identifier: 0BSD
using Microsoft.UI.Xaml.Media;
using Slfx77.Multitool.Core.Media;
using Slfx77.Multitool.Media.MemoryCards;
using Slfx77.Multitool.WinUI.Images;

namespace Slfx77.Multitool.WinUI.MemoryCards;

/// <summary>Still pictures of save icons for lists.</summary>
public static class SaveIconThumbnail
{
    /// <summary>Draws the icon the console shows in its list of saves.</summary>
    /// <param name="icon">The save's icon.</param>
    /// <param name="side">The picture's side in pixels.</param>
    /// <returns>The picture. Call on the window's thread.</returns>
    public static ImageSource Create(MemoryCardIcon icon, int side)
    {
        ArgumentNullException.ThrowIfNull(icon);
        return icon.Models.Count > 0 ? Create(icon.Models[0].Model, icon.Scene, side) : Create(icon.Pictures[0], side);
    }

    /// <summary>Draws a PlayStation 2 icon as its view opens, on its background.</summary>
    /// <param name="model">The icon.</param>
    /// <param name="scene">The background and lights its save asks for, or null.</param>
    /// <param name="side">The picture's side in pixels.</param>
    /// <returns>The picture. Call on the window's thread.</returns>
    public static ImageSource Create(Ps2IconModel model, Ps2IconScene? scene, int side)
    {
        var picture = new Ps2IconRenderer(model, scene).Render(side, side, Ps2IconView.Start(model));
        return BitmapHelper.CreateFromRgba(side, side, picture.Pixels.Span);
    }

    /// <summary>Enlarges a small picture by the largest whole number that fits, without smoothing, and centers it.</summary>
    /// <param name="picture">A picture of a PlayStation icon.</param>
    /// <param name="side">The result's side in pixels.</param>
    /// <returns>The picture. Call on the window's thread.</returns>
    public static ImageSource Create(DecodedImage picture, int side)
    {
        ArgumentNullException.ThrowIfNull(picture);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(side);
        var scale = Math.Max(1, side / Math.Max(picture.Width, picture.Height));
        var (left, top) = ((side - picture.Width * scale) / 2, (side - picture.Height * scale) / 2);
        var source = picture.Pixels.Span;
        var pixels = new byte[checked(side * side * 4)];
        for (var y = Math.Max(0, top); y < Math.Min(side, top + picture.Height * scale); y++)
        {
            for (var x = Math.Max(0, left); x < Math.Min(side, left + picture.Width * scale); x++)
            {
                source.Slice(((y - top) / scale * picture.Width + (x - left) / scale) * 4, 4).CopyTo(pixels.AsSpan((y * side + x) * 4));
            }
        }

        return BitmapHelper.CreateFromRgba(side, side, pixels);
    }

    /// <summary>The screen pixels a length takes.</summary>
    internal static int Pixels(double length, double scale) => Math.Max(1, (int)Math.Round(length * scale));

    /// <summary>Turns straight RGBA into the bitmap's premultiplied BGRA in place, so playing an icon allocates nothing.</summary>
    internal static void ToBitmapOrder(Span<byte> pixels)
    {
        for (var at = 0; at + 3 < pixels.Length; at += 4)
        {
            int alpha = pixels[at + 3];
            var red = pixels[at];
            pixels[at] = (byte)((pixels[at + 2] * alpha + 127) / 255);
            pixels[at + 1] = (byte)((pixels[at + 1] * alpha + 127) / 255);
            pixels[at + 2] = (byte)((red * alpha + 127) / 255);
        }
    }
}
