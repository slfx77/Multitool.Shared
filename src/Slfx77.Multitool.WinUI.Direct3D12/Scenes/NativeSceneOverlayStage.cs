// SPDX-License-Identifier: 0BSD

using System.Diagnostics.CodeAnalysis;
using Windows.Foundation;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Slfx77.Multitool.Core.Localization;
using Slfx77.Multitool.Core.Presentation;
using Slfx77.Multitool.WinUI.Localization;
using Slfx77.Multitool.WinUI.Maps;
using Slfx77.Multitool.WinUI.Rendering;

namespace Slfx77.Multitool.WinUI.Direct3D12.Scenes;

/// <summary>
///     The viewport of a scene preview with its two overlay strips: the Statistics strip over the viewport's top edge
///     and the controls help strip over its bottom edge.
/// </summary>
/// <remarks>
///     <para>
///         Children, in tab and reading order: the Statistics strip, the viewport, the map and the controls help strip,
///         so keyboard focus and the automation tree follow the screen from top to bottom (the preview's commands above
///         the stage, the Statistics chevron, the viewport, the help chevron, the preview's rows below the stage). Both
///         strips carry Canvas.ZIndex 1, so they draw and take hits over the viewport; only their chevrons are
///         hit-testable. The one-line rule, the trimming and the chevron live in each strip
///         (<see cref="NativeSceneOverlayStrip" />).
///     </para>
///     <para>
///         A preview that moved its commands onto the picture gives the stage their panel (<see cref="SetCorner" />).
///         It becomes the second child, after the Statistics strip and before the viewport, with Canvas.ZIndex 1, and
///         lies over the viewport's top right corner below the Statistics strip
///         (<see cref="SceneOverlayCornerLayout" />): it moves down when that strip expands, up when it hides, and is
///         cut off before it would reach the controls help strip. The panel is measured after the strips and never
///         changes the stage's desired size; the preview shows and hides it. A stage that was given no panel is laid
///         out exactly as before.
///     </para>
///     <para>
///         The stage measures as its viewport, and as the map in map mode, so no strip, expansion or toggle changes the
///         viewport's size or the camera aspect. Each strip is measured at the stage's width basis and at
///         <see cref="SceneOverlayStripLayout.MaximumExpandedShare" /> of its height basis, the expanded cap, so a size
///         change measures the strips again. A basis is the finite constraint, else the stage's last arranged size,
///         else the viewport's desired size (<see cref="SceneOverlayStripLayout.LayoutBasis" />). A host that measures
///         the stage without a limit and arranges it at another size gets one InvalidateMeasure from arrange, and the
///         next measure takes the arranged size as its basis; that converges, because the stage's desired size never
///         depends on the strips or on the stored size, so the host's layout does not move and the next arrange finds
///         nothing to correct. Arrange never measures.
///     </para>
///     <para>
///         The strips' visibility, the help text's key and the Overlays menu's checks are applied only when they
///         change, because the view raises StateChanged on every rendered frame: an unchanged frame costs one copy of
///         the view's snapshot, for the help's key, and three comparisons, and no layout. A visibility change measures
///         the stage by itself. The Statistics strip shows while statistics are bound, the controls help strip while a
///         viewport is mounted and shown, neither in map mode. The help is <c>SceneInspection.Prompt</c>, or
///         <c>SceneInspection.AuthoredCameraPrompt</c> while an authored camera is followed, and it is also the help
///         text of the view and of its mounted viewport, the control that takes keyboard focus, in every state. A strip
///         whose chevron holds keyboard focus when it must hide while the viewport is shown gives focus to the mounted
///         viewport first, with a programmatic focus that brings nothing into view. With no viewport shown (nothing
///         presented, or map mode, whose view collapses before the strips hide), WinUI moves focus; the view mode
///         selector that switches to the map holds focus then. <see cref="Retire" /> sets every display property the
///         stage bound through the window's language owner raw at its current value and forgets the owner; until the
///         next <see cref="SetLocalization" />, nothing is bound or rendered again. Owns no native resource; use on the
///         owning UI thread.
///     </para>
/// </remarks>
internal sealed class NativeSceneOverlayStage : Panel
{
    private readonly MapPreviewControl? _map;
    private readonly NativeSceneView _view;
    private Size? _arranged;
    private FrameworkElement? _corner;
    private Size _available;
    private Size _basis;
    private string? _helpKey;
    private LocalizationController? _helpOwner;
    private LocalizationController? _localization;
    private bool _mapMode;
    private bool _presentationActive = true;
    private string? _presenterHelpKey;
    private bool _retired;
    private SceneOverlayVisibility _visibility = SceneOverlayVisibility.Default;

