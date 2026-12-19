// SPDX-License-Identifier: 0BSD

using System.Globalization;
using Slfx77.Multitool.Core.Localization;
using Slfx77.Multitool.Core.Presentation.DataTabs;
using Xunit;

namespace Slfx77.Multitool.Core.Tests.Presentation;

/// <summary>
///     Pins which Data tabs show and in what order: BMT's standard order, application keys after it or among it, a
///     host's filter, a conditional tab and the selection kept across a change, each against the near miss it rules out.
/// </summary>
/// <remarks>
///     The expected lists are written out by hand from BMT's Explore &gt; Data strip, never produced by the policy itself.
///     BMT's own keys DialogueViews, RawView and Coverage stand for an application's keys.
/// </remarks>
public sealed class DataTabPolicyTests
{
    private const string Coverage = "Coverage";
    private const string DialogueViews = "DialogueViews";
    private const string RawView = "RawView";

    /// <summary>The seven standard keys come in display order, whatever order they are given in.</summary>
    /// <remarks>Near miss: keeping the input order would put Reports first.</remarks>
    [Fact]
    public void StandardKeysFollowBmtOrder()
    {
        string[] given = ["Reports", "Unused", "Layouts", "Actors", "Dialogue", "Records", "Overview"];

        var ordered = DataTabPolicy.Order(given, DataTabKeys.StandardOrder);

        Assert.Equal(["Overview", "Records", "Dialogue", "Actors", "Layouts", "Unused", "Reports"], ordered);
        Assert.Equal(["Overview", "Records", "Dialogue", "Actors", "Layouts", "Unused", "Reports"], DataTabKeys.StandardOrder);
    }

    /// <summary>An application's own keys follow the standard ones, in the order the application gave them.</summary>
    /// <remarks>Near misses: sorting the unlisted keys by name would put Coverage before RawView, and dropping them would lose both.</remarks>
    [Fact]
    public void ApplicationKeysFollowInTheirGivenOrder()
    {
        string[] given = [RawView, "Records", Coverage, "Overview"];

        var ordered = DataTabPolicy.Order(given, DataTabKeys.StandardOrder);

        Assert.Equal(["Overview", "Records", RawView, Coverage], ordered);
    }

    /// <summary>An application that places its key among the standard ones passes its own order, as BMT puts Dialogue Views after Dialogue.</summary>
    /// <remarks>Near miss: the standard order alone would put Dialogue Views after Reports.</remarks>
    [Fact]
    public void ApplicationOrderPlacesItsKeyAmongTheStandardOnes()
    {
        string[] bmtOrder =
            ["Overview", "Records", "Dialogue", DialogueViews, "Actors", "Layouts", "Reports", RawView, Coverage];
        string[] given =
            [Coverage, "Reports", DialogueViews, "Layouts", "Actors", "Dialogue", "Overview", RawView, "Records"];

        var ordered = DataTabPolicy.Order(given, bmtOrder);

        Assert.Equal(bmtOrder, ordered);
    }

    /// <summary>The order works over an application's own tab type through its key, and keeps the tab instances.</summary>
    /// <remarks>Near miss: ordering by the tab's caption would put Actors first.</remarks>
    [Fact]
    public void GenericOrderKeepsTheApplicationsTabs()
    {
        var actors = new TestTab("Actors", "Actors");
        var overview = new TestTab("Overview", "Summary");
        var records = new TestTab("Records", "Records");

        var ordered = DataTabPolicy.Order(new[] { records, actors, overview }, static tab => tab.Key,
            DataTabKeys.StandardOrder);

        Assert.Equal([overview, records, actors], ordered);
        Assert.Same(overview, ordered[0]);
    }

    /// <summary>Two tabs with one key are refused, so a doubled tab shows as an error rather than twice.</summary>
    /// <remarks>Near miss: removing duplicates silently would hide the application's mistake.</remarks>
    [Fact]
    public void RepeatedKeysAreRefused()
    {
        var exception = Assert.Throws<ArgumentException>(() =>
            DataTabPolicy.Order(["Overview", "Records", "Overview"], DataTabKeys.StandardOrder));

        Assert.Contains("Overview", exception.Message, StringComparison.Ordinal);
        Assert.Throws<ArgumentException>(() => DataTabPolicy.ForHost(["Records", "Records"], static _ => true));
        Assert.Throws<ArgumentException>(() => DataTabPolicy.WithConditional(["Layouts", "Layouts"], "Layouts", true));
    }

