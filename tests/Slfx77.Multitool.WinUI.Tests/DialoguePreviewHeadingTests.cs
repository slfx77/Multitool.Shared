// SPDX-License-Identifier: 0BSD
using System.Text.RegularExpressions;
using Xunit;

namespace Slfx77.Multitool.WinUI.Tests;

/// <summary>The dialogue preview keeps its own heading unless a host turns it off.</summary>
public sealed class DialoguePreviewHeadingTests
{
    /// <summary>Only ShowsHeading touches the heading's visibility, so a host that says nothing sees the heading.</summary>
    [Fact]
    public void OnlyShowsHeadingHidesTheHeading()
    {
        using var stream = typeof(DialoguePreviewHeadingTests).Assembly.GetManifestResourceStream("DialoguePreviewSource.cs")
                           ?? throw new InvalidOperationException("The preview's source is not embedded.");
        using var reader = new StreamReader(stream);
        var source = reader.ReadToEnd();

        Assert.Contains("TextBlock _heading = new();", source, StringComparison.Ordinal);
        Assert.Matches(@"public bool ShowsHeading\s*\{\s*get => _heading\.Visibility == Visibility\.Visible;\s*" +
                       @"set => _heading\.Visibility = value \? Visibility\.Visible : Visibility\.Collapsed;\s*\}", source);
        Assert.Equal(2, Regex.Count(source, @"_heading\.Visibility"));
        Assert.DoesNotContain("ShowsHeading = ", source, StringComparison.Ordinal);
    }
}
