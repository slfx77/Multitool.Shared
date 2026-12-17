using Slfx77.Multitool.Core.Presentation;
using Xunit;

namespace Slfx77.Multitool.Core.Tests;

/// <summary>Checks formatted value ordering and public-property paths through the actual table projection.</summary>
public sealed class SortedTableValueTests
{
    /// <summary>Checks numeric byte-size ordering, whitespace/case parsing and stable equal-byte ties in both directions.</summary>
    [Fact]
    public void ByteSizesUseBinaryUnitsAndStableEqualValueTies()
    {
        var mega = new SortedTableTestRow("mega") { Display = "1 MB" };
        var kilo = new SortedTableTestRow("kilo") { Display = "1 KB" };
        var middle = new SortedTableTestRow("middle") { Display = " 1.5   kb " };
        var small = new SortedTableTestRow("small") { Display = "900 B" };
        var equal = new SortedTableTestRow("equal") { Display = "1,024 B" };
        var giga = new SortedTableTestRow("giga") { Display = "1 GB" };
        var queue = new SortedTableTestQueue();
        using var view = new SortedTableView(
            new object[] { mega, kilo, middle, small, equal, giga }, queue.TryEnqueue, static () => null);

        view.SetSort(nameof(SortedTableTestRow.Display), true);
        Assert.Equal([small, kilo, equal, middle, mega, giga], view.Cast<object?>());

        view.SetSort(nameof(SortedTableTestRow.Display), false);
        Assert.Equal([giga, mega, middle, kilo, equal, small], view.Cast<object?>());
    }

    /// <summary>Checks minute-second and hour-minute-second display values with stable equivalent-duration ties.</summary>
    [Fact]
    public void DisplayDurationsUseMinutesBelowHourAndStableEquivalentValues()
    {
        var hour = new SortedTableTestRow("hour") { Display = "1:00:00" };
        var seconds = new SortedTableTestRow("seconds") { Display = "0:59" };
        var belowHour = new SortedTableTestRow("below") { Display = "59:59" };
        var equalHour = new SortedTableTestRow("equal") { Display = "60:00" };
        var aboveHour = new SortedTableTestRow("above") { Display = "1:02:03" };
        var minutes = new SortedTableTestRow("minutes") { Display = "2:00" };
        var queue = new SortedTableTestQueue();
        using var view = new SortedTableView(
            new object[] { hour, seconds, belowHour, equalHour, aboveHour, minutes }, queue.TryEnqueue,
            static () => null);

        view.SetSort(nameof(SortedTableTestRow.Display), true);
        Assert.Equal([seconds, minutes, belowHour, hour, equalHour, aboveHour], view.Cast<object?>());

        view.SetSort(nameof(SortedTableTestRow.Display), false);
        Assert.Equal([aboveHour, hour, equalHour, belowHour, minutes, seconds], view.Cast<object?>());
    }

    /// <summary>Checks that missing public-property paths become stable null keys instead of changing source order.</summary>
    /// <param name="path">A missing direct, nested or case-mismatched property path.</param>
    [Theory]
    [InlineData("Missing")]
    [InlineData("Child.Missing")]
    [InlineData("name")]
    public void MissingPropertyPathsPreserveSourceOrder(string path)
    {
        var later = new SortedTableTestRow("clip10") { Child = new SortedTableTestRow("child10") };
        var first = new SortedTableTestRow("clip2") { Child = new SortedTableTestRow("child2") };
        var queue = new SortedTableTestQueue();
        using var view = new SortedTableView(new object[] { later, first }, queue.TryEnqueue, static () => null);

        view.SetSort(path, true);
        Assert.Equal([later, first], view.Cast<object?>());

        view.SetSort(path, false);
        Assert.Equal([later, first], view.Cast<object?>());
    }

    /// <summary>Rejects absent path definitions while preserving null rows and missing-property results.</summary>
    [Fact]
    public void NullPropertyPathRejectsWithoutChangingNullableValues()
    {
        var row = new SortedTableTestRow("clip");

        Assert.Throws<ArgumentNullException>("path", () => TablePropertyValue.Get(row, null!));
        Assert.Throws<ArgumentNullException>("path", () => TablePropertyValue.Get(null, null!));
        Assert.Null(TablePropertyValue.Get(null, nameof(SortedTableTestRow.Name)));
        Assert.Null(TablePropertyValue.Get(row, "Missing"));
    }

    /// <summary>Checks null nested values, natural names and normalized public-property path resolution.</summary>
    [Fact]
    public void NestedPropertyPathsOrderNullsAndNaturalNames()
    {
        var later = new SortedTableTestRow("later") { Child = new SortedTableTestRow("clip10") };
        var missing = new SortedTableTestRow("missing");
        var first = new SortedTableTestRow("first") { Child = new SortedTableTestRow("clip2") };
        var equal = new SortedTableTestRow("equal") { Child = new SortedTableTestRow("CLIP2") };
        var queue = new SortedTableTestQueue();
        using var view = new SortedTableView(new object[] { later, missing, first, equal }, queue.TryEnqueue,
            static () => null);

        view.SetSort("Child.Name", true);
        Assert.Equal([missing, first, equal, later], view.Cast<object?>());
        view.SetSort("Child.Name", false);
        Assert.Equal([later, first, equal, missing], view.Cast<object?>());
        Assert.Equal("clip10", TablePropertyValue.Get(later, " Child . . Name "));
        Assert.Null(TablePropertyValue.Get(missing, "Child.Name"));
    }
}
