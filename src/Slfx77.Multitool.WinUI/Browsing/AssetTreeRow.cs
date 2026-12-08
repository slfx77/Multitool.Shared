// SPDX-License-Identifier: 0BSD

using System.ComponentModel;
using WinRT;

namespace Slfx77.Multitool.WinUI.Browsing;

/// <summary>
///     One row of an <see cref="AssetTreePane" />: the content of its <c>TreeViewNode</c>, carrying the application's node,
///     its label, whether its check is enabled, and the check state the source's check owner last committed.
/// </summary>
/// <remarks>
///     The pane creates a row the first time it lists a node and keeps it while the source stays bound, so a row hidden
///     by a filter and shown again keeps its expansion; a row whose node the source drops is released. Only the check
///     state changes; the pane updates it on the UI thread from the check owner's notifications.
/// </remarks>
[GeneratedWinRTExposedType]
public sealed class AssetTreeRow : INotifyPropertyChanged
{
    private static readonly PropertyChangedEventArgs IsCheckedChangedArgs = new(nameof(IsChecked));

    private bool? _isChecked;

    /// <summary>Creates the row for one listed node.</summary>
    /// <param name="binding">The binding that listed the node.</param>
    /// <param name="node">The application's node.</param>
    /// <param name="name">Its display name.</param>
    /// <param name="isCheckable">Whether its check is enabled.</param>
    /// <param name="isChecked">Its committed check state; null for mixed.</param>
    internal AssetTreeRow(AssetTreeBinding binding, object node, string name, bool isCheckable, bool? isChecked)
    {
        Binding = binding;
        Node = node;
        Name = name;
        IsCheckable = isCheckable;
        _isChecked = isChecked;
    }

    /// <summary>The application's node, as its source listed it.</summary>
    public object Node { get; }

    /// <summary>The row's label and its check's accessible name.</summary>
    public string Name { get; }

    /// <summary>Whether the row's check is enabled.</summary>
    public bool IsCheckable { get; }

    /// <summary>The check owner's last committed state for the node; null means mixed.</summary>
    public bool? IsChecked => _isChecked;

    /// <summary>Raised when <see cref="IsChecked" /> changes.</summary>
    public event PropertyChangedEventHandler? PropertyChanged;

    /// <summary>The binding that listed the node; a row of an earlier binding is stale.</summary>
    internal AssetTreeBinding Binding { get; }

    /// <summary>Copies a committed check state without propagating it; the check owner did that.</summary>
    /// <param name="value">The committed state.</param>
    internal void SetChecked(bool? value)
    {
        if (_isChecked == value)
        {
            return;
        }

        _isChecked = value;
        PropertyChanged?.Invoke(this, IsCheckedChangedArgs);
    }
}
