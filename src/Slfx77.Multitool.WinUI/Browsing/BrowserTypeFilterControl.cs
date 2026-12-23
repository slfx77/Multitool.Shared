using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Slfx77.Multitool.Core.Browsing;
using Slfx77.Multitool.Core.Localization;
using Slfx77.Multitool.WinUI.Localization;
using WinRT;

namespace Slfx77.Multitool.WinUI.Browsing;

/// <summary>Displays adapter-provided asset types as native visibility checkboxes in a browser's Filters slot.</summary>
/// <remarks>
///     Use on the owning UI thread. The caller retains the selection and localization services.
///     This control owns no source, export checks, preview, filtering predicate or persistent settings.
/// </remarks>
[GeneratedWinRTExposedType]
public sealed partial class BrowserTypeFilterControl : UserControl, IDisposable
{
    private readonly CheckBox _folders = new() { Visibility = Visibility.Collapsed, IsChecked = true };
    private readonly CheckBox _all = new();
    private readonly TextBlock _empty = new() { TextWrapping = TextWrapping.Wrap };
    private readonly StackPanel _options = new() { Spacing = 2 };
    private readonly Dictionary<string, CheckBox> _rows = new(StringComparer.Ordinal);
    private readonly TextBlock _title = new();
    private string? _automationId;
    private bool _disposed;
    private LocalizationController? _localization;
    private BrowserTypeFilterSelection? _selection;
    private bool _updating;

    /// <summary>Creates a bounded native checkbox panel without enumerating a source or acquiring resources.</summary>
    public BrowserTypeFilterControl()
    {
        var panel = new StackPanel { Spacing = 4, MinWidth = 220, MaxWidth = 400 };
        panel.Children.Add(_title);
        panel.Children.Add(_folders);
        panel.Children.Add(_all);
        _folders.Checked += OnFoldersChanged;
        _folders.Unchecked += OnFoldersChanged;
        panel.Children.Add(_empty);
        panel.Children.Add(new ScrollViewer
        {
            Content = _options,
            MaxHeight = 320,
            Padding = new Thickness(4),
            HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled,
            VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
            HorizontalScrollMode = ScrollMode.Disabled
        });
        Content = panel;
        _all.Checked += OnAllChanged;
        _all.Unchecked += OnAllChanged;
        IsEnabled = false;
    }

    /// <summary>Offer navigation rows independently of the available file kinds.</summary>
    public bool ShowFolderOption
    {
        get => _folders.Visibility == Visibility.Visible;
        set => _folders.Visibility = value ? Visibility.Visible : Visibility.Collapsed;
    }

    /// <summary>Show folder rows by default. Hiding them leaves the tree, recursion and file types unchanged.</summary>
    public bool IncludeFolders => _folders.IsChecked == true;

    /// <summary>Raised when the user toggles folder visibility.</summary>
    public event EventHandler? FoldersChanged;

    private void OnFoldersChanged(object sender, RoutedEventArgs args) => FoldersChanged?.Invoke(this, EventArgs.Empty);

    /// <summary>Detaches presentation events and bindings; borrowed services and decisions remain usable.</summary>
    /// <exception cref="InvalidOperationException">Called off the owning UI thread.</exception>
    public void Dispose()
    {
        VerifyThread();
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        if (_selection is not null)
        {
            _selection.Changed -= OnSelectionChanged;
        }

        _folders.Checked -= OnFoldersChanged;
        _folders.Unchecked -= OnFoldersChanged;
        FoldersChanged = null;
        Unbind(_folders, ContentControl.ContentProperty);
        _all.Checked -= OnAllChanged;
        _all.Unchecked -= OnAllChanged;
        foreach (var row in _rows.Values)
        {
            RetireRow(row);
        }

        _rows.Clear();
        Unbind(_title, TextBlock.TextProperty);
        Unbind(_all, ContentControl.ContentProperty);
        Unbind(_all, AutomationProperties.NameProperty);
        Unbind(_empty, TextBlock.TextProperty);
        _selection = null;
        _localization = null;
        IsEnabled = false;
    }

