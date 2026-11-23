using System.Collections.ObjectModel;
using Slfx77.Multitool.Core.Assets;

namespace Slfx77.Multitool.Core.Browsing;

/// <summary>Tracks replaceable group membership and recursive export checks independently of preview focus.</summary>
/// <remarks>
///     Use on the owning presentation thread. Group and item handles use reference equality; selection rules use
///     complete source occurrences and the source's path comparer. Replacing membership retires old handles while
///     preserving rules for rediscovery. Mutations rebuild a cached immutable capture through the existing
///     selection rules. Repeated capture and count reads do not scan the catalog.
///     This controller owns neither the source nor a lease; export callers retain source ownership separately.
/// </remarks>
/// <typeparam name="TGroup">The application's group handles, which remain fixed for this catalog.</typeparam>
/// <typeparam name="TItem">The application's replaceable item handles.</typeparam>
public sealed class AssetSelectionCatalog<TGroup, TItem> where TGroup : class where TItem : class
{
    private readonly CancellationToken _cancellationToken;
    private readonly List<TGroup> _groups = [];
    private readonly AssetReferenceComparer _identityComparer;
    private readonly StringComparer _pathComparer;
    private readonly Dictionary<TGroup, string> _paths = new(ReferenceEqualityComparer.Instance);

    private readonly Dictionary<TGroup, Dictionary<TItem, AssetReference>> _references =
        new(ReferenceEqualityComparer.Instance);

    private readonly AssetSelection _selection;
    private bool _operating;
    private IReadOnlyList<TItem> _selected = Array.Empty<TItem>();

    /// <summary>Captures initially unchecked groups and their current members without retaining the enumeration callbacks.</summary>
    /// <param name="snapshot">The caller-owned source opening whose retirement cancels catalog use.</param>
    /// <param name="groups">Ordered group handles, each supplied once; different handles may share a grouping path.</param>
    /// <param name="groupPath">A source-relative recursive-selection path, normalized once per group.</param>
    /// <param name="items">Current item handles mapped to complete source references within their group's path.</param>
    /// <exception cref="ArgumentException">
    ///     A group repeats, a path is invalid, or an item mapping conflicts or lies outside
    ///     its group or source.
    /// </exception>
    /// <exception cref="OperationCanceledException">The source opening retires before attachment completes.</exception>
    public AssetSelectionCatalog(BrowserSnapshot snapshot, IEnumerable<TGroup> groups,
        Func<TGroup, string> groupPath, Func<TGroup, IEnumerable<KeyValuePair<TItem, AssetReference>>> items)
        : this((snapshot ?? throw new ArgumentNullException(nameof(snapshot))).Source.Id,
            snapshot.Source.PathComparer, groups, groupPath, items, snapshot.CancellationToken)
    {
        Snapshot = snapshot;
    }

    /// <summary>Attaches checks to an independently owned input without creating another browser or source owner.</summary>
    /// <param name="sourceId">The immutable source identity shared by every registered occurrence.</param>
    /// <param name="pathComparer">The input owner's source-path equality policy.</param>
    /// <param name="groups">Ordered exact group handles, each supplied once.</param>
    /// <param name="groupPath">The recursive-selection path for each group.</param>
    /// <param name="items">Complete current occurrence references beneath each group path.</param>
    /// <param name="cancellationToken">The caller-owned input lifetime; retirement rejects new commands and captures.</param>
    /// <exception cref="ArgumentException">The source or any handle/reference mapping is invalid.</exception>
    /// <exception cref="OperationCanceledException">The input retires during attachment.</exception>
    /// <remarks>
    ///     The caller retains all source ownership, cancels retirement and drains already admitted exports.
    ///     Catalog identity and selection behavior are identical to the BrowserSnapshot overload.
    /// </remarks>
    public AssetSelectionCatalog(string sourceId, StringComparer pathComparer, IEnumerable<TGroup> groups,
        Func<TGroup, string> groupPath, Func<TGroup, IEnumerable<KeyValuePair<TItem, AssetReference>>> items,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(groups);
        ArgumentNullException.ThrowIfNull(groupPath);
        ArgumentNullException.ThrowIfNull(items);
        _pathComparer = pathComparer;
        _cancellationToken = cancellationToken;
        EnsureCurrent();
        _selection = new AssetSelection(sourceId, pathComparer);
        _identityComparer = new AssetReferenceComparer(pathComparer);
        foreach (var group in groups)
        {
            EnsureCurrent();
            ArgumentNullException.ThrowIfNull(group);
            var path = AssetPath.Normalize(groupPath(group));
            if (!_paths.TryAdd(group, path))
            {
                throw new ArgumentException("A group handle cannot be registered twice.", nameof(groups));
            }

            _groups.Add(group);
            _references.Add(group, Register(path, items(group)));
        }

        EnsureCurrent();
    }

    /// <summary>The borrowed browser opening, or null for an independently owned input; no lease is acquired.</summary>
    public BrowserSnapshot? Snapshot { get; }

    /// <summary>The cached deduplicated checked count, including registered items hidden by presentation filters.</summary>
    public int SelectedCount => _selected.Count;

