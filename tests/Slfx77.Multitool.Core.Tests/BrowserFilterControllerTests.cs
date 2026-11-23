using System.Collections;
using System.Collections.Specialized;
using System.ComponentModel;
using Slfx77.Multitool.Core.Browsing;
using Xunit;

namespace Slfx77.Multitool.Core.Tests;

/// <summary>Exercises portable browser projection through real observable results and borrowed item identities.</summary>
public sealed class BrowserFilterControllerTests
{
    /// <summary>Replacement enumerates the caller's sequence once and does not retain its mutable list.</summary>
    [Fact]
    public void ReplacementCopiesSequenceOnceWithoutCloningItems()
    {
        using var controller = new BrowserFilterController<BrowserFilterTestItem>(Fields);
        var first = new BrowserFilterTestItem("first");
        var second = new BrowserFilterTestItem("second");
        var source = new List<BrowserFilterTestItem> { first, second };
        var visited = 0;
        controller.ReplaceItems(source.Select(item =>
        {
            if (++visited > 2)
            {
                throw new InvalidOperationException("Source enumerated again.");
            }

            return item;
        }));
        source.Clear();
        Assert.Equal(2, visited);
        Assert.Equal(2, controller.SourceCount);
        Assert.Same(first, controller.VisibleItems[0]);
        Assert.Same(second, controller.VisibleItems[1]);
        controller.SetFilter("second");
        Assert.Same(second, Assert.Single(controller.VisibleItems));
    }

    /// <summary>Whitespace disables text matching but still applies the independent adapter predicate.</summary>
    /// <param name="query">A query that contains no searchable characters.</param>
    [Theory]
    [InlineData("")]
    [InlineData(" ")]
    [InlineData("\t\r\n")]
    [InlineData("\u00A0")]
    public void EmptySearchSkipsFieldsButRetainsPredicate(string query)
    {
        using var controller = new BrowserFilterController<BrowserFilterTestItem>(_ =>
            throw new InvalidOperationException("An empty query must not enumerate fields."));
        var accepted = new BrowserFilterTestItem("accepted");
        controller.ReplaceItems([accepted, new BrowserFilterTestItem("rejected", eligible: false)]);
        controller.SetFilter(query, item => item.Eligible);
        Assert.Equal(query, controller.Query);
        Assert.Same(accepted, Assert.Single(controller.VisibleItems));
    }

    /// <summary>Search matches different adapter fields without depending on localized case rules.</summary>
    /// <param name="query">A name or path substring using different letter case.</param>
    [Theory]
    [InlineData("VOICE")]
    [InlineData("DATA/Sub")]
    [InlineData("tone.WAV")]
    public void SearchMatchesAnyFieldWithOrdinalIgnoreCase(string query)
    {
        using var controller = new BrowserFilterController<BrowserFilterTestItem>(Fields);
        var item = new BrowserFilterTestItem("voice", "data/sub/tone.wav");
        controller.ReplaceItems([new BrowserFilterTestItem("unrelated"), item]);
        controller.SetFilter(query);
        Assert.Same(item, Assert.Single(controller.VisibleItems));
    }

    /// <summary>Nonempty queries retain literal surrounding spaces instead of changing the caller's search semantics.</summary>
    [Fact]
    public void LiteralWhitespaceIsNotTrimmedAndNullFieldsAreIgnored()
    {
        using var controller = new BrowserFilterController<BrowserFilterTestItem>(Fields);
        var spaced = new BrowserFilterTestItem(" tone ");
        controller.ReplaceItems([new BrowserFilterTestItem("tone"), spaced]);
        controller.SetFilter(" tone ");
        Assert.Equal(" tone ", controller.Query);
        Assert.Same(spaced, Assert.Single(controller.VisibleItems));
    }

    /// <summary>Filtering never merges equal labels, calls value equality, or recreates retained item objects.</summary>
    [Fact]
    public void DuplicateLabelsAndRepeatedReferencesRetainSourcePositions()
    {
        using var controller = new BrowserFilterController<BrowserFilterTestItem>(Fields);
        var first = new BrowserFilterTestItem("same");
        var second = new BrowserFilterTestItem("same");
        Assert.True(first.Equals(second));
        controller.ReplaceItems([first, second, first]);
        controller.SetFilter("SAME");
        Assert.Equal(3, controller.VisibleItems.Count);
        Assert.Same(first, controller.VisibleItems[0]);
        Assert.Same(second, controller.VisibleItems[1]);
        Assert.Same(first, controller.VisibleItems[2]);
    }

