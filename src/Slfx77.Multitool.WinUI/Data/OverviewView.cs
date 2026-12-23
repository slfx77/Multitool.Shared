// SPDX-License-Identifier: 0BSD
// Owned BMT adaptation; see NOTICE.md in this folder for source provenance.

using Slfx77.Multitool.WinUI.Styles;
using System.Globalization;
using Microsoft.UI.Text;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Automation.Peers;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Slfx77.Multitool.Core.Documents;
using Slfx77.Multitool.Core.Presentation.DataTabs;
using Slfx77.Multitool.WinUI.Code;
using Slfx77.Multitool.WinUI.Localization;
using WinRT;

namespace Slfx77.Multitool.WinUI.Data;

/// <summary>
///     The Data Overview: a search through the counts and Copy summary, the opened file's facts in one card, and its counts
///     in cards dealt over as many columns as fit. Everything scrolls together.
/// </summary>
/// <remarks>Use the control on its window's UI thread.</remarks>
[GeneratedWinRTExposedType]
public sealed partial class OverviewView : UserControl
{
    private const double ThreeColumns = 720;
    private const double TwoColumns = 480;

    private readonly StackPanel _breakdown = new() { Spacing = 12 };
    private readonly ContentPresenter _commands = new() { Visibility = Visibility.Collapsed };
    private readonly Button _copy = new();
    private readonly FontFamily _countFont = new("Consolas");
    private readonly Border _factsCard;
    private readonly Grid _factsGrid = new() { ColumnSpacing = 20 };
    private readonly Grid _head = new() { ColumnSpacing = 8, Margin = new Thickness(0, 0, 0, 16), Visibility = Visibility.Collapsed };
    private readonly TextBlock _heading = new() { FontSize = 13, FontWeight = FontWeights.SemiBold, Margin = new Thickness(0, 0, 0, 16), Visibility = Visibility.Collapsed };
    private readonly TextBox _search = new();
    private readonly TextBlock _status = new() { Style = (Style)Application.Current.Resources["ExploreMetadataStyle"], VerticalAlignment = VerticalAlignment.Center };
    private int _columns = OverviewLayout.Columns;
    private IReadOnlyList<OverviewFact> _facts = [];
    private IFormatProvider? _formatProvider;
    private IReadOnlyList<OverviewGroup> _groups = [];
    private DocumentText? _headingText;
    private LocalizationController? _localization;

