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
///     <para>
///         A host that wants the picture first, as BethesdaMultitool lays its preview out, opts in (owner request,
///         December 7, 2026; nothing changes for a host that makes none of these calls).
///         <see cref="MoveCommandsOntoPicture" /> places the wireframe toggle and the Overlays button over the
///         viewport's top right corner, below the Statistics strip; <see cref="DetachCameraControls" /> and
///         <see cref="NativeSceneRenderControls.DetachCaptureCommand" /> give the camera commands and the Save image
///         command to the host, which shows them elsewhere, for instance in a
///         <see cref="SceneRenderPane" />. After the first of these calls the row above the viewport takes room only
///         while one of the commands left in it is shown, so a preview whose view mode and scene selectors are hidden
///         has nothing above its picture. Keyboard focus then goes from the row, while it shows, to the Statistics
///         chevron, the wireframe toggle, the Overlays button, the viewport, the help chevron and the rows below.
///     </para>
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

    private readonly ResponsiveCommandPanel _commands = new() { Margin = new Thickness(0, 0, 0, 8) };
    private readonly ContentControl _inlineAnimationHost = new()
    {
        HorizontalContentAlignment = HorizontalAlignment.Stretch,
        IsTabStop = false
    };
    private ContentControl _animationHost;
    private bool _changingOverlays;
    private ResponsiveCommandPanel? _corner;
    private ResponsiveCommandPanel? _hostCommands;
    private bool _showsMap;
    private bool _watchesCommandRow;
    private FrameworkElement? _wireframe;

    /// <summary>Creates the retained native layout without opening a source or allocating a graphics device.</summary>
    public NativeScenePreview()
    {
        _animationHost = _inlineAnimationHost;
        var layout = new Grid { RowSpacing = 4 };
        layout.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        layout.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
        layout.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        layout.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        layout.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        // The host's message below a picture; empty while it lies in the viewport's place or is hidden.
        layout.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        ViewMode.Items.Add(SceneModeItem);
        ViewMode.Items.Add(MapModeItem);
        ViewMode.SelectedIndex = 0;
        _commands.Children.Add(ViewMode);
        _commands.Children.Add(SceneSelector);
        _commands.Children.Add(CameraControls);
        RenderControls.VerticalAlignment = VerticalAlignment.Top;
        _commands.Children.Add(RenderControls);
        Overlay = new NativeSceneOverlayStage(View, Map, SetOverlayVisibility);
        Overlay.OptionsButton.VerticalAlignment = VerticalAlignment.Top;
        _commands.Children.Add(Overlay.OptionsButton);
        AnimationControls.Margin = new Thickness(0, 8, 0, 0);
        AnimationControls.Visibility = Visibility.Collapsed;
        InspectionControls.Margin = new Thickness(0, 8, 0, 0);
        InspectionControls.ShowsIdlePrompt = false;
        InspectionControls.ShowsAuthoredCameraPrompt = !ShowControlsHelp;
        // Kept for hosts that place the unplaced diagnostic summary in their own layout.
        DiagnosticControls.Margin = new Thickness(0, 0, 0, 8);
        Grid.SetRow(Overlay, 1);
        _inlineAnimationHost.Content = AnimationControls;
        Grid.SetRow(_inlineAnimationHost, 2);
        Grid.SetRow(InspectionControls, 3);
        Grid.SetRow(Map.InspectionPanel, 3);
        Map.InspectionPanel.Visibility = Visibility.Collapsed;
        Map.InspectionPanel.Margin = new Thickness(0, 8, 0, 0);
        var messages = new StackPanel();
        messages.Children.Add(MapMessage);
        messages.Children.Add(SceneSelectionMessage);
        Grid.SetRow(messages, 4);
        MessagePanel = new NativeScenePreviewMessagePanel(this, View, Map, 1, 5);
        layout.Children.Add(_commands);
        layout.Children.Add(Overlay);
        layout.Children.Add(MessagePanel.Root);
        layout.Children.Add(_inlineAnimationHost);
        layout.Children.Add(InspectionControls);
        layout.Children.Add(Map.InspectionPanel);
        layout.Children.Add(messages);
        Content = layout;
        Overlay.KeyDown += OnOverlayKeyDown;
        Overlay.HelpTextChanged += OnOverlayHelpTextChanged;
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

    /// <summary>Places the retained animation controls in an empty host, or returns them below the viewport.</summary>
    /// <param name="host">An empty content slot on this UI thread, or null for inline placement.</param>
    /// <remarks>The control, bindings, visibility and automation identities follow it. Leave the active slot's content
    /// owned by this preview until it has been restored or moved again.</remarks>
    /// <exception cref="InvalidOperationException">Either content slot is owned by someone else.</exception>
    public void SetAnimationHost(ContentControl? host)
    {
        var destination = host ?? _inlineAnimationHost;
        if (ReferenceEquals(destination, _animationHost))
        {
            return;
        }
        if (destination.Content is not null || !ReferenceEquals(_animationHost.Content, AnimationControls))
        {
            throw new InvalidOperationException("The animation content slots must be owned by this preview.");
        }

        _animationHost.Content = null;
        try
        {
            destination.Content = AnimationControls;
        }
        catch
        {
            _animationHost.Content = AnimationControls;
            throw;
        }
        _animationHost = destination;
    }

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
    ///     A viewer preference: hiding the strip leaves the Overlays button where it is, changes nothing drawn and
    ///     never resizes the viewport.
    /// </remarks>
    public bool ShowControlsHelp
    {
        get => (bool)GetValue(ShowControlsHelpProperty);
        set => SetValue(ShowControlsHelpProperty, value);
    }

    /// <summary>
    ///     Gets the controls help for the current camera in the current language: the text of the help strip, which a
    ///     host that turns <see cref="ShowControlsHelp" /> off may show in its own layout instead.
    /// </summary>
    public string ControlsHelpText => Overlay.ControlsHelpText.Text;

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

    /// <summary>Gets the host's message, placed in the viewport's row or the last row; the presenter clears it.</summary>
    internal NativeScenePreviewMessagePanel MessagePanel { get; }

    /// <summary>Gets the message the host set and no adoption has cleared since, or null.</summary>
    public ScenePreviewMessage? Message => MessagePanel.Current;

    /// <summary>
    ///     Shows why there is no picture, which parts the picture leaves out, or that a picture is on its way; null
    ///     removes the message.
    /// </summary>
    /// <param name="message">The message, its texts in the window's display language, or null.</param>
    /// <remarks>
    ///     Placed by <see cref="ScenePreviewMessageLayout" />, never over the render; an equal message changes nothing.
    ///     Every adoption clears it, a scene choice included. Use on the owning UI thread, with or without a presenter.
    /// </remarks>
    public void SetMessage(ScenePreviewMessage? message) => MessagePanel.Show(message);

    /// <summary>
    ///     The prefix before .Viewport, .Camera, .Render, .Animation, .Inspection, the overlay identities
    ///     (.Statistics with .Caption, .Values and .Expand, .ControlsHelp with .Text and .Expand, and .Overlays with
    ///     .Statistics and .ControlsHelp) and .Message with .Summary, .Reason, .NotDrawn and .Loading; source state is
    ///     unaffected.
    /// </summary>
    /// <remarks>
    ///     After <see cref="MoveCommandsOntoPicture" /> the prefix also stands before .Corner, the on-picture commands,
    ///     and before .Wireframe, the toggle there, which is "SceneRender.Wireframe" while it lies in the command row.
    /// </remarks>
    public string AutomationPrefix
    {
        get => (string)GetValue(AutomationPrefixProperty);
        set => SetValue(AutomationPrefixProperty, value);
    }

    /// <summary>
    ///     Gets whether <see cref="MoveCommandsOntoPicture" /> placed the wireframe toggle and the Overlays button over
    ///     the viewport.
    /// </summary>
    public bool CommandsOnPicture => _corner is not null;

    /// <summary>
    ///     Raised once after <see cref="ShowStatistics" />, <see cref="ShowControlsHelp" /> or both changed.
    /// </summary>
    /// <remarks>
    ///     Raised for every change, whether the host, the Overlays menu or the H key made it; a host that persists the
    ///     choice compares the values with the ones it stored.
    /// </remarks>
    public event EventHandler? OverlayVisibilityChanged;

    /// <summary>Raised after <see cref="ControlsHelpText" /> changed, as for an authored camera or another language.</summary>
    public event EventHandler? ControlsHelpChanged;

    /// <summary>
    ///     Moves the wireframe toggle and the Overlays button out of the row above the viewport and onto the picture:
    ///     over the viewport's top right corner, below the Statistics strip.
    /// </summary>
    /// <remarks>
    ///     One way; repeated calls change nothing. The toggle and the button keep their owners, captions and state; the
    ///     toggle's automation identifier becomes the prefix with .Wireframe, and both lie in a panel identified by the
    ///     prefix with .Corner, which is hidden while the map shows. From this call on the row above the viewport takes
    ///     room only while one of the commands left in it is shown. Call it on the owning UI thread, at any time before
    ///     or after a source is shown.
    /// </remarks>
    /// <exception cref="InvalidOperationException">
    ///     The host already took the wireframe toggle with
    ///     <see cref="NativeSceneRenderControls.DetachWireframeToggle" /> and placed it in its own layout.
    /// </exception>
    public void MoveCommandsOntoPicture()
    {
        if (_corner is not null)
        {
            return;
        }
        if (_hostCommands is not null)
        {
            throw new InvalidOperationException(
                "The wireframe toggle and the Overlays button already lie in the host's command row.");
        }

        var wireframe = RenderControls.DetachWireframeToggle();
        if (wireframe.Parent is not null)
        {
            throw new InvalidOperationException(
                "The wireframe toggle already lies in the host's layout and cannot move onto the picture.");
        }

        _commands.Children.Remove(Overlay.OptionsButton);
        var corner = new ResponsiveCommandPanel
        {
            Visibility = _showsMap ? Visibility.Collapsed : Visibility.Visible
        };
        corner.Children.Add(wireframe);
        corner.Children.Add(Overlay.OptionsButton);
        _wireframe = wireframe;
        _corner = corner;
        Overlay.SetCorner(corner);
        ApplyAutomationPrefix();
        WatchCommandRow();
    }

    /// <summary>
    ///     Moves the camera commands out of the row above the viewport, for a host that places them elsewhere, such as
    ///     a render pane beside the preview.
    /// </summary>
    /// <returns><see cref="CameraControls" />; repeated calls return the same control.</returns>
    /// <remarks>
    ///     The presenter keeps the control bound, localized and disposed, and the preview still hides it while the map
    ///     shows. Place the returned control once; it is not returned to this preview. From this call on the row above
    ///     the viewport takes room only while one of the commands left in it is shown. A host that does not call this
    ///     keeps the camera commands above the picture.
    /// </remarks>
    public FrameworkElement DetachCameraControls()
    {
        _commands.Children.Remove(CameraControls);
        WatchCommandRow();
        return CameraControls;
    }

    /// <summary>
    ///     Moves the wireframe toggle and the Overlays button out of the row above the viewport, for a host that places
    ///     them at the end of its own command row rather than over the picture.
    /// </summary>
    /// <returns>A panel holding the toggle, then the button; repeated calls return the same panel.</returns>
    /// <remarks>
    ///     The toggle and the button keep their owners, captions and state, and the preview hides the panel while the
    ///     map shows. The toggle's automation identifier becomes the prefix with .Wireframe and the panel's the prefix
    ///     with .PictureCommands. Place the returned panel once; it is not returned to this preview. From this call on
    ///     the row above the viewport takes room only while one of the commands left in it is shown.
    /// </remarks>
    /// <exception cref="InvalidOperationException">
    ///     <see cref="MoveCommandsOntoPicture" /> already placed them over the viewport, or the host already took the
    ///     wireframe toggle with <see cref="NativeSceneRenderControls.DetachWireframeToggle" />.
    /// </exception>
    public FrameworkElement DetachPictureCommands()
    {
        if (_hostCommands is not null)
        {
            return _hostCommands;
        }
        if (_corner is not null)
        {
            throw new InvalidOperationException(
                "The wireframe toggle and the Overlays button already lie over the picture.");
        }

        var wireframe = RenderControls.DetachWireframeToggle();
        if (wireframe.Parent is not null)
        {
            throw new InvalidOperationException(
                "The wireframe toggle already lies in the host's layout and cannot move with the Overlays button.");
        }

        _commands.Children.Remove(Overlay.OptionsButton);
        var commands = new ResponsiveCommandPanel
        {
            Visibility = _showsMap ? Visibility.Collapsed : Visibility.Visible
        };
        commands.Children.Add(wireframe);
        commands.Children.Add(Overlay.OptionsButton);
        _wireframe = wireframe;
        _hostCommands = commands;
        ApplyAutomationPrefix();
        WatchCommandRow();
        return commands;
    }

    /// <summary>
    ///     Moves the choice between the scene and the map out of the row above the viewport, for a host whose own
    ///     controls already make that choice, such as a page with its own 2D and 3D tabs.
    /// </summary>
    /// <returns><see cref="ViewMode" />; repeated calls return the same control.</returns>
    /// <remarks>
    ///     The presenter keeps the control bound, localized and shown or hidden as before, and resets it to the scene for
    ///     each new source. A host may place it once or leave it out of its layout; left out, the preview stays on the
    ///     scene. From this call on the row above the viewport takes room only while one of the commands left in it is
    ///     shown.
    /// </remarks>
    public ComboBox DetachViewMode()
    {
        _commands.Children.Remove(ViewMode);
        WatchCommandRow();
        return ViewMode;
    }

    /// <summary>Switches retained native controls without replacing the scene, map or their owners.</summary>
    /// <param name="showMap">True presents the map and its inspector; false presents the existing scene controls.</param>
    /// <param name="hasAnimation">Whether this adopted scene has implemented animation controls.</param>
    internal void SetMapMode(bool showMap, bool hasAnimation)
    {
        _showsMap = showMap;
        View.Visibility = showMap ? Visibility.Collapsed : Visibility.Visible;
        CameraControls.Visibility = showMap ? Visibility.Collapsed : Visibility.Visible;
        // Render controls whose commands the host took show nothing and take no room in the row.
        RenderControls.Visibility =
            showMap || !RenderControls.HoldsCommands ? Visibility.Collapsed : Visibility.Visible;
        Overlay.OptionsButton.Visibility = CameraControls.Visibility;
        if (_corner is not null)
        {
            _corner.Visibility = CameraControls.Visibility;
        }
        if (_hostCommands is not null)
        {
            _hostCommands.Visibility = CameraControls.Visibility;
        }

        AnimationControls.Visibility = !showMap && hasAnimation ? Visibility.Visible : Visibility.Collapsed;
        InspectionControls.Visibility = showMap ? Visibility.Collapsed : Visibility.Visible;
        Map.Visibility = showMap ? Visibility.Visible : Visibility.Collapsed;
        Map.InspectionPanel.Visibility = Map.Visibility;
        Overlay.SetMapMode(showMap);
    }

    /// <summary>
    ///     Starts showing the row above the viewport only while it holds a shown command; the first call that takes a
    ///     command out of the row starts it, so a host that takes none keeps the row as it always was.
    /// </summary>
    private void WatchCommandRow()
    {
        if (!_watchesCommandRow)
        {
            _watchesCommandRow = true;
            // Every command the row can hold; one that was moved elsewhere is ignored when the row is read.
            foreach (var command in new UIElement[]
                         { ViewMode, SceneSelector, CameraControls, RenderControls, Overlay.OptionsButton })
            {
                command.RegisterPropertyChangedCallback(VisibilityProperty, OnCommandVisibilityChanged);
            }
        }

        ApplyCommandRowVisibility();
    }

    /// <summary>Shows or collapses the row above the viewport when one of its commands shows or hides.</summary>
    /// <param name="sender">The command.</param>
    /// <param name="property">Its visibility property.</param>
    private void OnCommandVisibilityChanged(DependencyObject sender, DependencyProperty property)
    {
        ApplyCommandRowVisibility();
    }

    /// <summary>Collapses the row above the viewport, with its margin, while none of its commands is shown.</summary>
    private void ApplyCommandRowVisibility()
    {
        var shown = false;
        foreach (var command in _commands.Children)
        {
            shown |= command.Visibility == Visibility.Visible;
        }

        _commands.Visibility = shown ? Visibility.Visible : Visibility.Collapsed;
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

    /// <summary>Passes a new help text on to the host.</summary>
    /// <param name="sender">The overlay stage.</param>
    /// <param name="args">Unused.</param>
    private void OnOverlayHelpTextChanged(object? sender, EventArgs args)
    {
        ControlsHelpChanged?.Invoke(this, EventArgs.Empty);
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
        MessagePanel.ApplyAutomationPrefix(prefix);
        if (_corner is not null && _wireframe is not null)
        {
            AutomationProperties.SetAutomationId(_corner, prefix + ".Corner");
            AutomationProperties.SetAutomationId(_wireframe, prefix + ".Wireframe");
        }
        if (_hostCommands is not null && _wireframe is not null)
        {
            AutomationProperties.SetAutomationId(_hostCommands, prefix + ".PictureCommands");
            AutomationProperties.SetAutomationId(_wireframe, prefix + ".Wireframe");
        }
    }
}