    /// <summary>Places an existing native viewport between the strips without creating an unused map.</summary>
    /// <param name="view">The native viewport.</param>
    /// <param name="requested">Receives the strip state the Overlays menu asks for.</param>
    /// <exception cref="ArgumentNullException">The view or callback is null.</exception>
    internal NativeSceneOverlayStage(NativeSceneView view, Action<SceneOverlayVisibility> requested)
        : this(view, null, requested)
    {
    }

    /// <summary>
    ///     Places the preview's existing viewport and map between the two strips; no source or device is opened.
    /// </summary>
    /// <param name="view">The native viewport.</param>
    /// <param name="map">The derived map, or null for a native-only presenter.</param>
    /// <param name="requested">Receives the strip state the Overlays menu asks for.</param>
    /// <exception cref="ArgumentNullException">The view or callback is null.</exception>
    [SuppressMessage("Major Code Smell", "S1075:URIs should not be hardcoded",
        Justification = "The ms-appx URI identifies the packaged shared theme, independent of user filesystem paths.")]
    internal NativeSceneOverlayStage(NativeSceneView view, MapPreviewControl? map,
        Action<SceneOverlayVisibility> requested)
    {
        ArgumentNullException.ThrowIfNull(view);
        ArgumentNullException.ThrowIfNull(requested);
        Resources.MergedDictionaries.Add(new ResourceDictionary
        {
            Source = new Uri("ms-appx:///Slfx77.Multitool.WinUI/Styles/AwtTheme.xaml")
        });
        var scrim = (Style)Resources["MultitoolSceneOverlayStripStyle"];
        _view = view;
        _map = map;
        Statistics = new NativeSceneStatisticsStrip(scrim);
        ControlsHelpStrip = new NativeSceneOverlayStrip(scrim, true, ControlsHelpText, null,
            "SceneOverlay.ControlsHelp", "SceneOverlay.ExpandControlsHelp", "SceneOverlay.CollapseControlsHelp");
        Options = new NativeSceneOverlayOptions(requested);
        foreach (var strip in new[] { StatisticsStrip, ControlsHelpStrip })
        {
            Canvas.SetZIndex(strip, 1);
            strip.Visibility = Visibility.Collapsed;
            strip.FocusFallback = MountedViewport;
        }

        Children.Add(StatisticsStrip);
        Children.Add(view);
        if (map is not null)
        {
            Children.Add(map);
        }

        Children.Add(ControlsHelpStrip);
        ControlsHelpText.RegisterPropertyChangedCallback(TextBlock.TextProperty, OnHelpTextChanged);
        view.RegisterPropertyChangedCallback(ContentControl.ContentProperty, OnViewContentChanged);
        view.RegisterPropertyChangedCallback(VisibilityProperty, OnViewVisibilityChanged);
        view.StateChanged += OnViewStateChanged;
        ApplyState();
    }

    /// <summary>Gets the content of the Statistics strip: the document name and the counts.</summary>
    internal NativeSceneStatisticsStrip Statistics { get; }

    /// <summary>Gets the Statistics strip over the top of the viewport.</summary>
    internal NativeSceneOverlayStrip StatisticsStrip => Statistics.Strip;

    /// <summary>Gets the Statistics strip's document name.</summary>
    internal TextBlock StatisticsCaption => Statistics.Caption;

    /// <summary>Gets the Statistics strip's counts.</summary>
    internal TextBlock StatisticsValues => Statistics.Values;

    /// <summary>Gets the controls help strip over the bottom of the viewport.</summary>
    internal NativeSceneOverlayStrip ControlsHelpStrip { get; }

    /// <summary>Gets the controls help: the text explaining the camera's mouse actions.</summary>
    internal TextBlock ControlsHelpText { get; } = new();

    /// <summary>Raised after <see cref="ControlsHelpText" /> changed, for an owner that shows the help outside the picture.</summary>
    internal event EventHandler? HelpTextChanged;

    /// <summary>
    ///     Gets the Overlays button and its menu, which the preview places at the end of its command row, or over the
    ///     viewport's corner once its commands moved onto the picture.
    /// </summary>
    internal NativeSceneOverlayOptions Options { get; }

    /// <summary>Gets the Overlays button.</summary>
    internal DropDownButton OptionsButton => Options.Button;

