using Slfx77.Multitool.Core.Browsing;
using Xunit;

namespace Slfx77.Multitool.Core.Tests;

/// <summary>Checks bounded type-filter decisions, immutable publication and notification atomicity.</summary>
public sealed class BrowserTypeFilterSelectionTests
{
    private static readonly string[] RefreshedOrder = ["audio", "image", "video"];
    private static readonly string[] OriginalOrder = ["image", "audio"];

    /// <summary>Type descriptions reject missing identities, missing localization keys and negative counts.</summary>
    [Fact]
    public void OptionsValidateTheirImmutableValues()
    {
        Assert.Throws<ArgumentNullException>(() => new BrowserTypeFilterOption(null!, "Label", 0));
        Assert.Throws<ArgumentException>(() => new BrowserTypeFilterOption(" ", "Label", 0));
        Assert.Throws<ArgumentException>(() => new BrowserTypeFilterOption("", "Label", 0));
        Assert.Throws<ArgumentNullException>(() => new BrowserTypeFilterOption("type", null!, 0));
        Assert.Throws<ArgumentException>(() => new BrowserTypeFilterOption("type", "\t", 0));
        Assert.Throws<ArgumentException>(() => new BrowserTypeFilterOption("type", "", 0));
        Assert.Throws<ArgumentOutOfRangeException>(() => new BrowserTypeFilterOption("type", "Label", -1));
        var option = new BrowserTypeFilterOption(" Type ", " Label ", long.MaxValue);
        Assert.Equal(" Type ", option.Id);
        Assert.Equal(" Label ", option.LabelKey);
        Assert.Equal(long.MaxValue, option.Count);
    }

    /// <summary>Aggregate state distinguishes an empty filter, all, mixed and none, including zero-count types.</summary>
    [Fact]
    public void AggregateSelectionTracksAllNoneMixedAndEmpty()
    {
        var selection = new BrowserTypeFilterSelection();
        Assert.False(selection.AllSelected);
        Assert.Empty(selection.Options);
        selection.ReplaceOptions([Option("image", 0), Option("audio", 10)]);
        Assert.True(selection.AllSelected);
        selection.SetSelected("image", false);
        Assert.Null(selection.AllSelected);
        Assert.True(selection.IsSelected("audio"));
        Assert.False(selection.IsSelected("image"));
        selection.SelectAll(false);
        Assert.False(selection.AllSelected);
        selection.SelectAll(true);
        Assert.True(selection.AllSelected);
        selection.ReplaceOptions([]);
        Assert.False(selection.AllSelected);
        Assert.Empty(selection.SelectedIds);
    }

    /// <summary>Refresh retains decisions only for current identities, and newly discovered types start selected.</summary>
    [Fact]
    public void ReplacementPrunesRemovedDecisionsAndSelectsNewTypes()
    {
        var selection = new BrowserTypeFilterSelection();
        selection.ReplaceOptions([Option("image"), Option("audio"), Option("old")]);
        selection.SetSelected("image", false);
        selection.SetSelected("old", false);
        selection.ReplaceOptions([Option("audio"), Option("image"), Option("video")]);
        Assert.Equal(RefreshedOrder, selection.Options.Select(option => option.Id));
        Assert.True(selection.SelectedIds.SetEquals(["audio", "video"]));
        Assert.False(selection.IsSelected("old"));
        selection.ReplaceOptions([Option("old")]);
        Assert.True(selection.IsSelected("old"));
        Assert.True(selection.AllSelected);
    }

    /// <summary>An explicit source-reset policy selects retained types as well as newly discovered types.</summary>
    [Fact]
    public void ResetSelectionSelectsEveryReplacementOption()
    {
        var selection = new BrowserTypeFilterSelection();
        selection.ReplaceOptions([Option("image"), Option("audio")]);
        selection.SelectAll(false);
        selection.ReplaceOptions([Option("audio"), Option("image"), Option("new")], true);
        Assert.True(selection.AllSelected);
        Assert.True(selection.SelectedIds.SetEquals(["image", "audio", "new"]));
    }

