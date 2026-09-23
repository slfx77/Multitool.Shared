using System.ComponentModel;
using System.Runtime.CompilerServices;
using Microsoft.UI.Xaml;
using Slfx77.Multitool.WinUI.Images;

namespace Slfx77.Multitool.WinUI.Browsing;

/// <summary>Supplies a native gallery header and a borrowed, observable projection of its existing leaf tiles.</summary>
/// <remarks>
/// The application owns expansion, loading, filtering and source lifetime on the UI thread. Object references
/// identify groups and leaves; labels are not keys. The partial declaration supports generated WinRT exposure.
/// </remarks>
[WinRT.GeneratedWinRTExposedType]
public sealed partial class ThumbnailGroup : INotifyPropertyChanged
{
    private string _displayName = string.Empty;
    private string _summary = string.Empty;
    private string _metadata = string.Empty;
    private bool _isExpanded;
    private bool _canExpand = true;
    private bool _canCheck;
    private bool? _isChecked = false;

    /// <summary>Borrows the exact leaf projection without wrapping, enumerating or copying its items.</summary>
    /// <param name="items">A repeatable collection, optionally observable, retaining its own tile identities.</param>
    /// <exception cref="ArgumentNullException">The leaf projection is null.</exception>
    public ThumbnailGroup(IEnumerable<ThumbnailTile> items)
    {
        ArgumentNullException.ThrowIfNull(items);
        Items = items;
    }

    /// <summary>The exact collection exposed to native grouping, including its original change notifications.</summary>
    public IEnumerable<ThumbnailTile> Items { get; }

    /// <summary>The current localized header label or source-provided name.</summary>
    public string DisplayName
    {
        get => _displayName;
        set => SetText(ref _displayName, value);
    }

    /// <summary>The current localized secondary header text, such as entry count or recovery status.</summary>
    public string Summary
    {
        get => _summary;
        set => SetText(ref _summary, value);
    }

    /// <summary>Complete localized metadata for the header tooltip and accessibility help.</summary>
    public string Metadata
    {
        get => _metadata;
        set => SetText(ref _metadata, value);
    }

    /// <summary>The application's expansion intent; setting it does not load or mutate the leaf projection.</summary>
    public bool IsExpanded
    {
        get => _isExpanded;
        set
        {
            if (_isExpanded == value) return;
            _isExpanded = value;
            OnPropertyChanged();
            OnPropertyChanged(nameof(ExpansionGlyph));
        }
    }

    /// <summary>Whether the header accepts an expansion request.</summary>
    public bool CanExpand
    {
        get => _canExpand;
        set
        {
            if (_canExpand == value) return;
            _canExpand = value;
            OnPropertyChanged();
            OnPropertyChanged(nameof(ExpansionVisibility));
        }
    }

    /// <summary>Whether the application exposes group export selection independently of expansion and preview focus.</summary>
    /// <remarks>Existing groups hide the check control unless their adapter explicitly opts in.</remarks>
    public bool CanCheck
    {
        get => _canCheck;
        set
        {
            if (_canCheck == value) return;
            _canCheck = value;
            OnPropertyChanged();
            OnPropertyChanged(nameof(CheckVisibility));
        }
    }

    /// <summary>The application's aggregate export selection: checked, unchecked or mixed when null.</summary>
    /// <remarks>
    /// Changing this value only notifies the adapter; it does not enumerate, select or mutate leaves.
    /// The application forwards changes to its operation owner and refreshes this aggregate after leaf changes.
    /// </remarks>
    public bool? IsChecked
    {
        get => _isChecked;
        set
        {
            if (_isChecked == value) return;
            _isChecked = value;
            OnPropertyChanged();
        }
    }

    /// <summary>Hides the optional native check control without reserving space for groups that do not support it.</summary>
    public Visibility CheckVisibility => CanCheck ? Visibility.Visible : Visibility.Collapsed;

    /// <summary>The native chevron representing the application's current expansion intent.</summary>
    public string ExpansionGlyph => IsExpanded ? "\uE70D" : "\uE76C";

    /// <summary>Hides an unavailable expansion affordance while keeping the native header focusable for metadata.</summary>
    public Visibility ExpansionVisibility => CanExpand ? Visibility.Visible : Visibility.Collapsed;

    /// <summary>Refreshes the retained header without replacing its group or leaf identities.</summary>
    public event PropertyChangedEventHandler? PropertyChanged;

    /// <summary>Validates and publishes one changed display value on the caller's UI thread.</summary>
    /// <param name="field">The retained display value.</param>
    /// <param name="value">The replacement non-null display text.</param>
    /// <param name="property">The public property whose bindings must refresh.</param>
    private void SetText(ref string field, string value, [CallerMemberName] string? property = null)
    {
        ArgumentNullException.ThrowIfNull(value);
        if (string.Equals(field, value, StringComparison.Ordinal)) return;
        field = value;
        OnPropertyChanged(property);
    }

    /// <summary>Notifies display subscribers; subscriber failures propagate after the value changes.</summary>
    /// <param name="property">The property whose current value changed.</param>
    private void OnPropertyChanged([CallerMemberName] string? property = null) =>
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(property));
}
