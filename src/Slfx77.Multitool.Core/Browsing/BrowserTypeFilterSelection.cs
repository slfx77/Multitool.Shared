using System.Collections.Frozen;

namespace Slfx77.Multitool.Core.Browsing;

/// <summary>Retains visibility decisions for the current asset types independently of export checks and preview focus.</summary>
/// <remarks>
///     Use on the presentation's owning thread. State is bounded by the current number of options; removed identities
///     are forgotten. Returned snapshots remain immutable after replacement. The controller owns no source, leases,
///     localization, controls or storage. Validation and enumeration failures preserve committed state. Observer
///     failures propagate after commitment, with reentrant mutations rejected throughout evaluation and notification.
/// </remarks>
public sealed class BrowserTypeFilterSelection
{
    private FrozenSet<string> _ids = FrozenSet<string>.Empty;

    /// <summary>Creates an empty visibility filter without enumerating assets or acquiring resources.</summary>
    public BrowserTypeFilterSelection()
    {
    }

    /// <summary>The immutable, adapter-ordered option snapshot; old snapshots remain unchanged.</summary>
    public IReadOnlyList<BrowserTypeFilterOption> Options { get; private set; } =
        Array.Empty<BrowserTypeFilterOption>();

    /// <summary>The immutable ordinal snapshot of selected type identities, restricted to current options.</summary>
    public IReadOnlySet<string> SelectedIds { get; private set; } = FrozenSet<string>.Empty;

    /// <summary>False for an empty filter or no selected types, true for all types, and null for a mixed selection.</summary>
    public bool? AllSelected => SelectedIds.Count == 0 ? false : SelectedIds.Count == Options.Count ? true : null;

    /// <summary>Whether input evaluation or change notification is underway on the owning thread.</summary>
    public bool IsUpdating { get; private set; }

    /// <summary>Reports committed option or selection changes; subscribers may read state but must not mutate it.</summary>
    public event EventHandler? Changed;

    /// <summary>Atomically replaces the available types, retaining existing decisions and selecting new identities.</summary>
    /// <remarks>
    ///     Removed identities are pruned rather than retained as history. Equal values in the same order do not notify;
    ///     label, count and ordering changes do. Uses expected O(N + S) time and O(N) temporary space for N new options
    ///     and S retained selected identities, excluding input enumeration and string hashing costs.
    /// </remarks>
    /// <param name="options">Finite sequence of immutable option descriptions in display order.</param>
    /// <param name="resetSelection">Whether to select every replacement option instead of retaining decisions.</param>
    /// <exception cref="ArgumentNullException">The sequence is null.</exception>
    /// <exception cref="ArgumentException">An option is null or two options share an ordinal identity.</exception>
    /// <exception cref="InvalidOperationException">Another mutation is evaluating or notifying.</exception>
    public void ReplaceOptions(IEnumerable<BrowserTypeFilterOption> options, bool resetSelection = false)
    {
        BeginUpdate();
        try
        {
            ArgumentNullException.ThrowIfNull(options);
            var replacement = new List<BrowserTypeFilterOption>();
            var ids = new HashSet<string>(StringComparer.Ordinal);
            var selected = new HashSet<string>(StringComparer.Ordinal);
            foreach (var option in options)
            {
                if (option is null)
                {
                    throw new ArgumentException("Browser type options cannot be null.", nameof(options));
                }

                if (!ids.Add(option.Id))
                {
                    throw new ArgumentException("Browser type identities must be unique.", nameof(options));
                }

                replacement.Add(option);
                if (resetSelection || !_ids.Contains(option.Id) || SelectedIds.Contains(option.Id))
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

    /// <summary>Changes one type's visibility without altering any other decision.</summary>
    /// <remarks>Uses expected O(S) time and temporary space to publish an immutable snapshot of S selected identities.</remarks>
    /// <param name="id">A current option's ordinal identity.</param>
    /// <param name="selected">Whether items of this type should pass the visibility filter.</param>
    /// <exception cref="ArgumentNullException">The identity is null.</exception>
    /// <exception cref="ArgumentException">The identity is blank or is not a current option.</exception>
    /// <exception cref="InvalidOperationException">Another mutation is evaluating or notifying.</exception>
    public void SetSelected(string id, bool selected)
    {
        BeginUpdate();
        try
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(id);
            if (!_ids.Contains(id))
            {
                throw new ArgumentException("Unknown browser type identity.", nameof(id));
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

    /// <summary>Selects or clears all current types, notifying once only when the decision changes.</summary>
    /// <remarks>Reuses existing immutable identity storage; comparison is O(N) in the number of options.</remarks>
    /// <param name="selected">Whether every current type is selected.</param>
    /// <exception cref="InvalidOperationException">Another mutation is evaluating or notifying.</exception>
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

    /// <summary>Queries a type's visibility without changing state; unknown nonblank identities return false.</summary>
    /// <param name="id">The ordinal identity to inspect.</param>
    /// <returns>Whether the current immutable selection contains the identity.</returns>
    /// <exception cref="ArgumentNullException">The identity is null.</exception>
    /// <exception cref="ArgumentException">The identity is empty or whitespace.</exception>
    public bool IsSelected(string id)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(id);
        return SelectedIds.Contains(id);
    }

    /// <summary>Commits fully evaluated snapshots before notifying observers, preserving no-op snapshot identities.</summary>
    /// <param name="options">Validated replacement options.</param>
    /// <param name="ids">The exact ordinal identities represented by the options.</param>
    /// <param name="selected">A subset of the validated identities.</param>
    private void Publish(IReadOnlyList<BrowserTypeFilterOption> options, FrozenSet<string> ids,
        FrozenSet<string> selected)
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

    /// <summary>Compares ordered option values without treating new description instances as a visible change.</summary>
    /// <param name="options">Validated candidate options.</param>
    /// <returns>Whether identity, label key and count match the committed snapshot in the same order.</returns>
    private bool SameOptions(IReadOnlyList<BrowserTypeFilterOption> options)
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
            if (!StringComparer.Ordinal.Equals(before.Id, after.Id) ||
                !StringComparer.Ordinal.Equals(before.LabelKey, after.LabelKey) || before.Count != after.Count)
            {
                return false;
            }
        }

        return true;
    }

    /// <summary>Rejects reentrant writes before validation, enumeration or state changes begin.</summary>
    /// <exception cref="InvalidOperationException">An update is already evaluating or notifying.</exception>
    private void BeginUpdate()
    {
        if (IsUpdating)
        {
            throw new InvalidOperationException("Browser type selection cannot be changed during an update.");
        }

        IsUpdating = true;
    }
}
