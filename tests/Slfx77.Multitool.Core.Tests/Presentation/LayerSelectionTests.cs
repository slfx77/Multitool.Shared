using Slfx77.Multitool.Core.Documents;
using Slfx77.Multitool.Core.Presentation;
using Xunit;

namespace Slfx77.Multitool.Core.Tests.Presentation;

/// <summary>
///     Checks source defaults, retained decisions, atomic snapshots and notification boundaries for reusable layer
///     controls.
/// </summary>
public sealed class LayerSelectionTests
{
    private static readonly DocumentText SharedLabel = DocumentText.Raw("same displayed name");
    private static readonly string[] OriginalOrder = ["first", "second"];
    private static readonly string[] ReversedOrder = ["second", "first"];

    /// <summary>
    ///     Descriptions validate identities and captions while retaining exact source identity and immutable display
    ///     expressions.
    /// </summary>
    [Fact]
    public void OptionValidatesAndRetainsImmutableInputs()
    {
        Assert.Throws<ArgumentNullException>(() => new LayerSelectionOption(null!, SharedLabel));
        Assert.Throws<ArgumentException>(() => new LayerSelectionOption("", SharedLabel));
        Assert.Throws<ArgumentException>(() => new LayerSelectionOption(" ", SharedLabel));
        Assert.Throws<ArgumentNullException>(() => new LayerSelectionOption("layer", null!));
        var description = DocumentText.Resource("Layer.Depth", 3, "00A0");
        var option = new LayerSelectionOption(" Layer ", SharedLabel, false, description);
        Assert.Equal(" Layer ", option.Id);
        Assert.Same(SharedLabel, option.Label);
        Assert.Same(description, option.Description);
        Assert.False(option.IsSelected);
        Assert.True(Option("default").IsSelected);
        Assert.Null(Option("default").Description);
    }

    /// <summary>Duplicate display names and case-distinct identities never combine independent source placements.</summary>
    [Fact]
    public void DuplicateLabelsRetainOrdinalIdentityAndIndependentDecisions()
    {
        var selection = new LayerSelection();
        selection.ReplaceOptions([Option("layer"), Option("LAYER")]);
        selection.SetSelected("layer", false);
        Assert.Equal(1, selection.SelectedCount);
        Assert.True(selection.IsSelected("LAYER"));
        Assert.False(selection.IsSelected("layer"));
        Assert.False(selection.IsSelected("Layer"));
        Assert.Throws<ArgumentException>(() => selection.SetSelected("Layer", true));
        Assert.Throws<ArgumentNullException>(() => selection.SetSelected(null!, true));
        Assert.Throws<ArgumentException>(() => selection.SetSelected(" ", true));
        Assert.Throws<ArgumentNullException>(() => selection.IsSelected(null!));
        Assert.Throws<ArgumentException>(() => selection.IsSelected(""));
        Assert.True(selection.Options[0].IsSelected);
        Assert.False(selection.IsUpdating);
    }

    /// <summary>Ordinary replacement applies exact incoming defaults instead of retaining decisions from a previous source.</summary>
    [Fact]
    public void SourceReplacementUsesIncomingDefaults()
    {
        var selection = new LayerSelection();
        selection.ReplaceOptions([Option("first"), Option("second", false)]);
        selection.SetSelected("first", false);
        selection.SetSelected("second", true);
        selection.ReplaceOptions([Option("first"), Option("second", false), Option("new", false)]);
        Assert.Equal("first", Assert.Single(selection.SelectedIds));
        Assert.False(selection.IsSelected("second"));
        Assert.False(selection.IsSelected("new"));
        Assert.Equal(1, selection.SelectedCount);
    }

    /// <summary>Explicit retention keeps current-ID decisions, uses new defaults and forgets removed identities.</summary>
    [Fact]
    public void RetainedReplacementPreservesOnlyExistingDecisions()
    {
        var selection = new LayerSelection();
        selection.ReplaceOptions([Option("first"), Option("second", false), Option("removed")]);
        selection.SetSelected("first", false);
        selection.SetSelected("second", true);
        selection.ReplaceOptions([Option("second", false), Option("first"), Option("new-on"), Option("new-off", false)],
            true);
        Assert.True(selection.SelectedIds.SetEquals(["second", "new-on"]));
        Assert.False(selection.IsSelected("removed"));
        selection.ReplaceOptions([Option("removed", false)], true);
        Assert.Empty(selection.SelectedIds);
        selection.ReplaceOptions([]);
        Assert.Empty(selection.Options);
        Assert.Equal(0, selection.SelectedCount);
    }

