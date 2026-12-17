using System.Collections.Frozen;

namespace Slfx77.Multitool.Core.Presentation;

/// <summary>
///     Owns ordinal layer decisions and immutable option snapshots independently of scene interpretation or
///     presentation.
/// </summary>
/// <remarks>
///     Use on the presentation's owning thread. State retains only current options; removed identities are
///     forgotten. The controller owns no source, leases, navigation, localization, controls or storage. Input failures
///     preserve committed snapshots. Observer failures propagate after commitment. All mutation reentrancy, including
///     no-op mutations, is rejected throughout input evaluation and notification.
/// </remarks>
public sealed class LayerSelection
{
    private FrozenSet<string> _ids = FrozenSet<string>.Empty;

    /// <summary>Creates empty selection state without enumerating layers or acquiring source resources.</summary>
    public LayerSelection()
    {
    }

    /// <summary>Gets the immutable adapter-ordered option snapshot; previous snapshots remain unchanged.</summary>
    public IReadOnlyList<LayerSelectionOption> Options { get; private set; } = Array.Empty<LayerSelectionOption>();

    /// <summary>Gets the immutable ordinal set of currently selected identities, restricted to the current options.</summary>
    public IReadOnlySet<string> SelectedIds { get; private set; } = FrozenSet<string>.Empty;

    /// <summary>Gets the number of selected current options without scanning their presentation rows.</summary>
    public int SelectedCount => SelectedIds.Count;

    /// <summary>Gets whether a mutation is evaluating input or notifying observers on the owning thread.</summary>
    public bool IsUpdating { get; private set; }

    /// <summary>Reports committed option or selection changes; subscribers may read snapshots but must not mutate state.</summary>
    public event EventHandler? Changed;

    /// <summary>Atomically replaces layer descriptions using incoming defaults or explicitly retained current decisions.</summary>
    /// <param name="options">Finite sequence of immutable descriptions in adapter display order.</param>
    /// <param name="retainSelection">Whether existing IDs retain their decisions while new IDs use incoming defaults.</param>
    /// <exception cref="ArgumentNullException">The sequence is null.</exception>
    /// <exception cref="ArgumentException">An option is null or ordinal identities repeat.</exception>
    /// <exception cref="InvalidOperationException">Another mutation is evaluating or notifying.</exception>
    /// <remarks>
    ///     Removed identities are pruned. Ordered ID/default/text-reference changes notify; the controller never
    ///     resolves text to compare localized strings. Input enumeration and observers may throw their own exceptions.
    ///     Expected time is O(N), with O(N) temporary storage for N incoming options, excluding enumeration and ID hashing.
    /// </remarks>
    public void ReplaceOptions(IEnumerable<LayerSelectionOption> options, bool retainSelection = false)
    {
        BeginUpdate();
        try
        {
            ArgumentNullException.ThrowIfNull(options);
            var replacement = new List<LayerSelectionOption>();
            var ids = new HashSet<string>(StringComparer.Ordinal);
            var selected = new HashSet<string>(StringComparer.Ordinal);
            foreach (var option in options)
            {
                if (option is null)
                {
                    throw new ArgumentException("Layer options cannot be null.", nameof(options));
                }

                if (!ids.Add(option.Id))
                {
                    throw new ArgumentException("Layer identities must be unique.", nameof(options));
                }

                replacement.Add(option);
                var include = retainSelection && _ids.Contains(option.Id)
                    ? SelectedIds.Contains(option.Id)
                    : option.IsSelected;
                if (include)
                {
                    selected.Add(option.Id);
                }
            }

            Publish(replacement.AsReadOnly(), ids.ToFrozenSet(StringComparer.Ordinal),
                selected.ToFrozenSet(StringComparer.Ordinal));
        }
        finally
        {
            IsUpdating = false;
        }
    }