    /// <summary>Gets the menu item that shows or hides the Statistics strip.</summary>
    internal ToggleMenuFlyoutItem StatisticsItem => Options.StatisticsItem;

    /// <summary>Gets the menu item that shows or hides the controls help strip.</summary>
    internal ToggleMenuFlyoutItem ControlsHelpItem => Options.ControlsHelpItem;

    /// <summary>Gets whether a native surface is mounted and shown, so the controls help applies to it.</summary>
    /// <remarks>
    ///     The presenter mounts the viewport as the view's content before it shows the view, and collapses the view
    ///     before it retires the viewport, so an empty or collapsed view means nothing is presented.
    /// </remarks>
    private bool ViewportShown => _view.Visibility == Visibility.Visible && _view.Content is not null;

    /// <summary>Gets the shared catalog of a window's display language.</summary>
    /// <param name="localization">The window's language owner, or null for the current UI culture.</param>
    /// <returns>The catalog; the application's own catalog is not used for shared captions.</returns>
    internal static IStringCatalog Strings(LocalizationController? localization)
    {
        return localization is null
            ? SharedStrings.Create()
            : SharedStrings.Create(localization.Language.Culture, localization.Language.IsPseudoLocalized);
    }

    /// <summary>Shows one shared string on a property, bound to the display language when an owner is given.</summary>
    /// <param name="localization">The window's language owner, or null to set the shared English text once.</param>
    /// <param name="target">The element.</param>
    /// <param name="property">The display property.</param>
    /// <param name="key">The shared resource key.</param>
    internal static void Display(LocalizationController? localization, DependencyObject target,
        DependencyProperty property, string key)
    {
        if (localization is null)
        {
            target.SetValue(property, Strings(null).GetString(key));
        }
        else
        {
            localization.Bind(target, property, _ => Strings(localization).GetString(key));
        }
    }

    /// <summary>Binds the overlays' captions to the window's language owner, as the presenter does for its controls.</summary>
    /// <param name="localization">The owner, or null for the shared English text.</param>
    internal void SetLocalization(LocalizationController? localization)
    {
        _localization = localization;
        _retired = false;
        Options.Localize(localization);
        Statistics.Relocalize(localization);
        ControlsHelpStrip.Localize(localization);
        ApplyState();
    }

    /// <summary>Shows a newly adopted scene's statistics in the top strip.</summary>
    /// <param name="caption">The document name.</param>
    /// <param name="statistics">What the adopted scene draws at rest.</param>
    internal void BindStatistics(string caption, SceneDrawStatistics statistics)
    {
        Statistics.Show(caption, statistics, _localization);
        ApplyState();
    }

    /// <summary>Removes the statistics and hides the top strip until the next adoption.</summary>
    internal void ClearStatistics()
    {
        Statistics.Clear(_localization);
        ApplyState();
    }

    /// <summary>
    ///     Clears the statistics, then releases every display binding the stage made through the window's language
    ///     owner as the presenter retires: the help text, both strips' names, both chevrons' names and tooltips and the
    ///     Overlays button's texts keep their current values and the owner is forgotten. Until the next
    ///     <see cref="SetLocalization" />, the help text is not rebound, so nothing renders in another language.
    /// </summary>
    internal void Retire()
    {
        ClearStatistics();
        if (_localization is { } owner)
        {
            owner.SetRaw(ControlsHelpText, TextBlock.TextProperty, ControlsHelpText.Text);
            Options.Release(owner);
        }

        StatisticsStrip.Release();
        ControlsHelpStrip.Release();
        _localization = null;
        _helpOwner = null;
        _retired = true;
    }

    /// <summary>Switches between the viewport and the map; neither strip shows over the map.</summary>
    /// <param name="mapMode">Whether the map is shown instead of the viewport.</param>
    internal void SetMapMode(bool mapMode)
    {
        if (mapMode && _map is null)
        {
            throw new InvalidOperationException("This native-only overlay stage has no map.");
        }

        if (_mapMode == mapMode)
        {
            return;
        }

        _mapMode = mapMode;
        ApplyState();
        InvalidateMeasure();
    }

    /// <summary>Shows the owning presenter's truthful help instead of the model preview's default prompt.</summary>
    /// <param name="resourceKey">A shared catalog key, or null to restore the automatic model-preview help.</param>
    internal void SetControlsHelp(string? resourceKey)
    {
        if (resourceKey is not null)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(resourceKey);
        }

        if (string.Equals(_presenterHelpKey, resourceKey, StringComparison.Ordinal))
        {
            return;
        }

