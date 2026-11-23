using System.Collections.ObjectModel;

namespace Slfx77.Multitool.Core.Browsing;

/// <summary>Projects borrowed browser items into a retained, read-only collection without owning selection.</summary>
/// <remarks>
///     Use on the presentation's owning thread. Search fields and predicates must finish synchronously and
///     must not mutate this controller. Each replacement copies the source sequence once; it neither clones
///     nor disposes its items. Source generations, preview focus, export checks and source leases remain with
///     the caller. Evaluation failures preserve the last committed source, query, predicate and visible items.
///     Notification failures propagate after state is committed and can interrupt later notifications.
/// </remarks>
/// <typeparam name="TItem">An existing adapter item whose identity is its object reference.</typeparam>
public sealed class BrowserFilterController<TItem> : IDisposable where TItem : class
{
    private readonly BrowserFilterCollection<TItem> _visible = new();
    private Func<TItem, IReadOnlyList<TItem>>? _children;
    private bool _disposed;
    private Predicate<TItem>? _isExpanded;
    private Predicate<TItem>? _predicate;
    private Func<TItem, IEnumerable<string?>>? _searchFields;
    private TItem[] _source = [];

    /// <summary>Creates an empty projection without enumerating fields or acquiring a source.</summary>
    /// <param name="searchFields">Finite searchable fields supplied by the adapter; individual null fields are ignored.</param>
    /// <exception cref="ArgumentNullException">The field provider is null.</exception>
    public BrowserFilterController(Func<TItem, IEnumerable<string?>> searchFields)
    {
        ArgumentNullException.ThrowIfNull(searchFields);
        _searchFields = searchFields;
        VisibleItems = new ReadOnlyObservableCollection<TItem>(_visible);
    }

    /// <summary>Projects a borrowed hierarchy using only already cached children and adapter-owned expansion.</summary>
    /// <param name="searchFields">Finite searchable fields; individual null fields are ignored.</param>
    /// <param name="children">Returns cached children in display order, without loading or changing expansion.</param>
    /// <param name="isExpanded">Reads whether this occurrence's children may be rendered.</param>
    /// <exception cref="ArgumentNullException">A required adapter callback is null.</exception>
    /// <remarks>
    ///     Empty queries visit expanded branches only. Other queries examine cached descendants even below
    ///     collapsed ancestors, retaining their context without expanding them. A matching parent's text
    ///     includes its eligible descendants; a descendant-only match excludes unrelated siblings. Ancestors
    ///     remain as context for eligible matches even when the predicate excludes those ancestors themselves.
    ///     Shared nodes and repeated roots retain every occurrence; an ancestor cycle in a visited branch is
    ///     invalid. Adapters must supply stable finite collections during evaluation. Evaluation uses O(N + F)
    ///     time and O(N) temporary space for N visited occurrences and F examined search-field characters,
    ///     excluding adapter callback costs. It neither owns children nor mutates their metadata or expansion.
    /// </remarks>
    public BrowserFilterController(Func<TItem, IEnumerable<string?>> searchFields,
        Func<TItem, IReadOnlyList<TItem>> children, Predicate<TItem> isExpanded) : this(searchFields)
    {
        ArgumentNullException.ThrowIfNull(children);
        ArgumentNullException.ThrowIfNull(isExpanded);
        _children = children;
        _isExpanded = isExpanded;
    }

    /// <summary>The same read-only collection for the controller's lifetime, containing the original item objects.</summary>
    public ReadOnlyObservableCollection<TItem> VisibleItems { get; }

    /// <summary>The last committed query, including any intentional leading or trailing whitespace.</summary>
    public string Query { get; private set; } = string.Empty;

    /// <summary>The number of source roots before filtering, including repeated references but excluding children.</summary>
    public int SourceCount => _source.Length;

    /// <summary>
    ///     Whether evaluation or publication is underway, allowing native selection callbacks to ignore collection
    ///     changes.
    /// </summary>
    public bool IsUpdating { get; private set; }

    /// <summary>Releases item and callback references without disposing borrowed assets or source owners.</summary>
    /// <remarks>Repeated disposal is harmless. A notification failure propagates after disposal has committed.</remarks>
    /// <exception cref="InvalidOperationException">Disposal was requested during evaluation or notification.</exception>
    public void Dispose()
    {
        if (IsUpdating)
        {
            throw new InvalidOperationException("Browser filtering cannot be disposed during an update.");
        }

        if (_disposed)
        {
            return;
        }

        IsUpdating = true;
        try
        {
            _disposed = true;
            _source = [];
            _predicate = null;
            _searchFields = null;
            _children = null;
            _isExpanded = null;
            Query = string.Empty;
            Publish(Array.Empty<TItem>());
        }
        finally
        {
            IsUpdating = false;
        }
    }

