// SPDX-License-Identifier: 0BSD

using Slfx77.Multitool.Core.Assets;
using Slfx77.Multitool.Core.Browsing;

namespace Slfx77.Multitool.Core.Tables;

/// <summary>
///     The check boxes of one table, over the Shared <see cref="AssetCheckSelection{TNode}" />: in a tree, checking a
///     row checks every known row below it and a parent shows mixed while its children differ; in a list each row is
///     checked on its own. Checks are independent of selection, preview and filtering: hidden rows keep their checks.
/// </summary>
/// <typeparam name="TRow">The application's row object, compared by reference.</typeparam>
/// <remarks>
///     Use on the presentation thread. The checks cover the rows the table knows; when that changes (children load,
///     or a refresh forgets and reloads children) they attach again over the known rows and every checked row stays
///     checked. A checked row that a refresh made unknown is remembered and is checked again when it returns, unless a
///     command on one of its former ancestors, or Select all or Select none, decided its check meanwhile. A newly loaded
///     row under a checked parent in a tree is checked too. Every call is made against the source opening the checks
///     were attached for; once that opening is retired, calls throw <see cref="InvalidOperationException" />.
/// </remarks>
public sealed class TableChecks<TRow> where TRow : class
{
    private readonly Func<TRow, IReadOnlyList<TRow>> _children;
    private readonly Func<TRow, AssetReference?> _exportIdentity;
    private readonly Dictionary<TRow, TRow[]> _remembered = new(ReferenceEqualityComparer.Instance);
    private readonly Func<IReadOnlyList<TRow>> _roots;
    private readonly Func<TRow, bool> _unloaded;
    private readonly Func<long> _version;
    private List<TRow> _attached = [];
    private long _attachedVersion;
    private Dictionary<TRow, TRow?> _parents = new(ReferenceEqualityComparer.Instance);
    private AssetCheckSelection<TRow>? _selection;

    /// <summary>Creates the checks of one table; they attach over its known rows on first use.</summary>
    /// <param name="mode">Whether parents cover their children.</param>
    /// <param name="snapshot">The source opening the rows belong to.</param>
    /// <param name="exportIdentity">A row's export identity, or null for a row nothing is exported for.</param>
    /// <param name="roots">The known roots in source order.</param>
    /// <param name="children">A row's loaded children in source order.</param>
    /// <param name="version">The known rows' version, which changes whenever they change.</param>
    /// <param name="unloaded">Whether a row may have children that the table has not loaded.</param>
    internal TableChecks(TableCheckMode mode, BrowserSnapshot snapshot, Func<TRow, AssetReference?> exportIdentity,
        Func<IReadOnlyList<TRow>> roots, Func<TRow, IReadOnlyList<TRow>> children, Func<long> version,
        Func<TRow, bool> unloaded)
    {
        Mode = mode;
        Snapshot = snapshot;
        _exportIdentity = exportIdentity;
        _roots = roots;
        _children = children;
        _version = version;
        _unloaded = unloaded;
    }

    /// <summary>Whether parents cover their children (<see cref="TableCheckMode.Tree" />) or rows are checked on their own.</summary>
    public TableCheckMode Mode { get; }

    /// <summary>The source opening the checked rows belong to.</summary>
    public BrowserSnapshot Snapshot { get; }

    /// <summary>The number of checked known rows that have an export identity.</summary>
    public int SelectedCount => Current().SelectedCount;

    /// <summary>Whether the source opening has been retired, after which the checks cannot be used.</summary>
    internal bool IsRetired => Snapshot.CancellationToken.IsCancellationRequested;

    /// <summary>Raised after checks changed, including when newly loaded rows took their parent's check.</summary>
    public event EventHandler? Changed;

    /// <summary>Whether a row is one the checks cover: a row the table knows.</summary>
    /// <param name="row">Any row object.</param>
    /// <returns>Whether the row has a check.</returns>
    /// <exception cref="ArgumentNullException">The row is null.</exception>
    public bool Contains(TRow row)
    {
        ArgumentNullException.ThrowIfNull(row);
        return Current().ContainsNode(row);
    }

