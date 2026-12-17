using System.Numerics;
using Slfx77.Multitool.Core.Inspection;
using Xunit;

namespace Slfx77.Multitool.Core.Tests;

/// <summary>Behavioral selection/history and exact-source query publication tests, without a fake renderer.</summary>
public sealed class InspectionSelectionTests
{
    /// <summary>Cycles a fresh provider order, including fallbacks, without resorting by distance or content.</summary>
    [Fact]
    public void FreshOrderCyclesAndWrapsThenUsesFirstWhenCurrentIsAbsent()
    {
        var domain = Domain(4);
        var selection = Bound(domain);
        var far = new InspectionResult(new InspectionTarget(domain, 2), InspectionHitKind.Bounds, 50);
        var near = new InspectionResult(new InspectionTarget(domain, 0), InspectionHitKind.PosedTriangle, 1);
        var collision = new InspectionResult(new InspectionTarget(domain, 1), InspectionHitKind.CollisionGeometry, 3);
        InspectionResult[] results = [far, near, collision];
        foreach (var expected in new[] { far, near, collision, far })
        {
            Assert.True(selection.TryApply(selection.BeginQuery(), results, InspectionMissBehavior.RetainSelection,
                TestContext.Current.CancellationToken));
            Assert.Same(expected, selection.CurrentResult);
            Assert.Equal(expected.Target, selection.SelectedTarget);
        }

        selection.Select(new InspectionTarget(domain, 3));
        Assert.True(selection.TryApply(selection.BeginQuery(), results, InspectionMissBehavior.RetainSelection,
            TestContext.Current.CancellationToken));
        Assert.Equal(2, selection.SelectedTarget!.OccurrenceIndex);
    }

    /// <summary>Applies explicit miss policy while distinguishing clear-selection history from an Escape-style clear.</summary>
    [Fact]
    public void EmptyResultsRetainOrClearSelectionAndConsumeTheirQueries()
    {
        var domain = Domain(2);
        var selection = Bound(domain);
        var target = new InspectionTarget(domain, 0);
        selection.Select(target);
        var retain = selection.BeginQuery();
        Assert.True(selection.TryApply(retain, [], InspectionMissBehavior.RetainSelection,
            TestContext.Current.CancellationToken));
        Assert.Same(target, selection.SelectedTarget);
        Assert.Null(selection.CurrentResult);
        Assert.Equal(0, selection.HistoryCount);
        Assert.False(selection.TryApply(retain, NeverRead(), InspectionMissBehavior.ClearSelection,
            TestContext.Current.CancellationToken));
        Assert.True(selection.TryApply(selection.BeginQuery(), [], InspectionMissBehavior.ClearSelection,
            TestContext.Current.CancellationToken));
        Assert.Null(selection.SelectedTarget);
        Assert.Equal(1, selection.HistoryCount);
        Assert.True(selection.Back());
        Assert.Same(target, selection.SelectedTarget);
        selection.Clear();
        Assert.Null(selection.SelectedTarget);
        Assert.False(selection.Back());
        Assert.Same(domain, selection.Domain);
    }