    /// <summary>Copies a source sequence and evaluates the current filter before adopting the replacement.</summary>
    /// <param name="items">Borrowed source items in display order; distinct or repeated object references are preserved.</param>
    /// <exception cref="ArgumentNullException">The sequence is null.</exception>
    /// <exception cref="ArgumentException">The sequence contains a null item.</exception>
    /// <exception cref="InvalidOperationException">
    ///     A mutation is running, an adapter returns null fields or children,
    ///     or the visited hierarchy contains a null child or an ancestor cycle.
    /// </exception>
    /// <exception cref="ObjectDisposedException">The controller has been disposed.</exception>
    public void ReplaceItems(IEnumerable<TItem> items)
    {
        BeginUpdate();
        try
        {
            ArgumentNullException.ThrowIfNull(items);
            var replacement = items.ToArray();
            if (replacement.Any(item => item is null))
            {
                throw new ArgumentException("Browser source items cannot be null.", nameof(items));
            }

            var visible = Evaluate(replacement, Query, _predicate);
            _source = replacement;
            Publish(visible);
        }
        finally
        {
            IsUpdating = false;
        }
    }

    /// <summary>Evaluates and commits a query and optional adapter filter together.</summary>
    /// <remarks>
    ///     Empty or whitespace-only queries skip field enumeration. Other queries use ordinal case-insensitive
    ///     substring matching without trimming or tokenization. At least one field must match; the predicate
    ///     then decides eligibility. A null predicate removes the previous adapter filter. Repeating a filter
    ///     reevaluates current item metadata but does not reset identical reference-ordered results.
    ///     Hierarchical projections also retain ancestors of eligible matches and include eligible descendants
    ///     of matching ancestors, rendering only paths whose ancestors are expanded.
    /// </remarks>
    /// <param name="query">The complete user query.</param>
    /// <param name="predicate">
    ///     Additional eligibility evaluated for own or inherited search matches, or null to accept all.
    ///     Hierarchical ancestors may still be retained as context for eligible descendants.
    /// </param>
    /// <exception cref="ArgumentNullException">The query is null.</exception>
    /// <exception cref="InvalidOperationException">
    ///     A mutation is running, an adapter returns null fields or children,
    ///     or the visited hierarchy contains a null child or an ancestor cycle.
    /// </exception>
    /// <exception cref="ObjectDisposedException">The controller has been disposed.</exception>
    public void SetFilter(string query, Predicate<TItem>? predicate = null)
    {
        BeginUpdate();
        try
        {
            ArgumentNullException.ThrowIfNull(query);
            var visible = Evaluate(_source, query, predicate);
            Query = query;
            _predicate = predicate;
            Publish(visible);
        }
        finally
        {
            IsUpdating = false;
        }
    }

    /// <summary>Builds a complete reference-ordered result without mutating committed presentation state.</summary>
    /// <param name="source">The candidate source array.</param>
    /// <param name="query">The candidate search text.</param>
    /// <param name="predicate">The candidate eligibility filter.</param>
    /// <returns>Original item references in source order.</returns>
    /// <exception cref="InvalidOperationException">The adapter returns a null field sequence.</exception>
    private List<TItem> Evaluate(TItem[] source, string query, Predicate<TItem>? predicate)
    {
        if (_children is not null)
        {
            return EvaluateHierarchy(source, query, predicate);
        }

        var results = new List<TItem>();
        var searchAll = string.IsNullOrWhiteSpace(query);
        foreach (var item in source)
        {
            if ((searchAll || MatchesSearch(item, query)) && (predicate is null || predicate(item)))
            {
                results.Add(item);
            }
        }

        return results;
    }

