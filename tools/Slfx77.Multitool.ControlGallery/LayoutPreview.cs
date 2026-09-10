using CommunityToolkit.WinUI.Controls;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Slfx77.Multitool.WinUI.Localization;

namespace Slfx77.Multitool.ControlGallery;

/// <summary>Displays the shared AWT panels and native resizing, text-entry and dialog styles.</summary>
internal sealed class LayoutPreview
{
    private readonly LocalizationController _localization;

    /// <summary>Creates a retained layout fixture using the production resource dictionary and Toolkit splitters.</summary>
    /// <param name="localization">The gallery window's existing display-language controller.</param>
    internal LayoutPreview(LocalizationController localization)
    {
        _localization = localization;
        View.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(220), MinWidth = 160, MaxWidth = 400 });
        View.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(8) });
        View.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star), MinWidth = 220 });
        var navigation = new StackPanel { Spacing = 12, Padding = new Thickness(12) };
        navigation.Children.Add(Label("Gallery.Layout.Assets"));
        var search = new TextBox { Style = Style("MultitoolIoTextBoxStyle") };
        _localization.Bind(search, TextBox.PlaceholderTextProperty, "Gallery.Layout.Search");
        AutomationProperties.SetAutomationId(search, "Gallery.Layout.Search");
        navigation.Children.Add(search);
        var list = new ListView { ItemsSource = new[] { "scene.mesh", "texture.png", "voice.wav" }, SelectedIndex = 0 };
        navigation.Children.Add(list);
        View.Children.Add(Card(navigation, "Gallery.Layout.AssetPanel"));
        var column = new GridSplitter { Style = Style("MultitoolColumnSplitterStyle") };
        AutomationProperties.SetAutomationId(column, "Gallery.Layout.ColumnSplitter");
        _localization.Bind(column, AutomationProperties.NameProperty, "Gallery.Layout.ResizeColumns");
        Grid.SetColumn(column, 1);
        View.Children.Add(column);

        var content = new Grid();
        content.RowDefinitions.Add(new RowDefinition { Height = new GridLength(2, GridUnitType.Star), MinHeight = 160 });
        content.RowDefinitions.Add(new RowDefinition { Height = new GridLength(8) });
        content.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star), MinHeight = 100 });
        Grid.SetColumn(content, 2);
        View.Children.Add(content);
        var preview = new StackPanel { Spacing = 12, Padding = new Thickness(12) };
        preview.Children.Add(Label("Gallery.Layout.Preview"));
        var path = new TextBox { Text = "scene.mesh", IsReadOnly = true, Style = Style("MultitoolIoTextBoxStyle") };
        AutomationProperties.SetAutomationId(path, "Gallery.Layout.SourcePath");
        preview.Children.Add(path);
        var help = new Button();
        _localization.Bind(help, ContentControl.ContentProperty, "Gallery.Layout.Help");
        AutomationProperties.SetAutomationId(help, "Gallery.Layout.Help");
        help.Click += OnHelp;
        preview.Children.Add(help);
        content.Children.Add(Card(preview, "Gallery.Layout.PreviewPanel"));
        var row = new GridSplitter { Style = Style("MultitoolRowSplitterStyle") };
        AutomationProperties.SetAutomationId(row, "Gallery.Layout.RowSplitter");
        _localization.Bind(row, AutomationProperties.NameProperty, "Gallery.Layout.ResizeRows");
        Grid.SetRow(row, 1);
        content.Children.Add(row);
        var details = Card(Label("Gallery.Layout.Properties"), "Gallery.Layout.PropertiesPanel");
        details.Padding = new Thickness(12);
        Grid.SetRow(details, 2);
        content.Children.Add(details);
    }

    /// <summary>The same mounted panel hierarchy retained across gallery navigation.</summary>
    internal Grid View { get; } = new() { Padding = new Thickness(16), Visibility = Visibility.Collapsed };

    /// <summary>Resolves an actual production style after the application's dictionaries have loaded.</summary>
    /// <param name="key">The shared dictionary key.</param>
    /// <returns>The shared style instance.</returns>
    private static Style Style(string key) => (Style)Application.Current.Resources[key];

    /// <summary>Creates a localized heading without retaining a separate string catalog.</summary>
    /// <param name="key">The gallery caption key.</param>
    /// <returns>The heading bound to the window's existing controller.</returns>
    private TextBlock Label(string key)
    {
        var label = new TextBlock { TextWrapping = TextWrapping.Wrap };
        _localization.Bind(label, TextBlock.TextProperty, key);
        return label;
    }

    /// <summary>Frames a fixture using the unchanged shared AWT card appearance.</summary>
    /// <param name="child">The fixture content.</param>
    /// <param name="id">The invariant automation identifier.</param>
    /// <returns>The shared-style card.</returns>
    private static Border Card(UIElement child, string id)
    {
        var card = new Border { Child = child, Style = Style("MultitoolCardBorderStyle") };
        AutomationProperties.SetAutomationId(card, id);
        return card;
    }

    /// <summary>Shows a derived dialog with the actual native WinUI style used by application dialogs.</summary>
    /// <param name="sender">The fixture's Help button.</param>
    /// <param name="args">The native button invocation.</param>
    private async void OnHelp(object sender, RoutedEventArgs args)
    {
        var dialog = new GalleryHelpDialog
        {
            XamlRoot = View.XamlRoot,
            RequestedTheme = View.ActualTheme,
            Style = Style("MultitoolContentDialogStyle")
        };
        _localization.Bind(dialog, ContentDialog.TitleProperty, "Gallery.Layout.Help");
        _localization.Bind(dialog, ContentDialog.CloseButtonTextProperty, "Gallery.Layout.Close");
        dialog.Content = Label("Gallery.Layout.DialogText");
        await dialog.ShowAsync();
    }
}
