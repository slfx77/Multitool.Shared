// SPDX-License-Identifier: 0BSD
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;
using Slfx77.Multitool.Core.Localization;
using Slfx77.Multitool.WinUI.Localization;
using Slfx77.Multitool.WinUI.Styles;
using Windows.System;

namespace Slfx77.Multitool.WinUI.Workspaces;

/// <summary>A list whose order matters, such as a load order. Rows move by their buttons, by dragging or with Alt and the arrow keys.</summary>
public sealed partial class OrderedList : UserControl
{
    private const double RowHeight = 39;
    private readonly LocalizationController _localization;
    private readonly ListView _rows = new() { SelectionMode = ListViewSelectionMode.None, CanDragItems = true, CanReorderItems = true, AllowDrop = true };
    private readonly TextBlock _empty = new();

    /// <summary>Creates an empty list.</summary>
    /// <param name="localization">The window's display language.</param>
    /// <param name="name">Names the list for assistive technology.</param>
    /// <param name="emptyText">The text while the list has no rows.</param>
    /// <param name="automationId">The stable automation identity.</param>
    public OrderedList(LocalizationController localization, Func<IStringCatalog, string> name, Func<IStringCatalog, string> emptyText, string automationId)
    {
        ArgumentNullException.ThrowIfNull(localization);
        ArgumentNullException.ThrowIfNull(name);
        ArgumentNullException.ThrowIfNull(emptyText);
        ArgumentException.ThrowIfNullOrWhiteSpace(automationId);
        _localization = localization;
        localization.Bind(_rows, AutomationProperties.NameProperty, name);
        localization.Bind(_empty, TextBlock.TextProperty, emptyText);
        AutomationProperties.SetAutomationId(_rows, automationId);
        var resources = Application.Current.Resources;
        // Each row draws its own side space and the line below it.
        _rows.ItemContainerStyle = new Style(typeof(ListViewItem)) { BasedOn = (Style)resources["WorkspaceListRowStyle"], Setters = { new Setter(PaddingProperty, new Thickness(0)) } };
        (_rows.Padding, _rows.ItemContainerTransitions) = (new Thickness(0), null);
        _rows.DragItemsCompleted += (_, _) => Renumber(announce: true);
        _empty.Paint(TextBlock.ForegroundProperty, "TextFillColorSecondaryBrush");
        (_empty.HorizontalAlignment, _empty.Margin) = (HorizontalAlignment.Center, new Thickness(8, 24, 8, 24));
        HorizontalContentAlignment = HorizontalAlignment.Stretch;
        VerticalContentAlignment = VerticalAlignment.Stretch;
        Content = new Border
        {
            Child = new Grid { Children = { _rows, _empty } },
            BorderThickness = new Thickness(1)
        }.Paint(Border.BorderBrushProperty, "ExploreDividerBrush").Paint(Border.BackgroundProperty, "ExploreCanvasBrush");
    }

    /// <summary>The names in their order.</summary>
    public IReadOnlyList<string> Names => [.. _rows.Items.Select(NameOf)];

    /// <summary>Whether a check stands in the place of each row's number, for a list whose rows can be left out without removing them.</summary>
    public bool ShowsChecks { get; init; }

    /// <summary>The names of the checked rows in their order, or every name in a list without checks.</summary>
    public IReadOnlyList<string> CheckedNames => ShowsChecks ? [.. _rows.Items.Where(row => ((CheckBox)((Grid)row).Children[0]).IsChecked == true).Select(NameOf)] : Names;

    /// <summary>Raised after the person moved, removed or checked a row.</summary>
    public event EventHandler? Changed;

    /// <summary>Replaces the rows. With checks, every row starts checked.</summary>
    /// <param name="names">The names in their order.</param>
    public void SetNames(IEnumerable<string> names)
    {
        ArgumentNullException.ThrowIfNull(names);
        _rows.Items.Clear();
        foreach (string name in names)
        {
            _rows.Items.Add(Row(name));
        }
        Renumber(announce: false);
    }

    private static string NameOf(object row) => (string)((FrameworkElement)row).Tag;