    /// <summary>Connects the existing visibility decisions and live captions, including before a flyout first opens.</summary>
    /// <param name="selection">Borrowed state containing only types present in the current source.</param>
    /// <param name="localization">The owning window's retained localization controller.</param>
    /// <param name="automationId">Stable prefix; rows append .Type. and their ordinal identities, distinct from .All.</param>
    /// <exception cref="ArgumentNullException">A required service is null.</exception>
    /// <exception cref="ArgumentException">The automation identifier is blank.</exception>
    /// <exception cref="InvalidOperationException">Called off the UI thread or with different initialized bindings.</exception>
    /// <exception cref="ObjectDisposedException">This control has retired.</exception>
    public void Initialize(BrowserTypeFilterSelection selection, LocalizationController localization,
        string automationId)
    {
        VerifyThread();
        ObjectDisposedException.ThrowIf(_disposed, this);
        ArgumentNullException.ThrowIfNull(selection);
        ArgumentNullException.ThrowIfNull(localization);
        ArgumentException.ThrowIfNullOrWhiteSpace(automationId);
        if (_selection is not null)
        {
            if (ReferenceEquals(_selection, selection) && ReferenceEquals(_localization, localization)
                                                       && string.Equals(_automationId, automationId,
                                                           StringComparison.Ordinal))
            {
                return;
            }

            throw new InvalidOperationException("The asset-type filter already has different bindings.");
        }

        _selection = selection;
        _localization = localization;
        _automationId = automationId;
        AutomationProperties.SetAutomationId(this, automationId);
        AutomationProperties.SetAutomationId(_folders, automationId + ".Folders");
        BindShared(_folders, ContentControl.ContentProperty, "Browser.AssetType.Folder");
        AutomationProperties.SetAutomationId(_all, automationId + ".All");
        BindShared(_title, TextBlock.TextProperty, "Browser.AssetTypes.Title");
        BindShared(_all, ContentControl.ContentProperty, "Browser.AssetTypes.All");
        BindShared(_all, AutomationProperties.NameProperty, "Browser.AssetTypes.All");
        BindShared(_empty, TextBlock.TextProperty, "Browser.AssetTypes.Empty");
        selection.Changed += OnSelectionChanged;
        Refresh();
        IsEnabled = true;
    }

    /// <summary>Mirrors a committed snapshot without writing back to the selection during its notification.</summary>
    /// <param name="sender">The borrowed selection controller.</param>
    /// <param name="args">The committed-state notification.</param>
    private void OnSelectionChanged(object? sender, EventArgs args)
    {
        if (!_disposed)
        {
            Refresh();
        }
    }

    /// <summary>Reuses surviving rows and display bindings, retaining native focus during counts or checkbox changes.</summary>
    private void Refresh()
    {
        VerifyThread();
        var selection = _selection!;
        _updating = true;
        try
        {
            var retained = selection.Options.Select(option => option.Id).ToHashSet(StringComparer.Ordinal);
            foreach (var id in _rows.Keys.Where(id => !retained.Contains(id)).ToArray())
            {
                var row = _rows[id];
                RetireRow(row);
                _options.Children.Remove(row);
                _rows.Remove(id);
            }

            for (var index = 0; index < selection.Options.Count; index++)
            {
                var option = selection.Options[index];
                if (!_rows.TryGetValue(option.Id, out var row))
                {
                    row = new CheckBox { Content = new TextBlock { TextWrapping = TextWrapping.Wrap, MaxWidth = 340 } };
                    AutomationProperties.SetAutomationId(row, _automationId + ".Type." + option.Id);
                    row.Checked += OnTypeChanged;
                    row.Unchecked += OnTypeChanged;
                    _rows.Add(option.Id, row);
                }

                if (row.Tag is not BrowserTypeFilterOption prior || prior.LabelKey != option.LabelKey ||
                    prior.Count != option.Count)
                {
                    BindOption(row, option);
                }

                row.Tag = option;
                row.IsChecked = selection.IsSelected(option.Id);
                if (index < _options.Children.Count && ReferenceEquals(_options.Children[index], row))
                {
                    continue;
                }

                _options.Children.Remove(row);
                _options.Children.Insert(index, row);
            }

            _all.IsChecked = selection.AllSelected;
            _all.IsEnabled = selection.Options.Count != 0;
            _empty.Visibility = selection.Options.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
        }
        finally
        {
            _updating = false;
        }
    }