    /// <summary>A row's check: true, false, or null for a parent whose children differ.</summary>
    /// <param name="row">A row the table knows.</param>
    /// <returns>The check state.</returns>
    /// <exception cref="ArgumentNullException">The row is null.</exception>
    /// <exception cref="ArgumentException">The table does not know the row.</exception>
    public bool? GetState(TRow row)
    {
        ArgumentNullException.ThrowIfNull(row);
        return Current().GetState(row);
    }

    /// <summary>
    ///     Checks or clears a row, and in a tree every known row below it. Null, the third step of a three-state check
    ///     box, clears, as BMT's asset tree does.
    /// </summary>
    /// <param name="row">A row the table knows.</param>
    /// <param name="isChecked">The new check.</param>
    /// <exception cref="ArgumentNullException">The row is null.</exception>
    /// <exception cref="ArgumentException">The table does not know the row.</exception>
    public void SetChecked(TRow row, bool? isChecked)
    {
        ArgumentNullException.ThrowIfNull(row);
        SetChecked(new[] { row }, isChecked ?? false);
    }

    /// <summary>Checks or clears several rows in one change, such as the rows a filter shows.</summary>
    /// <param name="rows">Rows the table knows.</param>
    /// <param name="isChecked">The new check.</param>
    /// <exception cref="ArgumentNullException">The sequence or a row is null.</exception>
    /// <exception cref="ArgumentException">The table does not know a row; nothing changes.</exception>
    public void SetChecked(IEnumerable<TRow> rows, bool isChecked)
    {
        ArgumentNullException.ThrowIfNull(rows);
        var targets = rows.ToArray();
        Current().Apply(Snapshot, targets.Select(row => new AssetCheckChange<TRow>(row, isChecked)).ToArray());
        if (Mode == TableCheckMode.Tree)
        {
            ForgetRememberedBelow(targets);
        }
    }

    /// <summary>
    ///     Checks every row of the source, shown or hidden, as BMT's Select all does while no search or filter narrows
    ///     its list; while one does, a table's Select all checks only the shown rows, through
    ///     <see cref="SetChecked(IEnumerable{TRow}, bool)" />.
    /// </summary>
    public void SelectAll()
    {
        var selection = Current();
        IEnumerable<TRow> rows = Mode == TableCheckMode.Tree ? _roots() : _attached;
        selection.Apply(Snapshot, rows.Select(row => new AssetCheckChange<TRow>(row, true)).ToArray());
        if (Mode == TableCheckMode.Tree)
        {
            _remembered.Clear();
        }
    }

    /// <summary>Clears every check, shown, hidden or remembered.</summary>
    public void SelectNone()
    {
        Current().Clear(Snapshot);
        _remembered.Clear();
    }

    /// <summary>
    ///     The export identities of the checked known rows in source order; later changes do not alter the result. Rows
    ///     below a checked row whose children have not loaded are not known yet; see
    ///     <see cref="CaptureCheckedUnloadedRows" />.
    /// </summary>
    /// <returns>An immutable identity list.</returns>
    public IReadOnlyList<AssetReference> CaptureSelected()
    {
        return Current().CaptureSelected(Snapshot);
    }

    /// <summary>The checked known rows in source order, parents first; later changes do not alter the result.</summary>
    /// <returns>A new list of the rows whose check is true.</returns>
    public IReadOnlyList<TRow> CaptureCheckedRows()
    {
        var selection = Current();
        return _attached.Where(row => selection.GetState(row) == true).ToArray();
    }

    /// <summary>
    ///     The checked rows whose children the table has not loaded although the rows adapter says they may have some,
    ///     such as a checked folder nobody expanded, in source order. In a tree each one stands for its whole subtree,
    ///     which an export reads through the rows adapter, as BMT's Extract selected covers every file below a checked
    ///     folder; <see cref="CaptureSelected" /> holds only the rows the table knows.
    /// </summary>
    /// <returns>A new list of checked rows with unloaded children.</returns>
    public IReadOnlyList<TRow> CaptureCheckedUnloadedRows()
    {
        var selection = Current();
        return _attached.Where(row => selection.GetState(row) == true && _unloaded(row)).ToArray();
    }

