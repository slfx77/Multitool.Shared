// SPDX-License-Identifier: 0BSD
using System.Globalization;
using Slfx77.Multitool.Core.Documents;
using Slfx77.Multitool.Core.Localization;
using Slfx77.Multitool.Core.Presentation.DataTabs;
using Xunit;

namespace Slfx77.Multitool.Core.Tests.Presentation;

/// <summary>Pins what Find in counts keeps and what Copy summary writes.</summary>
public sealed class OverviewSearchTests
{
    private static readonly IStringCatalog Catalog = SharedStrings.Create(CultureInfo.InvariantCulture);
    private static readonly OverviewGroup[] Groups =
    [
        new(DocumentText.Raw("Items"), [new(DocumentText.Raw("Armor"), 1389), new(DocumentText.Raw("Books"), 0), new(DocumentText.Raw("Weapons"), 261)]),
        new(DocumentText.Raw("World"), [new(DocumentText.Raw("Doors"), 320)])
    ];

    /// <summary>A name, a number in either writing and a card's title all find; a count of zero never shows.</summary>
    [Theory]
    [InlineData("", "Armor,Weapons,Doors")]
    [InlineData(" weap ", "Weapons")]
    [InlineData("1,389", "Armor")]
    [InlineData("1389", "Armor")]
    [InlineData("items", "Armor,Weapons")]
    [InlineData("book", "")]
    public void FilterFindsNamesNumbersAndTitles(string query, string expected)
    {
        var kept = OverviewSearch.Filter(Groups, query, Catalog);

        Assert.Equal(expected, string.Join(',', kept.SelectMany(group => group.Counts).Select(count => count.Label.Resolve(Catalog))));
    }

    /// <summary>The summary holds the facts, the heading and every shown count, a tab between name and value.</summary>
    [Fact]
    public void SummaryWritesEveryFactAndCount()
    {
        string text = OverviewSearch.Summary([new(DocumentText.Raw("File"), "Example.esm")], DocumentText.Raw("Records: 1,970"), Groups, Catalog);

        Assert.Equal(["File\tExample.esm", "", "Records: 1,970", "", "Items", "Armor\t1,389", "Weapons\t261", "", "World", "Doors\t320"], text.ReplaceLineEndings("\n").Split('\n'));
    }
}
