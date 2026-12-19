// SPDX-License-Identifier: 0BSD

using Slfx77.Multitool.Core.Records;
using Xunit;

namespace Slfx77.Multitool.Core.Tests.Records;

/// <summary>The filter above a long list keeps the rows holding the text in any of their shown texts, in their order.</summary>
public sealed class RecordFieldFilterTests
{
    private static readonly RecordField[] Rows =
    [
        new("Iron Sword", "Weapon") { Note = "Skyrim.esm" },
        new("Shield", "Armor"),
        new(string.Empty, string.Empty) { Cells = ["Whiterun", "Tundra Homestead"] },
        new("Gold", "12") { Note = "Dragonborn.esm" }
    ];

    [Fact]
    public void ABlankTextKeepsTheVeryList()
    {
        Assert.Same(Rows, RecordFieldFilter.Matching(Rows, null));
        Assert.Same(Rows, RecordFieldFilter.Matching(Rows, "   "));
    }

    [Theory]
    [InlineData("sword", "Iron Sword")]
    [InlineData("ARMOR", "Shield")]
    [InlineData("homestead", "")]
    [InlineData("dragonborn", "Gold")]
    [InlineData("  shield ", "Shield")]
    public void EachShownTextIsSearchedIgnoringCase(string text, string name)
    {
        var found = Assert.Single(RecordFieldFilter.Matching(Rows, text));
        Assert.Equal(name, found.Name);
    }

    [Fact]
    public void MatchesKeepTheirOrderAndANonMatchIsEmpty()
    {
        Assert.Equal(["Iron Sword", "Gold"], RecordFieldFilter.Matching(Rows, ".esm").Select(row => row.Name));
        Assert.Empty(RecordFieldFilter.Matching(Rows, "Daedric"));
    }

    [Fact]
    public void NullRowsAreRefused() => Assert.Throws<ArgumentNullException>(() => RecordFieldFilter.Matching(null!, "a"));
}
