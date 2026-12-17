// SPDX-License-Identifier: 0BSD

using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Slfx77.Multitool.Core.Localization;
using Windows.Foundation;
using Windows.System;

namespace Slfx77.Multitool.WinUI.Browsing;

/// <summary>A lightweight location in the virtualized search list. Identical display names retain distinct targets.</summary>
public sealed class BrowserLocationChoice
{
    // A visual hint for hosts that don't say which locations are containers. The original node and index always determine navigation.
    private static readonly HashSet<string> ArchiveSuffixes = new(StringComparer.OrdinalIgnoreCase)
    {
        ".ba2", ".bsa", ".cab", ".omt", ".pak", ".pre", ".psx", ".wad", ".zip"
    };

    private readonly bool? _isContainer;

    internal BrowserLocationChoice(string name, int index, bool? isContainer = null) => (Name, Index, _isContainer) = (name, index, isContainer);
    /// <summary>The displayed folder or archive name.</summary>
    public string Name { get; }

    /// <summary>Folder or compressed folder glyph for the inline and overflow labels.</summary>
    public string Glyph => _isContainer ?? ArchiveSuffixes.Contains(Path.GetExtension(Name)) ? "\uE7B8" : "\uE8B7";

    internal int Index { get; }
}

/// <summary>One row of single-click locations, with a searchable list when the row would overflow.</summary>
public sealed partial class BrowserLocationChips : UserControl
{
    private static readonly Size Unbounded = new(double.PositiveInfinity, double.PositiveInfinity);
    private BrowserLocationChoice[] _items = [];
    private Action<int>? _open;
    private Func<int, FrameworkElement>? _content;
    private readonly List<Button> _buttons = [];
    private string? _idPrefix;

    /// <summary>Creates the folder row. A host can supply localized labels with the shared string catalog.</summary>
    public BrowserLocationChips()
    {
        InitializeComponent();
        Visibility = Visibility.Collapsed;
        SetCaptions(SharedStrings.Create());
        SizeChanged += (_, args) => Fit(args.NewSize.Width);
        Loaded += (_, _) => Fit(ActualWidth);
        MoreLabel.SizeChanged += (_, args) =>
        {
            if (args.NewSize.Width > 0)
            {
                Fit(ActualWidth);
            }
        };
        Popup.Opened += (_, _) =>
        {
            Find.Text = string.Empty;
            Filter();
            Find.Focus(FocusState.Programmatic);
        };
        Popup.Closed += (_, _) => Locations.ItemsSource = null;
    }

    /// <summary>Total child count, independent of the number of inline buttons.</summary>
    public int Count => _items.Length;

    /// <summary>Sets the overflow captions, including the search field's accessible name.</summary>
    public void SetCaptions(IStringCatalog strings)
    {
        ArgumentNullException.ThrowIfNull(strings);
        BindCaptions((target, property, render) => target.SetValue(property, render(strings)));
    }

    internal void BindCaptions(Action<DependencyObject, DependencyProperty, Func<IStringCatalog, string>> bind)
    {
        bind(MoreLabel, TextBlock.TextProperty, strings => strings.GetString("Browser.MoreLocations"));
        bind(More, AutomationProperties.NameProperty, strings => strings.GetString("Browser.MoreLocations"));
        bind(Find, TextBox.PlaceholderTextProperty, strings => strings.GetString("Browser.FindLocation"));
        bind(Find, AutomationProperties.NameProperty, strings => strings.GetString("Browser.FindLocation"));
        bind(Empty, TextBlock.TextProperty, strings => strings.GetString("Browser.NoLocations"));
        bind(Locations, AutomationProperties.NameProperty, strings => strings.GetString("Browser.ChildLocations"));
        Fit(ActualWidth);
    }

    /// <summary>Replaces the current location. Only the visible prefix needs native button controls.</summary>
    /// <param name="locations">The child folders and containers in display order.</param>
    /// <param name="label">Reads a location's display name.</param>
    /// <param name="open">Opens a location.</param>
    /// <param name="content">Draws a location's button, or null for its glyph and name.</param>
    /// <param name="automationIdPrefix">Begins each button's automation identity, or null for none.</param>
    /// <param name="isContainer">Whether a location is a file that opens like a folder; null decides by the file type in its name.</param>
    public void Show<TNode>(IReadOnlyList<TNode> locations, Func<TNode, string> label, Action<TNode> open,
        Func<TNode, FrameworkElement>? content = null, string? automationIdPrefix = null, Func<TNode, bool>? isContainer = null) where TNode : class
    {
        ArgumentNullException.ThrowIfNull(locations);
        ArgumentNullException.ThrowIfNull(label);
        ArgumentNullException.ThrowIfNull(open);
        Popup.Hide();
        Locations.ItemsSource = null;
        Chips.Children.Clear();
        _buttons.Clear();
        var nodes = locations.ToArray();
        _items = nodes.Select((node, index) => new BrowserLocationChoice(label(node), index, isContainer?.Invoke(node))).ToArray();
        _open = nodes.Length == 0 ? null : i => open(nodes[i]);
        _content = nodes.Length == 0 || content is null ? null : i => content(nodes[i]);
        _idPrefix = automationIdPrefix;
        Visibility = Count == 0 ? Visibility.Collapsed : Visibility.Visible;
        Fit(ActualWidth);
    }

