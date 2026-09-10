using Slfx77.Multitool.Core.Assets;

namespace Slfx77.Multitool.Core.Browsing;

/// <summary>Owns checks for one fixed tree or flat catalog, independently of preview focus and visible rows.</summary>
/// <remarks>
/// Use on the view's owning thread. Topology and export identities are captured once; late discovery requires
/// a new controller. The caller retains source leases for captured exports. This controller owns no source.
/// Notifications observe committed state; reentrant mutations are rejected until notification completes.
/// </remarks>
/// <typeparam name="TNode">The existing application's node objects, compared by reference.</typeparam>
public sealed class AssetCheckSelection<TNode> where TNode : class
{
    private readonly List<Entry> _entries = [];
    private readonly Dictionary<TNode, int> _indices = new(ReferenceEqualityComparer.Instance);
    private readonly List<int> _roots = [];
    private bool _operating;

    /// <summary>Attaches an initially unchecked fixed tree, preserving supplied root and child order.</summary>
    /// <param name="snapshot">The existing window session's exact source opening.</param>
    /// <param name="roots">Top-level nodes; a flat catalog supplies every record here.</param>
    /// <param name="children">Known children, enumerated once per node during attachment.</param>
    /// <param name="exportIdentity">An eligible node's opaque identity, or null for a nonexportable node.</param>
    /// <exception cref="ArgumentException">Topology repeats a node, an identity is foreign, or two nodes have the same export identity.</exception>
    public AssetCheckSelection(BrowserSnapshot snapshot, IEnumerable<TNode> roots,
        Func<TNode, IEnumerable<TNode>> children, Func<TNode, AssetReference?> exportIdentity)
    {
        ArgumentNullException.ThrowIfNull(snapshot);
        ArgumentNullException.ThrowIfNull(roots);
        ArgumentNullException.ThrowIfNull(children);
        ArgumentNullException.ThrowIfNull(exportIdentity);
        Snapshot = snapshot;
        EnsureCurrent(snapshot);
        var identities = new HashSet<string>(snapshot.Source.PathComparer);
        var pending = new Stack<(TNode Node, int Parent, int Exit)>();
        foreach (var root in roots.Reverse()) pending.Push((root, -1, -1));
        while (pending.TryPop(out var next))
        {
            if (next.Exit >= 0)
            {
                _entries[next.Exit].End = _entries.Count;
                continue;
            }

            ArgumentNullException.ThrowIfNull(next.Node);
            var index = _entries.Count;
            if (!_indices.TryAdd(next.Node, index))
                throw new ArgumentException("A fixed selection tree cannot repeat a node or contain a cycle.", nameof(roots));
            var identity = exportIdentity(next.Node);
            if (identity is not null && (!StringComparer.Ordinal.Equals(identity.SourceId, snapshot.Source.Id) ||
                                         !identities.Add(identity.Path)))
                throw new ArgumentException("Export identities must belong to this source and identify only one attached node.", nameof(exportIdentity));
            var descendants = children(next.Node).ToArray();
            _entries.Add(new Entry(next.Node, next.Parent, identity, descendants.Length));
            if (next.Parent < 0) _roots.Add(index);
            pending.Push((next.Node, next.Parent, index));
            for (var child = descendants.Length - 1; child >= 0; child--)
                pending.Push((descendants[child], index, -1));
        }
        // External enumeration callbacks must not publish a controller for a retired source.
        EnsureCurrent(snapshot);
    }

    /// <summary>The exact source opening; its generation number alone is not a global identity.</summary>
    public BrowserSnapshot Snapshot { get; }

    /// <summary>The cached number of true, export-eligible nodes, independent of visible rows.</summary>
    public int SelectedCount { get; private set; }

    /// <summary>Raised once for a nonempty final change set; no event is raised for a net no-op.</summary>
    public event EventHandler<AssetChecksChangedEventArgs<TNode>>? Changed;

    /// <summary>Reads an attached node's check state without changing preview or source ownership.</summary>
    /// <param name="node">An exact attached node object.</param>
    /// <returns>True, false, or the node's mixed/nullable state.</returns>
    public bool? GetState(TNode node) => _entries[IndexOf(node)].State;

    /// <summary>Tests whether a delayed view event refers to this fixed catalog's exact node object.</summary>
    /// <param name="node">The node carried by the view event.</param>
    /// <returns>Whether this controller contains the object, without matching by a possibly reused path.</returns>
    public bool ContainsNode(TNode node)
    {
        ArgumentNullException.ThrowIfNull(node);
        return _indices.ContainsKey(node);
    }

    /// <summary>Sets a node and its known descendants; null is only valid for a leaf.</summary>
    /// <param name="currentSnapshot">The caller's currently published window snapshot.</param>
    /// <param name="node">An exact attached node object.</param>
    /// <param name="isChecked">The new state; adapters map container null commands to their chosen boolean.</param>
    public void SetChecked(BrowserSnapshot currentSnapshot, TNode node, bool? isChecked) =>
        Apply(currentSnapshot, [new AssetCheckChange<TNode>(node, isChecked)]);

    /// <summary>Clears all checks, including hidden rows, in one operation.</summary>
    /// <param name="currentSnapshot">The caller's currently published window snapshot.</param>
    public void Clear(BrowserSnapshot currentSnapshot) => Apply(currentSnapshot,
        _roots.Select(index => new AssetCheckChange<TNode>(_entries[index].Node, false)));

