// SPDX-License-Identifier: 0BSD

using System.Collections.ObjectModel;

namespace Slfx77.Multitool.Core.Models;

/// <summary>
///     Owns which source layer sets of one document are shown, and the per-node answer every consumer of that
///     document reads.
/// </summary>
/// <remarks>
///     <para>
///         One rule serves every consumer: a node listed in one or more sets is shown when any of those sets is
///         selected; a node listed in no set inherits from its parent; an unlisted root is shown. A shown descendant
///         under a hidden listed ancestor therefore stays shown. The glTF layer planner applies the same rule when
///         it lowers a selection, so a live view and a written file agree.
///     </para>
///     <para>
///         Selection starts from each set's <see cref="SceneLayerSet.DefaultOn" />. Showing a set that names an
///         <see cref="SceneLayerSet.ExclusiveGroup" /> hides the other sets of that group. Hiding a set never shows
///         another, so a group may have no set shown.
///     </para>
///     <para>
///         Thread use: changes are made on the thread that owns the view, and the answer is read by the render
///         thread, a capture thread or a preparation task. Every change runs under one private lock and publishes a
///         new immutable state (selection, per-node flags, state table and version) with a single volatile
///         reference write. A reader takes one volatile read and answers from that object, so it never waits for a
///         writer and never sees the selection of one change beside the node flags of another. No published array
///         is written again.
///     </para>
/// </remarks>
public sealed class SceneLayerVisibility
{
    private readonly bool[] _defaults;
    private readonly Lock _gate = new();
    private readonly string?[] _groups;
    private readonly string[] _ids;
    private readonly Dictionary<string, int> _indices;
    private readonly IReadOnlyList<int>[] _members;
    private readonly int[] _parents;
    private volatile State _state;

    /// <summary>Reads the document's hierarchy and layer sets and selects the source defaults, then any named states.</summary>
    /// <param name="document">The document whose nodes and layer sets are answered for; it is retained, not copied.</param>
    /// <param name="states">
    ///     Optional states by layer-set identity, applied over the defaults as <see cref="Apply" /> does; null keeps
    ///     the defaults.
    /// </param>
    /// <exception cref="ArgumentNullException">The document is null.</exception>
    /// <exception cref="ArgumentException">
    ///     A child or member index is outside the node list, a node has two parents, the hierarchy has a cycle, two
    ///     sets share an identity, or the states show two sets of one exclusive group.
    /// </exception>
    public SceneLayerVisibility(ModelDocument document, IReadOnlyDictionary<string, bool>? states = null)
    {
        ArgumentNullException.ThrowIfNull(document);
        Document = document;
        _parents = Parents(document);
        var count = document.LayerSets.Count;
        _defaults = new bool[count];
        _groups = new string?[count];
        _ids = new string[count];
        _members = new IReadOnlyList<int>[count];
        _indices = new Dictionary<string, int>(count, StringComparer.Ordinal);
        for (var index = 0; index < count; index++)
        {
            var set = document.LayerSets[index];
            if (!_indices.TryAdd(set.Id, index))
            {
                throw new ArgumentException("Layer-set identities must be unique within the model.",
                    nameof(document));
            }

            _defaults[index] = set.DefaultOn;
            _groups[index] = set.ExclusiveGroup;
            _ids[index] = set.Id;
            _members[index] = set.Members;
        }

        var selected = (bool[])_defaults.Clone();
        if (states is not null)
        {
            Select(selected, states);
        }

        _state = CreateState(selected, 0);
    }

    /// <summary>The document whose node indices and layer-set identities this object answers for.</summary>
    public ModelDocument Document { get; }

    /// <summary>
    ///     A number that differs after every change that altered a set's state. It may wrap, so compare it for
    ///     equality only.
    /// </summary>
    public int Version => _state.Version;

    /// <summary>
    ///     The state of every layer set by identity, as of this read. The table is a snapshot: later changes do not
    ///     alter it.
    /// </summary>
    public IReadOnlyDictionary<string, bool> States => _state.States;

