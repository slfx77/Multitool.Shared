// SPDX-License-Identifier: 0BSD

using Microsoft.UI.Text;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Automation.Peers;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Controls.Primitives;
using Slfx77.Multitool.Core.Localization;
using Slfx77.Multitool.Core.Maps;
using Slfx77.Multitool.WinUI.Localization;
using WinRT;
using MapLayer = Slfx77.Multitool.Core.Maps.MapLayer;

namespace Slfx77.Multitool.WinUI.Maps;

/// <summary>The generic map settings of a world viewer's settings panel: layers, background, grid, categories, disabled.</summary>
/// <remarks>
///     Reproduces the generic toggles of the World tab's settings panel (Bethesda Multitool
///     <c>WorldMapSettingsPanel.xaml</c>): one checkbox per layer, a radio group per exclusive (background) layer group,
///     "Cell grid", optional category checkboxes such as the World tab's "Map markers", and "Initially disabled", off by
///     default and offered only when a layer can hold a disabled marker. Game-specific toggles stay in the consumer's own panel content. Every control writes through the bound
///     <see cref="MapPreviewControl" /> and follows its <see cref="MapPreviewControl.VisibilityChanged" />, so this
///     panel, the legend and the canvas never disagree. Use on the UI thread; dispose to detach from the map.
/// </remarks>
[GeneratedWinRTExposedType]
public sealed partial class MapLayerSettingsPanel : UserControl, IDisposable
{
    private readonly StackPanel _categories = new() { Spacing = 8 };
    private readonly CheckBox _disabled = new();
    private readonly CheckBox _grid = new();
    private readonly StackPanel _groups = new() { Spacing = 8 };
    private readonly TextBlock _heading = new() { FontWeight = FontWeights.SemiBold };
    private readonly StackPanel _layers = new() { Spacing = 8 };
    private IReadOnlyList<string> _categoryIds = [];
    private bool _disposed;
    private LocalizationController? _localization;
    private MapPreviewControl? _map;
    private IStringCatalog _strings = SharedStrings.Create();
    private bool _updating;

    /// <summary>Creates an unbound panel; <see cref="Bind" /> fills it from a map's document.</summary>
    public MapLayerSettingsPanel()
    {
        var layout = new StackPanel { Spacing = 8 };
        foreach (var child in new UIElement[] { _heading, _layers, _groups, _grid, _categories, _disabled })
        {
            layout.Children.Add(child);
        }

        Content = layout;
        AutomationProperties.SetHeadingLevel(_heading, AutomationHeadingLevel.Level2);
        AutomationProperties.SetAutomationId(this, "Map.Settings");
        AutomationProperties.SetAutomationId(_grid, "Map.Settings.Grid");
        AutomationProperties.SetAutomationId(_disabled, "Map.Settings.ShowDisabled");
        _grid.Checked += GridChanged;
        _grid.Unchecked += GridChanged;
        _disabled.Checked += DisabledChanged;
        _disabled.Unchecked += DisabledChanged;
        Loaded += OnLoaded;
        Rebuild();
    }

    /// <summary>
    ///     Gets or sets the legend categories offered as checkboxes, in order, such as the World tab's "Map markers";
    ///     identities absent from the bound legend are skipped. Empty by default.
    /// </summary>
    /// <exception cref="ArgumentNullException">The value is null.</exception>
    public IReadOnlyList<string> CategoryIds
    {
        get => _categoryIds;
        set
        {
            ArgumentNullException.ThrowIfNull(value);
            _categoryIds = [.. value];
            Rebuild();
        }
    }

    /// <summary>Detaches from the bound map and the window's localization.</summary>
    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        Unbind();
        _disposed = true;
        _grid.Checked -= GridChanged;
        _grid.Unchecked -= GridChanged;
        _disabled.Checked -= DisabledChanged;
        _disabled.Unchecked -= DisabledChanged;
        Loaded -= OnLoaded;
        if (_localization is not null)
        {
            _localization.Language.Changed -= LanguageChanged;
        }