    /// <summary>Atomically replaces one group's complete membership, retaining path rules and exact exclusions.</summary>
    /// <param name="group">An exact group handle supplied at construction.</param>
    /// <param name="items">The complete new membership; empty retires every old item handle for this group.</param>
    /// <exception cref="ArgumentException">
    ///     The group is foreign or any mapping is invalid; existing membership remains
    ///     unchanged.
    /// </exception>
    /// <exception cref="OperationCanceledException">The source opening retires before replacement commits.</exception>
    /// <exception cref="InvalidOperationException">Enumeration attempts a nested mutation.</exception>
    public void ReplaceItems(TGroup group, IEnumerable<KeyValuePair<TItem, AssetReference>> items)
    {
        BeginOperation();
        try
        {
            var replacement = Register(GroupPath(group), items);
            var selected = ResolveSelected(group, replacement);
            EnsureCurrent();
            _references[group] = replacement;
            _selected = selected;
        }
        finally
        {
            _operating = false;
        }
    }

    /// <summary>Tests exact current handles, returning false for null, foreign, retired or replaced handles.</summary>
    /// <param name="group">The group carried by a delayed view event.</param>
    /// <param name="item">The item carried by that event.</param>
    /// <returns>Whether both handles remain registered in the unretired source opening.</returns>
    public bool Contains(TGroup group, TItem item)
    {
        return !_cancellationToken.IsCancellationRequested && group is not null && item is not null &&
               _references.TryGetValue(group, out var references) && references.ContainsKey(item);
    }

    /// <summary>Reads an exact registered occurrence's override or nearest recursive path rule.</summary>
    /// <param name="group">The registered group handle.</param>
    /// <param name="item">The registered current item handle.</param>
    /// <returns>Whether this occurrence is checked.</returns>
    /// <exception cref="ArgumentException">Either handle is foreign or the item has retired.</exception>
    /// <exception cref="OperationCanceledException">The source opening has retired.</exception>
    public bool IsChecked(TGroup group, TItem item)
    {
        EnsureCurrent();
        return _selection.IsSelected(Identity(group, item));
    }

    /// <summary>Aggregates registered members; an empty group exposes its rule for future discoveries.</summary>
    /// <param name="group">The registered group handle.</param>
    /// <returns>True for all checked, false for all unchecked, or null for mixed membership.</returns>
    /// <exception cref="ArgumentException">The group is foreign.</exception>
    /// <exception cref="OperationCanceledException">The source opening has retired.</exception>
    public bool? GetState(TGroup group)
    {
        EnsureCurrent();
        var path = GroupPath(group);
        bool? state = null;
        foreach (var identity in _references[group].Values)
        {
            var current = _selection.IsSelected(identity);
            if (state is { } previous && previous != current)
            {
                return null;
            }

            state = current;
        }

        return state ?? _selection.IsSelected(path);
    }

    /// <summary>Checks a group path recursively, replacing covered exclusions and including future discoveries.</summary>
    /// <param name="group">The exact registered group handle; aliases affect the same path rules.</param>
    /// <param name="isChecked">The new recursive inclusion rule.</param>
    /// <exception cref="ArgumentException">The group is foreign.</exception>
    /// <exception cref="OperationCanceledException">The source opening has retired.</exception>
    public void SetChecked(TGroup group, bool isChecked)
    {
        BeginOperation();
        try
        {
            var path = GroupPath(group);
            EnsureCurrent();
            _selection.SetSelected(path, isChecked);
            _selected = ResolveSelected();
        }
        finally
        {
            _operating = false;
        }
    }

    /// <summary>Overrides one registered occurrence without changing other occurrences at the same path.</summary>
    /// <param name="group">The exact registered group handle.</param>
    /// <param name="item">The exact registered current item handle.</param>
    /// <param name="isChecked">The new occurrence inclusion rule.</param>
    /// <exception cref="ArgumentException">A handle is foreign or retired.</exception>
    /// <exception cref="OperationCanceledException">The source opening has retired.</exception>
    public void SetChecked(TGroup group, TItem item, bool isChecked)
    {
        SetChecked([(group, item)], isChecked);
    }

    /// <summary>Validates an entire item batch before changing its checks, rebuilding the capture once.</summary>
    /// <param name="items">Exact group/item handles, such as the current visible projection; repeats are permitted.</param>
    /// <param name="isChecked">The inclusion rule applied only to these occurrences.</param>
    /// <exception cref="ArgumentException">Any handle is foreign or retired; no checks change.</exception>
    /// <exception cref="OperationCanceledException">The source opening retires before validation ends; no checks change.</exception>
    /// <exception cref="InvalidOperationException">Enumeration attempts a nested mutation.</exception>
    public void SetChecked(IEnumerable<(TGroup Group, TItem Item)> items, bool isChecked)
    {
        BeginOperation();
        try
        {
            ArgumentNullException.ThrowIfNull(items);
            var identities = new HashSet<AssetReference>(_identityComparer);
            foreach (var item in items)
            {
                EnsureCurrent();
                identities.Add(Identity(item.Group, item.Item));
            }

            EnsureCurrent();
            foreach (var identity in identities)
            {
                _selection.SetSelected(identity, isChecked);
            }

            if (identities.Count > 0)
            {
                _selected = ResolveSelected();
            }
        }
        finally
        {
            _operating = false;
        }
    }

