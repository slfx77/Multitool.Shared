using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Controls.Primitives;
using Slfx77.Multitool.Core.Documents;
using Slfx77.Multitool.Core.Localization;
using Slfx77.Multitool.Core.Presentation;
using Slfx77.Multitool.WinUI.Localization;
using Slfx77.Multitool.WinUI.Workspaces;
using WinRT;

namespace Slfx77.Multitool.WinUI.Presentation;

/// <summary>Shared native layer checklist for inline panels and flyouts, independent of scene composition.</summary>
/// <remarks>
///     Use on the owning UI thread. The caller retains source semantics and the portable selection.
///     Rows survive option updates by ordinal identity. Synchronization and localization never raise user actions.
/// </remarks>
[GeneratedWinRTExposedType]
public sealed partial class LayerSelectionControl : UserControl, IDisposable
{
    private readonly StackPanel _actions = new() { Orientation = Orientation.Horizontal, Spacing = WorkspaceMetrics.Gap };
    private readonly Button _all = new();
    private readonly TextBlock _empty = new() { TextWrapping = TextWrapping.Wrap };
    private readonly Button _none = new();
    private readonly Dictionary<string, ToggleButton> _rows = new(StringComparer.Ordinal);
    private readonly StackPanel _rowsPanel = new() { Spacing = WorkspaceMetrics.Gap };
    private readonly TextBlock _summary = new() { TextWrapping = TextWrapping.NoWrap, TextTrimming = TextTrimming.CharacterEllipsis };
    private string _automationId = "Layers";
    private bool _disposed;
    private DocumentText? _emptyMessage;
    private LocalizationController? _localization;
    private LayerSelection? _selection;
    private bool _showBulkActions = true;
    private bool _showSummary = true;
    private bool _updating;
    private bool _useSharedLabels;

    /// <summary>Creates the retained checklist; its host supplies scrolling and inline or flyout placement.</summary>
    public LayerSelectionControl()
    {
        var panel = new StackPanel { Spacing = WorkspaceMetrics.Gap };
        _actions.Children.Add(_all);
        _actions.Children.Add(_none);
        // One line: the commands at its start, how many layers are on at its end.
        var line = new Grid { ColumnSpacing = 8 };
        line.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        line.ColumnDefinitions.Add(new ColumnDefinition());
        Grid.SetColumn(_summary, 1);
        (_summary.TextAlignment, _summary.VerticalAlignment) = (TextAlignment.Right, VerticalAlignment.Center);
        _summary.Style = (Style)Application.Current.Resources["ExploreMetadataStyle"];
        line.Children.Add(_actions);
        line.Children.Add(_summary);
        panel.Children.Add(line);
        panel.Children.Add(_empty);
        panel.Children.Add(_rowsPanel);
        Content = panel;
        _all.Click += SelectAllClicked;
        _none.Click += SelectNoneClicked;
        IsEnabled = false;
        RefreshText();
    }

    /// <summary>Whether this host offers show-all and hide-all commands.</summary>
    public bool ShowBulkActions
    {
        get => _showBulkActions;
        set
        {
            _showBulkActions = value;
            RefreshVisibility();
        }
    }

    /// <summary>Whether this host displays the selected and total layer count.</summary>
    public bool ShowSummary
    {
        get => _showSummary;
        set
        {
            _showSummary = value;
            RefreshVisibility();
        }
    }

    /// <summary>Optional application empty-state text; null uses the common layer message.</summary>
    public DocumentText? EmptyMessage
    {
        get => _emptyMessage;
        set
        {
            _emptyMessage = value;
            RefreshText();
        }
    }

    /// <summary>
    ///     Resolves option resource expressions in Shared instead of the application catalog; raw source text is
    ///     unchanged.
    /// </summary>
    public bool UseSharedLabels
    {
        get => _useSharedLabels;
        set
        {
            _useSharedLabels = value;
            RefreshText();
        }
    }

    /// <summary>Optional existing row prefix, set before initialization to preserve a migrated host's automation identities.</summary>
    public string? LayerAutomationIdPrefix { get; set; }

