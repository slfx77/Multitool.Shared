// SPDX-License-Identifier: 0BSD
using System.Globalization;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Media.Imaging;
using Windows.Graphics.Imaging;
using Windows.Storage;
using Windows.UI;

namespace Slfx77.Multitool.ControlGallery;

internal sealed partial class ExploreGallery
{
    private FrameworkElement ViewerBackground()
    {
        const string id = "Gallery.Background.";
        var mode = Options(id + "Mode", "Background type", ["Color", "Image"]);
        mode.Width = 106;
        var hex = new TextBox { Width = 100, MaxLength = 7, PlaceholderText = "#RRGGBB" };
        AutomationProperties.SetName(hex, "Background hex color");
        AutomationProperties.SetAutomationId(hex, id + "Hex");
        var picker = new ColorPicker { IsAlphaEnabled = false };
        var paint = new SolidColorBrush();
        var swatch = new Button
        {
            Content = new Border { Height = 18, Width = 28, Background = paint },
            Flyout = new Flyout { Content = picker }
        };
        AutomationProperties.SetName(swatch, "Choose background color");
        AutomationProperties.SetAutomationId(swatch, id + "Color");
        var browse = new Button { Content = "Choose image…" };
        var defaults = new Button { Content = "Default" };
        AutomationProperties.SetAutomationId(browse, id + "Browse");
        AutomationProperties.SetAutomationId(defaults, id + "Default");
        var background = new Image { Stretch = Stretch.UniformToFill };
        var model = Picture(Media + "jukeboxclean01-se.webp", "Jukebox on the selected background");
        model.Margin = new Thickness(6);
        var stage = new Border
        {
            Style = StyleFor("ExploreStageStyle"), Width = 160, Height = 114,
            Child = new Grid { Background = paint, Children = { background, model } }
        };
        var message = Label("", "ExploreMetadataStyle");
        var fields = new StackPanel
        {
            Spacing = 6, MaxWidth = 422, VerticalAlignment = VerticalAlignment.Center,
            Children = { Label("3D viewer background"), ToolBar(mode, swatch, hex, browse, defaults), message }
        };
        string? lastImage = null;
        var initial = Color.FromArgb(255, 0x1A, 0x1A, 0x2E);

        void ShowMode()
        {
            bool image = mode.SelectedIndex == 1;
            swatch.Visibility = hex.Visibility = image ? Visibility.Collapsed : Visibility.Visible;
            browse.Visibility = background.Visibility = image ? Visibility.Visible : Visibility.Collapsed;
            message.Text = image ? lastImage ?? "Choose a PNG, JPEG or BMP image." : "Choose a color or enter six hex digits.";
        }

        void SetColor(Color color)
        {
            paint.Color = color;
            hex.Text = $"#{color.R:X2}{color.G:X2}{color.B:X2}";
            if (!picker.Color.Equals(color)) picker.Color = color;
        }

        void ApplyHex()
        {
            var text = hex.Text.Trim();
            if (text.StartsWith('#')) text = text[1..];
            if (text.Length == 6 && uint.TryParse(text, NumberStyles.AllowHexSpecifier, CultureInfo.InvariantCulture, out var rgb))
                SetColor(Color.FromArgb(255, (byte)(rgb >> 16), (byte)(rgb >> 8), (byte)rgb));
            else
                SetColor(paint.Color);
        }

        async Task ChooseImageAsync()
        {
            mode.IsEnabled = browse.IsEnabled = defaults.IsEnabled = false;
            string? error = null;
            try
            {
                var path = await _picker.PickFileAsync([".png", ".jpg", ".jpeg", ".bmp"]);
                if (_galleryClosing || string.IsNullOrEmpty(path)) return;
                var file = await StorageFile.GetFileFromPathAsync(path);
                using var input = await file.OpenReadAsync();
                if (input.Size > 32 * 1024 * 1024) throw new InvalidDataException("Choose an image up to 32 MiB.");
                var decoder = await BitmapDecoder.CreateAsync(input);
                if (decoder.DecoderInformation.CodecId != BitmapDecoder.PngDecoderId &&
                    decoder.DecoderInformation.CodecId != BitmapDecoder.JpegDecoderId &&
                    decoder.DecoderInformation.CodecId != BitmapDecoder.BmpDecoderId)
                    throw new InvalidDataException("Choose a PNG, JPEG or BMP image.");
                if (decoder.PixelWidth > 8192 || decoder.PixelHeight > 8192)
                    throw new InvalidDataException("Choose an image up to 8,192 pixels on each side.");
                input.Seek(0);
                var bitmap = new BitmapImage();
                if (decoder.PixelWidth >= decoder.PixelHeight) bitmap.DecodePixelWidth = 480;
                else bitmap.DecodePixelHeight = 480;
                await bitmap.SetSourceAsync(input);
                if (_galleryClosing) return;
                background.Source = bitmap;
                lastImage = file.Name;
            }
            catch (Exception ex)
            {
                error = ex is InvalidDataException ? ex.Message : "Could not read that image. Choose a PNG, JPEG or BMP.";
            }
            finally
            {
                if (!_galleryClosing)
                {
                    mode.IsEnabled = browse.IsEnabled = defaults.IsEnabled = true;
                    if (lastImage is null) mode.SelectedIndex = 0;
                    ShowMode();
                    if (error is not null) message.Text = error;
                }
            }
        }

        SetColor(initial);
        ShowMode();
        mode.SelectionChanged += async (_, _) =>
        {
            ShowMode();
            if (mode.SelectedIndex == 1 && lastImage is null) await ChooseImageAsync();
        };
        browse.Click += async (_, _) => await ChooseImageAsync();
        defaults.Click += (_, _) => { mode.SelectedIndex = 0; SetColor(initial); ShowMode(); };
        picker.ColorChanged += (_, e) => SetColor(e.NewColor);
        hex.LostFocus += (_, _) => ApplyHex();
        hex.KeyDown += (_, e) =>
        {
            if (e.Key != Windows.System.VirtualKey.Enter) return;
            ApplyHex();
            e.Handled = true;
        };
        return ToolBar(fields, stage);
    }
}
