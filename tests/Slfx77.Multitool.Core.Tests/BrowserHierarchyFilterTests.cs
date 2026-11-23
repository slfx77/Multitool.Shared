using System.Collections.Specialized;
using Slfx77.Multitool.Core.Browsing;
using Xunit;

namespace Slfx77.Multitool.Core.Tests;

/// <summary>Verifies cached hierarchy search, expansion, repeated occurrences and atomic projection failures.</summary>
public sealed class BrowserHierarchyFilterTests
{
    /// <summary>Search retains collapsed ancestors without changing expansion or rendering their hidden descendants.</summary>
    [Fact]
    public void NestedSearchRetainsContextAndRendersOnlyExpandedPaths()
    {
        var match = new BrowserHierarchyFilterTestItem("target");
        var sibling = new BrowserHierarchyFilterTestItem("unrelated");
        var branch = new BrowserHierarchyFilterTestItem("branch", match, sibling);
        var root = new BrowserHierarchyFilterTestItem("root", branch);
        using var controller = Create();
        controller.ReplaceItems([root]);
        controller.SetFilter("TARGET");
        Assert.Equal([root], controller.VisibleItems);
        Assert.False(root.Expanded);
        Assert.False(branch.Expanded);

        root.Expanded = true;
        controller.SetFilter("TARGET");
        Assert.Equal([root, branch], controller.VisibleItems);
        branch.Expanded = true;
        controller.SetFilter("TARGET");
        Assert.Equal([root, branch, match], controller.VisibleItems);
        root.Expanded = false;
        controller.SetFilter("TARGET");
        Assert.Equal([root], controller.VisibleItems);
    }

    /// <summary>A textual parent match includes eligible descendants while preserving excluded intermediate context.</summary>
    [Fact]
    public void ParentMatchIncludesEligibleDescendantsAndTheirAncestors()
    {
        var accepted = new BrowserHierarchyFilterTestItem("accepted");
        var excluded = new BrowserHierarchyFilterTestItem("excluded") { Eligible = false };
        var branch = new BrowserHierarchyFilterTestItem("branch", accepted, excluded)
            { Expanded = true, Eligible = false };
        var root = new BrowserHierarchyFilterTestItem("match", branch) { Expanded = true, Eligible = false };
        using var controller = Create();
        controller.ReplaceItems([root]);
        controller.SetFilter("match", item => item.Eligible);
        Assert.Equal([root, branch, accepted], controller.VisibleItems);
        Assert.False(root.Eligible);
        Assert.False(branch.Eligible);
        branch.Expanded = false;
        controller.SetFilter("match", item => item.Eligible);
        Assert.Equal([root, branch], controller.VisibleItems);
    }

    /// <summary>A branch retained only for a child match does not admit its unmatched siblings.</summary>
    [Fact]
    public void DescendantMatchDoesNotTurnContextIntoInheritedTextMatch()
    {
        var match = new BrowserHierarchyFilterTestItem("match");
        var sibling = new BrowserHierarchyFilterTestItem("sibling");
        var branch = new BrowserHierarchyFilterTestItem("branch", match, sibling) { Expanded = true };
        var other = new BrowserHierarchyFilterTestItem("other");
        var root = new BrowserHierarchyFilterTestItem("root", branch, other) { Expanded = true };
        using var controller = Create();
        controller.ReplaceItems([root]);
        controller.SetFilter("match");
        Assert.Equal([root, branch, match], controller.VisibleItems);
        match.Eligible = false;
        controller.SetFilter("match", item => item.Eligible);
        Assert.Empty(controller.VisibleItems);
    }

    /// <summary>Empty queries inspect neither fields nor children under collapsed branches.</summary>
    [Fact]
    public void EmptyQueryVisitsExpandedBranchesOnlyWithoutInspectingFields()
    {
        var collapsed = new BrowserHierarchyFilterTestItem("collapsed");
        var child = new BrowserHierarchyFilterTestItem("child");
        var root = new BrowserHierarchyFilterTestItem("root", child, collapsed) { Expanded = true, Eligible = false };
        var visited = new List<BrowserHierarchyFilterTestItem>();
        using var controller = new BrowserFilterController<BrowserHierarchyFilterTestItem>(
            _ => throw new InvalidOperationException("No fields should be inspected."), item =>
            {
                Assert.True(item.Expanded);
                visited.Add(item);
                return item.Children;
            }, item => item.Expanded);
        controller.ReplaceItems([root]);
        controller.SetFilter(" \t", item => item.Eligible);
        Assert.Equal([root, child, collapsed], controller.VisibleItems);
        Assert.Equal([root, root], visited);
        Assert.Equal(1, controller.SourceCount);
    }

