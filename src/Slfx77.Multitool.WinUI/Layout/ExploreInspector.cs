// SPDX-License-Identifier: 0BSD
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;

namespace Slfx77.Multitool.WinUI.Layout;

/// <summary>Retains one vertical inspector per tab, with a compact picker when the tab labels cannot fit.</summary>
public sealed partial class ExploreInspector : UserControl
{
    private readonly SelectorBar _tabs = new();
    private readonly ComboBox _picker = new() { HorizontalAlignment = HorizontalAlignment.Stretch, MinWidth = 0 };
    private readonly Grid _pages = new();
    private bool _changing;

    /// <summary>Supplies localized tab names and content owned by the calling application.</summary>
    public ExploreInspector(string accessibleName, string automationPrefix, params (string Name, UIElement Body)[] pages)
    {
        ArgumentNullException.ThrowIfNull(pages);
        if (pages.Length == 0) throw new ArgumentException("At least one page is required.", nameof(pages));
        var grid = new Grid { RowSpacing = 12 };
        grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        grid.RowDefinitions.Add(new RowDefinition());
        Grid.SetRow(_pages, 1);
        grid.Children.Add(_tabs);
        grid.Children.Add(_picker);
        grid.Children.Add(_pages);
        Content = grid;
        AutomationProperties.SetName(_picker, accessibleName);
        AutomationProperties.SetName(_tabs, accessibleName);
        AutomationProperties.SetAutomationId(_picker, automationPrefix + ".Picker");
        AutomationProperties.SetAutomationId(_tabs, automationPrefix + ".Tabs");
        foreach (var (name, body) in pages)
        {
            _picker.Items.Add(name);
            var tab = new SelectorBarItem { Text = name };
            if (Application.Current.Resources.TryGetValue("ExploreChoiceStyle", out var style)) tab.Style = (Style)style;
            AutomationProperties.SetAutomationId(tab, automationPrefix + ".Tab" + _tabs.Items.Count);
            _tabs.Items.Add(tab);
            _pages.Children.Add(new ScrollViewer
            {
                Content = body, HorizontalScrollMode = ScrollMode.Disabled,
                HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled
            });
        }

        _picker.SelectionChanged += (_, _) => Select(_picker.SelectedIndex);
        _tabs.SelectionChanged += (_, _) => Select(_tabs.SelectedItem is { } tab ? _tabs.Items.IndexOf(tab) : -1);
        Select(0);
        _tabs.Measure(new Windows.Foundation.Size(double.PositiveInfinity, double.PositiveInfinity));
        var desired = _tabs.DesiredSize.Width;
        SizeChanged += (_, args) =>
        {
            bool compact = args.NewSize.Width < Math.Max(desired, 76 * pages.Length);
            _tabs.Visibility = compact ? Visibility.Collapsed : Visibility.Visible;
            _picker.Visibility = compact ? Visibility.Visible : Visibility.Collapsed;
        };
        _picker.Visibility = Visibility.Collapsed;
    }

    /// <summary>The active page in the order supplied to the constructor.</summary>
    public int SelectedIndex { get; private set; } = -1;

    /// <summary>Raised once after a page change from either selector or a call to Select.</summary>
    public event EventHandler? SelectionChanged;

    /// <summary>Shows one page without replacing the controls, selection or scroll offsets of the others.</summary>
    public void Select(int index)
    {
        if (_changing || index < 0 || index >= _pages.Children.Count) return;
        bool changed = index != SelectedIndex;
        _changing = true;
        try
        {
            _picker.SelectedIndex = index;
            _tabs.SelectedItem = _tabs.Items[index];
            for (var i = 0; i < _pages.Children.Count; i++)
                _pages.Children[i].Visibility = i == index ? Visibility.Visible : Visibility.Collapsed;
        }
        finally { _changing = false; }
        SelectedIndex = index;
        if (changed) { SelectionChanged?.Invoke(this, EventArgs.Empty); }
    }
}