    /// <summary>BMT's Explore Data host leaves out the dump-only Raw and Coverage tabs and keeps the rest in order.</summary>
    /// <remarks>Near miss: a filter that reorders would move Reports ahead of Actors.</remarks>
    [Fact]
    public void ExploreHostLeavesOutDumpOnlyTabs()
    {
        string[] all = ["Overview", "Records", "Dialogue", DialogueViews, "Actors", "Layouts", "Reports", RawView, Coverage];

        var shown = DataTabPolicy.ForHost(all, static key => key is not (RawView or Coverage));

        Assert.Equal(["Overview", "Records", "Dialogue", DialogueViews, "Actors", "Layouts", "Reports"], shown);
    }

    /// <summary>BMT's Recovery document keeps only Overview, Raw, Coverage and Reports, in the order given.</summary>
    /// <remarks>Near miss: returning the host's own list would put Raw and Coverage before Reports.</remarks>
    [Fact]
    public void RecoveryHostKeepsItsFourTabs()
    {
        string[] all = ["Overview", "Records", "Dialogue", "Actors", "Layouts", "Reports", RawView, Coverage];
        string[] recovery = ["Overview", RawView, Coverage, "Reports"];

        var shown = DataTabPolicy.ForHost(all, key => recovery.Contains(key, StringComparer.Ordinal));

        Assert.Equal(["Overview", "Reports", RawView, Coverage], shown);
    }

    /// <summary>A conditional tab the source offers nothing for is dropped, and only that tab.</summary>
    /// <remarks>Near miss: dropping by position would remove Reports, the tab after Layouts.</remarks>
    [Fact]
    public void ConditionalTabWithNothingOfferedIsDropped()
    {
        string[] shown = ["Overview", "Records", "Dialogue", "Actors", "Layouts", "Reports"];

        var narrowed = DataTabPolicy.WithConditional(shown, DataTabKeys.Layouts, false);

        Assert.Equal(["Overview", "Records", "Dialogue", "Actors", "Reports"], narrowed);
    }

    /// <summary>A conditional tab the source offers something for keeps its place, and the list given is returned.</summary>
    /// <remarks>Near miss: moving an offered tab to the end would put Layouts after Reports.</remarks>
    [Fact]
    public void ConditionalTabOfferedKeepsItsPlace()
    {
        IReadOnlyList<string> shown = ["Overview", "Records", "Dialogue", "Actors", "Layouts", "Reports"];

        var kept = DataTabPolicy.WithConditional(shown, DataTabKeys.Layouts, true);

        Assert.Same(shown, kept);
        Assert.Equal("Layouts", kept[4]);
    }

    /// <summary>An offer never adds a conditional tab the host or file type left out.</summary>
    /// <remarks>Near miss: treating the offer as "show the tab" would add Layouts to a save file's tabs.</remarks>
    [Fact]
    public void ConditionalTabIsNeverAdded()
    {
        IReadOnlyList<string> save = ["Overview", "Records", "Reports"];

        Assert.Same(save, DataTabPolicy.WithConditional(save, DataTabKeys.Layouts, true));
        Assert.Same(save, DataTabPolicy.WithConditional(save, DataTabKeys.Layouts, false));
    }

    /// <summary>The generic conditional form drops the application's tab by its key and keeps the other instances.</summary>
    /// <remarks>Near miss: comparing the caption instead of the key would keep a tab captioned differently.</remarks>
    [Fact]
    public void GenericConditionalDropsByKey()
    {
        var overview = new TestTab("Overview", "Summary");
        var layouts = new TestTab("Layouts", "Book pages");
        var reports = new TestTab("Reports", "Reports");

        var narrowed = DataTabPolicy.WithConditional(new[] { overview, layouts, reports }, static tab => tab.Key,
            "Layouts", false);

        Assert.Equal([overview, reports], narrowed);
    }

    /// <summary>The selection stays on a tab still shown, falls back to the first tab, and is null with no tabs.</summary>
    /// <param name="previous">The key selected before, or null.</param>
    /// <param name="expected">The key to select.</param>
    /// <remarks>Near misses: keeping a key that is gone (Layouts), and falling back to the last tab (Reports).</remarks>
    [Theory]
    [InlineData("Dialogue", "Dialogue")]
    [InlineData("Layouts", "Overview")]
    [InlineData(null, "Overview")]
    [InlineData("dialogue", "Overview")]
    public void SelectionStaysOrFallsBackToTheFirstTab(string? previous, string expected)
    {
        string[] shown = ["Overview", "Records", "Dialogue", "Reports"];

        Assert.Equal(expected, DataTabPolicy.SelectionAfter(previous, shown));
        Assert.Null(DataTabPolicy.SelectionAfter(previous, []));
    }