    /// <summary>Type identity uses ordinal comparison independently of display keys or source naming conventions.</summary>
    [Fact]
    public void IdentitiesAreOrdinalAndUnknownWritesAreRejected()
    {
        var selection = new BrowserTypeFilterSelection();
        selection.ReplaceOptions([
            new BrowserTypeFilterOption("image", "Shared.Label", 1),
            new BrowserTypeFilterOption("IMAGE", "Shared.Label", 2)
        ]);
        selection.SetSelected("image", false);
        Assert.True(selection.IsSelected("IMAGE"));
        Assert.False(selection.IsSelected("Image"));
        Assert.Throws<ArgumentException>(() => selection.SetSelected("Image", true));
        Assert.Throws<ArgumentNullException>(() => selection.SetSelected(null!, true));
        Assert.Throws<ArgumentException>(() => selection.SetSelected(" ", false));
        Assert.Throws<ArgumentNullException>(() => selection.IsSelected(null!));
        Assert.Throws<ArgumentException>(() => selection.IsSelected(""));
        Assert.False(selection.IsUpdating);
        Assert.Equal("IMAGE", Assert.Single(selection.SelectedIds));
    }

    /// <summary>Invalid replacement data cannot partially replace options or publish incomplete decisions.</summary>
    [Fact]
    public void InvalidReplacementPreservesCommittedSnapshots()
    {
        var selection = new BrowserTypeFilterSelection();
        selection.ReplaceOptions([Option("old")]);
        selection.SelectAll(false);
        var options = selection.Options;
        var selected = selection.SelectedIds;
        var notifications = 0;
        selection.Changed += (_, _) => notifications++;
        Assert.Throws<ArgumentNullException>(() => selection.ReplaceOptions(null!));
        Assert.Throws<ArgumentException>(() => selection.ReplaceOptions([Option("new"), null!]));
        Assert.Throws<ArgumentException>(() => selection.ReplaceOptions([Option("same"), Option("same", 2)]));
        Assert.Same(options, selection.Options);
        Assert.Same(selected, selection.SelectedIds);
        Assert.False(selection.IsUpdating);
        Assert.Equal(0, notifications);
    }

    /// <summary>A lazy enumeration failure after an otherwise valid item leaves the old filter usable.</summary>
    [Fact]
    public void EnumerationFailureDoesNotCommitPartialState()
    {
        var selection = new BrowserTypeFilterSelection();
        selection.ReplaceOptions([Option("old")]);
        var options = selection.Options;
        var selected = selection.SelectedIds;
        Assert.Throws<InvalidDataException>(() => selection.ReplaceOptions(FailingOptions()));
        Assert.Same(options, selection.Options);
        Assert.Same(selected, selection.SelectedIds);
        Assert.False(selection.IsUpdating);
        selection.SetSelected("old", false);
        Assert.False(selection.AllSelected);
    }

    /// <summary>Descriptions are copied once and published snapshots cannot be mutated through collection interfaces.</summary>
    [Fact]
    public void SnapshotsAreImmutableAndDetachedFromInput()
    {
        var selection = new BrowserTypeFilterSelection();
        var source = new List<BrowserTypeFilterOption> { Option("image"), Option("audio") };
        selection.ReplaceOptions(source);
        var options = selection.Options;
        var selected = selection.SelectedIds;
        source.Clear();
        Assert.Equal(2, options.Count);
        Assert.Throws<NotSupportedException>(() => ((IList<BrowserTypeFilterOption>)options).Clear());
        Assert.Throws<NotSupportedException>(() => ((ISet<string>)selected).Add("foreign"));
        selection.SetSelected("audio", false);
        selection.ReplaceOptions([Option("video")]);
        Assert.Equal(OriginalOrder, options.Select(option => option.Id));
        Assert.True(selected.SetEquals(["image", "audio"]));
        Assert.Equal("video", Assert.Single(selection.SelectedIds));
    }

    /// <summary>Identical values and repeated checkbox actions preserve snapshots without redundant notifications.</summary>
    [Fact]
    public void NoOpMutationsDoNotNotifyOrReplaceSnapshots()
    {
        var selection = new BrowserTypeFilterSelection();
        var notifications = 0;
        selection.Changed += (_, _) => notifications++;
        selection.SelectAll(true);
        selection.ReplaceOptions([]);
        Assert.Equal(0, notifications);
        selection.ReplaceOptions([Option("image"), Option("audio")]);
        var options = selection.Options;
        var selected = selection.SelectedIds;
        selection.ReplaceOptions([Option("image"), Option("audio")], true);
        selection.SetSelected("audio", true);
        selection.SelectAll(true);
        Assert.Equal(1, notifications);
        Assert.Same(options, selection.Options);
        Assert.Same(selected, selection.SelectedIds);
        selection.SelectAll(false);
        selection.SelectAll(false);
        selection.SetSelected("audio", false);
        Assert.Equal(2, notifications);
    }

