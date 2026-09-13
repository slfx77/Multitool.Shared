using Slfx77.Multitool.Core.Presentation;
using Xunit;

namespace Slfx77.Multitool.Core.Tests;

/// <summary>Preserves the donor's numeric, text and deferred leading-zero ordering with synthetic labels.</summary>
public sealed class NaturalStringComparerTests
{
    /// <summary>Checks exact expected ordering and reverse ordering across nulls, text, numbers and zero ties.</summary>
    /// <param name="left">The first synthetic label.</param>
    /// <param name="right">The second synthetic label.</param>
    /// <param name="sign">The independently expected sign of the comparison.</param>
    [Theory]
    [InlineData(null, null, 0)]
    [InlineData(null, "", -1)]
    [InlineData("", "n0", -1)]
    [InlineData("Anim_2", "aNIM_2", 0)]
    [InlineData("Anim_2", "anim_10", -1)]
    [InlineData("anim_9_part_12", "anim_10_part_2", -1)]
    [InlineData("n0", "n000", -1)]
    [InlineData("a01b2", "a1b02", -1)]
    [InlineData("a001b2", "a1b02", 1)]
    [InlineData("anim_0001", "anim_1a", -1)]
    [InlineData("a0002x", "a2y", -1)]
    [InlineData("item_٢", "item_١٠", 1)]
    [InlineData("item_２", "item_１０", 1)]
    public void SyntheticPairsPreserveOrdering(string? left, string? right, int sign)
    {
        var comparer = NaturalStringComparer.OrdinalIgnoreCase;
        Assert.Equal(sign, Math.Sign(comparer.Compare(left, right)));
        Assert.Equal(-sign, Math.Sign(comparer.Compare(right, left)));
    }

    /// <summary>Checks digit runs that exceed fixed-width numeric types, including long runs of leading zeroes.</summary>
    [Fact]
    public void ArbitrarilyLongDigitRunsKeepNumericOrdering()
    {
        var comparer = NaturalStringComparer.OrdinalIgnoreCase;
        var shorterNumber = "n" + new string('9', 1000);
        var largerNumber = "n1" + new string('0', 1000);
        var equalLengthPrefix = "n1" + new string('0', 1000);
        var paddedTwo = "n" + new string('0', 1000) + "2";

        Assert.True(comparer.Compare(shorterNumber, largerNumber) < 0);
        Assert.True(comparer.Compare(equalLengthPrefix + "2", equalLengthPrefix + "3") < 0);
        Assert.True(comparer.Compare(paddedTwo, "n10") < 0);
    }

    /// <summary>Checks complete natural ordering while preserving input order for labels differing only by case.</summary>
    [Fact]
    public void StableSortUsesNaturalNumbersAndCaseInsensitiveTies()
    {
        string?[] labels = ["clip10", "Clip02", "clip2", "CLIP2", "clip0002", "clip1", "", null];

        var actual = labels.OrderBy(static label => label, NaturalStringComparer.OrdinalIgnoreCase).ToArray();

        Assert.Equal([null, "", "clip1", "clip2", "CLIP2", "Clip02", "clip0002", "clip10"], actual);
    }

    /// <summary>Checks transitivity where a terminal numeric run competes with longer text suffixes.</summary>
    [Fact]
    public void TerminalNumericRunKeepsSuffixOrderingTransitive()
    {
        var comparer = NaturalStringComparer.OrdinalIgnoreCase;
        const string first = "take_0001";
        const string second = "take_1aa";
        const string third = "take_1b";

        Assert.True(comparer.Compare(first, second) < 0);
        Assert.True(comparer.Compare(second, third) < 0);
        Assert.True(comparer.Compare(first, third) < 0);
    }

    /// <summary>Checks that non-ASCII digits remain text when mixed with ASCII numeric runs and letters.</summary>
    [Fact]
    public void NonAsciiDigitsKeepTextOrderingTransitive()
    {
        var comparer = NaturalStringComparer.OrdinalIgnoreCase;
        const string first = "take_0:0١";
        const string second = "take_0:A";
        const string third = "take_0:١";

        Assert.True(comparer.Compare(first, second) < 0);
        Assert.True(comparer.Compare(second, third) < 0);
        Assert.True(comparer.Compare(first, third) < 0);
    }
}