    /// <summary>
    ///     Attaches the checks over the rows the table knows now, when they changed, keeping every checked row
    ///     checked. Raises <see cref="Changed" /> when that changes the number of checked export identities.
    /// </summary>
    /// <returns>The current selection.</returns>
    /// <exception cref="ArgumentException">Two rows have the same export identity, or an identity is foreign.</exception>
    /// <exception cref="InvalidOperationException">The source opening has been retired.</exception>
    internal AssetCheckSelection<TRow> Current()
    {
        var version = _version();
        if (_selection is { } current && version == _attachedVersion)
        {
            return current;
        }

        var parents = new Dictionary<TRow, TRow?>(ReferenceEqualityComparer.Instance);
        var attached = Preorder(parents);
        var next = Mode == TableCheckMode.Tree
            ? new AssetCheckSelection<TRow>(Snapshot, _roots(), _children, _exportIdentity)
            : new AssetCheckSelection<TRow>(Snapshot, attached, static _ => Array.Empty<TRow>(), _exportIdentity);
        var carried = new List<AssetCheckChange<TRow>>();
        var previousCount = 0;
        if (_selection is { } previous)
        {
            previousCount = previous.SelectedCount;
            foreach (var row in _attached.Where(candidate => previous.GetState(candidate) == true))
            {
                if (next.ContainsNode(row))
                {
                    carried.Add(new AssetCheckChange<TRow>(row, true));
                }
                else
                {
                    _remembered[row] = AncestorsOf(row, _parents);
                }
            }

            previous.Changed -= Selection_Changed;
        }

        foreach (var row in _remembered.Keys.Where(next.ContainsNode).ToArray())
        {
            carried.Add(new AssetCheckChange<TRow>(row, true));
            _remembered.Remove(row);
        }

        if (carried.Count != 0)
        {
            next.Apply(Snapshot, carried);
        }

        next.Changed += Selection_Changed;
        _selection = next;
        _attached = attached;
        _parents = parents;
        _attachedVersion = version;
        if (next.SelectedCount != previousCount)
        {
            Changed?.Invoke(this, EventArgs.Empty);
        }

        return next;
    }

    /// <summary>A row's ancestors in a topology, nearest first.</summary>
    /// <param name="row">A row of the topology.</param>
    /// <param name="parents">The topology's parent of each row.</param>
    private static TRow[] AncestorsOf(TRow row, Dictionary<TRow, TRow?> parents)
    {
        var ancestors = new List<TRow>();
        for (var parent = parents.GetValueOrDefault(row); parent is not null; parent = parents.GetValueOrDefault(parent))
        {
            ancestors.Add(parent);
        }

        return ancestors.ToArray();
    }

    /// <summary>Forgets remembered rows whose former ancestor a command has just decided.</summary>
    /// <param name="rows">The rows the command set.</param>
    private void ForgetRememberedBelow(TRow[] rows)
    {
        if (_remembered.Count == 0)
        {
            return;
        }

        var decided = new HashSet<TRow>(rows, ReferenceEqualityComparer.Instance);
        foreach (var (row, ancestors) in _remembered.ToArray())
        {
            if (ancestors.Any(decided.Contains))
            {
                _remembered.Remove(row);
            }
        }
    }

    /// <summary>The known rows in source preorder, recording each row's parent.</summary>
    /// <param name="parents">Receives each known row's parent.</param>
    private List<TRow> Preorder(Dictionary<TRow, TRow?> parents)
    {
        var ordered = new List<TRow>();
        var pending = new Stack<(TRow Row, TRow? Parent)>();
        var roots = _roots();
        for (var index = roots.Count - 1; index >= 0; index--)
        {
            pending.Push((roots[index], null));
        }

        while (pending.TryPop(out var next))
        {
            ordered.Add(next.Row);
            parents[next.Row] = next.Parent;
            var children = _children(next.Row);
            for (var index = children.Count - 1; index >= 0; index--)
            {
                pending.Push((children[index], next.Row));
            }
        }

        return ordered;
    }

    /// <summary>Forwards a committed change of the attached selection.</summary>
    /// <param name="sender">The selection.</param>
    /// <param name="args">The final changes.</param>
    private void Selection_Changed(object? sender, AssetChecksChangedEventArgs<TRow> args)
    {
        Changed?.Invoke(this, EventArgs.Empty);
    }
}
