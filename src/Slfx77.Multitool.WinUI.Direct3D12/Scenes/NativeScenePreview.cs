using Windows.System;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Slfx77.Multitool.Core.Presentation;
using Slfx77.Multitool.WinUI.Layout;
using Slfx77.Multitool.WinUI.Maps;
using Slfx77.Multitool.WinUI.Rendering;

namespace Slfx77.Multitool.WinUI.Direct3D12.Scenes;

/// <summary>Native camera, viewport, animation and inspection layout shared by model and level previews.</summary>
/// <remarks>
///     The view mode, scene, camera and render commands lie in a row above the viewport, ending with the Overlays
///     button; the animation controls, the inspection row and the messages lie below it. Nothing interactive lies over
///     the render but two small chevrons. Over the viewport's top edge a one-line Statistics strip shows the document
///     name and what its scene draws (<see cref="ShowStatistics" />); over its bottom edge a one-line strip shows the
///     controls help, the text explaining the camera's mouse actions (<see cref="ShowControlsHelp" />), both on a
///     slightly darkened background. A strip whose text does not fit on its line trims it and shows a chevron that
///     expands the strip to every line, up to 40% of the viewport, and collapses it again. The Overlays menu and H in
///     the focused viewport or on a focused chevron hide and show the strips; Shared never persists the choice
///     (<see cref="OverlayVisibilityChanged" />). The control measures as it did before the strips, and the strips
///     never change the viewport's size or the camera aspect; frame captures read the native frame without them. The
///     inspection row keeps its height while nothing is selected and stays empty then, so a pick never resizes the
///     viewport; while the controls help strip is hidden, the row says when an authored camera is followed, which the
///     strip says otherwise. Keyboard focus follows the screen from top to bottom: the commands with the Overlays
///     button, the Statistics chevron, the viewport, the help chevron, then the rows below.
///     <see cref="DiagnosticControls" /> stays bound by the presenter but is not placed; a host that wants the notes
///     summary on screen places it in its own layout. This composition owns no session or presentation lifecycle. Its
///     presenter retires the exposed controls.
/// </remarks>
public sealed class NativeScenePreview : UserControl
{
    /// <summary>Identifies the optional prefix used for stable application-specific automation identifiers.</summary>
    public static readonly DependencyProperty AutomationPrefixProperty = DependencyProperty.Register(
        nameof(AutomationPrefix), typeof(string), typeof(NativeScenePreview),
        new PropertyMetadata("Scene.Native", OnAutomationPrefixChanged));

    /// <summary>Identifies <see cref="ShowStatistics" />.</summary>
    public static readonly DependencyProperty ShowStatisticsProperty = DependencyProperty.Register(
        nameof(ShowStatistics), typeof(bool), typeof(NativeScenePreview),
        new PropertyMetadata(true, OnOverlayVisibilityChanged));

    /// <summary>Identifies <see cref="ShowControlsHelp" />.</summary>
    public static readonly DependencyProperty ShowControlsHelpProperty = DependencyProperty.Register(
        nameof(ShowControlsHelp), typeof(bool), typeof(NativeScenePreview),
        new PropertyMetadata(true, OnOverlayVisibilityChanged));

    private bool _changingOverlays;

    /// <summary>Creates the retained native layout without opening a source or allocating a graphics device.</summary>
    public NativeScenePreview()
    {
        var layout = new Grid();
        layout.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        layout.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
        layout.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        layout.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        layout.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        var commands = new ResponsiveCommandPanel { Margin = new Thickness(0, 0, 0, 8) };
        ViewMode.Items.Add(SceneModeItem);
        ViewMode.Items.Add(MapModeItem);
        ViewMode.SelectedIndex = 0;
        commands.Children.Add(ViewMode);
        commands.Children.Add(SceneSelector);
        commands.Children.Add(CameraControls);
        RenderControls.VerticalAlignment = VerticalAlignment.Top;
        commands.Children.Add(RenderControls);
        Overlay = new NativeSceneOverlayStage(View, Map, SetOverlayVisibility);
        Overlay.OptionsButton.VerticalAlignment = VerticalAlignment.Top;
        commands.Children.Add(Overlay.OptionsButton);
        AnimationControls.Margin = new Thickness(0, 8, 0, 0);
        AnimationControls.Visibility = Visibility.Collapsed;
        InspectionControls.Margin = new Thickness(0, 8, 0, 0);
        InspectionControls.ShowsIdlePrompt = false;
        InspectionControls.ShowsAuthoredCameraPrompt = !ShowControlsHelp;
        // Kept for hosts that place the unplaced diagnostic summary in their own layout.
        DiagnosticControls.Margin = new Thickness(0, 0, 0, 8);
        Grid.SetRow(Overlay, 1);
        Grid.SetRow(AnimationControls, 2);
        Grid.SetRow(InspectionControls, 3);
        Grid.SetRow(Map.InspectionPanel, 3);
        Map.InspectionPanel.Visibility = Visibility.Collapsed;
        Map.InspectionPanel.Margin = new Thickness(0, 8, 0, 0);
        var messages = new StackPanel();
        messages.Children.Add(MapMessage);
        messages.Children.Add(SceneSelectionMessage);
        Grid.SetRow(messages, 4);
        layout.Children.Add(commands);
        layout.Children.Add(Overlay);
        layout.Children.Add(AnimationControls);
        layout.Children.Add(InspectionControls);
        layout.Children.Add(Map.InspectionPanel);
        layout.Children.Add(messages);
        Content = layout;
        Overlay.KeyDown += OnOverlayKeyDown;
        ApplyAutomationPrefix();
    }