    private Grid Row(string name)
    {
        var row = new Grid
        {
            Tag = name,
            Height = RowHeight,
            ColumnSpacing = 3,
            Background = new SolidColorBrush(Microsoft.UI.Colors.Transparent),
            Padding = new Thickness(10, 0, 4, 0)
        }.Paint(Grid.BorderBrushProperty, "ExploreDividerBrush");
        foreach (var width in (GridLength[])[new GridLength(24), new GridLength(1, GridUnitType.Star), GridLength.Auto, GridLength.Auto, GridLength.Auto])
        {
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = width });
        }
        var resources = Application.Current.Resources;
        Add(ShowsChecks ? Check(name) : new TextBlock { Style = (Style)resources["CaptionTextBlockStyle"], VerticalAlignment = VerticalAlignment.Center }.Paint(TextBlock.ForegroundProperty, "TextFillColorSecondaryBrush"), 0);
        Add(new TextBlock { Text = name, TextTrimming = TextTrimming.CharacterEllipsis, VerticalAlignment = VerticalAlignment.Center }, 1);
        Add(Command("\uE70E", "OrderedList.MoveUp", () => Move(row, -1)), 2);
        Add(Command("\uE70D", "OrderedList.MoveDown", () => Move(row, 1)), 3);
        Add(Command("\uE711", "OrderedList.Remove", () => Remove(row)), 4);
        row.KeyDown += (_, args) =>
        {
            if (args.Key is not (VirtualKey.Up or VirtualKey.Down) || !args.KeyStatus.IsMenuKeyDown)
            {
                return;
            }
            args.Handled = true;
            Move(row, args.Key == VirtualKey.Up ? -1 : 1);
        };
        return row;

        void Add(FrameworkElement part, int column)
        {
            Grid.SetColumn(part, column);
            row.Children.Add(part);
        }

        Button Command(string glyph, string key, Action run)
        {
            var button = new Button
            {
                Content = new FontIcon { Glyph = glyph, FontSize = 12 },
                Style = (Style)resources["WorkspaceIconButtonStyle"],
                Width = WorkspaceMetrics.ControlHeight,
                Height = WorkspaceMetrics.ControlHeight,
                Padding = new Thickness(0),
                Background = new SolidColorBrush(Microsoft.UI.Colors.Transparent),
                BorderThickness = new Thickness(0)
            };
            button.Resources["ButtonBackgroundDisabled"] = button.Background;
            _localization.Bind(button, AutomationProperties.NameProperty, _localization.SharedFormat(key, name));
            _localization.Bind(button, ToolTipService.ToolTipProperty, _localization.SharedFormat(key, name));
            button.Click += (_, _) => run();
            return button;
        }
    }

    private CheckBox Check(string name)
    {
        var check = new CheckBox { IsChecked = true, MinWidth = 0, VerticalAlignment = VerticalAlignment.Center };
        AutomationProperties.SetName(check, name);
        check.Click += (_, _) => Changed?.Invoke(this, EventArgs.Empty);
        return check;
    }

    private void Move(Grid row, int by)
    {
        int from = _rows.Items.IndexOf(row), to = from + by;
        if (from < 0 || to < 0 || to >= _rows.Items.Count)
        {
            return;
        }
        _rows.Items.RemoveAt(from);
        _rows.Items.Insert(to, row);
        Renumber(announce: true);
        _rows.ScrollIntoView(row);
        // The moved row keeps the focus, on the same command while that still works.
        var command = (Button)row.Children[by < 0 ? 2 : 3];
        _rows.DispatcherQueue.TryEnqueue(() => (command.IsEnabled ? command : (Button)row.Children[by < 0 ? 3 : 2]).Focus(FocusState.Programmatic));
    }

    private void Remove(Grid row)
    {
        _rows.Items.Remove(row);
        Renumber(announce: true);
    }

    private void Renumber(bool announce)
    {
        int count = _rows.Items.Count;
        for (int i = 0; i < count; i++)
        {
            var row = (Grid)_rows.Items[i];
            row.BorderThickness = new Thickness(0, i > 0 ? 1 : 0, 0, 0);
            var parts = row.Children;
            if (parts[0] is TextBlock number)
            {
                number.Text = (i + 1).ToString(System.Globalization.CultureInfo.CurrentCulture);
            }
            (((Button)parts[2]).IsEnabled, ((Button)parts[3]).IsEnabled) = (i > 0, i < count - 1);
        }
        _empty.Visibility = count == 0 ? Visibility.Visible : Visibility.Collapsed;
        if (announce)
        {
            Changed?.Invoke(this, EventArgs.Empty);
        }
    }
}
