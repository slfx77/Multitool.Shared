// SPDX-License-Identifier: 0BSD

using System.Globalization;

namespace Slfx77.Multitool.Core.Documents;

/// <summary>Retains bounded ordinal-path expansion and focus for one immutable structured document binding.</summary>
/// <remarks>
///     Use from one serialized presentation context. This controller owns no source, parser, native elements or
///     navigation commands.
/// </remarks>
public sealed class DocumentPropertyTree
{
    private readonly HashSet<string> _expanded = new(StringComparer.Ordinal);
    private Dictionary<string, DocumentPropertyTreeRow> _byPath = new(StringComparer.Ordinal);
    private StructuredDocument? _document;
    private Dictionary<string, int> _indices = new(StringComparer.Ordinal);

    /// <summary>Gets every property occurrence in bounded depth-first order, including collapsed descendants.</summary>
    public IReadOnlyList<DocumentPropertyTreeRow> Rows { get; private set; } = Array.Empty<DocumentPropertyTreeRow>();

    /// <summary>Gets the last explicitly focused occurrence, independently of reference navigation.</summary>
    public string? FocusedPath { get; private set; }

    /// <summary>Gets whether any property occurrence has children.</summary>
    public bool HasHierarchy { get; private set; }

    /// <summary>Projects all property occurrences iteratively and retains state only for the same exact nonnull target/domain.</summary>
    /// <param name="document">The immutable complete document; all descendants were admitted by its row budget.</param>
    /// <param name="preserveView">Whether the caller requests retention for that same occurrence.</param>
    /// <exception cref="ArgumentNullException">The document is null.</exception>
    public void SetDocument(StructuredDocument document, bool preserveView = false)
    {
        ArgumentNullException.ThrowIfNull(document);
        var retain = preserveView && _document is { Target: { } previousTarget } previous &&
                     ReferenceEquals(previous.Domain, document.Domain) && previousTarget.Equals(document.Target);
        List<DocumentPropertyTreeRow> rows = [];
        AddRoots(rows, document.Facts, "facts");
        AddRoots(rows, document.Properties, "properties");
        for (var index = 0; index < document.Sections.Count; index++)
        {
            AddRoots(rows, document.Sections[index].Properties,
                "sections." + index.ToString(CultureInfo.InvariantCulture));
        }

        var byPath = rows.ToDictionary(row => row.Path, StringComparer.Ordinal);
        if (!retain)
        {
            _expanded.Clear();
            FocusedPath = null;
        }
        else
        {
            _expanded.RemoveWhere(path => !byPath.TryGetValue(path, out var row) || row.Property.Children.Count == 0);
        }

        Rows = rows.AsReadOnly();
        _byPath = byPath;
        _indices = rows.Select((row, index) => (row.Path, index))
            .ToDictionary(item => item.Path, item => item.index, StringComparer.Ordinal);
        _document = document;
        HasHierarchy = rows.Any(row => row.Property.Children.Count != 0);
        if (FocusedPath is { } focus && !IsVisible(focus))
        {
            FocusedPath = null;
        }
    }

    /// <summary>Releases copied presentation references and all binding-local state.</summary>
    public void Clear()
    {
        _document = null;
        Rows = Array.Empty<DocumentPropertyTreeRow>();
        _byPath.Clear();
        _indices.Clear();
        _expanded.Clear();
        FocusedPath = null;
        HasHierarchy = false;
    }

    /// <summary>Resolves an exact ordinal path without interpreting labels or crossing document bindings.</summary>
    /// <param name="path">The proposed property occurrence path.</param>
    /// <returns>The current immutable occurrence, or null for an unknown path.</returns>
    public DocumentPropertyTreeRow? Find(string path)
    {
        ArgumentNullException.ThrowIfNull(path);
        return _byPath.GetValueOrDefault(path);
    }

    /// <summary>Reports current expansion for a current branch, never for a leaf or an obsolete path.</summary>
    /// <param name="path">The group-qualified ordinal occurrence.</param>
    /// <returns>Whether its children are expanded.</returns>
    public bool IsExpanded(string path)
    {
        return Find(path)?.Property.Children.Count > 0 && _expanded.Contains(path);
    }

