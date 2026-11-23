// SPDX-License-Identifier: 0BSD

using Slfx77.Multitool.Core.Documents;
using Slfx77.Multitool.Core.Inspection;
using Xunit;

namespace Slfx77.Multitool.Core.Tests;

/// <summary>Exercises immutable hierarchical data, aggregate admission and binding-local native presentation state.</summary>
public sealed class DocumentPropertyTreeTests
{
    private static readonly string[] ExpectedCollapsedPaths = ["facts.0", "properties.0", "sections.0.0"];

    private static readonly string[] ExpectedExpandedPaths =
        ["properties.0", "properties.0.0", "properties.0.1", "properties.1"];

    /// <summary>The original constructor remains a leaf while child membership snapshots survive caller mutation.</summary>
    [Fact]
    public void CopiedChildrenAreImmutableAndOriginalLeafContractRemains()
    {
        var leaf = Leaf("same", "first");
        var children = new List<DocumentProperty> { leaf, leaf };
        var branch = new DocumentProperty(DocumentText.Raw("root"), DocumentText.Raw("summary"), children);
        children.Clear();
        Assert.Equal(2, branch.Children.Count);
        Assert.Same(leaf, branch.Children[0]);
        Assert.Same(leaf, branch.Children[1]);
        Assert.Empty(leaf.Children);
        Assert.Throws<NotSupportedException>(() => ((IList<DocumentProperty>)branch.Children).Clear());
        Assert.Throws<ArgumentNullException>(() => new DocumentProperty(null!, DocumentText.Raw("value")));
        Assert.Throws<ArgumentException>(() =>
            new DocumentProperty(DocumentText.Raw("root"), DocumentText.Raw("value"), [null!]));
    }

    /// <summary>All descendants consume the same budget across facts, top-level properties and section headers.</summary>
    [Fact]
    public void AggregateBudgetCountsAllDescendantsAndSectionHeader()
    {
        var branch = Branch(Leaf("child", "value"));
        var remaining = Enumerable.Repeat(Leaf("padding", "value"), StructuredDocument.MaximumRows - 3);
        var section = new DocumentSection(DocumentText.Raw("group"), [branch]);
        var document =
            new StructuredDocument(Domain(), DocumentText.Raw("document"), facts: remaining, sections: [section]);
        Assert.Same(section, Assert.Single(document.Sections));
        Assert.Throws<ArgumentOutOfRangeException>(() => new StructuredDocument(Domain(), DocumentText.Raw("document"),
            facts: remaining, properties: [Leaf("extra", "value")], sections: [section]));
        Assert.Throws<ArgumentOutOfRangeException>(() => new DocumentSection(DocumentText.Raw("group"),
            Enumerable.Repeat(branch, StructuredDocument.MaximumRows / 2)));
    }