    /// <summary>The existing native viewport whose lifetime belongs to the presenter.</summary>
    public NativeSceneView View { get; } = new();

    /// <summary>The shared camera command controls bound to the presenter's input owner.</summary>
    public NativeSceneCameraControls CameraControls { get; } = new();

    /// <summary>The shared fill controls borrowing the same source and renderer as the viewport.</summary>
    public NativeSceneRenderControls RenderControls { get; } = new();

    /// <summary>The shared animation controls bound to the adopted native source.</summary>
    public NativeSceneAnimationControls AnimationControls { get; } = new();

    /// <summary>The retained shared inspection panel borrowing the view's selection and history.</summary>
    /// <remarks>
    ///     Below the viewport; its idle prompt is not shown (<c>ShowsIdlePrompt</c> false), because the controls help
    ///     strip shows the help, and it says that an authored camera is followed only while that strip is hidden
    ///     (<c>ShowsAuthoredCameraPrompt</c>).
    /// </remarks>
    public NativeSceneInspectionControls InspectionControls { get; } = new();

    /// <summary>The retained shared warning panel for incomplete scenes, with presenter-owned binding and disposal.</summary>
    /// <remarks>
    ///     Not placed in this layout (owner request, October 2026: no notes over the preview). The presenter still binds,
    ///     localizes and disposes it; a host that wants the summary on screen places this control in its own layout.
    /// </remarks>
    public NativeSceneDiagnosticControls DiagnosticControls { get; } = new();

    /// <summary>The persistent summary text retained for text-only constructor compatibility.</summary>
    public TextBlock InspectionText => InspectionControls.SummaryText;

    /// <summary>Optional native map/scene mode selection; the presenter supplies capability and localization.</summary>
    public ComboBox ViewMode { get; } = new() { MinWidth = 96, Visibility = Visibility.Collapsed };

    /// <summary>Selects admitted roots within one retained multi-scene document in the existing command row.</summary>
    public ComboBox SceneSelector { get; } =
        new() { MinWidth = 140, MaxWidth = 240, Visibility = Visibility.Collapsed };

    /// <summary>The retained native map borrowing copied geometry and the current scene's inspection domain.</summary>
    public MapPreviewControl Map { get; } = new() { Visibility = Visibility.Collapsed };

    /// <summary>
    ///     Gets or sets whether the Statistics strip over the top of the viewport is shown; true by default.
    /// </summary>
    /// <remarks>A viewer preference: hiding the strip changes nothing drawn and never resizes the viewport.</remarks>
    public bool ShowStatistics
    {
        get => (bool)GetValue(ShowStatisticsProperty);
        set => SetValue(ShowStatisticsProperty, value);
    }

    /// <summary>
    ///     Gets or sets whether the controls help strip over the bottom of the viewport is shown; true by default.
    /// </summary>
    /// <remarks>
    ///     A viewer preference: hiding the strip leaves the Overlays button in the command row, changes nothing drawn
    ///     and never resizes the viewport.
    /// </remarks>
    public bool ShowControlsHelp
    {
        get => (bool)GetValue(ShowControlsHelpProperty);
        set => SetValue(ShowControlsHelpProperty, value);
    }

    /// <summary>Gets the ordinary 3D mode item without using its localized caption as an identifier.</summary>
    internal ComboBoxItem SceneModeItem { get; } = new();

    /// <summary>Gets the optional derived-map mode item without using its caption as an identifier.</summary>
    internal ComboBoxItem MapModeItem { get; } = new();

    /// <summary>Gets the retained workflow diagnostic for a map that exceeds its fidelity or size limits.</summary>
    internal TextBlock MapMessage { get; } =
        new() { TextWrapping = TextWrapping.Wrap, Visibility = Visibility.Collapsed };

