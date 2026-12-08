// SPDX-License-Identifier: 0BSD
// Owned BMT adaptation; see NOTICE.md in this folder for source provenance.

using System.Globalization;
using Microsoft.UI.Text;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Automation.Peers;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Slfx77.Multitool.Core.Documents;
using Slfx77.Multitool.Core.Presentation.DataTabs;
using Slfx77.Multitool.WinUI.Localization;
using WinRT;

namespace Slfx77.Multitool.WinUI.Data;

/// <summary>
///     The Data Overview tab's content in BMT's look: a full-width facts card of label and value rows, then an optional
///     heading and the count cards, dealt into three columns, with full-width cards below them.
/// </summary>
/// <remarks>
///     <para>
///         The application supplies <see cref="SetFacts" /> for the facts card, such as File, Size, Format and
///         Endianness, and <see cref="SetGroups" /> for the counts, such as BMT's record categories under its record
///         totals line. <see cref="OverviewLayout" /> places them: the facts fill the card's three columns top to bottom,
///         rows whose count is zero are left out, cards with nothing to count are left out, and the rest are dealt
///         round-robin so the columns stay balanced. A part with nothing to show is collapsed.
///     </para>
///     <para>
///         Captions, titles and the heading are document text: a resource of the window's catalog follows the display
///         language live, as the Data tab captions do, though the tab fills only once per source; raw text, such as a
///         record type the source names, stays as given. Counts are written in the display language's culture unless the
///         application passes its own. Fact values are shown as given. Give the view its window's localization owner
///         with <see cref="Initialize" />, or show it in that window before giving it text.
///     </para>
///     <para>
///         Automation identities: <c>Data.Overview.Fact.&lt;n&gt;</c> on each fact's value and
///         <c>Data.Overview.Fact.&lt;n&gt;.Label</c> on its caption, <c>Data.Overview.Heading</c> on the heading (heading
///         level 2), and <c>Data.Overview.Group.&lt;n&gt;</c> on each card's title (heading level 3), where n is the
///         item's position in the list given. Each value and count is labeled by its caption. The card styles come from
///         the application's resources, which merge the Shared theme (<c>AwtTheme.xaml</c>); the view merges no theme of
///         its own. Use on the UI thread. The partial declaration lets C#/WinRT generate this control's WinRT interface
///         metadata; the class has no other part.
///     </para>
/// </remarks>
[GeneratedWinRTExposedType]
public sealed partial class OverviewView : UserControl
{
    private const double FactValueMaxWidth = 300;

    private readonly StackPanel _breakdown = new() { Spacing = 12 };
    private readonly ScrollViewer _breakdownScroller;
    private readonly Style _cardStyle;
    private readonly FontFamily _countFont = new("Consolas");
    private readonly Border _factsCard;
    private readonly Grid _factsGrid = new() { Padding = new Thickness(12) };
    private LocalizationController? _localization;

    /// <summary>Creates an empty Overview; both parts stay collapsed until they are given something to show.</summary>
    public OverviewView()
    {
        _cardStyle = (Style)Application.Current.Resources["MultitoolOverviewGroupCardStyle"];
        for (var column = 0; column < OverviewLayout.Columns; column++)
        {
            // BMT's file card: two shared columns, then a last column only as wide as its rows.
            _factsGrid.ColumnDefinitions.Add(new ColumnDefinition
            {
                Width = column < OverviewLayout.Columns - 1 ? new GridLength(1, GridUnitType.Star) : GridLength.Auto
            });
        }

        _factsCard = new Border
        {
            Style = (Style)Application.Current.Resources["MultitoolCardBorderStyle"],
            Padding = new Thickness(8),
            Margin = new Thickness(0, 0, 0, 16),
            Child = _factsGrid,
            Visibility = Visibility.Collapsed
        };
        AutomationProperties.SetAutomationId(_factsCard, "Data.Overview.Facts");
        _breakdownScroller = new ScrollViewer
        {
            VerticalScrollBarVisibility = ScrollBarVisibility.Auto, Content = _breakdown, Visibility = Visibility.Collapsed
        };
        AutomationProperties.SetAutomationId(_breakdownScroller, "Data.Overview.Breakdown");
        Grid.SetRow(_breakdownScroller, 1);
        var root = new Grid { Padding = new Thickness(16) };
        root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        root.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
        root.Children.Add(_factsCard);
        root.Children.Add(_breakdownScroller);
        Content = root;
    }