    /// <summary>Says whether the current selection shows one node.</summary>
    /// <param name="nodeIndex">The node's index in <see cref="Document" />.</param>
    /// <returns>True when the node is shown. A document without layer sets shows every node.</returns>
    /// <exception cref="ArgumentOutOfRangeException">The index is outside the document's node list.</exception>
    /// <remarks>The per-node flags are resolved once for each <see cref="Version" />, not on each call.</remarks>
    public bool IsNodeShown(int nodeIndex)
    {
        var shown = _state.Shown;
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual((uint)nodeIndex, (uint)shown.Length,
            nameof(nodeIndex));
        return shown[nodeIndex];
    }

    /// <summary>Shows or hides one layer set, hiding the other sets of its exclusive group when it is shown.</summary>
    /// <param name="id">The layer set's exact identity.</param>
    /// <param name="shown">True to show the set, false to hide it.</param>
    /// <returns>True when any set's state changed; false leaves <see cref="Version" /> as it was.</returns>
    /// <exception cref="ArgumentNullException">The identity is null.</exception>
    /// <exception cref="ArgumentException">The document declares no layer set with this identity.</exception>
    public bool SetShown(string id, bool shown)
    {
        ArgumentNullException.ThrowIfNull(id);
        if (!_indices.TryGetValue(id, out var index))
        {
            throw new ArgumentException("The document declares no layer set with this identity.", nameof(id));
        }

        lock (_gate)
        {
            var current = _state;
            var selected = (bool[])current.Selected.Clone();
            selected[index] = shown;
            if (shown && _groups[index] is { } group)
            {
                for (var other = 0; other < selected.Length; other++)
                {
                    if (other != index && string.Equals(_groups[other], group, StringComparison.Ordinal))
                    {
                        selected[other] = false;
                    }
                }
            }

            return Publish(current, selected);
        }
    }

    /// <summary>Applies a table of states over the current selection as one change.</summary>
    /// <param name="states">
    ///     States by layer-set identity. A set the table does not name keeps its state, unless the table shows
    ///     another set of its exclusive group. An identity the document does not declare selects nothing and is
    ///     ignored, so a host may pass its whole state table.
    /// </param>
    /// <returns>True when any set's state changed; false leaves <see cref="Version" /> as it was.</returns>
    /// <exception cref="ArgumentNullException">The table is null.</exception>
    /// <exception cref="ArgumentException">The table shows two sets of one exclusive group.</exception>
    public bool Apply(IReadOnlyDictionary<string, bool> states)
    {
        ArgumentNullException.ThrowIfNull(states);
        lock (_gate)
        {
            var current = _state;
            var selected = (bool[])current.Selected.Clone();
            Select(selected, states);
            return Publish(current, selected);
        }
    }

    /// <summary>Restores every layer set to its source default.</summary>
    /// <returns>True when any set's state changed; false leaves <see cref="Version" /> as it was.</returns>
    public bool Reset()
    {
        lock (_gate)
        {
            return Publish(_state, (bool[])_defaults.Clone());
        }
    }

    /// <summary>Applies the visibility rule to a hierarchy and member lists that need not come from a document.</summary>
    /// <param name="parents">For each node, its parent's index, or -1 for a root.</param>
    /// <param name="members">For each layer set, the indices of the nodes it lists; repeats and overlaps are allowed.</param>
    /// <param name="selected">For each layer set, whether it is on.</param>
    /// <returns>
    ///     One flag per node: a listed node is shown when any set listing it is on, an unlisted node takes its
    ///     parent's flag, and an unlisted root is shown.
    /// </returns>
    /// <exception cref="ArgumentNullException">The member lists are null.</exception>
    /// <exception cref="ArgumentException">
    ///     The member lists and the selection differ in count, a member list is null, a member or parent index is
    ///     outside the hierarchy, or the hierarchy has a cycle.
    /// </exception>
    public static bool[] ResolveLocal(ReadOnlySpan<int> parents, IReadOnlyList<IReadOnlyList<int>> members,
        ReadOnlySpan<bool> selected)
    {
        ArgumentNullException.ThrowIfNull(members);
        if (members.Count != selected.Length)
        {
            throw new ArgumentException("One selection flag is required for every layer set.", nameof(selected));
        }

        RequireForest(parents);
        var count = parents.Length;
        var shown = new bool[count];
        var resolved = new bool[count];
        for (var set = 0; set < members.Count; set++)
        {
            var nodes = members[set] ??
                        throw new ArgumentException("A layer set has no member list.", nameof(members));
            var on = selected[set];
            for (var index = 0; index < nodes.Count; index++)
            {
                var node = nodes[index];
                if ((uint)node >= (uint)count)
                {
                    throw new ArgumentException("A layer set lists a node outside the hierarchy.", nameof(members));
                }

                resolved[node] = true;
                shown[node] |= on;
            }
        }

        for (var node = 0; node < count; node++)
        {
            if (resolved[node])
            {
                continue;
            }

            var inherited = Inherited(parents, resolved, shown, node);
            var current = node;
            while (!resolved[current])
            {
                resolved[current] = true;
                shown[current] = inherited;
                if (parents[current] < 0)
                {
                    break;
                }

                current = parents[current];
            }
        }

        return shown;
    }