    /// <summary>Creates the empty view; every part stays hidden until it has something to show.</summary>
    public OverviewView()
    {
        var card = (Style)Application.Current.Resources["MultitoolOverviewGroupCardStyle"];
        _factsCard = new Border { Style = card, Margin = new Thickness(0, 0, 0, 16), Child = _factsGrid, Visibility = Visibility.Collapsed };
        AutomationProperties.SetAutomationId(_factsCard, "Data.Overview.Facts");
        AutomationProperties.SetAutomationId(_search, "Data.Overview.Search");
        AutomationProperties.SetAutomationId(_copy, "Data.Overview.Copy");
        AutomationProperties.SetAutomationId(_heading, "Data.Overview.Heading");
        AutomationProperties.SetAutomationId(_breakdown, "Data.Overview.Breakdown");
        AutomationProperties.SetHeadingLevel(_heading, AutomationHeadingLevel.Level2);
        AutomationProperties.SetLiveSetting(_status, AutomationLiveSetting.Polite);
        _head.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star), MaxWidth = 340 });
        _head.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        _head.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        _head.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        FrameworkElement[] parts = [_search, _status, _commands, _copy];
        for (int column = 0; column < parts.Length; column++)
        {
            Grid.SetColumn(parts[column], column);
            _head.Children.Add(parts[column]);
        }
        _search.TextChanged += (_, _) => Draw();
        _copy.Click += (_, _) => Copy();
        var page = new StackPanel { Padding = new Thickness(12, 12, 12, 16) };
        foreach (FrameworkElement part in new FrameworkElement[] { _head, _factsCard, _heading, _breakdown })
        {
            page.Children.Add(part);
        }
        Content = new ScrollViewer { VerticalScrollBarVisibility = ScrollBarVisibility.Auto, Content = page };
        SizeChanged += (_, args) =>
        {
            int columns = args.NewSize.Width >= ThreeColumns ? OverviewLayout.Columns : args.NewSize.Width >= TwoColumns ? 2 : 1;
            if (columns == _columns)
            {
                return;
            }
            _columns = columns;
            DrawFacts();
            Draw();
        };
    }

    /// <summary>Raised with a count's own target when the person opens it.</summary>
    public event EventHandler<object>? CountInvoked;

    /// <summary>The application's own command before Copy summary, such as a list of record types to open; null for none.</summary>
    public UIElement? Commands
    {
        get => _commands.Content as UIElement;
        set
        {
            _commands.Content = value;
            _commands.Visibility = value is null ? Visibility.Collapsed : Visibility.Visible;
        }
    }

    /// <summary>Whether the search and Copy summary are offered. An application that leaves them out sets this once.</summary>
    public bool ShowsCommands { get; set; } = true;

    /// <summary>Connects the window's localization owner. Call it once before the first facts or counts.</summary>
    /// <param name="localization">The window's localization owner, borrowed.</param>
    /// <exception cref="InvalidOperationException">The view already has a different owner.</exception>
    public void Initialize(LocalizationController localization)
    {
        ArgumentNullException.ThrowIfNull(localization);
        if (_localization is not null)
        {
            if (!ReferenceEquals(_localization, localization))
            {
                throw new InvalidOperationException("The Overview already has a different localization owner.");
            }

            return;
        }

        _localization = localization;
        Localization.Localization.SetContext(this, localization);
        localization.BindShared(_search, TextBox.PlaceholderTextProperty, "Data.Overview.Find");
        localization.BindShared(_search, AutomationProperties.NameProperty, "Data.Overview.Find");
        localization.BindShared(_copy, ContentControl.ContentProperty, "Data.Overview.Copy");
    }

    /// <summary>Shows the opened file's facts; an empty list hides the card.</summary>
    /// <param name="facts">The facts, filled down one column after the other.</param>
    public void SetFacts(IReadOnlyList<OverviewFact> facts)
    {
        ArgumentNullException.ThrowIfNull(facts);
        foreach (var fact in facts)
        {
            ArgumentNullException.ThrowIfNull(fact, nameof(facts));
        }

        Owner();
        _facts = facts;
        DrawFacts();
    }

    /// <summary>Shows the count cards; counts of zero and cards without a count are left out.</summary>
    /// <param name="groups">The cards.</param>
    /// <param name="heading">The line over the cards, or null.</param>
    /// <param name="formatProvider">The format of the numbers, or null for the language's.</param>
    public void SetGroups(IReadOnlyList<OverviewGroup> groups, DocumentText? heading = null,
        IFormatProvider? formatProvider = null)
    {
        ArgumentNullException.ThrowIfNull(groups);
        var localization = Owner();
        (_groups, _headingText, _formatProvider) = (groups, heading, formatProvider);
        _heading.Visibility = heading is null ? Visibility.Collapsed : Visibility.Visible;
        if (heading is not null)
        {
            BindText(localization, _heading, heading);
        }
        _head.Visibility = ShowsCommands && groups.Any(static group => group is not null && OverviewLayout.IsShown(group)) ? Visibility.Visible : Visibility.Collapsed;
        Draw();
    }

    /// <summary>Empties the view and its search.</summary>
    public void Clear()
    {
        (_facts, _groups, _headingText) = ([], [], null);
        _search.Text = string.Empty;
        _factsGrid.Children.Clear();
        _breakdown.Children.Clear();
        _factsCard.Visibility = _heading.Visibility = _head.Visibility = Visibility.Collapsed;
    }

    private void Copy()
    {
        var strings = Owner().Language.Catalog;
        CodeView.Copy(OverviewSearch.Summary(_facts, _headingText, _groups, strings, _formatProvider));
        Owner().BindShared(_status, TextBlock.TextProperty, "Data.Overview.Copied");
    }

    private void DrawFacts()
    {
        if (_localization is not { } localization)
        {
            return;
        }
        _factsGrid.Children.Clear();
        _factsGrid.ColumnDefinitions.Clear();
        var columns = OverviewLayout.FillColumns(_facts, _columns == OverviewLayout.Columns ? _columns : 1).Where(column => column.Count > 0).ToArray();
        int index = 0;
        for (int column = 0; column < columns.Length; column++)
        {
            _factsGrid.ColumnDefinitions.Add(new ColumnDefinition());
            var panel = new StackPanel { Spacing = 4 };
            Grid.SetColumn(panel, column);
            foreach (var fact in columns[column])
            {
                panel.Children.Add(BuildFact(fact, index++, localization));
            }
            _factsGrid.Children.Add(panel);
        }

        _factsCard.Visibility = _facts.Count > 0 ? Visibility.Visible : Visibility.Collapsed;
    }

    private void Draw()
    {
        if (_localization is not { } localization)
        {
            return;
        }
        string query = _search.Text.Trim();
        var shown = OverviewSearch.Filter(_groups, query, localization.Language.Catalog, _formatProvider);
        int matches = shown.Sum(group => group.Counts.Count);
        if (query.Length == 0)
        {
            localization.Bind(_status, TextBlock.TextProperty, static _ => string.Empty);
        }
        else
        {
            localization.Bind(_status, TextBlock.TextProperty, matches switch
            {
                0 => localization.Shared("Data.Overview.NoMatches"),
                1 => localization.Shared("Data.Overview.OneMatch"),
                _ => localization.SharedFormat("Data.Overview.Matches", matches)
            });
        }

        _breakdown.Children.Clear();
        int index = 0;
        var dealt = OverviewLayout.DealCards(shown, _columns);
        if (dealt.Any(static column => column.Count > 0))
        {
            var grid = new Grid { ColumnSpacing = 16 };
            for (int column = 0; column < dealt.Count; column++)
            {
                grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
                var stack = new StackPanel { Spacing = 12 };
                Grid.SetColumn(stack, column);
                foreach (var group in dealt[column])
                {
                    stack.Children.Add(BuildCard(group, index++, localization));
                }
                grid.Children.Add(stack);
            }
            _breakdown.Children.Add(grid);
        }

        foreach (var group in OverviewLayout.SpanningCards(shown))
        {
            _breakdown.Children.Add(BuildCard(group, index++, localization));
        }
    }

    // The label takes its own width and the value the rest of its column, so a long value (a source path) ends in
    // an ellipsis and shows whole in its tooltip. Side by side in a horizontal stack the value was never narrowed
    // and the column's edge cut it mid-word.
    private static Grid BuildFact(OverviewFact fact, int index, LocalizationController localization)
    {
        var id = "Data.Overview.Fact." + index.ToString(CultureInfo.InvariantCulture);
        var label = new TextBlock { FontWeight = FontWeights.SemiBold }.Paint(TextBlock.ForegroundProperty, "TextFillColorSecondaryBrush");
        BindText(localization, label, fact.Label);
        var value = new TextBlock { Text = fact.Value, TextTrimming = TextTrimming.CharacterEllipsis, IsTextSelectionEnabled = true };
        value.IsTextTrimmedChanged += static (sender, _) =>
            ToolTipService.SetToolTip(sender, sender.IsTextTrimmed ? sender.Text : null);
        AutomationProperties.SetAutomationId(label, id + ".Label");
        AutomationProperties.SetAutomationId(value, id);
        AutomationProperties.SetLabeledBy(value, label);
        var row = new Grid { ColumnSpacing = 8 };
        row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        Grid.SetColumn(value, 1);
        row.Children.Add(label);
        row.Children.Add(value);
        return row;
    }

    private Border BuildCard(OverviewGroup group, int index, LocalizationController localization)
    {
        var panel = new StackPanel();
        var title = new TextBlock { FontSize = 13, FontWeight = FontWeights.SemiBold, Margin = new Thickness(0, 0, 0, 5) };
        BindText(localization, title, group.Title);
        AutomationProperties.SetHeadingLevel(title, AutomationHeadingLevel.Level3);
        AutomationProperties.SetAutomationId(title, "Data.Overview.Group." + index.ToString(CultureInfo.InvariantCulture));
        panel.Children.Add(title);
        foreach (var count in group.Counts)
        {
            panel.Children.Add(BuildCount(count, localization));
        }
        return new Border { Style = (Style)Application.Current.Resources["MultitoolOverviewGroupCardStyle"], Child = panel };
    }

    private FrameworkElement BuildCount(OverviewCount count, LocalizationController localization)
    {
        var label = new TextBlock { FontSize = 12, LineHeight = 17, LineStackingStrategy = LineStackingStrategy.BlockLineHeight, TextWrapping = TextWrapping.Wrap };
        BindText(localization, label, count.Label);
        var value = new TextBlock { FontSize = 12, FontFamily = _countFont, LineHeight = 17, LineStackingStrategy = LineStackingStrategy.BlockLineHeight };
        long shown = count.Count;
        localization.Bind(value, TextBlock.TextProperty, catalog => shown.ToString("N0", _formatProvider ?? catalog.Culture));
        AutomationProperties.SetLabeledBy(value, label);
        var row = new Grid { ColumnSpacing = 12, Padding = new Thickness(0, 1, 0, 1) };
        row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        Grid.SetColumn(value, 1);
        row.Children.Add(label);
        row.Children.Add(value);
        if (count.Target is not { } target)
        {
            return row;
        }
        var link = new HyperlinkButton
        {
            Content = row,
            Padding = new Thickness(0),
            BorderThickness = new Thickness(0),
            MinHeight = 0,
            HorizontalAlignment = HorizontalAlignment.Stretch,
            HorizontalContentAlignment = HorizontalAlignment.Stretch
        };
        BindName(localization, link, count.Label);
        link.Click += (_, _) => CountInvoked?.Invoke(this, target);
        return link;
    }

    private static void BindText(LocalizationController localization, TextBlock target, DocumentText text)
    {
        localization.Bind(target, TextBlock.TextProperty, catalog => text.Resolve(catalog));
    }

    private static void BindName(LocalizationController localization, HyperlinkButton target, DocumentText text)
    {
        localization.Bind(target, AutomationProperties.NameProperty, catalog => text.Resolve(catalog));
    }

    private LocalizationController Owner()
    {
        if (_localization is null && Localization.Localization.GetContext(this) is { } found)
        {
            Initialize(found);
        }

        return _localization ??
               throw new InvalidOperationException(
                   "Initialize the Overview with its window's localization owner before giving it text.");
    }
}