    /// <summary>A key is one or more ASCII letters or digits, and names the automation identity Data.Tab.&lt;Key&gt;.</summary>
    /// <param name="key">The key to check.</param>
    /// <param name="valid">Whether it can name a tab.</param>
    /// <remarks>Near misses: a dotted or spaced key would break the automation identity, and a non-ASCII letter its lookup.</remarks>
    [Theory]
    [InlineData("Overview", true)]
    [InlineData("RawView", true)]
    [InlineData("Tab2", true)]
    [InlineData("", false)]
    [InlineData("Raw View", false)]
    [InlineData("Data.Raw", false)]
    [InlineData("Raw_View", false)]
    [InlineData("Übersicht", false)]
    [InlineData(null, false)]
    public void KeysAreAsciiLettersOrDigits(string? key, bool valid)
    {
        Assert.Equal(valid, DataTabKeys.IsValidKey(key));
        if (valid)
        {
            Assert.Equal("Data.Tab." + key, DataTabKeys.AutomationId(key!));
            return;
        }

        Assert.Throws<ArgumentException>(() => DataTabPolicy.ForHost([key!], static _ => true));
    }

    /// <summary>Only the seven standard keys are standard, compared exactly.</summary>
    /// <remarks>Near miss: a case-insensitive check would take "overview" for a standard key with a Shared caption.</remarks>
    [Fact]
    public void OnlyTheSevenKeysAreStandard()
    {
        Assert.All(DataTabKeys.StandardOrder, static key => Assert.True(DataTabKeys.IsStandard(key)));
        Assert.False(DataTabKeys.IsStandard("overview"));
        Assert.False(DataTabKeys.IsStandard(RawView));
        Assert.False(DataTabKeys.IsStandard(null));
        Assert.Throws<ArgumentException>(() => DataTabKeys.CaptionKey(RawView));
    }

    /// <summary>Each standard caption resolves in the Shared catalog, with BMT's Summary tab captioned Overview.</summary>
    /// <param name="key">The standard key.</param>
    /// <param name="caption">Its US English caption.</param>
    /// <remarks>Near miss: a missing resource resolves to the visible key, Data.Tab.Overview.</remarks>
    [Theory]
    [InlineData("Overview", "Overview")]
    [InlineData("Records", "Records")]
    [InlineData("Dialogue", "Dialogue")]
    [InlineData("Actors", "Actors")]
    [InlineData("Layouts", "Layouts")]
    [InlineData("Unused", "Unused Content")]
    [InlineData("Reports", "Reports")]
    public void StandardCaptionsResolveInSharedStrings(string key, string caption)
    {
        var strings = SharedStrings.Create(CultureInfo.GetCultureInfo("en-US"));

        Assert.Equal("Data.Tab." + key, DataTabKeys.CaptionKey(key));
        Assert.Equal(caption, strings.GetString(DataTabKeys.CaptionKey(key)));
    }

    /// <summary>The placeholder texts and the strip's name resolve in the Shared catalog.</summary>
    /// <param name="resource">The Shared resource key.</param>
    /// <remarks>Near miss: a missing resource resolves to the visible key itself.</remarks>
    [Theory]
    [InlineData("Data.Tabs")]
    [InlineData("Data.Placeholder.OpenSource")]
    [InlineData("Data.Placeholder.Loading")]
    [InlineData("Data.Placeholder.Failed")]
    public void HostTextsResolveInSharedStrings(string resource)
    {
        var strings = SharedStrings.Create(CultureInfo.GetCultureInfo("en-US"));

        var text = strings.GetString(resource);

        Assert.NotEqual(resource, text);
        Assert.False(string.IsNullOrWhiteSpace(text));
    }

    /// <summary>Null arguments are refused by name.</summary>
    /// <remarks>Near miss: a null key selector would otherwise fail later with a null reference.</remarks>
    [Fact]
    public void NullArgumentsAreRefused()
    {
        Assert.Throws<ArgumentNullException>(() => DataTabPolicy.Order(null!, DataTabKeys.StandardOrder));
        Assert.Throws<ArgumentNullException>(() => DataTabPolicy.Order(["Overview"], null!));
        Assert.Throws<ArgumentNullException>(() =>
            DataTabPolicy.Order(Array.Empty<TestTab>(), null!, DataTabKeys.StandardOrder));
        Assert.Throws<ArgumentNullException>(() => DataTabPolicy.ForHost(["Overview"], null!));
        Assert.Throws<ArgumentNullException>(() => DataTabPolicy.WithConditional(null!, "Layouts", true));
        Assert.Throws<ArgumentException>(() => DataTabPolicy.WithConditional(["Overview"], "Lay outs", true));
        Assert.Throws<ArgumentNullException>(() => DataTabPolicy.SelectionAfter("Overview", null!));
    }

    /// <summary>An application's tab: its key and its caption.</summary>
    /// <param name="Key">The tab's key.</param>
    /// <param name="Caption">The tab's caption, which the policy never reads.</param>
    private sealed record TestTab(string Key, string Caption);
}
