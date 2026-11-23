using System.Collections.Specialized;
using System.ComponentModel;
using Slfx77.Multitool.Core.Browsing;
using Xunit;

namespace Slfx77.Multitool.Core.Tests;

/// <summary>Exercises immutable browser-tile replacement without resetting retained native list anchors.</summary>
public sealed class BrowserFilterReplacementTests
{
    private static readonly string[] IndexerProperties = ["Item[]"];
    private static readonly int[] ReplacementIndices = [0, 2];

    /// <summary>Indexed events identify changed occurrences while every observer sees the complete committed result.</summary>
    [Fact]
    public void ImmutableTileReplacementsPublishIndexedChangesAfterCompleteCommit()
    {
        using var controller = new BrowserFilterController<BrowserFilterTestItem>(item => [item.Name]);
        var previousFirst = new BrowserFilterTestItem("match");
        var anchor = new BrowserFilterTestItem("match anchor");
        var previousLast = new BrowserFilterTestItem("match");
        var nextFirst = new BrowserFilterTestItem("match");
        var nextLast = new BrowserFilterTestItem("match");
        controller.ReplaceItems([previousFirst, anchor, previousLast]);
        controller.SetFilter("match");
        var properties = new List<string?>();
        var indices = new List<int>();
        PropertyChangedEventHandler propertyChanged = (_, args) =>
        {
            Assert.True(controller.IsUpdating);
            Assert.Equal("match", controller.Query);
            AssertReferences(controller, nextFirst, anchor, nextLast);
            properties.Add(args.PropertyName);
        };
        NotifyCollectionChangedEventHandler collectionChanged = (_, args) =>
        {
            Assert.True(controller.IsUpdating);
            AssertReferences(controller, nextFirst, anchor, nextLast);
            Assert.Equal(NotifyCollectionChangedAction.Replace, args.Action);
            Assert.Equal(args.OldStartingIndex, args.NewStartingIndex);
            if (args.NewStartingIndex == 0)
            {
                Assert.Same(previousFirst, Assert.Single(args.OldItems!.Cast<object>()));
                Assert.Same(nextFirst, Assert.Single(args.NewItems!.Cast<object>()));
            }
            else
            {
                Assert.Equal(2, args.NewStartingIndex);
                Assert.Same(previousLast, Assert.Single(args.OldItems!.Cast<object>()));
                Assert.Same(nextLast, Assert.Single(args.NewItems!.Cast<object>()));
            }

            Assert.Throws<InvalidOperationException>(() => controller.ReplaceItems([]));
            Assert.Throws<InvalidOperationException>(() => controller.SetFilter("other"));
            Assert.Throws<InvalidOperationException>(controller.Dispose);
            indices.Add(args.NewStartingIndex);
        };
        ((INotifyPropertyChanged)controller.VisibleItems).PropertyChanged += propertyChanged;
        ((INotifyCollectionChanged)controller.VisibleItems).CollectionChanged += collectionChanged;
        try
        {
            controller.ReplaceItems([nextFirst, anchor, nextLast]);
        }
        finally
        {
            ((INotifyPropertyChanged)controller.VisibleItems).PropertyChanged -= propertyChanged;
            ((INotifyCollectionChanged)controller.VisibleItems).CollectionChanged -= collectionChanged;
        }

        Assert.Equal(IndexerProperties, properties);
        Assert.Equal(ReplacementIndices, indices);
        Assert.False(controller.IsUpdating);
        Assert.False(previousFirst.Disposed);
        Assert.False(previousLast.Disposed);
    }

    /// <summary>Reevaluating identical references changes neither collection nor indexer properties.</summary>
    [Fact]
    public void IdenticalReferencesRemainSilentForPropertiesAndCollection()
    {
        using var controller = new BrowserFilterController<BrowserFilterTestItem>(item => [item.Name]);
        var item = new BrowserFilterTestItem("same");
        controller.ReplaceItems([item, item]);
        var properties = 0;
        var collections = 0;
        ((INotifyPropertyChanged)controller.VisibleItems).PropertyChanged += (_, _) => properties++;
        ((INotifyCollectionChanged)controller.VisibleItems).CollectionChanged += (_, _) => collections++;
        controller.ReplaceItems([item, item]);
        controller.SetFilter("SAME");
        Assert.Equal("SAME", controller.Query);
        Assert.Equal(0, properties);
        Assert.Equal(0, collections);
        AssertReferences(controller, item, item);
    }

