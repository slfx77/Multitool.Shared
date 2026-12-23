// SPDX-License-Identifier: 0BSD

using Xunit;

namespace Slfx77.Multitool.WinUI.Tests;

/// <summary>
///     Pins how the overview page lays out one fact, read as text from OverviewView.cs embedded into this assembly
///     (the page needs a XAML host to run). The facts share the card's width in equal columns, and a source path is
///     longer than its column. The value takes what its label leaves of the column, so it trims with an ellipsis and
///     its tooltip shows it whole. Near miss: label and value in a horizontal stack, where the value is never
///     narrowed, never counts as trimmed and is cut mid-word by the column's edge.
/// </summary>
public sealed class OverviewFactTrimTests
{
    private static string BuildFact()
    {
        const string resource = "DataSource.OverviewView.cs";
        using var stream = typeof(OverviewFactTrimTests).Assembly.GetManifestResourceStream(resource) ??
                           throw new InvalidOperationException("Missing embedded source " + resource);
        using var reader = new StreamReader(stream);
        var source = reader.ReadToEnd();
        var start = source.IndexOf("private static Grid BuildFact(", StringComparison.Ordinal);
        Assert.True(start >= 0, "BuildFact returns the fact's row as a Grid.");
        var end = source.IndexOf("\n    }", start, StringComparison.Ordinal);
        Assert.True(end > start);
        return source[start..end];
    }

    /// <summary>The label column is as wide as the label and the value column takes the rest.</summary>
    [Fact]
    public void TheValueTakesTheRestOfItsColumn()
    {
        var body = BuildFact();
        var label = body.IndexOf("new ColumnDefinition { Width = GridLength.Auto }", StringComparison.Ordinal);
        var value = body.IndexOf("new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) }", StringComparison.Ordinal);
        Assert.True(label >= 0 && value > label);
        Assert.Contains("Grid.SetColumn(value, 1);", body, StringComparison.Ordinal);
        Assert.DoesNotContain("Orientation.Horizontal", body, StringComparison.Ordinal);
    }

    /// <summary>The value trims with an ellipsis and offers the whole text once it is trimmed.</summary>
    [Fact]
    public void ATrimmedValueShowsWholeInItsTooltip()
    {
        var body = BuildFact();
        Assert.Contains("TextTrimming = TextTrimming.CharacterEllipsis", body, StringComparison.Ordinal);
        Assert.Contains("sender.IsTextTrimmed ? sender.Text : null", body, StringComparison.Ordinal);
    }
}