    /// <summary>Caption, count and display-order refreshes notify while preserving the same visibility decisions.</summary>
    [Fact]
    public void LabelCountAndOrderChangesNotify()
    {
        var selection = new BrowserTypeFilterSelection();
        selection.ReplaceOptions([Option("image"), Option("audio")]);
        selection.SetSelected("image", false);
        var notifications = 0;
        selection.Changed += (_, _) => notifications++;
        selection.ReplaceOptions([new BrowserTypeFilterOption("image", "Renamed", 1), Option("audio")]);
        Assert.Equal("Renamed", selection.Options[0].LabelKey);
        selection.ReplaceOptions([new BrowserTypeFilterOption("image", "Renamed", long.MaxValue), Option("audio")]);
        Assert.Equal(long.MaxValue, selection.Options[0].Count);
        selection.ReplaceOptions([Option("audio"), new BrowserTypeFilterOption("image", "Renamed", long.MaxValue)]);
        Assert.Equal(3, notifications);
        Assert.Equal("audio", selection.Options[0].Id);
        Assert.Equal("audio", Assert.Single(selection.SelectedIds));
    }

    /// <summary>Observers see a complete committed state while all mutation entry points remain guarded.</summary>
    [Fact]
    public void NotificationsRejectReentrantMutationsAndPermitQueries()
    {
        var selection = new BrowserTypeFilterSelection();
        var notifications = 0;
        selection.Changed += (sender, args) =>
        {
            Assert.Same(selection, sender);
            Assert.Same(EventArgs.Empty, args);
            Assert.True(selection.IsUpdating);
            Assert.Equal("image", Assert.Single(selection.Options).Id);
            Assert.True(selection.IsSelected("image"));
            Assert.True(selection.AllSelected);
            Assert.Throws<InvalidOperationException>(() => selection.ReplaceOptions([]));
            Assert.Throws<InvalidOperationException>(() => selection.SetSelected("image", false));
            Assert.Throws<InvalidOperationException>(() => selection.SelectAll(false));
            Assert.True(selection.IsUpdating);
            notifications++;
        };
        selection.ReplaceOptions([Option("image")]);
        Assert.Equal(1, notifications);
        Assert.False(selection.IsUpdating);
    }

    /// <summary>A source enumeration cannot mutate the filter before its replacement has finished validation.</summary>
    [Fact]
    public void ReentrantEnumerationCannotChangeCommittedState()
    {
        var selection = new BrowserTypeFilterSelection();
        selection.ReplaceOptions([Option("old")]);
        selection.ReplaceOptions(new[] { Option("new") }.Select(option =>
        {
            Assert.True(selection.IsUpdating);
            Assert.True(selection.IsSelected("old"));
            Assert.Throws<InvalidOperationException>(() => selection.SelectAll(false));
            return option;
        }));
        Assert.Equal("new", Assert.Single(selection.SelectedIds));
        Assert.False(selection.IsUpdating);
    }

    /// <summary>An observer failure propagates after commitment and cannot leave the update guard engaged.</summary>
    [Fact]
    public void ObserverFailurePreservesCommittedChangeAndReleasesGuard()
    {
        var selection = new BrowserTypeFilterSelection();
        selection.ReplaceOptions([Option("image"), Option("audio")]);
        var failure = new InvalidDataException("Observer failed.");
        EventHandler handler = (_, _) => throw failure;
        selection.Changed += handler;
        Assert.Same(failure, Assert.Throws<InvalidDataException>(() => selection.SetSelected("image", false)));
        Assert.False(selection.IsUpdating);
        Assert.Equal("audio", Assert.Single(selection.SelectedIds));
        selection.Changed -= handler;
        selection.SetSelected("image", true);
        Assert.True(selection.AllSelected);
    }

    /// <summary>Creates a distinct immutable option with a predictable localization key.</summary>
    /// <param name="id">Ordinal fixture identity.</param>
    /// <param name="count">Nonnegative fixture item count.</param>
    /// <returns>A new description whose label key derives from its identity.</returns>
    private static BrowserTypeFilterOption Option(string id, long count = 1)
    {
        return new BrowserTypeFilterOption(id, "Type." + id, count);
    }

    /// <summary>Yields one valid option before simulating a lazy adapter enumeration failure.</summary>
    /// <returns>A finite failing option sequence.</returns>
    /// <exception cref="InvalidDataException">Iteration continues after the first option.</exception>
    private static IEnumerable<BrowserTypeFilterOption> FailingOptions()
    {
        yield return Option("new");
        throw new InvalidDataException("Type enumeration failed.");
    }
}
