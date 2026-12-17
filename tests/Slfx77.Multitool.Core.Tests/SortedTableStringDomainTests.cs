using Slfx77.Multitool.Core.Presentation;
using Xunit;

namespace Slfx77.Multitool.Core.Tests;

/// <summary>Checks a consistent order for mixed display-string domains through the actual sortable projection.</summary>
public sealed class SortedTableStringDomainTests
{
    /// <summary>Checks every input permutation of each formerly cyclic triple in both sort directions.</summary>
    /// <param name="text">The unrecognized caption ordered before formatted values.</param>
    /// <param name="smaller">The smaller recognized quantity.</param>
    /// <param name="larger">The larger recognized quantity.</param>
    [Theory]
    [InlineData("2 x", "900 B", "1 KB")]
    [InlineData("2:xx", "59:00", "1:00:00")]
    public void FormerComparisonCyclesHaveOneOrderForEveryPermutation(string text, string smaller, string larger)
    {
        var first = new SortedTableTestRow("text") { Display = text };
        var second = new SortedTableTestRow("smaller") { Display = smaller };
        var third = new SortedTableTestRow("larger") { Display = larger };
        SortedTableTestRow[][] orders =
        [
            [first, second, third], [first, third, second], [second, first, third],
            [second, third, first], [third, first, second], [third, second, first]
        ];
        foreach (var order in orders)
        {
            var queue = new SortedTableTestQueue();
            using var view = new SortedTableView(order, queue.TryEnqueue, static () => null);
            view.SetSort(nameof(SortedTableTestRow.Display), true);
            Assert.Equal([first, second, third], view.Cast<object?>());
            view.SetSort(nameof(SortedTableTestRow.Display), false);
            Assert.Equal([third, second, first], view.Cast<object?>());
        }
    }

    /// <summary>Checks null/text/byte/duration precedence and source-stable numeric ties across a mixed column.</summary>
    [Fact]
    public void MixedDomainsRetainNaturalTextAndStableQuantityTies()
    {
        var duration = new SortedTableTestRow("hour") { Display = "1:00:00" };
        var size = new SortedTableTestRow("kilo") { Display = "1 KB" };
        var laterText = new SortedTableTestRow("laterText") { Display = "clip10" };
        var nullValue = new SortedTableTestRow("null");
        var equalDuration = new SortedTableTestRow("equalHour") { Display = "60:00" };
        var empty = new SortedTableTestRow("empty") { Display = "" };
        var equalSize = new SortedTableTestRow("equalKilo") { Display = "1,024 B" };
        var firstText = new SortedTableTestRow("firstText") { Display = "clip2" };
        var shortDuration = new SortedTableTestRow("short") { Display = "0:59" };
        var small = new SortedTableTestRow("small") { Display = "900 B" };
        var queue = new SortedTableTestQueue();
        using var view = new SortedTableView(new object[]
        {
            duration, size, laterText, nullValue, equalDuration, empty, equalSize, firstText, shortDuration, small
        }, queue.TryEnqueue, static () => null);

        view.SetSort(nameof(SortedTableTestRow.Display), true);
        Assert.Equal(
            [nullValue, empty, firstText, laterText, small, size, equalSize, shortDuration, duration, equalDuration],
            view.Cast<object?>());
        view.SetSort(nameof(SortedTableTestRow.Display), false);
        Assert.Equal(
            [duration, equalDuration, shortDuration, size, equalSize, small, laterText, firstText, empty, nullValue],
            view.Cast<object?>());
    }

    /// <summary>
    ///     Checks that invalid timing and unknown size units remain natural text rather than partner-dependent numeric
    ///     values.
    /// </summary>
    [Fact]
    public void MalformedFormattedCaptionsStayInTheTextDomain()
    {
        var badSeconds = new SortedTableTestRow("badSeconds") { Display = "1:60" };
        var unknownUnit = new SortedTableTestRow("unknownUnit") { Display = "1 XB" };
        var goodTime = new SortedTableTestRow("time") { Display = "0:01" };
        var goodSize = new SortedTableTestRow("size") { Display = "1 B" };
        var queue = new SortedTableTestQueue();
        using var view = new SortedTableView(new object[] { goodTime, badSeconds, goodSize, unknownUnit },
            queue.TryEnqueue, static () => null);

        view.SetSort(nameof(SortedTableTestRow.Display), true);
        Assert.Equal([unknownUnit, badSeconds, goodSize, goodTime], view.Cast<object?>());
    }
}