    /// <summary>Applies the visibility rule to a document for a writer or a check that needs no live state.</summary>
    /// <param name="document">The document whose hierarchy and layer sets are read.</param>
    /// <param name="states">Optional states by layer-set identity over the source defaults; null keeps the defaults.</param>
    /// <returns>One flag per node of the document, owned by the caller. A document without layer sets shows every node.</returns>
    /// <exception cref="ArgumentNullException">The document is null.</exception>
    /// <exception cref="ArgumentException">The document or the states are refused as the constructor refuses them.</exception>
    public static bool[] ResolveLocal(ModelDocument document, IReadOnlyDictionary<string, bool>? states = null)
    {
        return new SceneLayerVisibility(document, states)._state.Shown;
    }

    /// <summary>Gives the presentation one coherent publication: the per-node flags and the version they belong to.</summary>
    /// <param name="version">The version of the returned flags.</param>
    /// <returns>The published per-node flags, which the caller must only read.</returns>
    internal bool[] ReadShown(out int version)
    {
        var state = _state;
        version = state.Version;
        return state.Shown;
    }

    /// <summary>Refuses a parent table that is not a forest, before any node is resolved.</summary>
    /// <param name="parents">For each node, its parent's index, or -1 for a root.</param>
    /// <exception cref="ArgumentException">A parent index is outside the hierarchy, or the hierarchy has a cycle.</exception>
    /// <remarks>
    ///     Every node is checked, listed or not. Each node is visited once: a walk stops at a root or at a node an
    ///     earlier walk has already cleared, and meeting a node of its own walk is a cycle.
    /// </remarks>
    private static void RequireForest(ReadOnlySpan<int> parents)
    {
        var count = parents.Length;
        var walk = new int[count];
        for (var start = 0; start < count; start++)
        {
            var current = start;
            while (current != -1 && walk[current] == 0)
            {
                walk[current] = start + 1;
                current = parents[current];
                if (current < -1 || current >= count)
                {
                    throw new ArgumentException("A parent index is outside the hierarchy.", nameof(parents));
                }
            }

            if (current != -1 && walk[current] == start + 1)
            {
                throw new ArgumentException("The hierarchy contains a cycle.", nameof(parents));
            }
        }
    }

    /// <summary>Finds the flag an unlisted node takes: that of its nearest resolved ancestor, or shown at a root.</summary>
    /// <param name="parents">For each node, its parent's index, or -1 for a root; already checked to form a forest.</param>
    /// <param name="resolved">Which nodes already have a flag.</param>
    /// <param name="shown">The flags of the resolved nodes.</param>
    /// <param name="node">An unresolved node.</param>
    /// <returns>The flag for the node and for every unresolved node between it and that ancestor.</returns>
    private static bool Inherited(ReadOnlySpan<int> parents, bool[] resolved, bool[] shown, int node)
    {
        var parent = parents[node];
        while (parent != -1 && !resolved[parent])
        {
            parent = parents[parent];
        }

        return parent == -1 || shown[parent];
    }