    /// <summary>Evaluates cached occurrences iteratively, then retains matching paths without changing expansion.</summary>
    /// <param name="source">The copied candidate roots, including repeated references.</param>
    /// <param name="query">The literal query; whitespace skips fields and collapsed children.</param>
    /// <param name="predicate">Optional eligibility for own or inherited matches.</param>
    /// <returns>Original references in preorder, limited to expanded paths and retained match context.</returns>
    /// <exception cref="InvalidOperationException">
    ///     An adapter returns null fields or children, a child is null,
    ///     or a visited branch contains an ancestor cycle.
    /// </exception>
    private List<TItem> EvaluateHierarchy(TItem[] source, string query, Predicate<TItem>? predicate)
    {
        var searchAll = string.IsNullOrWhiteSpace(query);
        var nodes = new List<(TItem Item, int Parent, bool Visible, bool Retained)>();
        var path = new HashSet<TItem>(ReferenceEqualityComparer.Instance);
        var pending = new Stack<(TItem Item, int Parent, bool Visible, bool AncestorMatched, bool Exit)>();
        for (var index = source.Length - 1; index >= 0; index--)
        {
            pending.Push((source[index], -1, true, false, false));
        }

        while (pending.TryPop(out var frame))
        {
            if (frame.Exit)
            {
                path.Remove(frame.Item);
                continue;
            }

            if (frame.Item is null)
            {
                throw new InvalidOperationException("The browser child provider returned a null item.");
            }

            if (!path.Add(frame.Item))
            {
                throw new InvalidOperationException("The browser hierarchy contains an ancestor cycle.");
            }

            var matches = searchAll || frame.AncestorMatched || MatchesSearch(frame.Item, query);
            var retained = matches && (predicate is null || predicate(frame.Item));
            var nodeIndex = nodes.Count;
            nodes.Add((frame.Item, frame.Parent, frame.Visible, retained));
            pending.Push((frame.Item, frame.Parent, frame.Visible, frame.AncestorMatched, true));

            var expanded = _isExpanded!(frame.Item);
            if (searchAll && !expanded)
            {
                continue;
            }

            var children = _children!(frame.Item)
                           ?? throw new InvalidOperationException(
                               "The browser child provider returned a null collection.");
            for (var index = children.Count - 1; index >= 0; index--)
            {
                pending.Push((children[index], nodeIndex, frame.Visible && expanded, matches, false));
            }
        }

        // Each occurrence has one parent index even when its underlying object also occurs elsewhere.
        for (var index = nodes.Count - 1; index >= 0; index--)
        {
            var node = nodes[index];
            if (!node.Retained || node.Parent < 0)
            {
                continue;
            }

            var parent = nodes[node.Parent];
            nodes[node.Parent] = (parent.Item, parent.Parent, parent.Visible, true);
        }

        var results = new List<TItem>();
        foreach (var node in nodes)
        {
            if (node.Visible && node.Retained)
            {
                results.Add(node.Item);
            }
        }

        return results;
    }

    /// <summary>Matches one literal query against the adapter's fields, stopping at the first match.</summary>
    /// <param name="item">The borrowed item to inspect.</param>
    /// <param name="query">A non-whitespace query.</param>
    /// <returns>Whether any non-null field contains the query using ordinal case-insensitive comparison.</returns>
    /// <exception cref="InvalidOperationException">The adapter returns a null field sequence.</exception>
    private bool MatchesSearch(TItem item, string query)
    {
        var fields = _searchFields!(item)
                     ?? throw new InvalidOperationException("The browser search field provider returned null.");
        foreach (var field in fields)
        {
            if (field?.Contains(query, StringComparison.OrdinalIgnoreCase) == true)
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>
    ///     Publishes changed references, preserving unchanged slots when the evaluated result has no retained-reference
    ///     moves.
    /// </summary>
    /// <param name="items">A fully evaluated replacement.</param>
    private void Publish(IReadOnlyList<TItem> items)
    {
        if (_visible.Count == items.Count)
        {
            var identical = true;
            for (var index = 0; index < items.Count; index++)
            {
                if (!ReferenceEquals(_visible[index], items[index]))
                {
                    identical = false;
                    break;
                }
            }

            if (identical)
            {
                return;
            }
        }

        _visible.ReplaceContents(items);
    }

    /// <summary>Rejects disposal and reentrant mutation before any adapter or source enumeration runs.</summary>
    /// <exception cref="ObjectDisposedException">The controller has been disposed.</exception>
    /// <exception cref="InvalidOperationException">Evaluation or notification is already in progress.</exception>
    private void BeginUpdate()
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        if (IsUpdating)
        {
            throw new InvalidOperationException("Browser filtering cannot be changed during an update.");
        }

        IsUpdating = true;
    }
}
