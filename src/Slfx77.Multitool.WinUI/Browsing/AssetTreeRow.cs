// SPDX-License-Identifier: 0BSD

using System.ComponentModel;
using Microsoft.UI.Xaml;
using WinRT;

namespace Slfx77.Multitool.WinUI.Browsing;

/// <summary>
///     One row of an <see cref="AssetTreePane" />: the content of its <c>TreeViewNode</c>, carrying the application's node,
///     its label, whether its check is enabled, and the check state the source's check owner last committed.
/// </summary>
/// <remarks>
///     The pane creates a row the first time it lists a node and keeps it while the source stays bound, so a row hidden
///     by a filter and shown again keeps its expansion; a row whose node the source drops is released. The pane updates
///     details on refresh and check state on the UI thread from the check owner's notifications.
/// </remarks>
[GeneratedWinRTExposedType]
public sealed class AssetTreeRow : INotifyPropertyChanged
{
    private static readonly PropertyChangedEventArgs AccessibleNameChangedArgs = new(nameof(AccessibleName));
    private static readonly PropertyChangedEventArgs DetailTextChangedArgs = new(nameof(DetailText));
    private static readonly PropertyChangedEventArgs IsCheckedChangedArgs = new(nameof(IsChecked));

    private bool? _isChecked;

    /// <summary>Creates the row for one listed node.</summary>
    /// <param name="binding">The binding that listed the node.</param>
    /// <param name="node">The application's node.</param>
    /// <param name="name">Its display name.</param>
    /// <param name="isCheckable">Whether its check is enabled.</param>
    /// <param name="isChecked">Its committed check state; null for mixed.</param>
    /// <param name="glyph">Its icon before the name, or null.</param>
    internal AssetTreeRow(AssetTreeBinding binding, object node, string name, bool isCheckable, bool? isChecked, string? glyph)
    {
        Glyph = glyph ?? string.Empty;
        Binding = binding;
        Node = node;
        Name = name;
        AccessibleName = name;
        IsCheckable = isCheckable;
        _isChecked = isChecked;
        RefreshDetails();
    }

    /// <summary>The application's node, as its source listed it.</summary>
    public object Node { get; }

    /// <summary>The icon before the name; empty without one.</summary>
    public string Glyph { get; }

    /// <summary>Whether the row shows an icon.</summary>
    public Visibility GlyphVisibility => Glyph.Length == 0 ? Visibility.Collapsed : Visibility.Visible;

    /// <summary>The row's label and its check's accessible name.</summary>
    public string Name { get; }

    /// <summary>The row's name, followed by any visible and spoken details.</summary>
    public string AccessibleName { get; private set; }

    /// <summary>The row's secondary text, with a space before it when present.</summary>
    public string DetailText { get; private set; } = string.Empty;

    /// <summary>Whether the row's check is enabled.</summary>
    public bool IsCheckable { get; }

    /// <summary>The check owner's last committed state for the node; null means mixed.</summary>
    public bool? IsChecked => _isChecked;

    /// <summary>Raised when the row's details or check state change.</summary>
    public event PropertyChangedEventHandler? PropertyChanged;

    /// <summary>The binding that listed the node; a row of an earlier binding is stale.</summary>
    internal AssetTreeBinding Binding { get; }

    /// <summary>The check box shows only in a tree whose source has checks.</summary>
    public Visibility CheckVisibility => Binding.HasChecks ? Visibility.Visible : Visibility.Collapsed;

    /// <summary>Reads the source's current descriptions while keeping the original row name.</summary>
    internal void RefreshDetails()
    {
        var (detail, spokenDetail) = Binding.Details(Node);
        var accessibleName = Name;
        var detailText = string.Empty;
        if (!string.IsNullOrWhiteSpace(detail))
        {
            accessibleName = $"{accessibleName}, {detail}";
            detailText = $"  {detail}";
        }

        if (!string.IsNullOrWhiteSpace(spokenDetail))
        {
            accessibleName = $"{accessibleName}, {spokenDetail}";
        }

        var detailChanged = DetailText != detailText;
        var nameChanged = AccessibleName != accessibleName;
        DetailText = detailText;
        AccessibleName = accessibleName;
        if (detailChanged)
        {
            PropertyChanged?.Invoke(this, DetailTextChangedArgs);
        }

        if (nameChanged)
        {
            PropertyChanged?.Invoke(this, AccessibleNameChangedArgs);
        }
    }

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