    /// <summary>Input collection mutation and future selection changes cannot mutate previously published snapshots.</summary>
    [Fact]
    public void SnapshotsRemainDetachedAndImmutable()
    {
        var selection = new LayerSelection();
        var source = new List<LayerSelectionOption> { Option("first"), Option("second") };
        selection.ReplaceOptions(source);
        var options = selection.Options;
        var selected = selection.SelectedIds;
        source.Clear();
        Assert.Equal(OriginalOrder, options.Select(option => option.Id));
        Assert.Throws<NotSupportedException>(() => ((IList<LayerSelectionOption>)options).Clear());
        Assert.Throws<NotSupportedException>(() => ((ISet<string>)selected).Add("foreign"));
        selection.SetSelected("first", false);
        selection.ReplaceOptions([Option("third", false)]);
        Assert.Equal(OriginalOrder, options.Select(option => option.Id));
        Assert.True(selected.SetEquals(OriginalOrder));
        Assert.Empty(selection.SelectedIds);
    }

    /// <summary>Validation and enumeration failures leave the complete committed state and its snapshot identities intact.</summary>
    [Fact]
    public void InvalidReplacementDoesNotPublishPartialState()
    {
        var selection = new LayerSelection();
        selection.ReplaceOptions([Option("old")]);
        var options = selection.Options;
        var selected = selection.SelectedIds;
        var notifications = 0;
        selection.Changed += (_, _) => notifications++;
        Assert.Throws<ArgumentNullException>(() => selection.ReplaceOptions(null!));
        Assert.Throws<ArgumentException>(() => selection.ReplaceOptions([Option("new"), null!]));
        Assert.Throws<ArgumentException>(() => selection.ReplaceOptions([Option("same"), Option("same", false)]));
        Assert.Throws<InvalidDataException>(() => selection.ReplaceOptions(FailingOptions()));
        Assert.Same(options, selection.Options);
        Assert.Same(selected, selection.SelectedIds);
        Assert.Equal(0, notifications);
        Assert.False(selection.IsUpdating);
        selection.SetSelected("old", false);
        Assert.Equal(1, notifications);
    }

    /// <summary>Single and bulk edits publish once per committed change while repeated decisions remain no-ops.</summary>
    [Fact]
    public void SingleAndBulkChangesHaveOneCommittedNotification()
    {
        var selection = new LayerSelection();
        var notifications = 0;
        selection.Changed += (sender, _) =>
        {
            Assert.Same(selection, sender);
            Assert.True(selection.IsUpdating);
            Assert.Equal(selection.SelectedIds.Count, selection.SelectedCount);
            notifications++;
        };
        selection.SelectAll(true);
        selection.SelectAll(false);
        selection.ReplaceOptions([]);
        Assert.Equal(0, notifications);
        selection.ReplaceOptions([Option("first"), Option("second", false)]);
        Assert.Equal(1, notifications);
        selection.SetSelected("first", true);
        selection.SetSelected("second", true);
        selection.SelectAll(true);
        Assert.Equal(2, notifications);
        Assert.Equal(2, selection.SelectedCount);
        selection.SelectAll(false);
        selection.SelectAll(false);
        selection.SetSelected("first", false);
        Assert.Equal(3, notifications);
        Assert.Empty(selection.SelectedIds);
    }

    /// <summary>Equivalent descriptors sharing immutable text expressions preserve no-op snapshots without catalog comparison.</summary>
    [Fact]
    public void EquivalentDescriptionsAndDecisionsPreserveSnapshotIdentity()
    {
        var description = DocumentText.Resource("Layer.Metadata", 3);
        var selection = new LayerSelection();
        selection.ReplaceOptions([
            new LayerSelectionOption("first", SharedLabel, true, description), Option("second", false)
        ]);
        var options = selection.Options;
        var selected = selection.SelectedIds;
        var notifications = 0;
        selection.Changed += (_, _) => notifications++;
        selection.ReplaceOptions([
            new LayerSelectionOption("first", SharedLabel, true, description), Option("second", false)
        ]);
        selection.SetSelected("second", false);
        Assert.Equal(0, notifications);
        Assert.Same(options, selection.Options);
        Assert.Same(selected, selection.SelectedIds);
    }