    /// <summary>Applies ordered commands atomically; later overlapping commands win.</summary>
    /// <remarks>
    /// Each affected subtree is visited once. Direct-child counters make ancestor aggregation constant work
    /// per affected ancestor; counts never rescan the tree per leaf. Input validation precedes mutation.
    /// Exceptions from Changed propagate after the operation has committed.
    /// </remarks>
    /// <param name="currentSnapshot">The caller's currently published window snapshot.</param>
    /// <param name="changes">Commands in precedence order; repeated handles are permitted.</param>
    public void Apply(BrowserSnapshot currentSnapshot, IEnumerable<AssetCheckChange<TNode>> changes)
    {
        EnsureCurrent(currentSnapshot);
        ArgumentNullException.ThrowIfNull(changes);
        if (_operating) throw new InvalidOperationException("Selection cannot be changed during an operation or its notification.");
        _operating = true;
        try
        {
            var commands = new Dictionary<int, Command>();
            var order = 0;
            foreach (var change in changes)
            {
                var index = IndexOf(change.Node);
                if (change.IsChecked is null && _entries[index].ChildCount != 0)
                    throw new ArgumentException("A container command requires a boolean state.", nameof(changes));
                commands[index] = new Command(checked(order++), change.IsChecked);
            }
            EnsureCurrent(currentSnapshot);
            var before = new Dictionary<int, bool?>();
            var ancestors = new HashSet<int>();
            var coveredEnd = -1;
            foreach (var index in commands.Keys.Order())
            {
                if (index < coveredEnd) continue;
                coveredEnd = _entries[index].End;
                ApplyRange(index, coveredEnd, commands, before, ancestors);
            }
            foreach (var index in ancestors.OrderDescending())
            {
                var entry = _entries[index];
                bool? state = entry.TrueChildren == entry.ChildCount ? true
                    : entry.FalseChildren == entry.ChildCount ? false : null;
                SetState(index, state, before);
            }
            var changed = before.Where(pair => pair.Value != _entries[pair.Key].State).OrderBy(pair => pair.Key)
                .Select(pair => new AssetCheckChange<TNode>(_entries[pair.Key].Node, _entries[pair.Key].State)).ToArray();
            if (changed.Length != 0)
                Changed?.Invoke(this, new AssetChecksChangedEventArgs<TNode>(Array.AsReadOnly(changed), SelectedCount));
        }
        finally { _operating = false; }
    }

    /// <summary>Captures true export identities in fixed catalog/tree order; later changes cannot alter the result.</summary>
    /// <param name="currentSnapshot">The snapshot already retained by the export caller's lease.</param>
    /// <returns>An immutable identity list. The caller continues work against this exact snapshot.</returns>
    public IReadOnlyList<AssetReference> CaptureSelected(BrowserSnapshot currentSnapshot)
    {
        EnsureCurrent(currentSnapshot);
        return Array.AsReadOnly(_entries.Where(entry => entry.State == true && entry.Identity is not null)
            .Select(entry => entry.Identity!).ToArray());
    }

    private void ApplyRange(int start, int end, Dictionary<int, Command> commands,
        Dictionary<int, bool?> before, HashSet<int> ancestors)
    {
        var active = new Stack<(int End, Command Command)>();
        for (var index = start; index < end; index++)
        {
            while (active.TryPeek(out var previous) && previous.End <= index) active.Pop();
            if (commands.TryGetValue(index, out var command) &&
                (!active.TryPeek(out var inherited) || command.Order > inherited.Command.Order))
                active.Push((_entries[index].End, command));
            SetState(index, active.Peek().Command.State, before);
            // Include containers even when a command first makes their state equal to its old value.
            // A later descendant exclusion can still change their final aggregate.
            if (_entries[index].ChildCount != 0) ancestors.Add(index);
            var parent = _entries[index].Parent;
            while (parent >= 0 && ancestors.Add(parent)) parent = _entries[parent].Parent;
        }
    }

    private void SetState(int index, bool? state, Dictionary<int, bool?> before)
    {
        var entry = _entries[index];
        if (entry.State == state) return;
        before.TryAdd(index, entry.State);
        if (entry.Identity is not null) SelectedCount += (state == true ? 1 : 0) - (entry.State == true ? 1 : 0);
        if (entry.Parent >= 0)
        {
            var parent = _entries[entry.Parent];
            parent.TrueChildren += (state == true ? 1 : 0) - (entry.State == true ? 1 : 0);
            parent.FalseChildren += (state == false ? 1 : 0) - (entry.State == false ? 1 : 0);
        }
        entry.State = state;
    }

    private int IndexOf(TNode node)
    {
        ArgumentNullException.ThrowIfNull(node);
        return _indices.TryGetValue(node, out var index) ? index
            : throw new ArgumentException("The node is not attached to this selection.", nameof(node));
    }

    private void EnsureCurrent(BrowserSnapshot currentSnapshot)
    {
        if (!ReferenceEquals(currentSnapshot, Snapshot) || Snapshot.CancellationToken.IsCancellationRequested)
            throw new InvalidOperationException("Selection belongs to a different or retired source opening.");
    }

    private readonly record struct Command(int Order, bool? State);

    private sealed class Entry(TNode node, int parent, AssetReference? identity, int childCount)
    {
        public TNode Node { get; } = node;
        public int Parent { get; } = parent;
        public AssetReference? Identity { get; } = identity;
        public int ChildCount { get; } = childCount;
        public int End { get; set; }
        public bool? State { get; set; } = false;
        public int TrueChildren { get; set; }
        public int FalseChildren { get; set; } = childCount;
    }
}