    /// <summary>Applies a native checkbox or automation toggle only for a surviving row outside state synchronization.</summary>
    /// <param name="sender">The native type checkbox.</param>
    /// <param name="args">Its checked-state event.</param>
    private void OnTypeChanged(object sender, RoutedEventArgs args)
    {
        if (_disposed || _updating || _selection is null || _selection.IsUpdating
            || sender is not CheckBox row || row.Tag is not BrowserTypeFilterOption option
            || !_rows.TryGetValue(option.Id, out var current) || !ReferenceEquals(current, row))
        {
            return;
        }

        _selection.SetSelected(option.Id, row.IsChecked == true);
    }

    /// <summary>Applies the aggregate checkbox without changing export checks or preview focus.</summary>
    /// <param name="sender">The retained all-types checkbox.</param>
    /// <param name="args">Its checked-state event.</param>
    private void OnAllChanged(object sender, RoutedEventArgs args)
    {
        if (_disposed || _updating || _selection is null || _selection.IsUpdating)
        {
            return;
        }

        _selection.SelectAll(_all.IsChecked == true);
    }

    /// <summary>Binds count and caption to the retained row, accessibility name and hover tooltip.</summary>
    /// <param name="row">The surviving native checkbox.</param>
    /// <param name="option">An immutable adapter description captured by the display formatter.</param>
    private void BindOption(CheckBox row, BrowserTypeFilterOption option)
    {
        var localization = _localization!;
        Func<IStringCatalog, string> render = catalog =>
        {
            var shared = SharedStrings.Create(catalog.Culture);
            var label = shared.GetString(option.LabelKey);
            if (string.Equals(label, option.LabelKey, StringComparison.Ordinal))
            {
                label = catalog.GetString(option.LabelKey);
            }

            return SharedStrings.Create(catalog.Culture, localization.Language.IsPseudoLocalized)
                .Format("Browser.AssetTypes.Count", label, option.Count);
        };
        localization.Bind((TextBlock)row.Content, TextBlock.TextProperty, render);
        localization.Bind(row, AutomationProperties.NameProperty, render);
        localization.Bind(row, ToolTipService.ToolTipProperty, render);
    }

    /// <summary>Binds a common caption independently of the application catalog's domain vocabulary.</summary>
    /// <param name="target">The retained native display object.</param>
    /// <param name="property">Its display-only property.</param>
    /// <param name="key">The invariant Shared resource key.</param>
    private void BindShared(DependencyObject target, DependencyProperty property, string key)
    {
        var localization = _localization!;
        localization.Bind(target, property,
            catalog => SharedStrings.Create(catalog.Culture, localization.Language.IsPseudoLocalized).GetString(key));
    }

    /// <summary>Detaches a removed row's events and live display bindings without changing its former selection.</summary>
    /// <param name="row">The retired type checkbox.</param>
    private void RetireRow(CheckBox row)
    {
        row.Checked -= OnTypeChanged;
        row.Unchecked -= OnTypeChanged;
        Unbind((TextBlock)row.Content, TextBlock.TextProperty);
        Unbind(row, AutomationProperties.NameProperty);
        Unbind(row, ToolTipService.ToolTipProperty);
    }

    /// <summary>Retires one display formatter while preserving its final visible value.</summary>
    /// <param name="target">The native display object.</param>
    /// <param name="property">The property whose binding is no longer needed.</param>
    private void Unbind(DependencyObject target, DependencyProperty property)
    {
        _localization?.SetRaw(target, property, target.GetValue(property));
    }

    /// <summary>Rejects cross-thread use before native state is read or changed.</summary>
    /// <exception cref="InvalidOperationException">The caller does not own this control's dispatcher.</exception>
    private void VerifyThread()
    {
        if (!DispatcherQueue.HasThreadAccess)
        {
            throw new InvalidOperationException("Asset-type filters require their owning UI thread.");
        }
    }
}