    /// <summary>
    ///     Cached repeated-subtree counts reject exponential occurrence growth without recursively traversing the shared
    ///     DAG.
    /// </summary>
    [Fact]
    public void SharedDagCountsEachOccurrenceWithoutRecursiveConstruction()
    {
        var shared = Leaf("leaf", "value");
        for (var level = 0; level < 15; level++)
        {
            shared = Branch(shared, shared);
        }

        var document = new StructuredDocument(Domain(), DocumentText.Raw("document"), properties: [shared]);
        Assert.Same(shared, Assert.Single(document.Properties));
        Assert.Throws<ArgumentOutOfRangeException>(() => Branch(shared, shared));
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            new StructuredDocument(Domain(), DocumentText.Raw("document"), properties: [shared, shared]));
    }

    /// <summary>Depth admission includes the root and iterative projection handles the entire admitted chain.</summary>
    [Fact]
    public void MaximumDepthIsExplicitAndProjectionIsIterative()
    {
        var chain = Leaf("leaf", "value");
        for (var level = 1; level < DocumentProperty.MaximumDepth; level++)
        {
            chain = Branch(chain);
        }

        var tree = new DocumentPropertyTree();
        tree.SetDocument(new StructuredDocument(Domain(), DocumentText.Raw("document"), properties: [chain]));
        Assert.Equal(DocumentProperty.MaximumDepth, tree.Rows.Count);
        Assert.Equal(DocumentProperty.MaximumDepth - 1, tree.Rows[^1].Depth);
        Assert.Throws<ArgumentOutOfRangeException>(() => Branch(chain));
    }

    /// <summary>Infinite children are stopped at the row budget and their producer is disposed deterministically.</summary>
    [Fact]
    public void LazyChildAdmissionStopsAndDisposesProducer()
    {
        var yielded = 0;
        var disposed = false;
#pragma warning disable S2190 // Deliberately infinite lazy input; admission must stop consumption at its row budget.
        // <summary>Yields child properties indefinitely while counting each yield and records iterator cleanup in a finally block.</summary>
        // <returns>The lazy child sequence used to exercise the aggregate row admission limit.</returns>
        IEnumerable<DocumentProperty> Children()
        {
            try
            {
                while (true)
                {
                    yielded++;
                    yield return Leaf("leaf", "value");
                }
            }
            finally
            {
                disposed = true;
            }
        }
#pragma warning restore S2190
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            new DocumentProperty(DocumentText.Raw("root"), DocumentText.Raw("summary"), Children()));
        Assert.Equal(StructuredDocument.MaximumRows, yielded);
        Assert.True(disposed);
    }

    /// <summary>Duplicate labels and reused child objects in distinct document groups have independent ordinal-path state.</summary>
    [Fact]
    public void DuplicateLabelsAndGroupsExpandIndependently()
    {
        var branch = Branch(Leaf("same", "value"));
        var document = new StructuredDocument(Domain(), DocumentText.Raw("document"), facts: [branch],
            properties: [branch],
            sections: [new DocumentSection(DocumentText.Raw("same"), [branch])]);
        var tree = new DocumentPropertyTree();
        tree.SetDocument(document);
        Assert.Equal(ExpectedCollapsedPaths, tree.GetVisibleRows().Select(row => row.Path));
        Assert.True(tree.SetExpanded("properties.0", true));
        Assert.True(tree.IsVisible("properties.0.0"));
        Assert.False(tree.IsVisible("facts.0.0"));
        Assert.False(tree.IsVisible("sections.0.0.0"));
        Assert.False(tree.SetExpanded("properties.0.0", true));
        Assert.False(tree.SetExpanded("missing", true));
        Assert.Equal(2, tree.GetSubtree("properties.0").Count());
        Assert.Empty(tree.GetSubtree("missing"));
    }

    /// <summary>Visible depth-first ordering and focus follow actual collapse state rather than translated labels.</summary>
    [Fact]
    public void CollapseRestoresHiddenFocusToItsParent()
    {
        var tree = new DocumentPropertyTree();
        tree.SetDocument(Document(Domain(), Branch(Leaf("same", "first"), Leaf("same", "second")),
            Leaf("last", "value")));
        Assert.False(tree.SetFocus("properties.0.1"));
        Assert.True(tree.SetExpanded("properties.0", true));
        Assert.Equal(ExpectedExpandedPaths, tree.GetVisibleRows().Select(row => row.Path));
        Assert.True(tree.SetFocus("properties.0.1"));
        Assert.True(tree.SetExpanded("properties.0", false));
        Assert.Equal("properties.0", tree.FocusedPath);
        Assert.False(tree.IsVisible("properties.0.1"));
    }

    /// <summary>Same-domain occurrence refresh retains expansion and focus while replacing copied label/value expressions.</summary>
    [Fact]
    public void SameOccurrenceRefreshRetainsStateWithChangedPresentation()
    {
        var domain = Domain();
        var tree = new DocumentPropertyTree();
        tree.SetDocument(Document(domain, Branch(Leaf("old", "source"))));
        tree.SetExpanded("properties.0", true);
        tree.SetFocus("properties.0.0");
        tree.SetDocument(
            Document(domain,
                new DocumentProperty(DocumentText.Resource("translated"), DocumentText.Raw("unchanged"),
                    [Leaf("new", "source")])), true);
        Assert.True(tree.IsExpanded("properties.0"));
        Assert.Equal("properties.0.0", tree.FocusedPath);
        Assert.Equal("properties.0.0", tree.Find(tree.FocusedPath!)!.Path);
    }

    /// <summary>Asset, domain and explicit reset boundaries never inherit equal-looking path state from another binding.</summary>
    [Fact]
    public void DifferentAssetDomainOrNullTargetResetsState()
    {
        var domain = Domain();
        var tree = new DocumentPropertyTree();
        tree.SetDocument(Document(domain, Branch(Leaf("same", "value"))));
        tree.SetExpanded("properties.0", true);
        tree.SetFocus("properties.0");
        tree.SetDocument(
            new StructuredDocument(domain, DocumentText.Raw("other"), new InspectionTarget(domain, 1),
                properties: [Branch(Leaf("same", "value"))]), true);
        Assert.False(tree.IsExpanded("properties.0"));
        Assert.Null(tree.FocusedPath);
        tree.SetExpanded("properties.0", true);
        tree.SetDocument(Document(Domain(), Branch(Leaf("same", "value"))), true);
        Assert.False(tree.IsExpanded("properties.0"));
        tree.SetExpanded("properties.0", true);
        tree.SetDocument(
            new StructuredDocument(domain, DocumentText.Raw("summary"), properties: [Branch(Leaf("same", "value"))]),
            true);
        Assert.False(tree.IsExpanded("properties.0"));
        tree.Clear();
        Assert.Empty(tree.Rows);
        Assert.False(tree.HasHierarchy);
        Assert.Null(tree.FocusedPath);
    }

    /// <summary>Pruning removed children or branches cannot retain stale focus or expansion authority.</summary>
    [Fact]
    public void SameOccurrenceRefreshPrunesRemovedState()
    {
        var domain = Domain();
        var tree = new DocumentPropertyTree();
        tree.SetDocument(Document(domain, Branch(Leaf("same", "value"))));
        tree.SetExpanded("properties.0", true);
        tree.SetFocus("properties.0.0");
        tree.SetDocument(Document(domain, Leaf("replacement", "value")), true);
        Assert.False(tree.HasHierarchy);
        Assert.False(tree.IsExpanded("properties.0"));
        Assert.Null(tree.FocusedPath);
    }

    /// <summary>Creates an independent exact domain with two possible asset occurrences.</summary>
    /// <returns>The borrowed-marker inspection identity used by each test binding.</returns>
    private static InspectionDomain Domain()
    {
        return new InspectionDomain(new object(), 1, new object(), typeof(DocumentPropertyTreeTests),
            typeof(DocumentProperty), 2);
    }

    /// <summary>Creates a source-bound detail document at its original zero-based occurrence.</summary>
    /// <param name="domain">The exact retained source and catalog identity.</param>
    /// <param name="properties">Already immutable root properties.</param>
    /// <returns>A complete bounded detail document at occurrence zero.</returns>
    private static StructuredDocument Document(InspectionDomain domain, params DocumentProperty[] properties)
    {
        return new StructuredDocument(domain, DocumentText.Raw("document"), new InspectionTarget(domain, 0),
            properties: properties);
    }

    /// <summary>Creates an ordinary original-contract leaf with raw display expressions.</summary>
    /// <param name="name">The raw label.</param>
    /// <param name="value">The raw source value.</param>
    /// <returns>An immutable leaf with no children.</returns>
    private static DocumentProperty Leaf(string name, string value)
    {
        return new DocumentProperty(DocumentText.Raw(name), DocumentText.Raw(value));
    }

    /// <summary>Creates a branch with repeated labels allowed and a stable raw summary.</summary>
    /// <param name="children">The ordered copied child occurrences.</param>
    /// <returns>A bounded immutable branch.</returns>
    private static DocumentProperty Branch(params DocumentProperty[] children)
    {
        return new DocumentProperty(DocumentText.Raw("same"), DocumentText.Raw("summary"), children);
    }
}