    /// <summary>Reports a failed scene choice without discarding the document or its available choices.</summary>
    internal TextBlock SceneSelectionMessage { get; } =
        new() { TextWrapping = TextWrapping.Wrap, Visibility = Visibility.Collapsed };

    /// <summary>Gets the viewport and the map with the two strips over the viewport, and the Overlays button.</summary>
    internal NativeSceneOverlayStage Overlay { get; }

    /// <summary>
    ///     The prefix before .Viewport, .Camera, .Render, .Animation, .Inspection and the overlay identities
    ///     (.Statistics with .Caption, .Values and .Expand, .ControlsHelp with .Text and .Expand, and .Overlays with
    ///     .Statistics and .ControlsHelp); source state is unaffected.
    /// </summary>
    public string AutomationPrefix
    {
        get => (string)GetValue(AutomationPrefixProperty);
        set => SetValue(AutomationPrefixProperty, value);
    }

    /// <summary>
    ///     Raised once after <see cref="ShowStatistics" />, <see cref="ShowControlsHelp" /> or both changed.
    /// </summary>
    /// <remarks>
    ///     Raised for every change, whether the host, the Overlays menu or the H key made it; a host that persists the
    ///     choice compares the values with the ones it stored.
    /// </remarks>
    public event EventHandler? OverlayVisibilityChanged;

    /// <summary>Switches retained native controls without replacing the scene, map or their owners.</summary>
    /// <param name="showMap">True presents the map and its inspector; false presents the existing scene controls.</param>
    /// <param name="hasAnimation">Whether this adopted scene has implemented animation controls.</param>
    internal void SetMapMode(bool showMap, bool hasAnimation)
    {
        View.Visibility = showMap ? Visibility.Collapsed : Visibility.Visible;
        CameraControls.Visibility = showMap ? Visibility.Collapsed : Visibility.Visible;
        RenderControls.Visibility = showMap ? Visibility.Collapsed : Visibility.Visible;
        Overlay.OptionsButton.Visibility = CameraControls.Visibility;
        AnimationControls.Visibility = !showMap && hasAnimation ? Visibility.Visible : Visibility.Collapsed;
        InspectionControls.Visibility = showMap ? Visibility.Collapsed : Visibility.Visible;
        Map.Visibility = showMap ? Visibility.Visible : Visibility.Collapsed;
        Map.InspectionPanel.Visibility = Map.Visibility;
        Overlay.SetMapMode(showMap);
    }

    /// <summary>Updates only automation identities when the host assigns its workflow prefix.</summary>
    /// <param name="sender">The exact composition control.</param>
    /// <param name="args">The committed dependency-property change.</param>
    private static void OnAutomationPrefixChanged(DependencyObject sender, DependencyPropertyChangedEventArgs args)
    {
        ((NativeScenePreview)sender).ApplyAutomationPrefix();
    }

    /// <summary>Applies a strip's new state to the layout and reports it unless a combined change is in progress.</summary>
    /// <param name="sender">The exact composition control.</param>
    /// <param name="args">The committed dependency-property change.</param>
    private static void OnOverlayVisibilityChanged(DependencyObject sender, DependencyPropertyChangedEventArgs args)
    {
        ((NativeScenePreview)sender).ApplyOverlayVisibility();
    }

    /// <summary>
    ///     Shows the strips as the properties say, lets the inspection row say that an authored camera is followed
    ///     while the help strip cannot, and raises <see cref="OverlayVisibilityChanged" /> for one change.
    /// </summary>
    private void ApplyOverlayVisibility()
    {
        Overlay.SetVisibility(new SceneOverlayVisibility(ShowStatistics, ShowControlsHelp));
        InspectionControls.ShowsAuthoredCameraPrompt = !ShowControlsHelp;
        if (!_changingOverlays)
        {
            OverlayVisibilityChanged?.Invoke(this, EventArgs.Empty);
        }
    }

    /// <summary>Sets both strips at once, raising <see cref="OverlayVisibilityChanged" /> once when anything changed.</summary>
    /// <param name="visibility">The requested state, from the Overlays menu or the H key.</param>
    private void SetOverlayVisibility(SceneOverlayVisibility visibility)
    {
        if (visibility == new SceneOverlayVisibility(ShowStatistics, ShowControlsHelp))
        {
            // A menu item that asked for the current state still shows it.
            Overlay.SetVisibility(visibility);
            return;
        }

        _changingOverlays = true;
        try
        {
            ShowStatistics = visibility.ShowStatistics;
            ShowControlsHelp = visibility.ShowControlsHelp;
        }
        finally
        {
            _changingOverlays = false;
        }

        OverlayVisibilityChanged?.Invoke(this, EventArgs.Empty);
    }