    /// <summary>Equivalent visible results retain the collection and avoid resets that would move native scroll or focus.</summary>
    [Fact]
    public void UnchangedReferencesDoNotNotifyButFilterStateStillCommits()
    {
        using var controller = new BrowserFilterController<BrowserFilterTestItem>(Fields);
        var item = new BrowserFilterTestItem("same");
        controller.ReplaceItems([item]);
        var view = controller.VisibleItems;
        var notifications = 0;
        ((INotifyCollectionChanged)view).CollectionChanged += (_, _) => notifications++;
        controller.SetFilter("SAME");
        controller.SetFilter("same");
        controller.ReplaceItems([item, new BrowserFilterTestItem("hidden")]);
        Assert.Same(view, controller.VisibleItems);
        Assert.Same(item, Assert.Single(view));
        Assert.Equal("same", controller.Query);
        Assert.Equal(2, controller.SourceCount);
        Assert.Equal(0, notifications);
    }

    /// <summary>Equal-valued replacement objects publish indexed changes while structural changes retain complete resets.</summary>
    [Fact]
    public void ReferenceReplacementAndOrderChangesAreObservable()
    {
        using var controller = new BrowserFilterController<BrowserFilterTestItem>(Fields);
        var first = new BrowserFilterTestItem("same");
        var second = new BrowserFilterTestItem("same");
        controller.ReplaceItems([first]);
        var notifications = new List<NotifyCollectionChangedAction>();
        ((INotifyCollectionChanged)controller.VisibleItems).CollectionChanged += (_, args) =>
        {
            Assert.True(controller.IsUpdating);
            notifications.Add(args.Action);
        };
        controller.ReplaceItems([second]);
        Assert.Same(second, Assert.Single(controller.VisibleItems));
        controller.ReplaceItems([first, second]);
        controller.ReplaceItems([second, first]);
        Assert.Same(second, controller.VisibleItems[0]);
        Assert.Same(first, controller.VisibleItems[1]);
        Assert.Equal(new[]
        {
            NotifyCollectionChangedAction.Replace, NotifyCollectionChangedAction.Reset,
            NotifyCollectionChangedAction.Reset
        }, notifications);
    }

    /// <summary>Hiding and revealing an item leaves external preview focus, checks and resource ownership intact.</summary>
    [Fact]
    public void HiddenItemsKeepIndependentSelectionAndCanBeRevealed()
    {
        using var controller = new BrowserFilterController<BrowserFilterTestItem>(Fields);
        var focused = new BrowserFilterTestItem("selected");
        var checks = new HashSet<BrowserFilterTestItem>(ReferenceEqualityComparer.Instance) { focused };
        controller.ReplaceItems([focused]);
        controller.SetFilter("missing");
        Assert.Empty(controller.VisibleItems);
        Assert.Same(focused, Assert.Single(checks));
        Assert.False(focused.Disposed);
        controller.SetFilter("");
        Assert.Same(focused, Assert.Single(controller.VisibleItems));
        Assert.Same(focused, Assert.Single(checks));
    }

    /// <summary>A repeated query reevaluates mutable metadata even when the query and callback identities are unchanged.</summary>
    [Fact]
    public void RepeatedFilterObservesChangedAdapterMetadata()
    {
        using var controller = new BrowserFilterController<BrowserFilterTestItem>(Fields);
        var item = new BrowserFilterTestItem("before");
        controller.ReplaceItems([item]);
        controller.SetFilter("after");
        Assert.Empty(controller.VisibleItems);
        item.Name = "after";
        controller.SetFilter("after");
        Assert.Same(item, Assert.Single(controller.VisibleItems));
    }

