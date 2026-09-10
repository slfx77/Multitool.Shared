using System.Runtime.CompilerServices;
using System.Text.Json;
using CommunityToolkit.WinUI.Controls;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Slfx77.Multitool.WinUI.Images;
using Slfx77.Multitool.WinUI.Layout;
using Slfx77.Multitool.WinUI.Localization;

namespace Slfx77.Multitool.ControlGallery;

/// <summary>Measures real retained image controls while exercising two- and three-pane width constraints.</summary>
internal sealed class PaneWidthPreview
{
    private readonly Grid _two = new() { Margin = new Thickness(8) };
    private readonly Grid _three = new() { Margin = new Thickness(12) };
    private readonly ImagePreviewControl _image = new() { ContinuousZoomEnabled = true, FilteringEnabled = true };
    private readonly TextBox _state = new() { IsReadOnly = true, MaxHeight = 80, TextWrapping = TextWrapping.Wrap };
    private readonly TextBox _search = new() { Text = "retained search" };
    private readonly ListView _list = new() { ItemsSource = new[] { "texture.png", "voice.wav" }, SelectedIndex = 0 };
    private readonly LocalizationController _localization;

    /// <summary>Creates actual production splitters, image controls and width controllers without copied layout algorithms.</summary>
    /// <param name="localization">The owning window's current display-language controller.</param>
    internal PaneWidthPreview(LocalizationController localization)
    {
        _localization = localization;
        View.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
        View.RowDefinitions.Add(new RowDefinition { Height = new GridLength(130) });
        View.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        View.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        _two.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(360), MinWidth = 280 });
        _two.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(8) });
        _two.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star), MinWidth = 420 });
        var navigation = new StackPanel { Spacing = 8 };
        AutomationProperties.SetAutomationId(_search, "Gallery.Panes.Search");
        AutomationProperties.SetAutomationId(_list, "Gallery.Panes.List");
        navigation.Children.Add(_search);
        navigation.Children.Add(_list);
        _two.Children.Add(Card(navigation, "Gallery.Panes.Tree", 0));
        _two.Children.Add(Splitter("Gallery.Panes.Splitter", 1));
        _image.SetLocalization(localization);
        _image.SetSource(BitmapHelper.CreateFromRgba(1600, 1000, new byte[1600 * 1000 * 4]));
        _two.Children.Add(Card(_image, "Gallery.Panes.Preview", 2));
        _ = new PanelWidthClamp(_two, _two.ColumnDefinitions[0], _two.ColumnDefinitions[2]);
        View.Children.Add(_two);
        _three.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(360), MinWidth = 160 });
        _three.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(8) });
        _three.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star), MinWidth = 220 });
        _three.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(8) });
        _three.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(220), MinWidth = 160 });
        _three.Children.Add(Card(new TextBlock { Text = "Left" }, "Gallery.Panes.Left", 0));
        _three.Children.Add(Splitter("Gallery.Panes.LeftSplitter", 1));
        _three.Children.Add(Card(new TextBlock { Text = "Middle" }, "Gallery.Panes.Middle", 2));
        _three.Children.Add(Splitter("Gallery.Panes.RightSplitter", 3));
        _three.Children.Add(Card(new TextBlock { Text = "Right" }, "Gallery.Panes.Right", 4));
        _ = new PanelWidthClamp(_three, _three.ColumnDefinitions[0], _three.ColumnDefinitions[2], _three.ColumnDefinitions[4]);
        Grid.SetRow(_three, 1);
        View.Children.Add(_three);
        var commands = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8 };
        commands.Children.Add(Command("State", OnState));
        commands.Children.Add(Command("Language", OnLanguage));
        Grid.SetRow(commands, 2);
        View.Children.Add(commands);
        AutomationProperties.SetAutomationId(_state, "Gallery.Panes.StateValue");
        Grid.SetRow(_state, 3);
        View.Children.Add(_state);
    }

    /// <summary>The retained fixture, with both nested padding and margin around its constrained grids.</summary>
    internal Grid View { get; } = new() { Padding = new Thickness(4), Visibility = Visibility.Collapsed };

    /// <summary>Creates a standard shared card in the requested column.</summary>
    private static Border Card(UIElement child, string id, int column)
    {
        var card = new Border { Child = child, Padding = new Thickness(12), Style = (Style)Application.Current.Resources["MultitoolCardBorderStyle"] };
        AutomationProperties.SetAutomationId(card, id);
        Grid.SetColumn(card, column);
        return card;
    }

    /// <summary>Creates the actual shared Toolkit splitter with an invariant native-test identifier.</summary>
    private static GridSplitter Splitter(string id, int column)
    {
        var splitter = new GridSplitter { Style = (Style)Application.Current.Resources["MultitoolColumnSplitterStyle"] };
        AutomationProperties.SetAutomationId(splitter, id);
        Grid.SetColumn(splitter, column);
        return splitter;
    }

    /// <summary>Builds a localized development command without adding product strings.</summary>
    private Button Command(string suffix, RoutedEventHandler handler)
    {
        var button = new Button();
        _localization.Bind(button, ContentControl.ContentProperty, "Gallery.ImageZoom." + suffix);
        AutomationProperties.SetAutomationId(button, "Gallery.Panes." + suffix);
        button.Click += handler;
        return button;
    }

    /// <summary>Changes only the window's display language to exercise wider retained captions.</summary>
    private void OnLanguage(object sender, RoutedEventArgs args)
        => _localization.Language.SetLanguage(_localization.Language.IsPseudoLocalized ? "en-US" : "qps-ploc");

    /// <summary>Records current native geometry and retained state after layout has settled.</summary>
    private void OnState(object sender, RoutedEventArgs args)
    {
        View.UpdateLayout();
        var image = (Image)Find(_image, "PreviewImage")!;
        var zoom = Find(_image, "ZoomModeCombo")!;
        var filter = Find(_image, "FilteringCheckbox")!;
        var dimensions = Find(_image, "DimensionsText")!;
        _state.Text = JsonSerializer.Serialize(new
        {
            rootWidth = View.XamlRoot.Size.Width,
            two = _two.ColumnDefinitions.Select(c => new { width = c.ActualWidth, minimum = c.MinWidth, kind = c.Width.GridUnitType.ToString() }),
            three = _three.ColumnDefinitions.Select(c => new { width = c.ActualWidth, minimum = c.MinWidth, kind = c.Width.GridUnitType.ToString() }),
            grid = Bounds(_two), zoom = Bounds(zoom), filter = Bounds(filter), dimensions = Bounds(dimensions),
            minimumHeaderWidth = zoom.ActualWidth + 12 + filter.ActualWidth + 12 + dimensions.ActualWidth + 26,
            previewAllocationRight = View.XamlRoot.Size.Width - View.Padding.Right - _two.Margin.Right,
            source = RuntimeHelpers.GetHashCode(image.Source), factor = _image.ZoomFactor,
            search = _search.Text, selected = _list.SelectedIndex
        });
    }

    /// <summary>Expresses an owned control's bounds in window coordinates for exact clipping checks.</summary>
    private static object Bounds(FrameworkElement element)
    {
        var origin = element.TransformToVisual(null).TransformPoint(default);
        return new { x = origin.X, y = origin.Y, width = element.ActualWidth, height = element.ActualHeight };
    }

    /// <summary>Finds a named part only within the actual retained image control.</summary>
    private static FrameworkElement? Find(DependencyObject root, string name)
    {
        if (root is FrameworkElement element && element.Name == name) return element;
        for (var index = 0; index < VisualTreeHelper.GetChildrenCount(root); index++)
            if (Find(VisualTreeHelper.GetChild(root, index), name) is { } match) return match;
        return null;
    }
}