    /// <summary>Changes one current layer decision without modifying the source description or another identity.</summary>
    /// <param name="id">The current option's ordinal identity.</param>
    /// <param name="selected">The new current decision.</param>
    /// <exception cref="ArgumentNullException">The identity is null.</exception>
    /// <exception cref="ArgumentException">The identity is blank or absent from the current options.</exception>
    /// <exception cref="InvalidOperationException">Another mutation is evaluating or notifying.</exception>
    /// <remarks>A changed decision takes expected O(S) time and temporary space for S selected identities.</remarks>
    public void SetSelected(string id, bool selected)
    {
        BeginUpdate();
        try
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(id);
            if (!_ids.Contains(id))
            {
                throw new ArgumentException("Unknown layer identity.", nameof(id));
            }

            if (SelectedIds.Contains(id) == selected)
            {
                return;
            }

            var replacement = new HashSet<string>(SelectedIds, StringComparer.Ordinal);
            if (selected)
            {
                replacement.Add(id);
            }
            else
            {
                replacement.Remove(id);
            }

            Publish(Options, _ids, replacement.ToFrozenSet(StringComparer.Ordinal));
        }
        finally
        {
            IsUpdating = false;
        }
    }

    /// <summary>Selects or clears all current layers with one notification only when a decision changes.</summary>
    /// <param name="selected">Whether all current options should be included.</param>
    /// <exception cref="InvalidOperationException">Another mutation is evaluating or notifying.</exception>
    /// <remarks>Reuses immutable ID storage; comparison takes O(N) time for N options.</remarks>
    public void SelectAll(bool selected)
    {
        BeginUpdate();
        try
        {
            Publish(Options, _ids, selected ? _ids : FrozenSet<string>.Empty);
        }
        finally
        {
            IsUpdating = false;
        }
    }

    /// <summary>Reads the current decision without mutation; unknown nonblank identities return false.</summary>
    /// <param name="id">The exact ordinal identity to query.</param>
    /// <returns>Whether that identity is currently selected.</returns>
    /// <exception cref="ArgumentNullException">The identity is null.</exception>
    /// <exception cref="ArgumentException">The identity is empty or whitespace.</exception>
    public bool IsSelected(string id)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(id);
        return SelectedIds.Contains(id);
    }

    /// <summary>
    ///     Publishes complete immutable snapshots before notification while retaining snapshot identities for no-op
    ///     mutations.
    /// </summary>
    /// <param name="options">Validated adapter-ordered descriptions.</param>
    /// <param name="ids">Exact ordinal option identities.</param>
    /// <param name="selected">The immutable selected subset.</param>
    private void Publish(IReadOnlyList<LayerSelectionOption> options, FrozenSet<string> ids, FrozenSet<string> selected)
    {
        if (SameOptions(options) && SelectedIds.SetEquals(selected))
        {
            return;
        }

        Options = options;
        _ids = ids;
        SelectedIds = selected;
        Changed?.Invoke(this, EventArgs.Empty);
    }

    /// <summary>Compares immutable descriptions without language resolution or interpreting source-owned defaults.</summary>
    /// <param name="options">The validated candidate descriptions.</param>
    /// <returns>Whether IDs, defaults and text expressions match the current snapshot in the same order.</returns>
    private bool SameOptions(IReadOnlyList<LayerSelectionOption> options)
    {
        if (ReferenceEquals(Options, options))
        {
            return true;
        }

        if (Options.Count != options.Count)
        {
            return false;
        }

        for (var index = 0; index < options.Count; index++)
        {
            var before = Options[index];
            var after = options[index];
            if (!StringComparer.Ordinal.Equals(before.Id, after.Id) || before.IsSelected != after.IsSelected ||
                !ReferenceEquals(before.Label, after.Label) ||
                !ReferenceEquals(before.Description, after.Description))
            {
                return false;
            }
        }

        return true;
    }

    /// <summary>Rejects reentrant writes before they can validate arguments, enumerate input or alter committed state.</summary>
    /// <exception cref="InvalidOperationException">Another update is already evaluating or notifying.</exception>
    private void BeginUpdate()
    {
        if (IsUpdating)
        {
            throw new InvalidOperationException("Layer selection cannot be changed during an update.");
        }

        IsUpdating = true;
    }
}