    /// <summary>
    ///     Toggles both strips on H while the viewport or a strip's chevron has keyboard focus, with the capture
    ///     shortcut's admission: not handled, not a repeat, this window in the foreground and no Control, Alt or Shift
    ///     held.
    /// </summary>
    /// <param name="sender">The stage, which holds the viewport and both strips.</param>
    /// <param name="args">A routed key press from the viewport or a chevron.</param>
    /// <remarks>
    ///     H is no camera key, so it also works while an authored camera is followed. A focused chevron whose strip
    ///     hides gives focus to the viewport first.
    /// </remarks>
    private void OnOverlayKeyDown(object sender, KeyRoutedEventArgs args)
    {
        if (args.Handled || args.Key != VirtualKey.H || args.KeyStatus.WasKeyDown ||
            View.Content is not NativeViewport viewport || viewport.XamlRoot is not { } root ||
            !NativeSceneCameraFocus.IsForeground(root) || NativeSceneCameraFocus.IsKeyDown(VirtualKey.Control) ||
            NativeSceneCameraFocus.IsKeyDown(VirtualKey.Menu) ||
            NativeSceneCameraFocus.IsKeyDown(VirtualKey.Shift))
        {
            return;
        }

        var focused = FocusManager.GetFocusedElement(root);
        if (!ReferenceEquals(focused, viewport) && !ReferenceEquals(focused, viewport.Panel) &&
            !ReferenceEquals(focused, Overlay.StatisticsStrip.Chevron) &&
            !ReferenceEquals(focused, Overlay.ControlsHelpStrip.Chevron))
        {
            return;
        }

        args.Handled = true;
        SetOverlayVisibility(new SceneOverlayVisibility(ShowStatistics, ShowControlsHelp).Toggled());
    }

    /// <summary>Applies stable distinct identifiers to the retained native controls and the overlay strips.</summary>
    private void ApplyAutomationPrefix()
    {
        var prefix = AutomationPrefix;
        ArgumentException.ThrowIfNullOrWhiteSpace(prefix);
        AutomationProperties.SetAutomationId(View, prefix + ".Viewport");
        AutomationProperties.SetAutomationId(CameraControls, prefix + ".Camera");
        AutomationProperties.SetAutomationId(RenderControls, prefix + ".Render");
        AutomationProperties.SetAutomationId(AnimationControls, prefix + ".Animation");
        AutomationProperties.SetAutomationId(InspectionControls, prefix + ".InspectionControls");
        AutomationProperties.SetAutomationId(InspectionText, prefix + ".Inspection");
        AutomationProperties.SetAutomationId(ViewMode, prefix + ".ViewMode");
        AutomationProperties.SetAutomationId(SceneSelector, prefix + ".SceneSelector");
        AutomationProperties.SetAutomationId(SceneSelectionMessage, prefix + ".SceneSelectionMessage");
        AutomationProperties.SetAutomationId(SceneModeItem, prefix + ".ViewMode.Scene");
        AutomationProperties.SetAutomationId(MapModeItem, prefix + ".ViewMode.Map");
        AutomationProperties.SetAutomationId(Map, prefix + ".Map");
        AutomationProperties.SetAutomationId(MapMessage, prefix + ".MapMessage");
        AutomationProperties.SetAutomationId(Overlay.StatisticsStrip, prefix + ".Statistics");
        AutomationProperties.SetAutomationId(Overlay.StatisticsCaption, prefix + ".Statistics.Caption");
        AutomationProperties.SetAutomationId(Overlay.StatisticsValues, prefix + ".Statistics.Values");
        AutomationProperties.SetAutomationId(Overlay.StatisticsStrip.Chevron, prefix + ".Statistics.Expand");
        AutomationProperties.SetAutomationId(Overlay.ControlsHelpStrip, prefix + ".ControlsHelp");
        AutomationProperties.SetAutomationId(Overlay.ControlsHelpText, prefix + ".ControlsHelp.Text");
        AutomationProperties.SetAutomationId(Overlay.ControlsHelpStrip.Chevron, prefix + ".ControlsHelp.Expand");
        AutomationProperties.SetAutomationId(Overlay.OptionsButton, prefix + ".Overlays");
        AutomationProperties.SetAutomationId(Overlay.StatisticsItem, prefix + ".Overlays.Statistics");
        AutomationProperties.SetAutomationId(Overlay.ControlsHelpItem, prefix + ".Overlays.ControlsHelp");
    }
}
