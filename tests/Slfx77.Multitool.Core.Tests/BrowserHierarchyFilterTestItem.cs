namespace Slfx77.Multitool.Core.Tests;

/// <summary>Supplies mutable cached hierarchy metadata without owning sources or loading descendants.</summary>
internal sealed class BrowserHierarchyFilterTestItem
{
    /// <summary>Creates a collapsed borrowed node with optional cached children.</summary>
    /// <param name="name">The single searchable display field.</param>
    /// <param name="children">Cached occurrences, retained in their supplied order.</param>
    internal BrowserHierarchyFilterTestItem(string name, params BrowserHierarchyFilterTestItem[] children)
    {
        Name = name;
        Children = children;
    }

    /// <summary>The display field refreshed independently of node identity.</summary>
    internal string Name { get; set; }

    /// <summary>The adapter's current cached children; tests may supply invalid data deliberately.</summary>
    internal IReadOnlyList<BrowserHierarchyFilterTestItem> Children { get; set; }

    /// <summary>The expansion intent owned by the caller.</summary>
    internal bool Expanded { get; set; }

    /// <summary>Eligibility independent of search and ancestor context.</summary>
    internal bool Eligible { get; set; } = true;
}