    /// <summary>A late predicate failure preserves the old query, predicate, source and result without partial notifications.</summary>
    [Fact]
    public void FailedPredicateDoesNotCommitPartialFilter()
    {
        using var controller = new BrowserFilterController<BrowserFilterTestItem>(Fields);
        var accepted = new BrowserFilterTestItem("old", eligible: true);
        var rejected = new BrowserFilterTestItem("old", eligible: false);
        controller.ReplaceItems([accepted, rejected]);
        controller.SetFilter("old", item => item.Eligible);
        var notifications = 0;
        ((INotifyCollectionChanged)controller.VisibleItems).CollectionChanged += (_, _) => notifications++;
        var failure = new InvalidDataException("adapter predicate failed");
        Assert.Same(failure, Assert.Throws<InvalidDataException>(() => controller.SetFilter("", item =>
            ReferenceEquals(item, rejected) ? throw failure : true)));
        Assert.Equal("old", controller.Query);
        Assert.Equal(2, controller.SourceCount);
        Assert.Same(accepted, Assert.Single(controller.VisibleItems));
        Assert.False(controller.IsUpdating);
        Assert.Equal(0, notifications);
        controller.ReplaceItems([rejected, accepted]);
        Assert.Same(accepted, Assert.Single(controller.VisibleItems));
    }

    /// <summary>Field-enumeration failure after an earlier match cannot publish an incomplete search result.</summary>
    [Fact]
    public void FailedFieldEnumerationDoesNotCommitPartialSearch()
    {
        using var controller = new BrowserFilterController<BrowserFilterTestItem>(item =>
            item.Eligible ? Fields(item) : FailingFields());
        var first = new BrowserFilterTestItem("match");
        var second = new BrowserFilterTestItem("match", eligible: false);
        controller.ReplaceItems([first, second]);
        Assert.Throws<InvalidDataException>(() => controller.SetFilter("match"));
        Assert.Equal("", controller.Query);
        Assert.Equal(2, controller.VisibleItems.Count);
        Assert.Same(first, controller.VisibleItems[0]);
        Assert.Same(second, controller.VisibleItems[1]);
        Assert.False(controller.IsUpdating);
    }

    /// <summary>A replacement that cannot be enumerated leaves the previously copied source available to later filtering.</summary>
    [Fact]
    public void FailedSourceEnumerationPreservesPreviousSnapshot()
    {
        using var controller = new BrowserFilterController<BrowserFilterTestItem>(Fields);
        var original = new BrowserFilterTestItem("original");
        controller.ReplaceItems([original]);
        Assert.Throws<InvalidDataException>(() => controller.ReplaceItems(
            new[] { new BrowserFilterTestItem("new"), original }.Select(item =>
                ReferenceEquals(item, original) ? throw new InvalidDataException("source failed") : item)));
        controller.SetFilter("original");
        Assert.Equal(1, controller.SourceCount);
        Assert.Same(original, Assert.Single(controller.VisibleItems));
    }

    /// <summary>Evaluation failure while replacing items preserves both the old source and its already committed query.</summary>
    [Fact]
    public void FailedReplacementEvaluationPreservesOriginalSource()
    {
        using var controller = new BrowserFilterController<BrowserFilterTestItem>(item =>
            item.Eligible ? Fields(item) : throw new InvalidDataException("fields failed"));
        var original = new BrowserFilterTestItem("same");
        controller.ReplaceItems([original]);
        controller.SetFilter("same");
        Assert.Throws<InvalidDataException>(() => controller.ReplaceItems(
            [new BrowserFilterTestItem("same"), new BrowserFilterTestItem("same", eligible: false)]));
        Assert.Equal("same", controller.Query);
        Assert.Equal(1, controller.SourceCount);
        Assert.Same(original, Assert.Single(controller.VisibleItems));
        controller.SetFilter("");
        Assert.Same(original, Assert.Single(controller.VisibleItems));
    }

    /// <summary>Invalid inputs do not clear the last valid projection or leave its update guard engaged.</summary>
    [Fact]
    public void InvalidInputsPreserveCommittedState()
    {
        Assert.Throws<ArgumentNullException>(() => new BrowserFilterController<BrowserFilterTestItem>(null!));
        using var controller = new BrowserFilterController<BrowserFilterTestItem>(Fields);
        var original = new BrowserFilterTestItem("original");
        controller.ReplaceItems([original]);
        Assert.Throws<ArgumentNullException>(() => controller.ReplaceItems(null!));
        Assert.Throws<ArgumentException>(() => controller.ReplaceItems([original, null!]));
        Assert.Throws<ArgumentNullException>(() => controller.SetFilter(null!));
        Assert.False(controller.IsUpdating);
        Assert.Same(original, Assert.Single(controller.VisibleItems));
    }

