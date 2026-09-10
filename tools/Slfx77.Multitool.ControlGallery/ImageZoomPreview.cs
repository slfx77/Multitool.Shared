using System.Globalization;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices.WindowsRuntime;
using System.Security.Cryptography;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Media.Imaging;
using Slfx77.Multitool.WinUI.Images;
using Slfx77.Multitool.WinUI.Localization;

namespace Slfx77.Multitool.ControlGallery;

/// <summary>Exercises the same shared image surface with optional native zoom and retained source identity.</summary>
internal sealed class ImageZoomPreview
{
    private readonly ImagePreviewControl _preview = new();
    private readonly LocalizationController _localization;
    private readonly TextBox _state = new() { IsReadOnly = true, TextWrapping = TextWrapping.Wrap, MaxHeight = 100 };
    private WriteableBitmap _bitmap = CreateImage(800, 480);
    private int _sourceNumber = 1;
    private readonly List<Button> _scaleButtons = [];

    /// <summary>Creates one finite viewport and explicit development-only actions around the actual shared control.</summary>
    /// <param name="localization">The window's existing display owner.</param>
    internal ImageZoomPreview(LocalizationController localization)
    {
        _localization = localization;
        View.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
        View.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        View.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        _preview.SetLocalization(localization);
        _preview.SetSource(_bitmap);
        AutomationProperties.SetAutomationId(_preview, "Gallery.ImageZoom.Preview");
        View.Children.Add(_preview);
        var actions = new VariableSizedWrapGrid
        {
            Orientation = Orientation.Horizontal, MaximumRowsOrColumns = 4,
            ItemWidth = 170, ItemHeight = 40, Margin = new Thickness(0, 8, 0, 8)
        };
        actions.Children.Add(Button("State", OnState));
        actions.Children.Add(Button("Continuous", OnContinuous));
        foreach (var button in new[] { Button("Quarter", OnQuarter), Button("Custom", OnCustom), Button("Maximum", OnMaximum), Button("Actual", OnActual) })
        {
            button.IsEnabled = false;
            _scaleButtons.Add(button);
            actions.Children.Add(button);
        }
        actions.Children.Add(Button("Replace", OnReplace));
        actions.Children.Add(Button("Clear", OnClear));
        actions.Children.Add(Button("Language", OnLanguage));
        Grid.SetRow(actions, 1);
        View.Children.Add(actions);
        AutomationProperties.SetAutomationId(_state, "Gallery.ImageZoom.StateValue");
        Grid.SetRow(_state, 2);
        View.Children.Add(_state);
    }

    /// <summary>The same finite image destination retained through navigation and language changes.</summary>
    internal Grid View { get; } = new() { Padding = new Thickness(16), Visibility = Visibility.Collapsed };

    /// <summary>Builds one localized fixture command with a stable machine identifier.</summary>
    private Button Button(string suffix, RoutedEventHandler handler)
    {
        var button = new Button();
        _localization.Bind(button, ContentControl.ContentProperty, "Gallery.ImageZoom." + suffix);
        AutomationProperties.SetAutomationId(button, "Gallery.ImageZoom." + suffix);
        button.Click += handler;
        return button;
    }

    /// <summary>Records actual native zoom, geometry, offsets and immutable source bytes without changing the view.</summary>
    private void OnState(object sender, RoutedEventArgs args)
    {
        View.UpdateLayout();
        var scroller = (ScrollViewer)FindPart(_preview, "Scroller")!;
        var image = (Image)FindPart(_preview, "PreviewImage")!;
        var mode = (ComboBox)FindPart(_preview, "ZoomModeCombo")!;
        var hash = Convert.ToHexString(SHA256.HashData(_bitmap.PixelBuffer.ToArray()));
        _state.Text = string.Create(CultureInfo.InvariantCulture,
            $"{{\"enabled\":{(_preview.ContinuousZoomEnabled ? "true" : "false")},\"factor\":{_preview.ZoomFactor},\"nativeFactor\":{scroller.ZoomFactor},\"horizontal\":{scroller.HorizontalOffset},\"vertical\":{scroller.VerticalOffset},\"scrollableWidth\":{scroller.ScrollableWidth},\"scrollableHeight\":{scroller.ScrollableHeight},\"imageWidth\":{image.ActualWidth},\"imageHeight\":{image.ActualHeight},\"rasterizationScale\":{View.XamlRoot.RasterizationScale},\"sourceNumber\":{_sourceNumber},\"sourceIdentity\":{RuntimeHelpers.GetHashCode(_bitmap)},\"sourceHash\":\"{hash}\",\"sourcePresent\":{(image.Source is not null ? "true" : "false")},\"selectedIndex\":{mode.SelectedIndex},\"optionCount\":{mode.Items.Count},\"caption\":\"{(mode.SelectedItem as ImageZoomOption)?.Label}\"}}");
    }