    /// <summary>Shared nodes and repeated roots retain their preorder occurrences without being mistaken for cycles.</summary>
    [Fact]
    public void RepeatedReferencesRetainEveryOccurrenceInPreorder()
    {
        var shared = new BrowserHierarchyFilterTestItem("match");
        var first = new BrowserHierarchyFilterTestItem("same", shared, shared) { Expanded = true };
        var second = new BrowserHierarchyFilterTestItem("same", shared) { Expanded = true };
        using var controller = Create();
        controller.ReplaceItems([first, second, first]);
        controller.SetFilter("match");
        Assert.Equal([first, shared, shared, second, shared, first, shared, shared], controller.VisibleItems);
        Assert.Equal(3, controller.SourceCount);
    }

    /// <summary>Repeated queries observe cached metadata updates and avoid notifications for unchanged reference sequences.</summary>
    [Fact]
    public void MetadataRefreshRetainsCollectionAndNotifiesOnlyChangedProjection()
    {
        var child = new BrowserHierarchyFilterTestItem("before");
        var root = new BrowserHierarchyFilterTestItem("root", child);
        using var controller = Create();
        controller.ReplaceItems([root]);
        controller.SetFilter("after");
        var view = controller.VisibleItems;
        var notifications = 0;
        ((INotifyCollectionChanged)view).CollectionChanged += (_, _) => notifications++;
        child.Name = "after";
        controller.SetFilter("after");
        Assert.Equal([root], view);
        controller.SetFilter("AFTER");
        Assert.Equal(1, notifications);
        Assert.Same(view, controller.VisibleItems);
        root.Expanded = true;
        controller.SetFilter("after");
        Assert.Equal([root, child], view);
        Assert.Equal(2, notifications);
    }

    /// <summary>A failed child, expansion, field or eligibility callback preserves the previous committed filter.</summary>
    /// <param name="provider">The callback whose later traversal step fails.</param>
    [Theory]
    [InlineData("children")]
    [InlineData("expansion")]
    [InlineData("fields")]
    [InlineData("predicate")]
    public void ProviderFailureRollsBackFilter(string provider)
    {
        var child = new BrowserHierarchyFilterTestItem("match");
        var root = new BrowserHierarchyFilterTestItem("root", child);
        var fail = false;
        var failure = new InvalidDataException("adapter failed");
        using var controller = new BrowserFilterController<BrowserHierarchyFilterTestItem>(
            item => fail && provider == "fields" && ReferenceEquals(item, child) ? throw failure : new[] { item.Name },
            item => fail && provider == "children" && ReferenceEquals(item, child) ? throw failure : item.Children,
            item => fail && provider == "expansion" && ReferenceEquals(item, child) ? throw failure : item.Expanded);
        controller.ReplaceItems([root]);
        var notifications = 0;
        ((INotifyCollectionChanged)controller.VisibleItems).CollectionChanged += (_, _) => notifications++;
        fail = true;
        Assert.Same(failure, Assert.Throws<InvalidDataException>(() => controller.SetFilter("match", item =>
            provider == "predicate" && ReferenceEquals(item, child) ? throw failure : true)));
        Assert.Equal("", controller.Query);
        Assert.Equal([root], controller.VisibleItems);
        Assert.Equal(1, controller.SourceCount);
        Assert.False(controller.IsUpdating);
        Assert.Equal(0, notifications);
        fail = false;
        controller.SetFilter("match");
        Assert.Equal([root], controller.VisibleItems);
    }

