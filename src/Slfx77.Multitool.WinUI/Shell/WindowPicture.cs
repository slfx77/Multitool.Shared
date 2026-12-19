// SPDX-License-Identifier: 0BSD
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Media.Imaging;
using Windows.Graphics;
using Windows.Graphics.Imaging;
using Windows.Storage.Streams;

namespace Slfx77.Multitool.WinUI.Shell;

/// <summary>Draws a window's content into a PNG file while the window stays outside the desktop.</summary>
/// <remarks>For checking a page's layout without taking the focus or showing anything on a display.</remarks>
public static class WindowPicture
{
    /// <summary>Shows the window outside every display, without the focus and without an entry in the task switcher.</summary>
    /// <param name="window">The window to show in place of activating it.</param>
    public static void ShowOutsideDesktop(Window window)
    {
        ArgumentNullException.ThrowIfNull(window);
        window.AppWindow.IsShownInSwitchers = false;
        window.AppWindow.Move(new PointInt32(-32000, -32000));
        window.AppWindow.Show(activateWindow: false);
    }

    /// <summary>Gives the window's content a size in device-independent pixels. The content must be loaded.</summary>
    /// <param name="window">The window to resize.</param>
    /// <param name="width">The content's width.</param>
    /// <param name="height">The content's height.</param>
    public static void Resize(Window window, int width, int height)
    {
        ArgumentNullException.ThrowIfNull(window);
        double scale = window.Content.XamlRoot.RasterizationScale;
        window.AppWindow.ResizeClient(new SizeInt32((int)(width * scale), (int)(height * scale)));
    }

    /// <summary>Writes the element as a PNG over the window material's neutral tone, which is not part of the element tree.</summary>
    /// <param name="content">The loaded element to draw, usually the window's content.</param>
    /// <param name="path">The file to write.</param>
    /// <param name="width">The picture's width in pixels; the height follows the element.</param>
    /// <param name="light">Whether the window shows the light theme.</param>
    /// <returns>A task that ends when the file is written.</returns>
    public static async Task SaveAsync(UIElement content, string path, int width, bool light = false)
    {
        ArgumentNullException.ThrowIfNull(content);
        ArgumentException.ThrowIfNullOrWhiteSpace(path);
        var bitmap = new RenderTargetBitmap();
        await bitmap.RenderAsync(content, width, 0);
        var pixels = await bitmap.GetPixelsAsync();
        byte[] bytes = new byte[pixels.Length];
        using (var reader = DataReader.FromBuffer(pixels))
        {
            reader.ReadBytes(bytes);
        }
        int material = light ? 0xF3 : 0x20;
        for (int i = 0; i < bytes.Length; i += 4)
        {
            int rest = 255 - bytes[i + 3];
            for (int c = 0; c < 3; c++)
            {
                bytes[i + c] = (byte)Math.Min(255, bytes[i + c] + (material * rest + 127) / 255);
            }
            bytes[i + 3] = 255;
        }
        using var stream = new InMemoryRandomAccessStream();
        var encoder = await BitmapEncoder.CreateAsync(BitmapEncoder.PngEncoderId, stream);
        encoder.SetPixelData(BitmapPixelFormat.Bgra8, BitmapAlphaMode.Premultiplied, (uint)bitmap.PixelWidth, (uint)bitmap.PixelHeight, 96, 96, bytes);
        await encoder.FlushAsync();
        stream.Seek(0);
        using var input = stream.AsStreamForRead();
        await using var output = File.Create(path);
        await input.CopyToAsync(output);
    }
}