    /// <summary>A null field sequence is an adapter error instead of an implicit no-match result.</summary>
    [Fact]
    public void NullFieldSequencePreservesStateAndReportsAdapterFailure()
    {
        using var controller = new BrowserFilterController<BrowserFilterTestItem>(_ => null!);
        var item = new BrowserFilterTestItem("original");
        controller.ReplaceItems([item]);
        Assert.Throws<InvalidOperationException>(() => controller.SetFilter("query"));
        Assert.Equal("", controller.Query);
        Assert.Same(item, Assert.Single(controller.VisibleItems));
    }

    /// <summary>All mutation entry points reject calls made by an adapter while the outer update can still finish.</summary>
    [Fact]
    public void ReentrantAdapterMutationsAreRejected()
    {
        using var controller = new BrowserFilterController<BrowserFilterTestItem>(Fields);
        var item = new BrowserFilterTestItem("item");
        controller.ReplaceItems([item]);
        controller.SetFilter("", _ =>
        {
            Assert.True(controller.IsUpdating);
            Assert.Throws<InvalidOperationException>(() => controller.SetFilter("other"));
            Assert.Throws<InvalidOperationException>(() => controller.ReplaceItems([]));
            Assert.Throws<InvalidOperationException>(controller.Dispose);
            Assert.True(controller.IsUpdating);
            return true;
        });
        Assert.False(controller.IsUpdating);
        Assert.Same(item, Assert.Single(controller.VisibleItems));
    }

    /// <summary>Every notification sees committed contents and filter state, with reentrant mutation still blocked.</summary>
    [Fact]
    public void NotificationsSeeOnlyCompleteCommittedResult()
    {
        using var controller = new BrowserFilterController<BrowserFilterTestItem>(Fields);
        var item = new BrowserFilterTestItem("keep");
        controller.ReplaceItems([new BrowserFilterTestItem("drop"), item]);
        var properties = new List<string?>();
        var resets = 0;
        PropertyChangedEventHandler propertyChanged = (_, args) =>
        {
            Assert.True(controller.IsUpdating);
            Assert.Equal("keep", controller.Query);
            Assert.Same(item, Assert.Single(controller.VisibleItems));
            properties.Add(args.PropertyName);
        };
        ((INotifyPropertyChanged)controller.VisibleItems).PropertyChanged += propertyChanged;
        NotifyCollectionChangedEventHandler changed = (_, args) =>
        {
            Assert.True(controller.IsUpdating);
            Assert.Equal(NotifyCollectionChangedAction.Reset, args.Action);
            Assert.Equal(2, controller.SourceCount);
            Assert.Same(item, Assert.Single(controller.VisibleItems));
            Assert.Throws<InvalidOperationException>(() => controller.ReplaceItems([]));
            resets++;
        };
        ((INotifyCollectionChanged)controller.VisibleItems).CollectionChanged += changed;
        controller.SetFilter("keep");
        Assert.Equal(new[] { "Count", "Item[]" }, properties);
        Assert.Equal(1, resets);
        ((INotifyCollectionChanged)controller.VisibleItems).CollectionChanged -= changed;
        ((INotifyPropertyChanged)controller.VisibleItems).PropertyChanged -= propertyChanged;
    }

    /// <summary>Observer failure is reported after commitment, and the controller can service a later update.</summary>
    [Fact]
    public void SubscriberFailureDoesNotClaimRollbackOrPoisonGuard()
    {
        using var controller = new BrowserFilterController<BrowserFilterTestItem>(Fields);
        var item = new BrowserFilterTestItem("keep");
        controller.ReplaceItems([new BrowserFilterTestItem("drop"), item]);
        var failure = new InvalidDataException("observer failed");
        NotifyCollectionChangedEventHandler changed = (_, _) => throw failure;
        ((INotifyCollectionChanged)controller.VisibleItems).CollectionChanged += changed;
        Assert.Same(failure, Assert.Throws<InvalidDataException>(() => controller.SetFilter("keep")));
        Assert.Equal("keep", controller.Query);
        Assert.Same(item, Assert.Single(controller.VisibleItems));
        Assert.False(controller.IsUpdating);
        ((INotifyCollectionChanged)controller.VisibleItems).CollectionChanged -= changed;
        controller.SetFilter("");
        Assert.Equal(2, controller.VisibleItems.Count);
    }