    /// <summary>Invalid cached children fail an entire replacement and do not retain its new root.</summary>
    /// <param name="invalid">The invalid child data supplied by the candidate hierarchy.</param>
    [Theory]
    [InlineData("null-collection")]
    [InlineData("null-child")]
    [InlineData("cycle")]
    public void InvalidHierarchyRollsBackReplacement(string invalid)
    {
        var original = new BrowserHierarchyFilterTestItem("original");
        var candidate = new BrowserHierarchyFilterTestItem("candidate");
        candidate.Children = invalid switch
        {
            "null-collection" => null!,
            "null-child" => [null!],
            _ => [new BrowserHierarchyFilterTestItem("nested", candidate)]
        };
        using var controller = Create();
        controller.ReplaceItems([original]);
        controller.SetFilter("original");
        Assert.Throws<InvalidOperationException>(() => controller.ReplaceItems([candidate]));
        Assert.Equal("original", controller.Query);
        Assert.Equal(1, controller.SourceCount);
        Assert.Equal([original], controller.VisibleItems);
        Assert.False(controller.IsUpdating);
        controller.SetFilter("");
        Assert.Equal([original], controller.VisibleItems);
    }

    /// <summary>Deep cached paths use iterative traversal and retain the matching leaf's complete expanded context.</summary>
    [Fact]
    public void DeepHierarchyDoesNotUseRecursiveTraversal()
    {
        var nodes = Enumerable.Range(0, 10000)
            .Select(index => new BrowserHierarchyFilterTestItem(index == 9999 ? "match" : "context")
                { Expanded = true }).ToArray();
        for (var index = 0; index < nodes.Length - 1; index++)
        {
            nodes[index].Children = [nodes[index + 1]];
        }

        using var controller = Create();
        controller.ReplaceItems([nodes[0]]);
        controller.SetFilter("match");
        Assert.Equal(nodes, controller.VisibleItems);
    }

    /// <summary>Hierarchy callbacks run under the existing mutation guard and disposal releases their retained projection.</summary>
    [Fact]
    public void HierarchyCallbacksRejectReentryAndDisposeClearsProjection()
    {
        var root = new BrowserHierarchyFilterTestItem("root") { Expanded = true };
        BrowserFilterController<BrowserHierarchyFilterTestItem>? controller = null;
        controller = new BrowserFilterController<BrowserHierarchyFilterTestItem>(item => [item.Name], item =>
        {
            Assert.True(controller!.IsUpdating);
            Assert.Throws<InvalidOperationException>(() => controller.SetFilter("other"));
            Assert.Throws<InvalidOperationException>(() => controller.ReplaceItems([]));
            Assert.Throws<InvalidOperationException>(controller.Dispose);
            return item.Children;
        }, item => item.Expanded);
        using (controller)
        {
            controller.ReplaceItems([root]);
            Assert.False(controller.IsUpdating);
            controller.Dispose();
            Assert.Empty(controller.VisibleItems);
            Assert.Equal(0, controller.SourceCount);
            Assert.False(controller.IsUpdating);
            Assert.Throws<ObjectDisposedException>(() => controller.SetFilter("root"));
        }
    }

    /// <summary>Hierarchy construction rejects missing adapters without invoking any supplied callback.</summary>
    [Fact]
    public void HierarchyConstructorRequiresAllAdapters()
    {
        Assert.Throws<ArgumentNullException>(() => new BrowserFilterController<BrowserHierarchyFilterTestItem>(
            null!, item => item.Children, item => item.Expanded));
        Assert.Throws<ArgumentNullException>(() => new BrowserFilterController<BrowserHierarchyFilterTestItem>(
            item => [item.Name], null!, item => item.Expanded));
        Assert.Throws<ArgumentNullException>(() => new BrowserFilterController<BrowserHierarchyFilterTestItem>(
            item => [item.Name], item => item.Children, null!));
    }

    /// <summary>Creates the real Shared controller with metadata-only cached-child and expansion adapters.</summary>
    /// <returns>An empty controller whose caller owns disposal.</returns>
    private static BrowserFilterController<BrowserHierarchyFilterTestItem> Create()
    {
        return new BrowserFilterController<BrowserHierarchyFilterTestItem>(
            item => [item.Name], item => item.Children, item => item.Expanded);
    }
}