    /// <summary>Binds the view's text to the window's display language from now on.</summary>
    /// <param name="localization">The window's localization owner.</param>
    /// <exception cref="ArgumentNullException">The owner is null.</exception>
    /// <exception cref="InvalidOperationException">A different owner was already given.</exception>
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
    }

    /// <summary>Shows the facts card with these rows, or collapses it for none.</summary>
    /// <param name="facts">The rows in reading order; they fill the card's three columns top to bottom.</param>
    /// <exception cref="ArgumentNullException">The rows, or a row in them, are null.</exception>
    /// <exception cref="InvalidOperationException">The view has no localization owner yet.</exception>
    public void SetFacts(IReadOnlyList<OverviewFact> facts)
    {
        ArgumentNullException.ThrowIfNull(facts);
        foreach (var fact in facts)
        {
            ArgumentNullException.ThrowIfNull(fact, nameof(facts));
        }

        var localization = Owner();
        _factsGrid.Children.Clear();
        var columns = OverviewLayout.FillColumns(facts, OverviewLayout.Columns);
        var index = 0;
        for (var column = 0; column < columns.Count; column++)
        {
            if (columns[column].Count == 0)
            {
                continue;
            }

            var panel = new StackPanel { Spacing = 4 };
            Grid.SetColumn(panel, column);
            foreach (var fact in columns[column])
            {
                panel.Children.Add(BuildFact(fact, index++, localization));
            }

            _factsGrid.Children.Add(panel);
        }

        _factsCard.Visibility = facts.Count > 0 ? Visibility.Visible : Visibility.Collapsed;
    }

    /// <summary>Shows the count cards under an optional heading, or collapses that part when nothing is shown.</summary>
    /// <param name="groups">
    ///     The cards in order. Those that do not span the columns are dealt into the grid; those that do follow it at full
    ///     width. Null entries and cards with nothing to count are skipped.
    /// </param>
    /// <param name="heading">A line above the cards, such as BMT's record totals; null for none.</param>
    /// <param name="formatProvider">
    ///     How the counts are written, with group separators; null for the display language's culture, followed live.
    /// </param>
    /// <exception cref="ArgumentNullException">The cards are null.</exception>
    /// <exception cref="InvalidOperationException">The view has no localization owner yet.</exception>
    public void SetGroups(IReadOnlyList<OverviewGroup> groups, DocumentText? heading = null,
        IFormatProvider? formatProvider = null)
    {
        ArgumentNullException.ThrowIfNull(groups);
        var localization = Owner();
        var positions = new Dictionary<OverviewGroup, int>(ReferenceEqualityComparer.Instance);
        for (var index = 0; index < groups.Count; index++)
        {
            if (groups[index] is { } group)
            {
                positions.TryAdd(group, index);
            }
        }

        _breakdown.Children.Clear();
        if (heading is not null)
        {
            var title = new TextBlock { FontSize = 13, FontWeight = FontWeights.SemiBold, Margin = new Thickness(0, 0, 0, 4) };
            BindText(localization, title, heading);
            AutomationProperties.SetHeadingLevel(title, AutomationHeadingLevel.Level2);
            AutomationProperties.SetAutomationId(title, "Data.Overview.Heading");
            _breakdown.Children.Add(title);
        }

        var dealt = OverviewLayout.DealCards(groups, OverviewLayout.Columns);
        if (dealt.Any(static column => column.Count > 0))
        {
            _breakdown.Children.Add(BuildCardGrid(dealt, positions, localization, formatProvider));
        }

        foreach (var group in OverviewLayout.SpanningCards(groups))
        {
            _breakdown.Children.Add(BuildCard(group, positions[group], localization, formatProvider));
        }

        _breakdownScroller.Visibility = _breakdown.Children.Count > 0 ? Visibility.Visible : Visibility.Collapsed;
    }

    /// <summary>Empties the facts card and the count cards and collapses both, as before a new source is shown.</summary>
    public void Clear()
    {
        _factsGrid.Children.Clear();
        _factsCard.Visibility = Visibility.Collapsed;
        _breakdown.Children.Clear();
        _breakdownScroller.Visibility = Visibility.Collapsed;
    }

    /// <summary>One fact: its caption in semibold, then its value, trimmed past 300 DIPs and whole in its tooltip.</summary>
    /// <param name="fact">The fact.</param>
    /// <param name="index">Its position in the list given.</param>
    /// <param name="localization">The window's localization owner.</param>
    /// <returns>The row.</returns>
    private static StackPanel BuildFact(OverviewFact fact, int index, LocalizationController localization)
    {
        var id = "Data.Overview.Fact." + index.ToString(CultureInfo.InvariantCulture);
        var label = new TextBlock { FontWeight = FontWeights.SemiBold };
        BindText(localization, label, fact.Label);
        var value = new TextBlock
        {
            Text = fact.Value, MaxWidth = FactValueMaxWidth, TextTrimming = TextTrimming.CharacterEllipsis
        };
        value.IsTextTrimmedChanged += static (sender, _) =>
            ToolTipService.SetToolTip(sender, sender.IsTextTrimmed ? sender.Text : null);
        AutomationProperties.SetAutomationId(label, id + ".Label");
        AutomationProperties.SetAutomationId(value, id);
        AutomationProperties.SetLabeledBy(value, label);
        var row = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8 };
        row.Children.Add(label);
        row.Children.Add(value);
        return row;
    }

    /// <summary>BMT's three-column card grid: three equal columns 16 DIPs apart, each a stack of cards 12 DIPs apart.</summary>
    /// <param name="columns">The cards of each column, top to bottom.</param>
    /// <param name="positions">Each card's position in the list given.</param>
    /// <param name="localization">The window's localization owner.</param>
    /// <param name="formatProvider">How the counts are written, or null for the display language's culture.</param>
    /// <returns>The grid.</returns>
    private Grid BuildCardGrid(IReadOnlyList<IReadOnlyList<OverviewGroup>> columns,
        Dictionary<OverviewGroup, int> positions, LocalizationController localization, IFormatProvider? formatProvider)
    {
        var grid = new Grid();
        for (var column = 0; column < columns.Count; column++)
        {
            if (column > 0)
            {
                grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(16) });
            }

            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            var stack = new StackPanel { Spacing = 12 };
            Grid.SetColumn(stack, column * 2);
            foreach (var group in columns[column])
            {
                stack.Children.Add(BuildCard(group, positions[group], localization, formatProvider));
            }

            grid.Children.Add(stack);
        }

        return grid;
    }

    /// <summary>One count card: its title, then a row per count that is not zero, the count right-aligned in Consolas.</summary>
    /// <param name="group">The card.</param>
    /// <param name="index">Its position in the list given.</param>
    /// <param name="localization">The window's localization owner.</param>
    /// <param name="formatProvider">How the counts are written, or null for the display language's culture.</param>
    /// <returns>The card.</returns>
    private Border BuildCard(OverviewGroup group, int index, LocalizationController localization,
        IFormatProvider? formatProvider)
    {
        var panel = new StackPanel { Spacing = 2 };
        var title = new TextBlock { FontSize = 13, FontWeight = FontWeights.SemiBold, Margin = new Thickness(0, 0, 0, 4) };
        BindText(localization, title, group.Title);
        AutomationProperties.SetHeadingLevel(title, AutomationHeadingLevel.Level3);
        AutomationProperties.SetAutomationId(title, "Data.Overview.Group." + index.ToString(CultureInfo.InvariantCulture));
        panel.Children.Add(title);
        var rows = new Grid();
        rows.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        rows.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        foreach (var count in OverviewLayout.ShownCounts(group))
        {
            rows.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            var row = rows.RowDefinitions.Count - 1;
            var label = new TextBlock { FontSize = 12, Padding = new Thickness(0, 1, 8, 1) };
            BindText(localization, label, count.Label);
            var value = new TextBlock
            {
                FontSize = 12,
                FontFamily = _countFont,
                HorizontalAlignment = HorizontalAlignment.Right,
                Padding = new Thickness(0, 1, 0, 1)
            };
            var shown = count.Count;
            localization.Bind(value, TextBlock.TextProperty,
                catalog => shown.ToString("N0", formatProvider ?? catalog.Culture));
            AutomationProperties.SetLabeledBy(value, label);
            Grid.SetRow(label, row);
            Grid.SetRow(value, row);
            Grid.SetColumn(value, 1);
            rows.Children.Add(label);
            rows.Children.Add(value);
        }

        panel.Children.Add(rows);
        return new Border { Style = _cardStyle, Child = panel };
    }

    /// <summary>Binds a text block to document text in the window's current catalog.</summary>
    /// <param name="localization">The window's localization owner.</param>
    /// <param name="target">The text block.</param>
    /// <param name="text">The text: a resource, which follows the display language, or raw text.</param>
    private static void BindText(LocalizationController localization, TextBlock target, DocumentText text)
    {
        localization.Bind(target, TextBlock.TextProperty, catalog => text.Resolve(catalog));
    }

    /// <summary>The window's localization owner, given or found through the window the view is shown in.</summary>
    /// <returns>The owner.</returns>
    /// <exception cref="InvalidOperationException">The view has no owner yet.</exception>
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
