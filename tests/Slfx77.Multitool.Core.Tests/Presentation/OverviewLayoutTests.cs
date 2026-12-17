// SPDX-License-Identifier: 0BSD

using System.Globalization;
using Slfx77.Multitool.Core.Documents;
using Slfx77.Multitool.Core.Localization;
using Slfx77.Multitool.Core.Presentation.DataTabs;
using Xunit;

namespace Slfx77.Multitool.Core.Tests.Presentation;

/// <summary>
///     Pins where the Data Overview puts its facts and count cards: the facts card filled top to bottom in three
///     columns, zero rows and empty cards left out, and the rest dealt round-robin, each against the near miss it rules out.
/// </summary>
/// <remarks>
///     The expected placements are worked by hand from BMT's Summary tab: File and Size, then Format and Endianness, then
///     Module and Compiled in its file card, and record categories dealt first card to the first column.
/// </remarks>
public sealed class OverviewLayoutTests
{
    private static readonly IStringCatalog Catalog = SharedStrings.Create(CultureInfo.InvariantCulture);

    /// <summary>The facts fill each column top to bottom, as tall as the first, before the next column.</summary>
    /// <param name="count">How many facts there are.</param>
    /// <param name="expected">The facts in each column, by position, columns separated by bars.</param>
    /// <remarks>
    ///     Near misses: filling rows first would give 0,3|1,4|2,5 for six facts, and an even split would give 0,1|2|3
    ///     for four, where BMT shows File and Size, then Format and Endianness, and an empty build column.
    /// </remarks>
    [Theory]
    [InlineData(6, "0,1|2,3|4,5")]
    [InlineData(4, "0,1|2,3|")]
    [InlineData(2, "0|1|")]
    [InlineData(7, "0,1,2|3,4,5|6")]
    [InlineData(0, "||")]
    public void FactsFillColumnsTopToBottom(int count, string expected)
    {
        var facts = Enumerable.Range(0, count).ToArray();

        var columns = OverviewLayout.FillColumns(facts, OverviewLayout.Columns);

        Assert.Equal(OverviewLayout.Columns, columns.Count);
        Assert.Equal(expected, string.Join('|', columns.Select(static column => string.Join(',', column))));
    }

    /// <summary>A card shows only its rows whose count is not zero, in the order given.</summary>
    /// <remarks>Near miss: sorting the rows by count would put Weapons before Armor.</remarks>
    [Fact]
    public void CardsShowOnlyRowsThatCountSomething()
    {
        var items = new OverviewGroup(Raw("Items"),
            [new(Raw("Armor"), 12), new(Raw("Books"), 0), new(Raw("Weapons"), 340)]);

        var shown = OverviewLayout.ShownCounts(items);

        Assert.Equal(["Armor", "Weapons"], shown.Select(static row => Text(row.Label)));
        Assert.True(OverviewLayout.IsShown(items));
        Assert.False(OverviewLayout.IsShown(new OverviewGroup(Raw("Magic"), [new(Raw("Spells"), 0)])));
        Assert.False(OverviewLayout.IsShown(new OverviewGroup(Raw("Empty"), [])));
    }

    /// <summary>The shown cards are dealt round-robin, first card to the first column, skipping cards with nothing to count.</summary>
    /// <remarks>
    ///     Near misses: dealing by the card's position in the list would leave a gap where the empty Magic card was
    ///     (Items would go to the third column, not the second), and filling columns top to bottom would stack Items
    ///     under Characters.
    /// </remarks>
    [Fact]
    public void ShownCardsAreDealtRoundRobin()
    {
        OverviewGroup[] groups =
        [
            Card("Characters", 3),
            Card("Magic", 0),
            Card("Items", 5),
            Card("World", 7),
            Card("Dialogue", 2),
            Card("Scripts", 1)
        ];

        var columns = OverviewLayout.DealCards(groups, OverviewLayout.Columns);

        Assert.Equal(3, columns.Count);
        Assert.Equal(["Characters", "Dialogue"], columns[0].Select(static card => Text(card.Title)));
        Assert.Equal(["Items", "Scripts"], columns[1].Select(static card => Text(card.Title)));
        Assert.Equal(["World"], columns[2].Select(static card => Text(card.Title)));
    }

    /// <summary>Spanning cards stay out of the grid and are listed for below it, in order, when they count something.</summary>
    /// <remarks>Near miss: dealing BMT's "Other (not parsed)" card into a column would squeeze its long type list.</remarks>
    [Fact]
    public void SpanningCardsStayOutOfTheGrid()
    {
        var other = new OverviewGroup(Raw("Other (not parsed)"), [new(Raw("IDLE"), 4), new(Raw("CSTY"), 9)], true);
        var empty = new OverviewGroup(Raw("Other (not reconstructed)"), [new(Raw("SCPT"), 0)], true);
        OverviewGroup[] groups = [Card("Characters", 3), other, Card("Items", 5), empty];

        var columns = OverviewLayout.DealCards(groups, OverviewLayout.Columns);
        var spanning = OverviewLayout.SpanningCards(groups);

        Assert.Equal(["Characters"], columns[0].Select(static card => Text(card.Title)));
        Assert.Equal(["Items"], columns[1].Select(static card => Text(card.Title)));
        Assert.Empty(columns[2]);
        Assert.Equal([other], spanning);
    }

    /// <summary>A column count below one and a missing list are refused before anything is placed.</summary>
    /// <param name="columns">The column count asked for.</param>
    /// <remarks>Near miss: a column count of zero would divide by zero when dealing.</remarks>
    [Theory]
    [InlineData(0)]
    [InlineData(-3)]
    public void ColumnCountsBelowOneAreRefused(int columns)
    {
        OverviewGroup[] groups = [Card("Characters", 3)];

        Assert.Throws<ArgumentOutOfRangeException>(() => OverviewLayout.FillColumns(groups, columns));
        Assert.Throws<ArgumentOutOfRangeException>(() => OverviewLayout.DealCards(groups, columns));
        Assert.Throws<ArgumentNullException>(() => OverviewLayout.DealCards(null!, OverviewLayout.Columns));
        Assert.Throws<ArgumentNullException>(() => OverviewLayout.ShownCounts(null!));
    }

    /// <summary>A null entry in the card list is skipped.</summary>
    /// <remarks>Near miss: placing it would make the view build a card from nothing.</remarks>
    [Fact]
    public void NullCardsAreSkipped()
    {
        OverviewGroup[] groups = [null!, Card("Characters", 3), null!];

        var columns = OverviewLayout.DealCards(groups, OverviewLayout.Columns);

        Assert.Equal(["Characters"], columns[0].Select(static card => Text(card.Title)));
        Assert.Empty(columns[1]);
        Assert.Empty(OverviewLayout.SpanningCards(groups));
    }

    /// <summary>A card with one row of the given count.</summary>
    /// <param name="title">The card's title.</param>
    /// <param name="count">The row's count.</param>
    /// <returns>The card.</returns>
    private static OverviewGroup Card(string title, long count)
    {
        return new OverviewGroup(Raw(title), [new OverviewCount(Raw(title + " records"), count)]);
    }

    /// <summary>Raw text, as a name the source gives.</summary>
    /// <param name="text">The text.</param>
    /// <returns>The document text.</returns>
    private static DocumentText Raw(string text)
    {
        return DocumentText.Raw(text);
    }

    /// <summary>The text a label shows; raw text resolves to itself in any catalog.</summary>
    /// <param name="text">The label.</param>
    /// <returns>The shown text.</returns>
    private static string Text(DocumentText text)
    {
        return text.Resolve(Catalog);
    }
}
