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

    /// <summary>Returns a lazy projection that fails if aggregate selection accidentally takes ownership of leaf enumeration.</summary>
    /// <returns>A retained but deliberately non-enumerable leaf projection.</returns>
    private static IEnumerable<ThumbnailTile> LeavesThatMustNotBeEnumerated()
    {
        foreach (var tile in Array.Empty<ThumbnailTile>()) yield return tile;
        throw new InvalidOperationException("Group selection must remain application-owned.");
    }
}
