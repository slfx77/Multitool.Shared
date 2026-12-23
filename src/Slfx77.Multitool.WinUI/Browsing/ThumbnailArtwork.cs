// SPDX-License-Identifier: 0BSD
using System.Runtime.InteropServices.WindowsRuntime;
using Windows.Foundation;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Media.Imaging;
using Slfx77.Multitool.Core.Media;
using Slfx77.Multitool.WinUI.Images;
using Slfx77.Multitool.WinUI.Styles;

namespace Slfx77.Multitool.WinUI.Browsing;

/// <summary>Presentation of one realized thumbnail, separate from its marker, caption and export check.</summary>
public sealed class ThumbnailArtwork : Panel
{
    private readonly Image _image = new() { Stretch = Stretch.Uniform };
    private ImageSource? _source;
    private int _displayFactor = 1;
    private Border? _modelWell;
    private ThumbnailArtworkMode _mode;

    /// <summary>Creates an empty well which leaves placeholder glyphs visible.</summary>
    public ThumbnailArtwork()
    {
        Children.Add(_image);
        IsHitTestVisible = false;
    }

    /// <summary>The tile's original image, released on recycling.</summary>
    public ImageSource? Source
    {
        get => _source;
        set
        {
            if (ReferenceEquals(_source, value)) return;
            _source = value;
            _displayFactor = 1;
            _image.Source = value;
            UpdateAppearance();
        }
    }

    /// <summary>The source adapter's artwork treatment.</summary>
    public ThumbnailArtworkMode Mode
    {
        get => _mode;
        set
        {
            _mode = value;
            UpdateAppearance();
        }
    }

    private void UpdateAppearance()
    {
        var showWell = _mode == ThumbnailArtworkMode.Model && Source is not null;
        if (showWell && _modelWell is null)
        {
            _modelWell = new Border
            {
                CornerRadius = new CornerRadius(3),
                Background = ThemeBrush.Create(this, "ExploreModelWellBrush")
            };
            Children.Insert(0, _modelWell);
        }

        if (_modelWell is not null)
        {
            _modelWell.Visibility = showWell ? Visibility.Visible : Visibility.Collapsed;
        }
        InvalidateMeasure();
    }

    /// <inheritdoc />
    protected override Size MeasureOverride(Size availableSize)
    {
        // A larger desired size can cause WinUI to clip the image when arranged in a smaller integer slot.
        var bounds = Bounds(availableSize);
        _modelWell?.Measure(availableSize);
        _image.Measure(new Size(bounds.Width, bounds.Height));
        return _image.DesiredSize;
    }

    /// <inheritdoc />
    protected override Size ArrangeOverride(Size finalSize)
    {
        _modelWell?.Arrange(new Rect(0, 0, finalSize.Width, finalSize.Height));
        var bounds = Bounds(finalSize);
        var scale = XamlRoot?.RasterizationScale ?? 1;
        var factor = _mode == ThumbnailArtworkMode.PixelArt && Source is WriteableBitmap bitmap
            ? ThumbnailArtworkLayout.DisplayFactor(bitmap.PixelWidth, bitmap.PixelHeight, bounds.Width, bounds.Height, scale)
            : 1;
        if (factor != _displayFactor)
        {
            // Image filters even integral enlargements. Give it one premultiplied pixel per display pixel.
            _image.Source = factor > 1 ? Enlarge((WriteableBitmap)_source!, factor) : _source;
            _displayFactor = factor;
            _image.Measure(new Size(bounds.Width, bounds.Height));
        }
        _image.Arrange(bounds);
        return finalSize;
    }

    private static WriteableBitmap Enlarge(WriteableBitmap bitmap, int factor)
    {
        var width = bitmap.PixelWidth;
        var height = bitmap.PixelHeight;
        var pixels = new byte[checked((int)NearestNeighborUpscaler.ScaledByteCount(width, height, factor))];
        NearestNeighborUpscaler.Upscale(bitmap.PixelBuffer.ToArray(), width, height, factor, pixels, swapRedBlue: false);
        return BitmapHelper.CreateFromBgra(width * factor, height * factor, pixels);
    }

    private Rect Bounds(Size size)
    {
        if (!double.IsFinite(size.Width) || !double.IsFinite(size.Height))
        {
            return new Rect(0, 0, size.Width, size.Height);
        }

        var source = Source as BitmapSource;
        var (x, y, width, height) = ThumbnailArtworkLayout.Fit(_mode, source?.PixelWidth ?? 0, source?.PixelHeight ?? 0,
            size.Width, size.Height, XamlRoot?.RasterizationScale ?? 1);
        return new Rect(x, y, width, height);
    }
}