    /// <summary>Failure before the Reset event still leaves one complete committed result, never a partially rebuilt list.</summary>
    /// <param name="property">The earlier property notification that deliberately fails.</param>
    [Theory]
    [InlineData("Count")]
    [InlineData("Item[]")]
    public void PropertySubscriberFailureLeavesCompleteResult(string property)
    {
        using var controller = new BrowserFilterController<BrowserFilterTestItem>(Fields);
        var item = new BrowserFilterTestItem("keep");
        controller.ReplaceItems([new BrowserFilterTestItem("drop"), item]);
        var failure = new InvalidDataException("property observer failed");
        PropertyChangedEventHandler changed = (_, args) =>
        {
            if (args.PropertyName == property)
            {
                throw failure;
            }
        };
        var resets = 0;
        ((INotifyPropertyChanged)controller.VisibleItems).PropertyChanged += changed;
        ((INotifyCollectionChanged)controller.VisibleItems).CollectionChanged += (_, _) => resets++;
        Assert.Same(failure, Assert.Throws<InvalidDataException>(() => controller.SetFilter("keep")));
        Assert.Equal("keep", controller.Query);
        Assert.Same(item, Assert.Single(controller.VisibleItems));
        Assert.False(controller.IsUpdating);
        Assert.Equal(0, resets);
        ((INotifyPropertyChanged)controller.VisibleItems).PropertyChanged -= changed;
        controller.SetFilter("");
        Assert.Equal(2, controller.VisibleItems.Count);
        Assert.Equal(1, resets);
    }

    /// <summary>Callers cannot bypass the controller by writing through its retained read-only view.</summary>
    [Fact]
    public void VisibleCollectionCannotBeMutatedByConsumers()
    {
        using var controller = new BrowserFilterController<BrowserFilterTestItem>(Fields);
        Assert.Throws<NotSupportedException>(() =>
            ((IList)controller.VisibleItems).Add(new BrowserFilterTestItem("foreign")));
        Assert.Equal(0, controller.SourceCount);
        Assert.Empty(controller.VisibleItems);
    }

    /// <summary>Disposal drops retained references while leaving borrowed assets usable and later reads well-defined.</summary>
    [Fact]
    public void DisposalClearsReferencesWithoutDisposingBorrowedItems()
    {
        var controller = new BrowserFilterController<BrowserFilterTestItem>(Fields);
        var item = new BrowserFilterTestItem("borrowed");
        controller.ReplaceItems([item]);
        var view = controller.VisibleItems;
        controller.Dispose();
        controller.Dispose();
        Assert.Same(view, controller.VisibleItems);
        Assert.Empty(view);
        Assert.Equal(0, controller.SourceCount);
        Assert.Equal("", controller.Query);
        Assert.False(item.Disposed);
        Assert.False(controller.IsUpdating);
        Assert.Throws<ObjectDisposedException>(() => controller.SetFilter("anything"));
        Assert.Throws<ObjectDisposedException>(() => controller.ReplaceItems([]));
    }

    /// <summary>
    ///     Even a failing disposal observer cannot leave item ownership retained or make disposal retry its
    ///     notifications.
    /// </summary>
    [Fact]
    public void DisposalNotificationFailureLeavesDisposalCommitted()
    {
        var controller = new BrowserFilterController<BrowserFilterTestItem>(Fields);
        var item = new BrowserFilterTestItem("borrowed");
        controller.ReplaceItems([item]);
        ((INotifyCollectionChanged)controller.VisibleItems).CollectionChanged += (_, _) =>
            throw new InvalidDataException("observer failed");
        Assert.Throws<InvalidDataException>(controller.Dispose);
        Assert.Empty(controller.VisibleItems);
        Assert.Equal(0, controller.SourceCount);
        Assert.False(item.Disposed);
        Assert.False(controller.IsUpdating);
        controller.Dispose();
        Assert.Throws<ObjectDisposedException>(() => controller.SetFilter("anything"));
    }

    /// <summary>Provides the fixture's two independent fields without creating new item objects.</summary>
    /// <param name="item">The original item whose metadata is requested.</param>
    /// <returns>Display name and nullable path in adapter-defined order.</returns>
    private static IEnumerable<string?> Fields(BrowserFilterTestItem item)
    {
        return [item.Name, item.Path];
    }

    /// <summary>Models a deferred adapter enumeration that fails after yielding an unmatched field.</summary>
    /// <returns>An enumerable whose later iteration throws an input failure.</returns>
    /// <exception cref="InvalidDataException">Iteration reaches the deliberately invalid field.</exception>
    private static IEnumerable<string?> FailingFields()
    {
        yield return "unrelated";
        throw new InvalidDataException("field enumeration failed");
    }
}
