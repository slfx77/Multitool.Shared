// SPDX-License-Identifier: 0BSD

using Slfx77.Multitool.Core.Tables;
using Xunit;

namespace Slfx77.Multitool.Core.Tests.Tables;

/// <summary>Type-ahead as Windows lists do it: one prefix per burst of typing, stepping on a repeated letter, wrapping round.</summary>
public sealed class TableTypeAheadTests
{
    private static readonly string?[] Names = ["Alik'r", "Bandit", "Bear", "Boar", null, "bandit chief", "Cave Bear"];

    private static int Find(int current, string prefix) => TableTypeAhead.Find(Names.Length, at => Names[at], current, prefix);

    [Fact]
    public void ALetterStepsPastTheCurrentRowAndWraps()
    {
        Assert.Equal(1, Find(0, "b"));
        Assert.Equal(2, Find(1, "b"));
        Assert.Equal(3, Find(2, "B"));
        Assert.Equal(5, Find(3, "b"));
        Assert.Equal(1, Find(5, "b"));
    }

    [Fact]
    public void TheSameLetterTypedAgainStepsOn()
    {
        Assert.Equal(2, Find(1, "bb"));
        Assert.Equal(3, Find(2, "bbb"));
    }

    [Fact]
    public void ALongerPrefixMayStayOnTheCurrentRow()
    {
        Assert.Equal(1, Find(1, "ban"));
        Assert.Equal(5, Find(2, "BAN"));
        Assert.Equal(6, Find(0, "cave b"));
    }

    [Fact]
    public void NoMatchOrNoRowsFindsNothing()
    {
        Assert.Equal(-1, Find(0, "z"));
        Assert.Equal(-1, TableTypeAhead.Find(0, _ => "a", -1, "a"));
        Assert.Equal(-1, Find(0, string.Empty));
    }

    [Fact]
    public void WithoutACurrentRowTheSearchStartsAtTheTop()
    {
        Assert.Equal(1, Find(-1, "b"));
        Assert.Equal(0, Find(-1, "al"));
    }

    [Fact]
    public void APauseOfASecondStartsANewPrefix()
    {
        var typing = new TableTypeAhead();

        Assert.False(typing.IsTyping(0));
        Assert.Equal("b", typing.Add('b', 1_000));
        Assert.Equal("be", typing.Add('e', 1_500));
        Assert.True(typing.IsTyping(2_499));
        Assert.False(typing.IsTyping(2_500));
        Assert.Equal("c", typing.Add('c', 2_500));
    }

    [Fact]
    public void ArgumentsAreChecked()
    {
        Assert.Throws<ArgumentNullException>(() => TableTypeAhead.Find(1, null!, 0, "a"));
        Assert.Throws<ArgumentNullException>(() => TableTypeAhead.Find(1, _ => "a", 0, null!));
        Assert.Throws<ArgumentOutOfRangeException>(() => TableTypeAhead.Find(-1, _ => "a", 0, "a"));
    }
}