    /// <summary>Evicts only the oldest bounded targets through multiple ring wraps and pops without repushing.</summary>
    /// <param name="capacity">Explicit history budget, including disabled and donor-sized history.</param>
    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(3)]
    [InlineData(32)]
    public void HistoryRingPreservesLatestTargetsAcrossWraps(int capacity)
    {
        var total = capacity * 3 + 7;
        var domain = Domain(total);
        var selection = Bound(domain, capacity);
        for (var index = 0; index < total; index++)
        {
            selection.Select(new InspectionTarget(domain, index));
        }

        Assert.Equal(capacity, selection.HistoryCount);
        for (var index = 0; index < capacity; index++)
        {
            Assert.True(selection.Back());
            Assert.Equal(total - index - 2, selection.SelectedTarget!.OccurrenceIndex);
            Assert.Equal(capacity - index - 1, selection.HistoryCount);
        }

        Assert.False(selection.Back());
    }

    /// <summary>Equivalent target objects do not duplicate history while repeated placements remain separate.</summary>
    [Fact]
    public void SameOccurrenceSuppressesHistoryButEqualContentPlacementsDoNot()
    {
        var domain = Domain(3);
        var selection = Bound(domain);
        var firstPlacement = new InspectionTarget(domain, 0);
        var secondPlacement = new InspectionTarget(domain, 1);
        selection.Select(firstPlacement);
        selection.Select(new InspectionTarget(domain, 0));
        Assert.Same(firstPlacement, selection.SelectedTarget);
        Assert.Equal(0, selection.HistoryCount);
        selection.Select(secondPlacement);
        selection.Select(new InspectionTarget(domain, 1));
        Assert.Equal(1, selection.HistoryCount);
        Assert.True(selection.Back());
        Assert.Same(firstPlacement, selection.SelectedTarget);
        Assert.False(selection.Back());
    }

    /// <summary>Camera/sample/visibility query invalidation expires hit geometry while preserving target history.</summary>
    [Fact]
    public void QueryContextChangesPreserveSelectionAndHistory()
    {
        var domain = Domain(2);
        var selection = Bound(domain);
        selection.Select(new InspectionTarget(domain, 0));
        var hit = Hit(domain, 1);
        Assert.True(selection.TryApply(selection.BeginQuery(), [hit], InspectionMissBehavior.RetainSelection,
            TestContext.Current.CancellationToken));
        Assert.Same(hit, selection.CurrentResult);
        var pending = selection.BeginQuery();
        selection.InvalidateQueries();
        Assert.Null(selection.CurrentResult);
        Assert.Equal(1, selection.SelectedTarget!.OccurrenceIndex);
        Assert.Equal(1, selection.HistoryCount);
        Assert.False(selection.TryApply(pending, NeverRead(), InspectionMissBehavior.ClearSelection,
            TestContext.Current.CancellationToken));
        Assert.True(selection.Back());
        Assert.Equal(0, selection.SelectedTarget!.OccurrenceIndex);
    }

    /// <summary>New domain objects with identical source numbers cannot reuse targets, queries or prior history.</summary>
    [Fact]
    public void SameNumericIdentitiesInAnotherDomainCannotCrossSelect()
    {
        var domain = Domain(2);
        var replacement = new InspectionDomain(domain.SourceIdentity, domain.SourceGeneration, domain.CatalogIdentity,
            domain.ProviderIdentity, domain.GranularityIdentity, domain.TargetCount);
        var selection = Bound(domain);
        selection.Select(new InspectionTarget(domain, 0));
        selection.Select(new InspectionTarget(domain, 1));
        var oldQuery = selection.BeginQuery();
        selection.Bind(replacement);
        Assert.Null(selection.SelectedTarget);
        Assert.Equal(0, selection.HistoryCount);
        Assert.False(selection.TryApply(oldQuery, NeverRead(), InspectionMissBehavior.RetainSelection,
            TestContext.Current.CancellationToken));
        var current = selection.BeginQuery();
        Assert.Throws<ArgumentException>(() => selection.Select(new InspectionTarget(domain, 0)));
        Assert.Throws<ArgumentException>(() => selection.TryApply(current, [Hit(domain, 0)],
            InspectionMissBehavior.RetainSelection, TestContext.Current.CancellationToken));
        Assert.True(selection.TryApply(current, [Hit(replacement, 0)], InspectionMissBehavior.RetainSelection,
            TestContext.Current.CancellationToken));
        Assert.Same(replacement, selection.SelectedTarget!.Domain);
        Assert.NotEqual(new InspectionTarget(domain, 0), selection.SelectedTarget);
    }

    /// <summary>Rebinding the same exact domain does not consume query admission, evidence or history.</summary>
    [Fact]
    public void SameDomainBindIsAnActualNoOp()
    {
        var domain = Domain(3);
        var selection = Bound(domain);
        selection.Select(new InspectionTarget(domain, 0));
        var hit = Hit(domain, 1);
        Assert.True(selection.TryApply(selection.BeginQuery(), [hit], InspectionMissBehavior.RetainSelection,
            TestContext.Current.CancellationToken));
        selection.Bind(domain);
        Assert.Same(hit, selection.CurrentResult);
        Assert.Equal(1, selection.HistoryCount);
        var pending = selection.BeginQuery();
        selection.Bind(domain);
        Assert.True(selection.TryApply(pending, [Hit(domain, 2)], InspectionMissBehavior.RetainSelection,
            TestContext.Current.CancellationToken));
        Assert.Equal(2, selection.SelectedTarget!.OccurrenceIndex);
    }

    /// <summary>Foreign, replaced and already-consumed tokens are rejected before any list access or cancellation check.</summary>
    /// <param name="kind">The way the supplied query ceased to be current.</param>
    [Theory]
    [InlineData("foreign")]
    [InlineData("replaced")]
    [InlineData("consumed")]
    public void StaleQueriesNeverAccessTheProviderCollection(string kind)
    {
        var domain = Domain(2);
        var selection = Bound(domain);
        var query = selection.BeginQuery();
        if (kind == "foreign")
        {
            query = Bound(domain).BeginQuery();
        }
        else if (kind == "replaced")
        {
            _ = selection.BeginQuery();
        }
        else
        {
            Assert.True(selection.TryApply(query, [Hit(domain, 0)], InspectionMissBehavior.RetainSelection,
                TestContext.Current.CancellationToken));
        }

        Assert.False(selection.TryApply(query, NeverRead(), (InspectionMissBehavior)99, new CancellationToken(true)));
    }

    /// <summary>Explicit no-op user commands still supersede an earlier asynchronous query result.</summary>
    /// <param name="command">Idempotent target selection, empty Back, or empty Clear.</param>
    [Theory]
    [InlineData("select")]
    [InlineData("back")]
    [InlineData("clear")]
    public void NoOpUserCommandsInvalidatePendingQueries(string command)
    {
        var domain = Domain(2);
        var selection = Bound(domain);
        if (command == "select")
        {
            selection.Select(new InspectionTarget(domain, 0));
        }

        var query = selection.BeginQuery();
        if (command == "select")
        {
            selection.Select(new InspectionTarget(domain, 0));
        }
        else if (command == "back")
        {
            Assert.False(selection.Back());
        }
        else
        {
            selection.Clear();
        }

        Assert.False(selection.TryApply(query, NeverRead(), InspectionMissBehavior.RetainSelection,
            TestContext.Current.CancellationToken));
        Assert.Null(selection.CurrentResult);
    }

    /// <summary>Whole-list validation rejects later defects without selecting an earlier valid hit or consuming the token.</summary>
    /// <param name="defect">Malformed current-query input to reject before atomic publication.</param>
    [Theory]
    [InlineData("duplicate")]
    [InlineData("foreign")]
    [InlineData("null-result")]
    [InlineData("null-list")]
    [InlineData("miss-policy")]
    public void FailedValidationRetainsHistoryAndCurrentQueryForCorrection(string defect)
    {
        var domain = Domain(3);
        var selection = Bound(domain);
        selection.Select(new InspectionTarget(domain, 0));
        selection.Select(new InspectionTarget(domain, 1));
        var query = selection.BeginQuery();
        InspectionResult[] results = [Hit(domain, 2), Hit(domain, 0)];
        if (defect == "duplicate")
        {
            results[1] = Hit(domain, 2);
        }

        if (defect == "foreign")
        {
            results[1] = Hit(Domain(3), 0);
        }

        if (defect == "null-result")
        {
            results[1] = null!;
        }

        var policy = defect == "miss-policy" ? (InspectionMissBehavior)99 : InspectionMissBehavior.RetainSelection;
        Assert.ThrowsAny<ArgumentException>(() => selection.TryApply(query, defect == "null-list" ? null! : results,
            policy, TestContext.Current.CancellationToken));
        Assert.Equal(1, selection.SelectedTarget!.OccurrenceIndex);
        Assert.Equal(1, selection.HistoryCount);
        Assert.Null(selection.CurrentResult);
        Assert.True(selection.TryApply(query, [Hit(domain, 2)], InspectionMissBehavior.RetainSelection,
            TestContext.Current.CancellationToken));
        Assert.Equal(2, selection.SelectedTarget!.OccurrenceIndex);
    }

    /// <summary>Rejects an oversized or invalid count before allocating result storage or reading any item.</summary>
    /// <param name="reportedCount">Count beyond the budget, or an invalid external list count.</param>
    [Theory]
    [InlineData(3)]
    [InlineData(-1)]
    [InlineData(int.MaxValue)]
    public void ResultBudgetRejectsBeforeIndexedAccessAndAllowsCorrectedRetry(int reportedCount)
    {
        var domain = Domain(4);
        var selection = Bound(domain, maximumResults: 2);
        selection.Select(new InspectionTarget(domain, 0));
        var query = selection.BeginQuery();
        var reads = 0;
        var list = new InspectionTestList(() => reportedCount, _ =>
        {
            reads++;
            return Hit(domain, 1);
        });
        Assert.Throws<ArgumentException>(() => selection.TryApply(query, list, InspectionMissBehavior.RetainSelection,
            TestContext.Current.CancellationToken));
        Assert.Equal(0, reads);
        Assert.Equal(0, selection.SelectedTarget!.OccurrenceIndex);
        Assert.True(selection.TryApply(query, [Hit(domain, 1)], InspectionMissBehavior.RetainSelection,
            TestContext.Current.CancellationToken));
    }

    /// <summary>A current canceled query throws before Count access and retains its query for an uncanceled retry.</summary>
    [Fact]
    public void CancellationBeforeCollectionReadRetainsSelectionAndAdmission()
    {
        var domain = Domain(2);
        var selection = Bound(domain);
        selection.Select(new InspectionTarget(domain, 0));
        var query = selection.BeginQuery();
        Assert.Throws<OperationCanceledException>(() => selection.TryApply(query, NeverRead(),
            InspectionMissBehavior.RetainSelection, new CancellationToken(true)));
        Assert.Equal(0, selection.SelectedTarget!.OccurrenceIndex);
        Assert.True(selection.TryApply(query, [Hit(domain, 1)], InspectionMissBehavior.RetainSelection,
            TestContext.Current.CancellationToken));
    }

    /// <summary>Cancellation after materialization begins prevents publication of any selected target or history change.</summary>
    [Fact]
    public void CancellationInLastIndexerPreventsPublicationAndKeepsQuery()
    {
        var domain = Domain(3);
        var selection = Bound(domain);
        selection.Select(new InspectionTarget(domain, 0));
        var query = selection.BeginQuery();
        using var cancellation = new CancellationTokenSource();
        var list = new InspectionTestList(() => 2, index =>
        {
            if (index == 1)
            {
                cancellation.Cancel();
            }

            return Hit(domain, index + 1);
        });
        Assert.Throws<OperationCanceledException>(() => selection.TryApply(query, list,
            InspectionMissBehavior.RetainSelection, cancellation.Token));
        Assert.Equal(0, selection.SelectedTarget!.OccurrenceIndex);
        Assert.Equal(0, selection.HistoryCount);
        Assert.True(selection.TryApply(query, [Hit(domain, 2)], InspectionMissBehavior.RetainSelection,
            TestContext.Current.CancellationToken));
    }

    /// <summary>Throwing later list access cannot publish the earlier valid item or strand mutation admission.</summary>
    [Fact]
    public void IndexerFailureAfterFirstItemAllowsAnUnchangedQueryRetry()
    {
        var domain = Domain(3);
        var selection = Bound(domain);
        selection.Select(new InspectionTarget(domain, 0));
        var query = selection.BeginQuery();
        var list = new InspectionTestList(() => 2,
            index => index == 0 ? Hit(domain, 1) : throw new FormatException("Provider failed."));
        Assert.Throws<FormatException>(() => selection.TryApply(query, list, InspectionMissBehavior.RetainSelection,
            TestContext.Current.CancellationToken));
        Assert.Equal(0, selection.SelectedTarget!.OccurrenceIndex);
        Assert.Equal(0, selection.HistoryCount);
        Assert.True(selection.TryApply(query, [Hit(domain, 2)], InspectionMissBehavior.RetainSelection,
            TestContext.Current.CancellationToken));
    }

    /// <summary>Reads one bounded count and each item once, retaining immutable evidence after the provider changes its list.</summary>
    [Fact]
    public void ChangingProviderListDoesNotEscapeOrRewritePublishedEvidence()
    {
        var domain = Domain(3);
        var selection = Bound(domain);
        InspectionResult[] items = [Hit(domain, 0), Hit(domain, 1)];
        var first = items[0];
        var counts = 0;
        int[] reads = [0, 0];
        var list = new InspectionTestList(() => ++counts == 1 ? 2 : int.MaxValue, index =>
        {
            reads[index]++;
            var captured = items[index];
            if (index == 1)
            {
                items[0] = Hit(domain, 2);
            }

            return captured;
        });
        Assert.True(selection.TryApply(selection.BeginQuery(), list, InspectionMissBehavior.RetainSelection,
            TestContext.Current.CancellationToken));
        Assert.Equal(1, counts);
        Assert.Collection(reads, first => Assert.Equal(1, first), second => Assert.Equal(1, second));
        Assert.Same(first, selection.CurrentResult);
        Assert.Equal(0, selection.SelectedTarget!.OccurrenceIndex);
        items[0] = Hit(domain, 1);
        Assert.Same(first, selection.CurrentResult);
    }

    /// <summary>A provider list that shrinks after its captured count fails without publishing a partially copied item.</summary>
    [Fact]
    public void ShrinkingProviderListFailsAtomicallyWithoutClaimingCoherentMutation()
    {
        var domain = Domain(3);
        var selection = Bound(domain);
        selection.Select(new InspectionTarget(domain, 0));
        var query = selection.BeginQuery();
        var items = new List<InspectionResult> { Hit(domain, 1), Hit(domain, 2) };
        var counts = 0;
        var list = new InspectionTestList(() =>
        {
            counts++;
            return items.Count;
        }, index =>
        {
            var item = items[index];
            if (index == 0)
            {
                items.RemoveAt(1);
            }

            return item;
        });
        Assert.Throws<ArgumentOutOfRangeException>(() => selection.TryApply(query, list,
            InspectionMissBehavior.RetainSelection, TestContext.Current.CancellationToken));
        Assert.Equal(1, counts);
        Assert.Equal(0, selection.SelectedTarget!.OccurrenceIndex);
        Assert.Equal(0, selection.HistoryCount);
        Assert.True(selection.TryApply(query, [Hit(domain, 2)], InspectionMissBehavior.RetainSelection,
            TestContext.Current.CancellationToken));
    }

    /// <summary>An empty catalog can accept an empty query but cannot construct any selectable occurrence.</summary>
    [Fact]
    public void EmptyCatalogHasNoImplicitDefaultTarget()
    {
        var domain = Domain(0);
        var selection = Bound(domain);
        Assert.Throws<ArgumentOutOfRangeException>(() => new InspectionTarget(domain, 0));
        Assert.Throws<ArgumentNullException>(() => new InspectionTarget(null!, 0));
        var query = selection.BeginQuery();
        Assert.True(selection.TryApply(query, [], InspectionMissBehavior.RetainSelection,
            TestContext.Current.CancellationToken));
        Assert.Null(selection.SelectedTarget);
        Assert.Equal(0, selection.HistoryCount);
        Assert.False(selection.TryApply(query, NeverRead(), InspectionMissBehavior.RetainSelection,
            TestContext.Current.CancellationToken));
    }

    /// <summary>Every mutator rejects reentry before action, even when the provider catches that rejection and continues.</summary>
    /// <param name="command">Mutator attempted from the external collection's Count accessor.</param>
    [Theory]
    [InlineData("bind")]
    [InlineData("query")]
    [InlineData("invalidate")]
    [InlineData("apply")]
    [InlineData("select")]
    [InlineData("back")]
    [InlineData("clear")]
    public void CaughtCollectionReentryCannotChangeState(string command)
    {
        var domain = Domain(2);
        var selection = Bound(domain);
        selection.Select(new InspectionTarget(domain, 0));
        var query = selection.BeginQuery();
        var attempts = 0;
        var list = new InspectionTestList(() =>
        {
            attempts++;
            Assert.Throws<InvalidOperationException>(() => Reenter(selection, query, command));
            Assert.Same(domain, selection.Domain);
            Assert.Equal(0, selection.SelectedTarget!.OccurrenceIndex);
            return 1;
        }, _ => Hit(domain, 1));
        Assert.True(selection.TryApply(query, list, InspectionMissBehavior.RetainSelection,
            TestContext.Current.CancellationToken));
        Assert.Equal(1, attempts);
        Assert.Equal(1, selection.SelectedTarget!.OccurrenceIndex);
        Assert.Equal(1, selection.HistoryCount);
    }

    /// <summary>Uncaught reentry unwinds admission while retaining the previous state and the query for correction.</summary>
    [Fact]
    public void UncaughtCollectionReentryDoesNotStrandTheController()
    {
        var domain = Domain(2);
        var selection = Bound(domain);
        selection.Select(new InspectionTarget(domain, 0));
        var query = selection.BeginQuery();
        var list = new InspectionTestList(() =>
        {
            selection.Clear();
            return 1;
        }, _ => Hit(domain, 1));
        Assert.Throws<InvalidOperationException>(() => selection.TryApply(query, list,
            InspectionMissBehavior.RetainSelection, TestContext.Current.CancellationToken));
        Assert.Equal(0, selection.SelectedTarget!.OccurrenceIndex);
        Assert.True(selection.TryApply(query, [Hit(domain, 1)], InspectionMissBehavior.RetainSelection,
            TestContext.Current.CancellationToken));
    }

    /// <summary>Null targets cannot be wrapped as results, and explicit unbinding removes domain/history/query retention.</summary>
    [Fact]
    public void UnbindingRejectsOldTargetsAndQueriesAndInvalidNullResults()
    {
        var domain = Domain(2);
        var selection = Bound(domain);
        selection.Select(new InspectionTarget(domain, 0));
        selection.Select(new InspectionTarget(domain, 1));
        var query = selection.BeginQuery();
        selection.Bind(null);
        Assert.Null(selection.Domain);
        Assert.Null(selection.SelectedTarget);
        Assert.Equal(0, selection.HistoryCount);
        Assert.False(selection.TryApply(query, NeverRead(), InspectionMissBehavior.RetainSelection,
            TestContext.Current.CancellationToken));
        Assert.Throws<InvalidOperationException>(() => selection.BeginQuery());
        Assert.Throws<ArgumentException>(() => selection.Select(new InspectionTarget(domain, 0)));
        Assert.Throws<ArgumentNullException>(() => new InspectionResult(null!, InspectionHitKind.Bounds));
        selection.Select(null);
        Assert.False(selection.Back());
    }

    /// <summary>Creates a distinct source/catalog/provider/granularity domain for a fixed occurrence mapping.</summary>
    /// <param name="count">Number of selectable occurrences.</param>
    /// <returns>A fresh exact domain with no source resource ownership.</returns>
    private static InspectionDomain Domain(int count)
    {
        return new InspectionDomain(new object(), 0, new object(), new object(), new object(), count);
    }

    /// <summary>Binds a new controller with explicit fixture budgets.</summary>
    /// <param name="domain">Stable fixture mapping.</param>
    /// <param name="historyCapacity">Bounded prior-target count.</param>
    /// <param name="maximumResults">Maximum current-query result count.</param>
    /// <returns>The bound portable controller.</returns>
    private static InspectionSelection Bound(InspectionDomain domain, int historyCapacity = 8, int maximumResults = 8)
    {
        var selection = new InspectionSelection(historyCapacity, maximumResults);
        selection.Bind(domain);
        return selection;
    }

    /// <summary>Creates one finite scalar hit for the indicated occurrence.</summary>
    /// <param name="domain">Exact result source domain.</param>
    /// <param name="index">Selectable occurrence ordinal.</param>
    /// <returns>Immutable hit evidence independent of any renderer.</returns>
    private static InspectionResult Hit(InspectionDomain domain, int index)
    {
        return new InspectionResult(new InspectionTarget(domain, index), InspectionHitKind.PosedTriangle, index + 1,
            Vector3.UnitZ, 0,
            index);
    }

    /// <summary>Creates an adversarial list whose every access fails, proving stale-result early rejection.</summary>
    /// <returns>A list that cannot be read or enumerated.</returns>
    private static InspectionTestList NeverRead()
    {
        return new InspectionTestList(
            () => throw new InvalidOperationException("Stale Count accessed."),
            _ => throw new InvalidOperationException("Stale index accessed."));
    }

    /// <summary>Attempts a selected public mutation from a provider callback.</summary>
    /// <param name="selection">Controller already materializing its current result list.</param>
    /// <param name="query">Current outer query.</param>
    /// <param name="command">Named mutation used by the theory.</param>
    private static void Reenter(InspectionSelection selection, InspectionQuery query, string command)
    {
        switch (command)
        {
            case "bind": selection.Bind(Domain(2)); break;
            case "query": _ = selection.BeginQuery(); break;
            case "invalidate": selection.InvalidateQueries(); break;
            case "apply":
                _ = selection.TryApply(query, [], InspectionMissBehavior.RetainSelection,
                    TestContext.Current.CancellationToken); break;
            case "select": selection.Select(null); break;
            case "back": _ = selection.Back(); break;
            case "clear": selection.Clear(); break;
            default: throw new ArgumentOutOfRangeException(nameof(command));
        }
    }
}