    /// <summary>Ordering, immutable caption expressions, descriptions and incoming defaults are committed descriptor changes.</summary>
    [Fact]
    public void DescriptionChangesNotifyWithoutDiscardingRetainedDecisions()
    {
        var selection = new LayerSelection();
        selection.ReplaceOptions([Option("first"), Option("second")]);
        selection.SetSelected("first", false);
        var notifications = 0;
        selection.Changed += (_, _) => notifications++;
        selection.ReplaceOptions([Option("second"), Option("first")], true);
        Assert.Equal(ReversedOrder, selection.Options.Select(option => option.Id));
        Assert.Equal(1, notifications);
        var caption = DocumentText.Resource("Layer.Unnamed");
        var second = selection.Options[0];
        selection.ReplaceOptions([second, new LayerSelectionOption("first", caption)], true);
        Assert.Equal(2, notifications);
        var description = DocumentText.Raw("offset 0000A0");
        selection.ReplaceOptions([second, new LayerSelectionOption("first", caption, description: description)], true);
        Assert.Equal(3, notifications);
        selection.ReplaceOptions([second, new LayerSelectionOption("first", caption, false, description)], true);
        Assert.Equal(4, notifications);
        Assert.False(selection.IsSelected("first"));
        Assert.True(selection.IsSelected("second"));
    }

    /// <summary>Even no-op mutation attempts are rejected during callbacks while committed snapshots remain readable.</summary>
    [Fact]
    public void ReentrantNoOpMutationsAreRejectedDuringNotification()
    {
        var selection = new LayerSelection();
        selection.Changed += (_, _) =>
        {
            Assert.True(selection.IsUpdating);
            Assert.True(selection.IsSelected("first"));
            Assert.Throws<InvalidOperationException>(() => selection.SetSelected("first", true));
            Assert.Throws<InvalidOperationException>(() => selection.SelectAll(true));
            Assert.Throws<InvalidOperationException>(() => selection.ReplaceOptions(selection.Options));
            Assert.Throws<InvalidOperationException>(() => selection.ReplaceOptions(null!));
        };
        selection.ReplaceOptions([Option("first")]);
        Assert.False(selection.IsUpdating);
        Assert.Equal("first", Assert.Single(selection.SelectedIds));
    }

    /// <summary>Input enumeration observes prior committed state and cannot recursively mutate the pending replacement.</summary>
    [Fact]
    public void EnumerationRejectsReentrancyBeforeCommit()
    {
        var selection = new LayerSelection();
        selection.ReplaceOptions([Option("old")]);
        selection.ReplaceOptions(ReentrantOptions(selection));
        Assert.Equal("new", Assert.Single(selection.SelectedIds));
        Assert.False(selection.IsUpdating);
    }

    /// <summary>An observer failure propagates after commitment and cannot leave the controller permanently updating.</summary>
    [Fact]
    public void ObserverFailurePreservesCommitAndReleasesMutationGuard()
    {
        var selection = new LayerSelection();
        EventHandler failure = (_, _) => throw new InvalidDataException("observer failure");
        selection.Changed += failure;
        Assert.Throws<InvalidDataException>(() => selection.ReplaceOptions([Option("first")]));
        Assert.Equal("first", Assert.Single(selection.SelectedIds));
        Assert.False(selection.IsUpdating);
        selection.Changed -= failure;
        selection.SetSelected("first", false);
        Assert.Empty(selection.SelectedIds);
    }

    /// <summary>Creates distinct source identities sharing one immutable display caption.</summary>
    /// <param name="id">The exact source identity.</param>
    /// <param name="selected">The incoming default.</param>
    /// <returns>The immutable option.</returns>
    private static LayerSelectionOption Option(string id, bool selected = true)
    {
        return new LayerSelectionOption(id, SharedLabel, selected);
    }

    /// <summary>Fails after one valid option so partial input cannot replace committed state.</summary>
    /// <returns>An enumeration that throws after its first item.</returns>
    /// <exception cref="InvalidDataException">The deliberate source-enumeration failure.</exception>
    private static IEnumerable<LayerSelectionOption> FailingOptions()
    {
        yield return Option("partial");
        throw new InvalidDataException("source enumeration failed");
    }

    /// <summary>Probes the replacement guard from adapter enumeration while the previous state remains committed.</summary>
    /// <param name="selection">The controller currently evaluating replacement input.</param>
    /// <returns>One valid replacement after attempted reentrant no-op writes.</returns>
    private static IEnumerable<LayerSelectionOption> ReentrantOptions(LayerSelection selection)
    {
        Assert.True(selection.IsUpdating);
        Assert.True(selection.IsSelected("old"));
        Assert.Throws<InvalidOperationException>(() => selection.SetSelected("old", true));
        Assert.Throws<InvalidOperationException>(() => selection.SelectAll(true));
        yield return Option("new");
        Assert.True(selection.IsSelected("old"));
        Assert.False(selection.IsSelected("new"));
    }
}