    /// <summary>Retained-reference movement remains structural even when count is fixed and other slots are new objects.</summary>
    /// <param name="repeated">Whether the original contains repeated references whose occurrences must remain conservative.</param>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void RetainedReferenceMovementWithReplacementUsesOneReset(bool repeated)
    {
        using var controller = new BrowserFilterController<BrowserFilterTestItem>(item => [item.Name]);
        var first = new BrowserFilterTestItem("first");
        var middle = repeated ? first : new BrowserFilterTestItem("middle");
        var last = new BrowserFilterTestItem("last");
        var replacement = new BrowserFilterTestItem("replacement");
        controller.ReplaceItems([first, middle, last]);
        var actions = new List<NotifyCollectionChangedAction>();
        ((INotifyCollectionChanged)controller.VisibleItems).CollectionChanged += (_, args) => actions.Add(args.Action);
        controller.ReplaceItems([repeated ? first : last, replacement, first]);
        Assert.Equal(new[] { NotifyCollectionChangedAction.Reset }, actions);
        AssertReferences(controller, repeated ? first : last, replacement, first);
    }

    /// <summary>A failing first replacement observer cannot leave later slots or the controller's source uncommitted.</summary>
    [Fact]
    public void ReplaceObserverFailureLeavesAllSlotsAndSourceCommitted()
    {
        using var controller = new BrowserFilterController<BrowserFilterTestItem>(item => [item.Name]);
        var anchor = new BrowserFilterTestItem("anchor");
        controller.ReplaceItems([
            new BrowserFilterTestItem("old first"), anchor, new BrowserFilterTestItem("old tail")
        ]);
        var nextFirst = new BrowserFilterTestItem("new first");
        var nextLast = new BrowserFilterTestItem("new tail");
        var failure = new IOException("replacement observer failed");
        var notifications = 0;
        NotifyCollectionChangedEventHandler changed = (_, args) =>
        {
            Assert.Equal(NotifyCollectionChangedAction.Replace, args.Action);
            Assert.Equal(0, args.NewStartingIndex);
            AssertReferences(controller, nextFirst, anchor, nextLast);
            notifications++;
            throw failure;
        };
        ((INotifyCollectionChanged)controller.VisibleItems).CollectionChanged += changed;
        try
        {
            Assert.Same(failure,
                Assert.Throws<IOException>(() => controller.ReplaceItems([nextFirst, anchor, nextLast])));
        }
        finally
        {
            ((INotifyCollectionChanged)controller.VisibleItems).CollectionChanged -= changed;
        }

        Assert.Equal(1, notifications);
        Assert.False(controller.IsUpdating);
        AssertReferences(controller, nextFirst, anchor, nextLast);
        controller.SetFilter("new tail");
        Assert.Same(nextLast, Assert.Single(controller.VisibleItems));
    }

    /// <summary>Indexer failure before any replacement event leaves final contents committed and permits later filtering.</summary>
    [Fact]
    public void IndexerObserverFailureLeavesAllSlotsCommittedWithoutCollectionEvents()
    {
        using var controller = new BrowserFilterController<BrowserFilterTestItem>(item => [item.Name]);
        controller.ReplaceItems([new BrowserFilterTestItem("old first"), new BrowserFilterTestItem("old tail")]);
        var nextFirst = new BrowserFilterTestItem("new first");
        var nextLast = new BrowserFilterTestItem("new tail");
        var failure = new IOException("indexer observer failed");
        var notifications = 0;
        PropertyChangedEventHandler changed = (_, args) =>
        {
            Assert.Equal("Item[]", args.PropertyName);
            AssertReferences(controller, nextFirst, nextLast);
            throw failure;
        };
        ((INotifyPropertyChanged)controller.VisibleItems).PropertyChanged += changed;
        ((INotifyCollectionChanged)controller.VisibleItems).CollectionChanged += (_, _) => notifications++;
        try
        {
            Assert.Same(failure, Assert.Throws<IOException>(() => controller.ReplaceItems([nextFirst, nextLast])));
        }
        finally
        {
            ((INotifyPropertyChanged)controller.VisibleItems).PropertyChanged -= changed;
        }

        Assert.Equal(0, notifications);
        Assert.False(controller.IsUpdating);
        AssertReferences(controller, nextFirst, nextLast);
        controller.SetFilter("new tail");
        Assert.Same(nextLast, Assert.Single(controller.VisibleItems));
    }

    /// <summary>Checks each original occurrence by reference rather than the fixture's deliberately equal-valued labels.</summary>
    /// <param name="controller">The real controller whose committed collection is inspected.</param>
    /// <param name="expected">The exact final objects in display order.</param>
    private static void AssertReferences(BrowserFilterController<BrowserFilterTestItem> controller,
        params BrowserFilterTestItem[] expected)
    {
        Assert.Equal(expected.Length, controller.VisibleItems.Count);
        for (var index = 0; index < expected.Length; index++)
        {
            Assert.Same(expected[index], controller.VisibleItems[index]);
        }
    }
}
