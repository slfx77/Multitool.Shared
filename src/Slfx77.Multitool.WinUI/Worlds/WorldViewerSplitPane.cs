// SPDX-License-Identifier: 0BSD

using CommunityToolkit.WinUI.Controls;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;

namespace Slfx77.Multitool.WinUI.Worlds;

/// <summary>Retains both view elements while switching between full-width and resizable split layouts.</summary>
internal sealed class WorldViewerSplitPane : IDisposable
{
    private readonly Action<WorldViewerMode> _activate;
    private readonly FrameworkElement _map;
    private readonly FrameworkElement _scene;
    private readonly ColumnDefinition _mapColumn = new() { Width = new GridLength(1, GridUnitType.Star) };
    private readonly ColumnDefinition _gap = new() { Width = new GridLength(0) };
    private readonly ColumnDefinition _sceneColumn = new() { Width = new GridLength(0) };
    private readonly GridSplitter _splitter = new();
    private readonly PointerEventHandler _mapPointer;
    private readonly PointerEventHandler _scenePointer;
    private bool _split;
    private double _mapWeight = 1;
    private double _sceneWeight = 1;

    /// <summary>Mounts the retained elements and listens for pointer or keyboard focus in either pane.</summary>
    /// <param name="map">The retained map.</param>
    /// <param name="scene">The retained scene and its optional cover.</param>
    /// <param name="placeholder">The empty-source message spanning the viewer.</param>
    /// <param name="splitterStyle">The host's accessible column-splitter style.</param>
    /// <param name="activate">Selects a pane for settings and inspection without moving its camera.</param>
    internal WorldViewerSplitPane(FrameworkElement map, FrameworkElement scene, FrameworkElement placeholder,
        Style splitterStyle, Action<WorldViewerMode> activate)
    {
        _map = map;
        _scene = scene;
        _activate = activate;
        _splitter.Style = splitterStyle;
        _mapPointer = OnMapPointer;
        _scenePointer = OnScenePointer;
        View.ColumnDefinitions.Add(_mapColumn);
        View.ColumnDefinitions.Add(_gap);
        View.ColumnDefinitions.Add(_sceneColumn);
        Grid.SetColumn(_splitter, 1);
        Grid.SetColumn(scene, 2);
        Grid.SetColumnSpan(placeholder, 3);
        View.Children.Add(map);
        View.Children.Add(_splitter);
        View.Children.Add(scene);
        View.Children.Add(placeholder);
        map.AddHandler(UIElement.PointerPressedEvent, _mapPointer, true);
        scene.AddHandler(UIElement.PointerPressedEvent, _scenePointer, true);
        map.GotFocus += OnMapFocus;
        scene.GotFocus += OnSceneFocus;
        AutomationProperties.SetAutomationId(_splitter, "World.ViewSplitter");
    }

    /// <summary>Gets the host's retained viewer grid.</summary>
    internal Grid View { get; } = new();

    /// <summary>Updates column widths without detaching either presenter or resetting its view.</summary>
    /// <param name="split">Whether both panes are visible.</param>
    /// <param name="mode">The pane taking the full width when not split.</param>
    internal void Update(bool split, WorldViewerMode mode)
    {
        if (_split && !split && _mapColumn.ActualWidth > 0 && _sceneColumn.ActualWidth > 0)
        {
            _mapWeight = _mapColumn.ActualWidth;
            _sceneWeight = _sceneColumn.ActualWidth;
        }

        if (split != _split || !split)
        {
            _mapColumn.Width = split
                ? new GridLength(_mapWeight, GridUnitType.Star)
                : mode == WorldViewerMode.Map2D ? new GridLength(1, GridUnitType.Star) : new GridLength(0);
            _sceneColumn.Width = split
                ? new GridLength(_sceneWeight, GridUnitType.Star)
                : mode == WorldViewerMode.Scene3D ? new GridLength(1, GridUnitType.Star) : new GridLength(0);
        }

        _split = split;
        _gap.Width = new GridLength(split ? 8 : 0);
        _splitter.Visibility = split ? Visibility.Visible : Visibility.Collapsed;
    }

    /// <summary>Refreshes the resize handle's accessible name.</summary>
    /// <param name="name">The localized name.</param>
    internal void SetSplitterName(string name) => AutomationProperties.SetName(_splitter, name);

    /// <summary>Detaches the exact routed handlers before the host retires its retained views.</summary>
    public void Dispose()
    {
        _map.RemoveHandler(UIElement.PointerPressedEvent, _mapPointer);
        _scene.RemoveHandler(UIElement.PointerPressedEvent, _scenePointer);
        _map.GotFocus -= OnMapFocus;
        _scene.GotFocus -= OnSceneFocus;
    }

    /// <summary>Recognizes map input even when the control handles its pointer event.</summary>
    private void OnMapPointer(object sender, PointerRoutedEventArgs args) => Activate(WorldViewerMode.Map2D);

    /// <summary>Recognizes scene input even when the native presenter handles its pointer event.</summary>
    private void OnScenePointer(object sender, PointerRoutedEventArgs args) => Activate(WorldViewerMode.Scene3D);

    /// <summary>Tracks keyboard focus entering the map.</summary>
    private void OnMapFocus(object sender, RoutedEventArgs args) => Activate(WorldViewerMode.Map2D);

    /// <summary>Tracks keyboard focus entering the scene.</summary>
    private void OnSceneFocus(object sender, RoutedEventArgs args) => Activate(WorldViewerMode.Scene3D);

    /// <summary>Changes the active pane only while both are visible.</summary>
    private void Activate(WorldViewerMode mode)
    {
        if (_split)
        {
            _activate(mode);
        }
    }
}