    /// <summary>Changes one current branch and moves a hidden descendant focus back to its collapsing parent.</summary>
    /// <param name="path">The branch occurrence, independent of its display label.</param>
    /// <param name="expanded">Whether its direct children should be visible.</param>
    /// <returns>Whether a current branch was accepted, including an unchanged requested state.</returns>
    public bool SetExpanded(string path, bool expanded)
    {
        var row = Find(path);
        if (row is null || row.Property.Children.Count == 0)
        {
            return false;
        }

        if (expanded)
        {
            _expanded.Add(path);
        }
        else
        {
            _expanded.Remove(path);
            if (FocusedPath is { } focus && focus.StartsWith(path + ".", StringComparison.Ordinal))
            {
                FocusedPath = path;
            }
        }

        return true;
    }

    /// <summary>Remembers focus only for a currently visible property occurrence.</summary>
    /// <param name="path">The occurrence receiving native focus.</param>
    /// <returns>Whether the current visible occurrence was accepted.</returns>
    public bool SetFocus(string path)
    {
        if (!IsVisible(path))
        {
            return false;
        }

        FocusedPath = path;
        return true;
    }

    /// <summary>Reports visibility through the bounded parent chain without allocating or revisiting sibling subtrees.</summary>
    /// <param name="path">The proposed occurrence path.</param>
    /// <returns>Whether the occurrence exists and every ancestor is expanded.</returns>
    public bool IsVisible(string path)
    {
        var row = Find(path);
        if (row is null)
        {
            return false;
        }

        while (row.ParentPath is { } parent)
        {
            if (!_expanded.Contains(parent))
            {
                return false;
            }

            row = _byPath[parent];
        }

        return true;
    }

    /// <summary>Enumerates one admitted subtree from the existing projection without scanning unrelated roots.</summary>
    /// <param name="path">The exact current root occurrence path.</param>
    /// <returns>The root and all its descendants in original depth-first order, or an empty sequence for an unknown root.</returns>
    public IEnumerable<DocumentPropertyTreeRow> GetSubtree(string path)
    {
        var root = Find(path);
        if (root is null)
        {
            yield break;
        }

        var first = _indices[path];
        var end = first + root.Property.RowCount;
        for (var index = first; index < end; index++)
        {
            yield return Rows[index];
        }
    }

    /// <summary>Returns visible occurrences in original depth-first order, with a bounded copied result.</summary>
    /// <returns>A read-only snapshot; property objects and text remain immutable shared values.</returns>
    public IReadOnlyList<DocumentPropertyTreeRow> GetVisibleRows()
    {
        List<DocumentPropertyTreeRow> visible = [];
        var hiddenBelow = int.MaxValue;
        foreach (var row in Rows)
        {
            if (row.Depth > hiddenBelow)
            {
                continue;
            }

            visible.Add(row);
            hiddenBelow = IsExpanded(row.Path) ? int.MaxValue : row.Depth;
        }

        return visible.AsReadOnly();
    }

    /// <summary>Copies root and child occurrence paths iteratively, counting repeated immutable subtrees by occurrence.</summary>
    /// <param name="rows">The document's bounded depth-first output.</param>
    /// <param name="roots">The immutable root collection for one group.</param>
    /// <param name="prefix">The invariant facts, properties or section ordinal prefix.</param>
    private static void AddRoots(List<DocumentPropertyTreeRow> rows, IReadOnlyList<DocumentProperty> roots,
        string prefix)
    {
        Stack<DocumentPropertyTreeRow> pending = new();
        for (var index = roots.Count - 1; index >= 0; index--)
        {
            pending.Push(new DocumentPropertyTreeRow(roots[index],
                prefix + "." + index.ToString(CultureInfo.InvariantCulture), null, 0));
        }

        while (pending.TryPop(out var row))
        {
            rows.Add(row);
            var children = row.Property.Children;
            for (var index = children.Count - 1; index >= 0; index--)
            {
                pending.Push(new DocumentPropertyTreeRow(children[index],
                    row.Path + "." + index.ToString(CultureInfo.InvariantCulture), row.Path, row.Depth + 1));
            }
        }
    }
}