    /// <summary>Clears all recursive rules and exact overrides, including temporarily undiscovered occurrences.</summary>
    /// <exception cref="OperationCanceledException">The source opening has retired.</exception>
    public void Clear()
    {
        BeginOperation();
        try
        {
            _selection.SetSelected(string.Empty, false);
            _selected = Array.Empty<TItem>();
        }
        finally
        {
            _operating = false;
        }
    }

    /// <summary>Returns the cached immutable capture, independent of later membership or check changes.</summary>
    /// <returns>One current handle per checked occurrence in shared deterministic path/occurrence order.</returns>
    /// <exception cref="OperationCanceledException">The source opening has retired.</exception>
    public IReadOnlyList<TItem> CaptureSelected()
    {
        EnsureCurrent();
        return _selected;
    }

    /// <summary>Validates unpublished membership without changing registered handles or selection rules.</summary>
    /// <param name="path">The group's normalized recursive path.</param>
    /// <param name="items">The proposed ordered handle/reference mappings.</param>
    /// <returns>A reference-keyed mapping; repeated identical mappings collapse to one member.</returns>
    private Dictionary<TItem, AssetReference> Register(string path,
        IEnumerable<KeyValuePair<TItem, AssetReference>> items)
    {
        ArgumentNullException.ThrowIfNull(items);
        var registered = new Dictionary<TItem, AssetReference>(ReferenceEqualityComparer.Instance);
        foreach (var pair in items)
        {
            EnsureCurrent();
            ArgumentNullException.ThrowIfNull(pair.Key);
            ArgumentNullException.ThrowIfNull(pair.Value);
            if (!StringComparer.Ordinal.Equals(pair.Value.SourceId, _selection.SourceId) ||
                !AssetPath.IsWithin(pair.Value.Path, path, _pathComparer))
            {
                throw new ArgumentException("An item must belong to this source and lie within its group path.",
                    nameof(items));
            }

            if (!registered.TryAdd(pair.Key, pair.Value) && !_identityComparer.Equals(registered[pair.Key], pair.Value))
            {
                throw new ArgumentException("An item handle cannot identify two different source occurrences.",
                    nameof(items));
            }
        }

        return registered;
    }

    /// <summary>Resolves an exact registered group without accepting a value-equal replacement object.</summary>
    /// <param name="group">The application group handle.</param>
    /// <returns>The captured normalized recursive path.</returns>
    private string GroupPath(TGroup group)
    {
        ArgumentNullException.ThrowIfNull(group);
        return _paths.TryGetValue(group, out var path)
            ? path
            : throw new ArgumentException("The group is not registered in this catalog.", nameof(group));
    }

    /// <summary>Resolves current reference handles before consulting persistent selection rules.</summary>
    /// <param name="group">The exact registered group.</param>
    /// <param name="item">The exact currently registered item.</param>
    /// <returns>The immutable complete source reference.</returns>
    private AssetReference Identity(TGroup group, TItem item)
    {
        _ = GroupPath(group);
        ArgumentNullException.ThrowIfNull(item);
        return _references[group].TryGetValue(item, out var identity)
            ? identity
            : throw new ArgumentException("The item is not registered in the current group membership.", nameof(item));
    }

    /// <summary>Uses existing shared rule resolution to deduplicate and order a capture before publishing it.</summary>
    /// <param name="replacedGroup">An optional group whose membership is still unpublished.</param>
    /// <param name="replacement">That group's proposed complete membership.</param>
    /// <returns>An immutable capture; aliases use the first handle encountered in captured group/member order.</returns>
    private ReadOnlyCollection<TItem> ResolveSelected(TGroup? replacedGroup = null,
        Dictionary<TItem, AssetReference>? replacement = null)
    {
        var originals = new Dictionary<AssetReference, TItem>(_identityComparer);
        foreach (var group in _groups)
        {
            var references = ReferenceEquals(group, replacedGroup) ? replacement! : _references[group];
            foreach (var pair in references)
            {
                originals.TryAdd(pair.Value, pair.Key);
            }
        }

        var resolved = _selection.Resolve(originals.Keys.Select(identity => new AssetEntry(identity, null)));
        return Array.AsReadOnly(resolved.Select(entry => originals[entry.Reference]).ToArray());
    }

    /// <summary>Rejects nested mutations from external enumeration callbacks before changing any catalog state.</summary>
    /// <exception cref="InvalidOperationException">Another mutation is validating or publishing its result.</exception>
    private void BeginOperation()
    {
        EnsureCurrent();
        if (_operating)
        {
            throw new InvalidOperationException("Catalog selection cannot be changed during another mutation.");
        }

        _operating = true;
    }

    /// <summary>Rejects retired source openings without acquiring source ownership.</summary>
    private void EnsureCurrent()
    {
        _cancellationToken.ThrowIfCancellationRequested();
    }
}