    /// <summary>Toggles only the optional capability, leaving default consumers unchanged.</summary>
    private void OnContinuous(object sender, RoutedEventArgs args)
    {
        _preview.ContinuousZoomEnabled = !_preview.ContinuousZoomEnabled;
        foreach (var button in _scaleButtons) button.IsEnabled = _preview.ContinuousZoomEnabled;
    }
    /// <summary>Exercises the exact supported minimum factor.</summary>
    private void OnQuarter(object sender, RoutedEventArgs args) => _preview.SetZoomFactor(0.25f);
    /// <summary>Exercises a fractional factor that cannot be confused with an integer enlargement.</summary>
    private void OnCustom(object sender, RoutedEventArgs args) => _preview.SetZoomFactor(1.375f);
    /// <summary>Exercises the exact supported maximum factor.</summary>
    private void OnMaximum(object sender, RoutedEventArgs args) => _preview.SetZoomFactor(16);
    /// <summary>Restores one device pixel per source pixel through the public capability API.</summary>
    private void OnActual(object sender, RoutedEventArgs args) => _preview.SetZoomFactor(1);
    /// <summary>Clears only source presentation while retaining the selected zoom mode.</summary>
    private void OnClear(object sender, RoutedEventArgs args) => _preview.Clear();
    /// <summary>Refreshes retained captions without touching bitmap, pan or zoom state.</summary>
    private void OnLanguage(object sender, RoutedEventArgs args)
        => _localization.Language.SetLanguage(_localization.Language.IsPseudoLocalized ? "en-US" : "qps-ploc");

    /// <summary>Replaces the source with a complete narrow strip while retaining the same image control.</summary>
    private void OnReplace(object sender, RoutedEventArgs args)
    {
        _sourceNumber++;
        _bitmap = _sourceNumber % 2 == 0 ? CreateImage(416, 43) : CreateImage(800, 480);
        _preview.SetSource(_bitmap);
    }

    /// <summary>Finds a current named template part only inside this owned fixture.</summary>
    private static FrameworkElement? FindPart(DependencyObject root, string name)
    {
        if (root is FrameworkElement element && element.Name == name) return element;
        for (var index = 0; index < VisualTreeHelper.GetChildrenCount(root); index++)
            if (FindPart(VisualTreeHelper.GetChild(root, index), name) is { } match) return match;
        return null;
    }

    /// <summary>Builds exact RGBA pixels with an opaque red perimeter and alpha-varying interior.</summary>
    private static WriteableBitmap CreateImage(int width, int height)
    {
        var rgba = new byte[checked(width * height * 4)];
        for (var y = 0; y < height; y++)
        for (var x = 0; x < width; x++)
        {
            var offset = (y * width + x) * 4;
            var border = x < 4 || y < 4 || x >= width - 4 || y >= height - 4;
            rgba[offset] = border ? (byte)255 : (byte)(x % 256);
            rgba[offset + 1] = border ? (byte)0 : (byte)(y % 256);
            rgba[offset + 2] = border ? (byte)0 : (byte)180;
            rgba[offset + 3] = border ? (byte)255 : (byte)((x / 32) % 3 * 127);
        }
        return BitmapHelper.CreateFromRgba(width, height, rgba);
    }
}
