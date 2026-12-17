using Microsoft.UI.Xaml;
using Slfx77.Multitool.WinUI.Browsing;
using Slfx77.Multitool.WinUI.Images;
using Xunit;

namespace Slfx77.Multitool.Core.Tests;

/// <summary>Exercises optional native group selection without replacing the application's leaf or expansion ownership.</summary>
public sealed class ThumbnailGroupTests
{
    /// <summary>Groups remain unchecked presentations until their adapter opts in, and visibility changes notify once.</summary>
    [Fact]
    public void GroupChecksAreOptInAndDoNotDiscardAggregateState()
    {
        var group = new ThumbnailGroup(Array.Empty<ThumbnailTile>());
        var notifications = new List<string?>();
        group.PropertyChanged += (_, args) => notifications.Add(args.PropertyName);

        Assert.False(group.CanCheck);
        Assert.False(group.IsChecked);
        Assert.Equal(Visibility.Collapsed, group.CheckVisibility);
        group.CanCheck = false;
        Assert.Empty(notifications);

        group.CanCheck = true;
        Assert.Equal(Visibility.Visible, group.CheckVisibility);
        Assert.Equal(new[] { nameof(group.CanCheck), nameof(group.CheckVisibility) }, notifications);
        notifications.Clear();
        group.CanCheck = true;
        Assert.Empty(notifications);

        group.IsChecked = null;
        notifications.Clear();
        group.CanCheck = false;
        Assert.Equal(Visibility.Collapsed, group.CheckVisibility);
        Assert.Null(group.IsChecked);
        Assert.Equal(new[] { nameof(group.CanCheck), nameof(group.CheckVisibility) }, notifications);
    }

    /// <summary>Aggregate check changes preserve the borrowed projection and expansion while duplicate values are silent.</summary>
    [Fact]
    public void MixedChecksNotifyWithoutEnumeratingLeavesOrChangingExpansion()
    {
        var leaves = LeavesThatMustNotBeEnumerated();
        var group = new ThumbnailGroup(leaves) { CanCheck = true, IsExpanded = true };
        var values = new List<bool?>();
        var properties = new List<string?>();
        group.PropertyChanged += (_, args) =>
        {
            properties.Add(args.PropertyName);
            values.Add(group.IsChecked);
        };

        group.IsChecked = false;
        group.IsChecked = true;
        group.IsChecked = true;
        group.IsChecked = null;
        group.IsChecked = null;
        group.IsChecked = false;

        Assert.Equal(new bool?[] { true, null, false }, values);
        Assert.All(properties, property => Assert.Equal(nameof(group.IsChecked), property));
        Assert.True(group.IsExpanded);
        Assert.True(group.CanExpand);
        Assert.Same(leaves, group.Items);
    }

    /// <summary>Binding and refresh publish authoritative mixed state without writing rules or enabling hidden checks.</summary>
    [Fact]
    public void BoundChecksRefreshWithoutWritingOrChangingAvailability()
    {
        var leaves = LeavesThatMustNotBeEnumerated();
        var group = new ThumbnailGroup(leaves) { IsExpanded = true };
        bool? state = null;
        var writes = new List<bool>();
        var values = new List<bool?>();
        group.PropertyChanged += (_, args) =>
        {
            if (args.PropertyName == nameof(group.IsChecked))
            {
                values.Add(group.IsChecked);
            }
        };

        group.BindExportGroupCheck(() => state, writes.Add);
        Assert.False(group.CanCheck);
        state = true;
        group.RefreshExportCheck();
        state = false;
        group.RefreshExportCheck();
        group.CanCheck = true;
        state = null;
        group.RefreshExportCheck();
        group.CanCheck = false;
        group.RefreshExportCheck();

        Assert.Collection(values, value => Assert.Null(value), value => Assert.True(value),
            value => Assert.False(value), value => Assert.Null(value), value => Assert.Null(value));
        Assert.Empty(writes);
        Assert.Null(group.IsChecked);
        Assert.False(group.CanCheck);
        Assert.Equal(Visibility.Collapsed, group.CheckVisibility);
        Assert.True(group.IsExpanded);
        Assert.Same(leaves, group.Items);
    }

    /// <summary>Mixed clicks check the group once, and ignored or rejected writes never shadow the owner's state.</summary>
    [Fact]
    public void BoundUserChecksRetainAuthoritativeState()
    {
        var group = new ThumbnailGroup(Array.Empty<ThumbnailTile>()) { CanCheck = true };
        bool? state = null;
        var accept = true;
        var writes = new List<bool>();
        group.BindExportGroupCheck(() => state, value =>
        {
            writes.Add(value);
            if (accept)
            {
                state = value;
            }
        });

        group.IsChecked = group.IsChecked != true;
        Assert.True(group.IsChecked);
        group.IsChecked = true;
        group.IsChecked = null;
        Assert.True(group.IsChecked);
        group.IsChecked = false;
        Assert.False(group.IsChecked);
        accept = false;
        group.IsChecked = true;

        Assert.Collection(writes, value => Assert.True(value), value => Assert.False(value),
            value => Assert.True(value));
        Assert.False(group.IsChecked);
    }

    /// <summary>Replacing and clearing bindings release both old callbacks while keeping availability application-owned.</summary>
    [Fact]
    public void ReplacedAndClearedCallbacksCannotReceiveLaterChecks()
    {
        var group = new ThumbnailGroup(Array.Empty<ThumbnailTile>()) { CanCheck = true };
        var firstRetired = false;
        group.BindExportGroupCheck(
            () => firstRetired ? throw new InvalidOperationException("Retired read callback.") : null,
            _ => throw new InvalidOperationException("Retired write callback."));
        firstRetired = true;
        bool? state = true;
        var secondRetired = false;
        group.BindExportGroupCheck(
            () => secondRetired ? throw new InvalidOperationException("Cleared read callback.") : state,
            value =>
            {
                if (secondRetired)
                {
                    throw new InvalidOperationException("Cleared write callback.");
                }

                state = value;
            });
        group.IsChecked = false;
        Assert.False(state);

        group.ClearExportCheck();
        secondRetired = true;
        group.RefreshExportCheck();
        Assert.False(group.IsChecked);
        Assert.True(group.CanCheck);
        group.IsChecked = true;
        group.IsChecked = null;

        Assert.Null(group.IsChecked);
        Assert.False(state);
        Assert.True(group.CanCheck);
    }

    /// <summary>Returns a lazy projection that fails if aggregate selection accidentally takes ownership of leaf enumeration.</summary>
    /// <returns>A retained but deliberately non-enumerable leaf projection.</returns>
    private static IEnumerable<ThumbnailTile> LeavesThatMustNotBeEnumerated()
    {
        foreach (var tile in Array.Empty<ThumbnailTile>())
        {
            yield return tile;
        }

        throw new InvalidOperationException("Group selection must remain application-owned.");
    }
}