    // The gallery's folder tree also uses this template. The caller owns the tree's target.
    internal FrameworkElement CreateLocationLabel(string name, double size) =>
        Label(new BrowserLocationChoice(name, -1), size);

    private ContentPresenter Label(BrowserLocationChoice item, double size) => new()
    {
        Content = item,
        ContentTemplate = (DataTemplate)Resources["LocationLabel"],
        FontSize = size
    };

    private Button ButtonAt(int index)
    {
        if (index < _buttons.Count)
        {
            return _buttons[index];
        }
        string name = _items[index].Name;
        var button = new Button
        {
            Content = _content?.Invoke(index) ?? Label(_items[index], 12),
            MinHeight = 32,
            MaxWidth = 240,
            Padding = new Thickness(6, 4, 6, 4)
        };
        AutomationProperties.SetName(button, name);
        if (_idPrefix is not null)
        {
            AutomationProperties.SetAutomationId(button, _idPrefix + name);
        }
        ToolTipService.SetToolTip(button, name);
        button.Click += (_, _) => _open?.Invoke(index);
        _buttons.Add(button);
        return button;
    }

    private void Fit(double width)
    {
        if (width <= 0 || Count == 0)
        {
            return;
        }
        // Measure only up to the first overflow. Reserve space for More only if the whole row cannot fit.
        double used = 0;
        int visible = 0;
        while (visible < Count)
        {
            var button = ButtonAt(visible);
            button.Measure(Unbounded);
            double next = used + (visible == 0 ? 0 : Chips.Spacing) + button.DesiredSize.Width;
            if (next > width)
            {
                break;
            }
            used = next;
            visible++;
        }
        if (visible < Count)
        {
            More.Visibility = Visibility.Visible;
            More.Measure(Unbounded);
            while (visible > 0 && used + Chips.Spacing + More.DesiredSize.Width > width)
            {
                used -= _buttons[--visible].DesiredSize.Width + (visible == 0 ? 0 : Chips.Spacing);
            }
        }
        else
        {
            Popup.Hide();
            More.Visibility = Visibility.Collapsed;
        }
        while (Chips.Children.Count > visible)
        {
            Chips.Children.RemoveAt(Chips.Children.Count - 1);
        }
        while (Chips.Children.Count < visible)
        {
            Chips.Children.Add(_buttons[Chips.Children.Count]);
        }
        Chips.Visibility = visible == 0 ? Visibility.Collapsed : Visibility.Visible;
    }

    private void OnSearch(object sender, TextChangedEventArgs args) => Filter();

    private void Filter()
    {
        string query = Find.Text.Trim();
        var matches = query.Length == 0 ? _items :
            _items.Where(item => item.Name.Contains(query, StringComparison.CurrentCultureIgnoreCase)).ToArray();
        Locations.ItemsSource = matches;
        Empty.Visibility = matches.Length == 0 ? Visibility.Visible : Visibility.Collapsed;
        if (matches.Length > 0)
        {
            Locations.ScrollIntoView(matches[0]);
        }
    }

    private void OnSearchKeyDown(object sender, KeyRoutedEventArgs args)
    {
        if (Locations.Items.Count == 0)
        {
            return;
        }
        if (args.Key == VirtualKey.Enter)
        {
            args.Handled = true;
            Open((BrowserLocationChoice)Locations.Items[0]);
        }
        else if (args.Key == VirtualKey.Down && Locations.ContainerFromIndex(0) is ListViewItem first)
        {
            args.Handled = first.Focus(FocusState.Keyboard);
        }
    }

    private void OnItemClick(object sender, ItemClickEventArgs args) => Open((BrowserLocationChoice)args.ClickedItem);

    private void Open(BrowserLocationChoice choice)
    {
        Popup.Hide();
        _open?.Invoke(choice.Index);
    }
}