    /// <summary>Reads each node's single parent from the document's child lists.</summary>
    /// <param name="document">The document whose nodes are read.</param>
    /// <returns>For each node, its parent's index, or -1 for a root.</returns>
    /// <exception cref="ArgumentException">A child index is outside the node list, or a node has two parents.</exception>
    private static int[] Parents(ModelDocument document)
    {
        var count = document.Nodes.Count;
        var parents = new int[count];
        Array.Fill(parents, -1);
        for (var node = 0; node < count; node++)
        {
            foreach (var child in document.Nodes[node].Children)
            {
                if ((uint)child >= (uint)count || parents[child] >= 0)
                {
                    throw new ArgumentException(
                        "Layer visibility requires in-range child indices and one parent per node.",
                        nameof(document));
                }

                parents[child] = node;
            }
        }

        return parents;
    }

    /// <summary>Writes a table of states into a working selection, hiding the rest of each exclusive group it shows.</summary>
    /// <param name="selected">The working selection, one flag per layer set in declaration order.</param>
    /// <param name="states">States by layer-set identity; undeclared identities are not visited.</param>
    /// <exception cref="ArgumentException">The table shows two sets of one exclusive group.</exception>
    private void Select(bool[] selected, IReadOnlyDictionary<string, bool> states)
    {
        Dictionary<string, int>? chosen = null;
        for (var index = 0; index < _ids.Length; index++)
        {
            if (!states.TryGetValue(_ids[index], out var shown))
            {
                continue;
            }

            selected[index] = shown;
            if (!shown || _groups[index] is not { } group)
            {
                continue;
            }

            chosen ??= new Dictionary<string, int>(StringComparer.Ordinal);
            if (!chosen.TryAdd(group, index))
            {
                throw new ArgumentException("The states show two layer sets of one exclusive group.",
                    nameof(states));
            }
        }

        if (chosen is null)
        {
            return;
        }

        for (var index = 0; index < _ids.Length; index++)
        {
            if (_groups[index] is { } group && chosen.TryGetValue(group, out var kept) && kept != index)
            {
                selected[index] = false;
            }
        }
    }

    /// <summary>Publishes a working selection when it differs from the current one.</summary>
    /// <param name="current">The state the working selection was copied from, read under the lock.</param>
    /// <param name="selected">The working selection; it becomes part of the published state and is not written again.</param>
    /// <returns>True when a new state was published.</returns>
    private bool Publish(State current, bool[] selected)
    {
        if (selected.AsSpan().SequenceEqual(current.Selected))
        {
            return false;
        }

        _state = CreateState(selected, unchecked(current.Version + 1));
        return true;
    }

    /// <summary>Resolves a selection into the complete immutable state readers answer from.</summary>
    /// <param name="selected">One flag per layer set in declaration order.</param>
    /// <param name="version">The version this state carries.</param>
    /// <returns>The selection, its per-node flags and its state table.</returns>
    private State CreateState(bool[] selected, int version)
    {
        var states = new Dictionary<string, bool>(selected.Length, StringComparer.Ordinal);
        for (var index = 0; index < selected.Length; index++)
        {
            states.Add(_ids[index], selected[index]);
        }

        return new State(selected, ResolveLocal(_parents, _members, selected),
            new ReadOnlyDictionary<string, bool>(states), version);
    }

    /// <summary>One publication. Nothing in it is written after construction.</summary>
    /// <param name="selected">One flag per layer set in declaration order.</param>
    /// <param name="shown">One resolved flag per node.</param>
    /// <param name="states">The selection by layer-set identity.</param>
    /// <param name="version">The version of this publication.</param>
    private sealed class State(bool[] selected, bool[] shown, ReadOnlyDictionary<string, bool> states, int version)
    {
        /// <summary>One flag per layer set in declaration order.</summary>
        internal bool[] Selected { get; } = selected;

        /// <summary>One resolved flag per node.</summary>
        internal bool[] Shown { get; } = shown;

        /// <summary>The selection by layer-set identity.</summary>
        internal ReadOnlyDictionary<string, bool> States { get; } = states;

        /// <summary>The version of this publication.</summary>
        internal int Version { get; } = version;
    }
}