    /// <summary>Retires only this presentation, leaving borrowed state and language services available to their owner.</summary>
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
            _selection.Changed -= SelectionChanged;
        }

        _all.Click -= SelectAllClicked;
        _none.Click -= SelectNoneClicked;
        foreach (var row in _rows.Values)
        {
            RetireRow(row);
        }

        UnbindAll();
        _rows.Clear();
        _rowsPanel.Children.Clear();
        _selection = null;
        _localization = null;
        UserSelectionChanged = null;
        IsEnabled = false;
    }

    /// <summary>Raised after a native row or bulk action commits, never during source or language synchronization.</summary>
    public event EventHandler? UserSelectionChanged;

    /// <summary>Binds borrowed state and localization without changing any selection or creating source resources.</summary>
    /// <param name="selection">The portable selection retained by the caller.</param>
    /// <param name="localization">The existing window language owner, or null before a map is mounted.</param>
    /// <param name="automationId">Stable control prefix; row identifiers append .Layer. and the exact source identity.</param>
    /// <exception cref="InvalidOperationException">Called off-thread or rebound to a different selection.</exception>
    /// <exception cref="ObjectDisposedException">The control has retired.</exception>
    public void Initialize(LayerSelection selection, LocalizationController? localization, string automationId)
    {
        VerifyThread();
        ObjectDisposedException.ThrowIf(_disposed, this);
        ArgumentNullException.ThrowIfNull(selection);
        ArgumentException.ThrowIfNullOrWhiteSpace(automationId);
        if (_selection is not null && (!ReferenceEquals(_selection, selection) || _automationId != automationId))
        {
            throw new InvalidOperationException("Layer selection already has different bindings.");
        }

        if (_selection is null)
        {
            _selection = selection;
            _automationId = automationId;
            selection.Changed += SelectionChanged;
            AutomationProperties.SetAutomationId(this, automationId);
            AutomationProperties.SetAutomationId(_all, automationId + ".All");
            AutomationProperties.SetAutomationId(_none, automationId + ".None");
            AutomationProperties.SetAutomationId(_summary, automationId + ".Summary");
        }

        SetLocalization(localization);
        Refresh();
        IsEnabled = true;
    }

    /// <summary>Adopts a mounted window's language owner while preserving rows, focus and selected identities.</summary>
    /// <param name="localization">Borrowed language owner, or null for standalone shared labels.</param>
    public void SetLocalization(LocalizationController? localization)
    {
        VerifyThread();
        ObjectDisposedException.ThrowIf(_disposed, this);
        if (ReferenceEquals(_localization, localization))
        {
            return;
        }

        UnbindAll();
        _localization = localization;
        RefreshText();
    }

    /// <summary>Mirrors a fully committed model snapshot without writing through its notification.</summary>
    private void SelectionChanged(object? sender, EventArgs args)
    {
        if (!_disposed)
        {
            Refresh();
        }
    }

    /// <summary>Reconciles retained native rows in source order; temporary storage is linear in current options.</summary>
    private void Refresh()
    {
        VerifyThread();
        if (_selection is null)
        {
            return;
        }

        _updating = true;
        try
        {
            var ids = _selection.Options.Select(option => option.Id).ToHashSet(StringComparer.Ordinal);
            foreach (var id in _rows.Keys.Where(id => !ids.Contains(id)).ToArray())
            {
                var row = _rows[id];
                RetireRow(row);
                _rowsPanel.Children.Remove(row);
                _rows.Remove(id);
            }

            for (var index = 0; index < _selection.Options.Count; index++)
            {
                var option = _selection.Options[index];
                if (!_rows.TryGetValue(option.Id, out var row))
                {
                    // A long filter button; what the layer is stays in its hover text.
                    row = FilterButton.CreateToggle(new TextBlock { TextWrapping = TextWrapping.Wrap },
                        (Windows.UI.Color)Application.Current.Resources["SystemAccentColor"]);
                    AutomationProperties.SetAutomationId(row,
                        (LayerAutomationIdPrefix ?? _automationId + ".Layer.") + option.Id);
                    row.Checked += RowChanged;
                    row.Unchecked += RowChanged;
                    _rows.Add(option.Id, row);
                }

                row.Tag = option;
                row.IsChecked = _selection.IsSelected(option.Id);
                if (index >= _rowsPanel.Children.Count || !ReferenceEquals(_rowsPanel.Children[index], row))
                {
                    _rowsPanel.Children.Remove(row);
                    _rowsPanel.Children.Insert(index, row);
                }
            }

            RefreshText();
            RefreshVisibility();
        }
        finally
        {
            _updating = false;
        }
    }

    /// <summary>Commits one native toggle after excluding synchronization, retired rows and observer reentrancy.</summary>
    private void RowChanged(object sender, RoutedEventArgs args)
    {
        if (_disposed || _updating || _selection is null || _selection.IsUpdating || !IsEnabled ||
            sender is not ToggleButton { Tag: LayerSelectionOption option } row ||
            !_rows.TryGetValue(option.Id, out var current) || !ReferenceEquals(current, row))
        {
            return;
        }

        var selected = row.IsChecked == true;
        if (_selection.IsSelected(option.Id) == selected)
        {
            return;
        }

        _selection.SetSelected(option.Id, selected);
        UserSelectionChanged?.Invoke(this, EventArgs.Empty);
    }

    /// <summary>Includes all current layers through a single user action.</summary>
    private void SelectAllClicked(object sender, RoutedEventArgs args)
    {
        SelectAll(true);
    }

    /// <summary>Excludes all current layers through a single user action.</summary>
    private void SelectNoneClicked(object sender, RoutedEventArgs args)
    {
        SelectAll(false);
    }

    /// <summary>Commits a bulk choice once, leaving application recomposition until after synchronization finishes.</summary>
    /// <param name="selected">The new choice for every current layer.</param>
    private void SelectAll(bool selected)
    {
        if (_disposed || _updating || _selection is null || _selection.IsUpdating || !IsEnabled)
        {
            return;
        }

        var before = _selection.SelectedCount;
        _selection.SelectAll(selected);
        if (before != _selection.SelectedCount)
        {
            UserSelectionChanged?.Invoke(this, EventArgs.Empty);
        }
    }

    /// <summary>Updates only display bindings; language changes neither recreate rows nor execute layer operations.</summary>
    private void RefreshText()
    {
        if (_disposed)
        {
            return;
        }

        Bind(_all, ContentControl.ContentProperty, _ => Shared().GetString("Layers.ShowAll"));
        Bind(_none, ContentControl.ContentProperty, _ => Shared().GetString("Layers.HideAll"));
        Bind(_summary, TextBlock.TextProperty,
            _ => Shared().Format("Layers.Count", _selection?.SelectedCount ?? 0, _selection?.Options.Count ?? 0));
        Bind(_empty, TextBlock.TextProperty,
            catalog => _emptyMessage?.Resolve(catalog) ?? Shared().GetString("Layers.Empty"));
        foreach (var row in _rows.Values)
        {
            var option = (LayerSelectionOption)row.Tag;
            var name = LabelOf(row);
            // Resolve only display expressions; source identity and selection remain in the portable owner.
            Func<IStringCatalog, string> label = catalog => option.Label.Resolve(_useSharedLabels ? Shared() : catalog);
            Func<IStringCatalog, string> detail = catalog =>
                option.Description?.Resolve(_useSharedLabels ? Shared() : catalog) ?? "";
            Bind(name, TextBlock.TextProperty, label);
            Bind(row, AutomationProperties.NameProperty, label);
            Bind(row, AutomationProperties.HelpTextProperty, detail);
            Bind(row, ToolTipService.ToolTipProperty,
                catalog => option.Description is null ? label(catalog) : label(catalog) + "\n" + detail(catalog));
        }
    }

    /// <summary>Gets current common messages using the existing language and pseudo-localization choice.</summary>
    private IStringCatalog Shared()
    {
        return SharedStrings.Create(_localization?.Language.Culture,
            _localization?.Language.IsPseudoLocalized ?? false);
    }

    /// <summary>Uses the existing window binding implementation, or immediately resolves standalone shared text.</summary>
    private void Bind(DependencyObject target, DependencyProperty property, Func<IStringCatalog, string> render)
    {
        if (_localization is { } owner)
        {
            owner.Bind(target, property, render);
        }
        else
        {
            target.SetValue(property, render(Shared()));
        }
    }

    /// <summary>Shows optional controls and empty state without altering source decisions.</summary>
    private void RefreshVisibility()
    {
        var count = _selection?.Options.Count ?? 0;
        _summary.Visibility = _showSummary && count != 0 ? Visibility.Visible : Visibility.Collapsed;
        _actions.Visibility = _showBulkActions ? Visibility.Visible : Visibility.Collapsed;
        var selected = _selection?.SelectedCount ?? 0;
        _all.IsEnabled = count != 0 && selected < count;
        _none.IsEnabled = selected > 0;
        _empty.Visibility = count == 0 ? Visibility.Visible : Visibility.Collapsed;
    }

    /// <summary>Removes one display binding while retaining its last visible value.</summary>
    private void Unbind(DependencyObject target, DependencyProperty property)
    {
        _localization?.SetRaw(target, property, target.GetValue(property));
    }

    // The row's name is the first part of the filter button's content.
    private static TextBlock LabelOf(ToggleButton row) => (TextBlock)((Grid)row.Content).Children[0];

    /// <summary>Detaches all label and accessibility formatters for one removed native row.</summary>
    private void UnbindRow(ToggleButton row)
    {
        Unbind(LabelOf(row), TextBlock.TextProperty);
        Unbind(row, AutomationProperties.NameProperty);
        Unbind(row, AutomationProperties.HelpTextProperty);
        Unbind(row, ToolTipService.ToolTipProperty);
    }

    /// <summary>Detaches a retired row's gestures and display formatters.</summary>
    private void RetireRow(ToggleButton row)
    {
        row.Checked -= RowChanged;
        row.Unchecked -= RowChanged;
        UnbindRow(row);
    }

    /// <summary>Releases borrowed localization bindings before rebinding or retirement.</summary>
    private void UnbindAll()
    {
        foreach (var row in _rows.Values)
        {
            UnbindRow(row);
        }

        Unbind(_all, ContentControl.ContentProperty);
        Unbind(_none, ContentControl.ContentProperty);
        Unbind(_summary, TextBlock.TextProperty);
        Unbind(_empty, TextBlock.TextProperty);
    }

    /// <summary>Rejects cross-thread access before native state changes.</summary>
    private void VerifyThread()
    {
        if (!DispatcherQueue.HasThreadAccess)
        {
            throw new InvalidOperationException("Layer selection requires its owning UI thread.");
        }
    }
}
