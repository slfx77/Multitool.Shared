// SPDX-License-Identifier: 0BSD

using System.ComponentModel;

namespace Slfx77.Multitool.Core.Tables;

/// <summary>
///     One shown row of a <see cref="TableProjection{TRow}" />: the application's row with its depth, expander, check
///     and status as the projection last published them. The projection keeps one of these per row object, so a row keeps
///     its identity across sorting, filtering and expansion.
/// </summary>
/// <typeparam name="TRow">The application's row object.</typeparam>
/// <remarks>Read and observe on the presentation thread; the projection changes these values only there.</remarks>
public sealed class TableRow<TRow> : INotifyPropertyChanged where TRow : class
{
    private bool _canCheck;
    private bool _canExpand;
    private string? _checkBlockedReason;
    private bool? _checkState = false;
    private int _depth;
    private bool _isExpanded;
    private bool _isLoading;
    private TableStatus? _status;

    /// <summary>Wraps one row object; only the projection creates rows.</summary>
    /// <param name="item">The application's row.</param>
    internal TableRow(TRow item)
    {
        Item = item;
    }

    /// <summary>The application's row.</summary>
    public TRow Item { get; }

    /// <summary>The number of ancestors: 0 for a root.</summary>
    public int Depth => _depth;

    /// <summary>Whether the row shows an expander: it can have children and has not loaded an empty list.</summary>
    public bool CanExpand => _canExpand;

    /// <summary>Whether the row is expanded; its children show once they have loaded.</summary>
    public bool IsExpanded => _isExpanded;

    /// <summary>Whether the row's children are loading.</summary>
    public bool IsLoading => _isLoading;

    /// <summary>Whether the row's check box can be changed.</summary>
    public bool CanCheck => _canCheck;

    /// <summary>The check: true, false, or null for a parent whose children differ.</summary>
    public bool? CheckState => _checkState;

    /// <summary>Why the check is disabled, for its tooltip, or null.</summary>
    public string? CheckBlockedReason => _checkBlockedReason;

    /// <summary>The row's status for the status column, or null.</summary>
    public TableStatus? Status => _status;

    /// <summary>Raised on the presentation thread when a published value changes.</summary>
    public event PropertyChangedEventHandler? PropertyChanged;

    /// <summary>Publishes the row's place in the tree.</summary>
    /// <param name="depth">The number of ancestors.</param>
    /// <param name="canExpand">Whether the row shows an expander.</param>
    /// <param name="isExpanded">Whether the row is expanded.</param>
    /// <param name="isLoading">Whether its children are loading.</param>
    internal void UpdateShape(int depth, bool canExpand, bool isExpanded, bool isLoading)
    {
        Set(ref _depth, depth, nameof(Depth));
        Set(ref _canExpand, canExpand, nameof(CanExpand));
        Set(ref _isExpanded, isExpanded, nameof(IsExpanded));
        Set(ref _isLoading, isLoading, nameof(IsLoading));
    }

    /// <summary>Publishes the row's check.</summary>
    /// <param name="canCheck">Whether the check can be changed.</param>
    /// <param name="state">The check state.</param>
    /// <param name="blockedReason">Why the check is disabled, or null.</param>
    internal void UpdateCheck(bool canCheck, bool? state, string? blockedReason)
    {
        Set(ref _canCheck, canCheck, nameof(CanCheck));
        Set(ref _checkState, state, nameof(CheckState));
        Set(ref _checkBlockedReason, blockedReason, nameof(CheckBlockedReason));
    }

    /// <summary>Publishes the row's status.</summary>
    /// <param name="status">The status, or null.</param>
    internal void UpdateStatus(TableStatus? status)
    {
        Set(ref _status, status, nameof(Status));
    }

    /// <summary>Stores a value and raises <see cref="PropertyChanged" /> only when it changed.</summary>
    /// <typeparam name="TValue">The value's type.</typeparam>
    /// <param name="field">The backing field.</param>
    /// <param name="value">The new value.</param>
    /// <param name="propertyName">The public property's name.</param>
    private void Set<TValue>(ref TValue field, TValue value, string propertyName)
    {
        if (EqualityComparer<TValue>.Default.Equals(field, value))
        {
            return;
        }

        field = value;
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
    }
}