        _localization = null;
    }

    /// <summary>Shows a map's layer, grid, category and disabled settings and keeps them in step with the map.</summary>
    /// <param name="map">The map the settings write to.</param>
    /// <exception cref="ArgumentNullException">The map is null.</exception>
    /// <exception cref="ObjectDisposedException">The panel was disposed.</exception>
    public void Bind(MapPreviewControl map)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        ArgumentNullException.ThrowIfNull(map);
        if (ReferenceEquals(map, _map))
        {
            return;
        }

        Unbind();
        _map = map;
        map.DocumentChanged += MapDocumentChanged;
        map.VisibilityChanged += MapVisibilityChanged;
        Rebuild();
    }

    /// <summary>Detaches from the bound map and removes the document's controls.</summary>
    public void Unbind()
    {
        if (_map is not { } map)
        {
            return;
        }

        map.DocumentChanged -= MapDocumentChanged;
        map.VisibilityChanged -= MapVisibilityChanged;
        _map = null;
        Rebuild();
    }

    /// <summary>Adopts the window's language owner once mounted.</summary>
    private void OnLoaded(object sender, RoutedEventArgs args)
    {
        if (_disposed || Localization.Localization.GetContext(this) is not { } owner ||
            ReferenceEquals(owner, _localization))
        {
            return;
        }

        if (_localization is not null)
        {
            _localization.Language.Changed -= LanguageChanged;
        }

        _localization = owner;
        owner.Language.Changed += LanguageChanged;
        RefreshText();
    }

    /// <summary>Rebuilds the controls for a new document.</summary>
    private void MapDocumentChanged(object? sender, EventArgs args)
    {
        Rebuild();
    }

    /// <summary>Mirrors visibility changed by any control bound to the map.</summary>
    private void MapVisibilityChanged(object? sender, EventArgs args)
    {
        Sync();
    }

    /// <summary>Recreates the layer, group and category controls from the bound document.</summary>
    private void Rebuild()
    {
        RetireToggles();
        var document = _map?.Document;
        var layers = document?.Layers ?? Array.Empty<MapLayer>();
        foreach (var layer in layers.Where(static candidate => candidate.ExclusiveGroupId is null))
        {
            _layers.Children.Add(Toggle(new CheckBox(), "Map.Settings.Layer." + layer.Id, layer));
        }

        // A map that offers its background groups as lists in its bar leaves them out here.
        string[] groups = _map is { LayersInSettings: true }
            ? []
            : [.. layers.Select(static candidate => candidate.ExclusiveGroupId).OfType<string>().Distinct(StringComparer.Ordinal)];
        foreach (var group in groups)
        {
            var heading = new TextBlock();
            AutomationProperties.SetHeadingLevel(heading, AutomationHeadingLevel.Level3);
            var buttons = new StackPanel { Spacing = 4 };
            foreach (var layer in layers.Where(candidate =>
                         string.Equals(candidate.ExclusiveGroupId, group, StringComparison.Ordinal)))
            {
                buttons.Children.Add(Toggle(new RadioButton(), "Map.Settings.Layer." + layer.Id, layer));
            }

            _groups.Children.Add(heading);
            _groups.Children.Add(buttons);
        }

        foreach (var id in _categoryIds)
        {
            if (document is not null && document.Legend.TryGetIndex(id, out var index))
            {
                _categories.Children.Add(Toggle(new CheckBox(), "Map.Settings.Category." + id,
                    document.Legend.Categories[index]));
            }
        }

        _heading.Visibility = _layers.Children.Count + _groups.Children.Count > 0
            ? Visibility.Visible
            : Visibility.Collapsed;
        _grid.Visibility = document?.Grid is null ? Visibility.Collapsed : Visibility.Visible;
        // Offered only where a marker can be disabled: a kept source may hold some, a materialized set says so itself.
        _disabled.Visibility = layers.Any(static candidate => candidate.MarkerSource is not null ||
                                                             candidate.Markers.Any(static marker =>
                                                                 (marker.Flags & MapMarkerStates.Disabled) != 0))
            ? Visibility.Visible
            : Visibility.Collapsed;
        RefreshText();
        Sync();
    }

    /// <summary>Configures one layer or category toggle and subscribes to its user gestures.</summary>
    /// <param name="toggle">A new checkbox or radio button.</param>
    /// <param name="automationId">The toggle's automation identity.</param>
    /// <param name="tag">The layer or category it controls.</param>
    /// <returns>The toggle.</returns>
    private ToggleButton Toggle(ToggleButton toggle, string automationId, object tag)
    {
        toggle.Tag = tag;
        AutomationProperties.SetAutomationId(toggle, automationId);
        toggle.Checked += ToggleChanged;
        toggle.Unchecked += ToggleChanged;
        return toggle;
    }

    /// <summary>Lists the layer, group and category toggles.</summary>
    /// <returns>The toggles in display order.</returns>
    private IEnumerable<ToggleButton> Toggles()
    {
        return _layers.Children.OfType<ToggleButton>()
            .Concat(_groups.Children.OfType<StackPanel>().SelectMany(static panel => panel.Children)
                .OfType<ToggleButton>())
            .Concat(_categories.Children.OfType<ToggleButton>());
    }

    /// <summary>Detaches and removes the document's toggles.</summary>
    private void RetireToggles()
    {
        foreach (var toggle in Toggles())
        {
            toggle.Checked -= ToggleChanged;
            toggle.Unchecked -= ToggleChanged;
        }

        _layers.Children.Clear();
        _groups.Children.Clear();
        _categories.Children.Clear();
    }

    /// <summary>Sets every control from the map's visibility without raising user gestures.</summary>
    private void Sync()
    {
        _updating = true;
        try
        {
            var map = _map;
            foreach (var toggle in Toggles())
            {
                toggle.IsChecked = toggle.Tag switch
                {
                    MapLayer layer => map?.VisibleLayers.Contains(layer.Id) == true,
                    MapCategory category => map?.VisibleCategories.Contains(category.Id) == true,
                    _ => false
                };
            }

            _grid.IsChecked = map?.ShowGrid ?? true;
            _disabled.IsChecked = map?.IncludeDisabled ?? false;
            _grid.IsEnabled = _disabled.IsEnabled = map?.Document is not null;
        }
        finally
        {
            _updating = false;
        }
    }

    /// <summary>Applies a user's layer or category toggle to the map.</summary>
    private void ToggleChanged(object sender, RoutedEventArgs args)
    {
        if (_updating || _map is not { Document: not null } map || sender is not ToggleButton toggle)
        {
            return;
        }

        var visible = toggle.IsChecked == true;
        switch (toggle.Tag)
        {
            case MapLayer layer when toggle is not RadioButton || visible:
                map.SetLayerVisibility(layer.Id, visible);
                break;
            case MapCategory category:
                map.SetCategoryVisibility(category.Id, visible);
                break;
        }
    }

    /// <summary>Applies the user's grid choice to the map.</summary>
    private void GridChanged(object sender, RoutedEventArgs args)
    {
        if (!_updating && _map is { } map)
        {
            map.ShowGrid = _grid.IsChecked == true;
        }
    }

    /// <summary>Applies the user's disabled-marker choice to the map.</summary>
    private void DisabledChanged(object sender, RoutedEventArgs args)
    {
        if (!_updating && _map is { } map)
        {
            map.IncludeDisabled = _disabled.IsChecked == true;
        }
    }

    /// <summary>Updates the shared catalog from the window's language.</summary>
    private void LanguageChanged(object? sender, EventArgs args)
    {
        RefreshText();
    }

    /// <summary>Refreshes headings, labels and accessible names in the current display language.</summary>
    private void RefreshText()
    {
        _strings = SharedStrings.Create(_localization?.Language.Culture,
            _localization?.Language.IsPseudoLocalized ?? false);
        var documentStrings = _localization?.Language.Catalog ?? _strings;
        _heading.Text = _strings.GetString("Map.Layers");
        AutomationProperties.SetName(this, _heading.Text);
        Label(_grid, _strings.GetString("Map.Grid"));
        Label(_disabled, _strings.GetString("Map.ShowDisabled"));
        foreach (var heading in _groups.Children.OfType<TextBlock>())
        {
            heading.Text = _strings.GetString("Map.Layers.Background");
        }

        foreach (var toggle in Toggles())
        {
            switch (toggle.Tag)
            {
                case MapLayer layer:
                    Label(toggle, layer.LabelResourceKey is { } key ? documentStrings.GetString(key) : layer.Label);
                    break;
                case MapCategory category:
                    var label = category.LabelResourceKey is { } resource
                        ? documentStrings.GetString(resource)
                        : category.Label;
                    Label(toggle, label);
                    AutomationProperties.SetHelpText(toggle, _strings.Format("Map.Legend.CategoryHelp", label));
                    break;
            }
        }
    }

    /// <summary>Sets a toggle's visible caption and accessible name.</summary>
    /// <param name="toggle">The toggle.</param>
    /// <param name="label">The caption.</param>
    private static void Label(ContentControl toggle, string label)
    {
        toggle.Content = label;
        AutomationProperties.SetName(toggle, label);
    }
}