        _presenterHelpKey = resourceKey;
        ApplyState();
    }

    /// <summary>Hides the strips and dismisses their menu while the owning source or pane is not presenting.</summary>
    /// <param name="active">Whether the exact current source is actively presented.</param>
    internal void SetPresentationActive(bool active)
    {
        if (_presentationActive == active)
        {
            return;
        }

        _presentationActive = active;
        if (!active)
        {
            OptionsButton.Flyout?.Hide();
        }

        ApplyState();
    }

    /// <summary>Shows or hides the strips.</summary>
    /// <param name="visibility">The strips' state.</param>
    internal void SetVisibility(SceneOverlayVisibility visibility)
    {
        _visibility = visibility;
        ApplyState();
    }

    /// <summary>
    ///     Places the preview's on-picture commands over the viewport's top right corner, below the Statistics strip.
    /// </summary>
    /// <param name="corner">The commands' panel, without a parent; the preview shows and hides it.</param>
    /// <exception cref="ArgumentNullException">The panel is null.</exception>
    /// <exception cref="InvalidOperationException">The stage already holds on-picture commands.</exception>
    internal void SetCorner(FrameworkElement corner)
    {
        ArgumentNullException.ThrowIfNull(corner);
        if (_corner is not null)
        {
            throw new InvalidOperationException("This overlay stage already holds its on-picture commands.");
        }

        _corner = corner;
        Canvas.SetZIndex(corner, 1);
        // After the Statistics strip and before the viewport, so keyboard focus still follows the screen downwards.
        Children.Insert(1, corner);
        InvalidateMeasure();
    }

    /// <summary>
    ///     Measures the viewport and the map, then each strip at the width basis and the expanded cap, then the
    ///     on-picture commands at the width they may take.
    /// </summary>
    /// <param name="availableSize">The host's constraint.</param>
    /// <returns>The viewport's desired size, or the map's in map mode; never the strips' or the commands'.</returns>
    protected override Size MeasureOverride(Size availableSize)
    {
        _view.Measure(availableSize);
        _map?.Measure(availableSize);
        var desired = _mapMode && _map is not null ? _map.DesiredSize : _view.DesiredSize;
        _available = availableSize;
        _basis = new Size(SceneOverlayStripLayout.LayoutBasis(availableSize.Width, _arranged?.Width, desired.Width),
            SceneOverlayStripLayout.LayoutBasis(availableSize.Height, _arranged?.Height, desired.Height));
        var strip = new Size(_basis.Width, SceneOverlayStripLayout.ExpandedHeightLimit(_basis.Height));
        StatisticsStrip.Measure(strip);
        ControlsHelpStrip.Measure(strip);
        _corner?.Measure(new Size(SceneOverlayCornerLayout.AvailableWidth(_basis.Width), double.PositiveInfinity));
        return desired;
    }

    /// <summary>
    ///     Arranges the viewport and the map over the whole stage, the strips along its top and bottom edges and the
    ///     on-picture commands between them at the right edge, then corrects a basis an unbounded measure guessed.
    /// </summary>
    /// <param name="finalSize">The stage's size.</param>
    /// <returns>The same size.</returns>
    protected override Size ArrangeOverride(Size finalSize)
    {
        var whole = new Rect(0, 0, finalSize.Width, finalSize.Height);
        _view.Arrange(whole);
        _map?.Arrange(whole);
        var top = Math.Min(StatisticsStrip.LayoutHeight, finalSize.Height);
        StatisticsStrip.Arrange(new Rect(0, 0, finalSize.Width, top));
        var bottom = Math.Min(ControlsHelpStrip.LayoutHeight, finalSize.Height);
        ControlsHelpStrip.Arrange(new Rect(0, finalSize.Height - bottom, finalSize.Width, bottom));
        if (_corner is { } corner)
        {
            // A collapsed strip keeps the height it last showed at, so only a shown strip moves or limits the commands.
            var above = StatisticsStrip.Visibility == Visibility.Visible ? top : 0;
            var below = ControlsHelpStrip.Visibility == Visibility.Visible ? bottom : 0;
            var width = SceneOverlayCornerLayout.Width(finalSize.Width, corner.DesiredSize.Width);
            corner.Arrange(new Rect(SceneOverlayCornerLayout.Left(finalSize.Width, width),
                SceneOverlayCornerLayout.Top(above), width,
                SceneOverlayCornerLayout.Height(finalSize.Height, above, below, corner.DesiredSize.Height)));
        }

        var moved = SceneOverlayStripLayout.NeedsRemeasure(_available.Width, _basis.Width, finalSize.Width) ||
                    SceneOverlayStripLayout.NeedsRemeasure(_available.Height, _basis.Height, finalSize.Height);
        _arranged = finalSize;
        if (moved)
        {
            InvalidateMeasure();
        }

        return finalSize;
    }

    /// <summary>
    ///     Applies the help text's key, the strips' visibility and the menu's checks, each only when it differs from
    ///     what is shown; a retired stage keeps its help text until it is localized again.
    /// </summary>
    private void ApplyState()
    {
        var key = _presenterHelpKey;
        if (key is null)
        {
            var snapshot = _view.Snapshot;
            key = NativeSceneControlsHelp.DefaultResourceKey(
                snapshot.IsSourceCurrent && snapshot.AuthoredCameraNodeIndex.HasValue);
        }

        var rebind = !string.Equals(key, _helpKey, StringComparison.Ordinal) ||
                     !ReferenceEquals(_helpOwner, _localization);
        if (rebind && !_retired)
        {
            _helpKey = key;
            _helpOwner = _localization;
            Display(_localization, ControlsHelpText, TextBlock.TextProperty, key);
        }

        ApplyStripVisibility(StatisticsStrip,
            _presentationActive && _visibility.ShowStatistics && !_mapMode && Statistics.HasStatistics);
        ApplyStripVisibility(ControlsHelpStrip,
            _presentationActive && _visibility.ShowControlsHelp && !_mapMode && ViewportShown);
        if (StatisticsItem.IsChecked != _visibility.ShowStatistics ||
            ControlsHelpItem.IsChecked != _visibility.ShowControlsHelp)
        {
            Options.SetChecked(_visibility);
        }
    }

    /// <summary>
    ///     Shows or hides one strip when its state changes; a strip whose chevron holds keyboard focus first gives it
    ///     to the mounted viewport while the viewport is shown.
    /// </summary>
    /// <param name="strip">The strip.</param>
    /// <param name="shown">Whether it is to be shown.</param>
    /// <remarks>
    ///     A collapsed viewport cannot take focus: in map mode the view collapses before the strips hide, so WinUI
    ///     moves focus there.
    /// </remarks>
    private void ApplyStripVisibility(NativeSceneOverlayStrip strip, bool shown)
    {
        var visibility = shown ? Visibility.Visible : Visibility.Collapsed;
        if (strip.Visibility == visibility)
        {
            return;
        }

        if (!shown && ViewportShown && strip.Chevron.FocusState != FocusState.Unfocused)
        {
            MountedViewport()?.Focus(FocusState.Programmatic);
        }

        strip.Visibility = visibility;
    }

    /// <summary>Gets the viewport mounted in the view, the control that takes keyboard focus.</summary>
    /// <returns>The viewport, or null while none is mounted.</returns>
    private Control? MountedViewport()
    {
        return _view.Content as NativeViewport;
    }

    /// <summary>Makes the help the help text of the view and of its mounted viewport.</summary>
    private void ApplyHelpText()
    {
        var help = ControlsHelpText.Text;
        AutomationProperties.SetHelpText(_view, help);
        if (MountedViewport() is { } viewport)
        {
            AutomationProperties.SetHelpText(viewport, help);
        }
    }

    /// <summary>Carries a new help text onto the view and its viewport.</summary>
    /// <param name="sender">The help text.</param>
    /// <param name="property">Its text property.</param>
    private void OnHelpTextChanged(DependencyObject sender, DependencyProperty property)
    {
        ApplyHelpText();
        HelpTextChanged?.Invoke(this, EventArgs.Empty);
    }

    /// <summary>Gives a newly mounted viewport the help text and shows or hides the help strip with it.</summary>
    /// <param name="sender">The view.</param>
    /// <param name="property">Its content property.</param>
    private void OnViewContentChanged(DependencyObject sender, DependencyProperty property)
    {
        ApplyHelpText();
        ApplyState();
    }

    /// <summary>Shows or hides the help strip with the view.</summary>
    /// <param name="sender">The view.</param>
    /// <param name="property">Its visibility property.</param>
    private void OnViewVisibilityChanged(DependencyObject sender, DependencyProperty property)
    {
        ApplyState();
    }

    /// <summary>Follows an authored camera's help and a retired source on the view's state changes.</summary>
    /// <param name="sender">The view.</param>
    /// <param name="args">Unused.</param>
    private void OnViewStateChanged(object? sender, EventArgs args)
    {
        ApplyState();
    }
}
