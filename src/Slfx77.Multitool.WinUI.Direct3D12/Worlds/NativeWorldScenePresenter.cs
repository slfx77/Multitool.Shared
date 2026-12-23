// SPDX-License-Identifier: 0BSD

using System.Collections.Concurrent;
using System.Numerics;
using Microsoft.UI.Dispatching;
using Microsoft.UI.Text;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Automation.Peers;
using Microsoft.UI.Xaml.Controls;
using Slfx77.Multitool.Core.Inspection;
using Slfx77.Multitool.Core.Lifetime;
using Slfx77.Multitool.Core.Localization;
using Slfx77.Multitool.Core.Maps;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Presentation;
using Slfx77.Multitool.Core.Worlds;
using Slfx77.Multitool.WinUI.Direct3D12.Scenes;
using Slfx77.Multitool.WinUI.Localization;
using Slfx77.Multitool.WinUI.Worlds;

namespace Slfx77.Multitool.WinUI.Direct3D12.Worlds;

/// <summary>
///     The shared default 3D view of a <see cref="WorldViewerHost" />: a world scene composed through
///     <c>ModelDocument</c> and shown in the shared native scene view with fly, walk and orbit camera input.
/// </summary>
/// <remarks>
///     Owner ruling D2: classic 3D goes through <c>ModelDocument</c> and the shared default renderer. Each distinct
///     model key loads once through the scene's <see cref="IWorldSceneContentProvider" />; the placed instances (minus
///     disabled objects, helpers and level-of-detail stand-ins, by default) compose into one document through
///     <c>ModelSceneComposer</c>, which shares every model's geometry among its placements. A loaded model's source
///     layer sets are lowered once with the world view's policy before it is composed (every set drawn, an exclusive
///     group at its default-on alternative; <see cref="WorldSceneLayerLowering" />), because the native scene stack
///     draws no layer set and refuses a document that declares one; the lowering is recorded in
///     <see cref="LayerLowerings" /> and noted in <see cref="Notes" />. Its source geometry forms, source images and
///     extras are
///     lowered next (<see cref="WorldSceneSourceLowering" />: face lists, point indices, attribute streams and normal
///     provenance dropped, vertex normals rescaled to unit length, each source image drawn from the PNG the model carries
///     for it, nothing drawn changed), recorded in
///     <see cref="SourceLowerings" /> and noted the same way. The composed scene opens in
///     <see cref="NativeSceneView" /> with <see cref="NativeSceneCameraInput" /> scaled to the document's units (World tab
///     constants for Bethesda units), the document's own collision for walking (else the shown geometry, composed with
///     the document's ground collision when it declares one: <see cref="WalkCollision" />), and the document's start
///     pose (else a view of the whole scene). <see cref="NativeSceneCameraControls" /> head the settings
///     panel, followed by independent display settings: faithful texture filtering keeps nearby texture magnification
///     point sampled (<see cref="WorldSceneTextureFiltering" />), while distant filtering requests display mipmaps for
///     minification (<see cref="FilterDistantTextures" />). With distant filtering off, faithful filtering retains the
///     classic full-resolution point sampling. When the scene's models declare layer sets, one switch per set without
///     alternatives (a dungeon's ceilings, for example) turns them off through the layer lowering's hidden sets. A display
///     change recomposes the shown scene from
///     the models already loaded and restores the camera, its mode and the selection once the new scene presents. All
///     of them are used through their public members only. Scenes over 4,096 placements, scenes that only
///     stream cells and scenes with nothing to show are refused with a visible message until chunk streaming arrives
///     (slice S4.6); billboards, lights, water and streamed cells beside placed instances are noted, not drawn. A
///     document's <see cref="WorldSceneDocument.ScreenBackground" /> is drawn first in every frame; the presenter
///     advances its frame counter at the source's rate only while the scene is shown and its pane active, and never
///     resets it (<see cref="BackgroundFrame" />).
///     <para>
///         Notes are not drawn over the scene (owner request, October 2026): <see cref="Notes" /> publishes them with
///         their <see cref="WorldSceneNoteKind" />, warnings for what the viewer misses (models that could not be
///         loaded, shared identities, a failed click) and information for what was lowered or skipped, and a host shows
///         the warnings in its own status line, as <see cref="WorldViewerHost" /> does.
///     </para>
///     <para>
///         Selection uses the presenter's own element domain: one occurrence per selectable placement, numbered by
///         <see cref="MaterializedMarkerTargets.FromElements" /> with the full 64-bit identities, scoped to the scene
///         document, the entry's source generation and the composed document. A pick resolves the picked node to its
///         placement's element; a selection by identity is also shown as the native selection outline once the native
///         picker has prepared its domain (after the first pick) and its numbering matches
///         (<see cref="WorldSceneCompositionMap.MatchesPickDomain" />).
///     </para>
///     <para>
///         Use on the window's UI thread. The window's <see cref="Direct3D12Graphics" /> must outlive this presenter;
///         await <see cref="DisposeAsync" /> before retiring it.
///     </para>
/// </remarks>
public sealed class NativeWorldScenePresenter : IWorldScenePresenter
{
    private static readonly object ElementGranularity = new();

    private static readonly NativeSceneLimits Limits =
        new(256UL * 1024 * 1024, 512UL * 1024 * 1024, 256UL * 1024 * 1024);

    private static readonly NativeScenePreparationOptions DeclaredPreparation =
        new(256L * 1024 * 1024, 16 * 1024 * 1024, 256L * 1024 * 1024);

    private static readonly NativeScenePreparationOptions FilteredPreparation =
        new(256L * 1024 * 1024, 16 * 1024 * 1024, 256L * 1024 * 1024)
            { DisplayFiltering = NativeSceneDisplayFiltering.Recommended };

    private readonly WorldSceneBackgroundCounter _backgroundCounter = new();
    private bool _showControlsHelp = true;
    private readonly NativeSceneCameraControls _cameraControls = new();
    private readonly TextBlock _cameraHeading = new() { FontWeight = FontWeights.SemiBold };
    private readonly WorldSceneCompositionOwner _compositionOwner = new();
    private readonly TextBlock _displayHeading = new() { FontWeight = FontWeights.SemiBold };
    private readonly ToggleSwitch _distantFiltering = new();
    private readonly HashSet<string> _hiddenLayerSets = new(StringComparer.Ordinal);
    private readonly StackPanel _layers = new() { Spacing = 4, Visibility = Visibility.Collapsed };

    private readonly TextBlock _layersHeading = new()
    {
        FontWeight = FontWeights.SemiBold, Visibility = Visibility.Collapsed
    };

    private readonly ProgressRing _loading = new()
    {
        Width = 32, Height = 32, HorizontalAlignment = HorizontalAlignment.Center,
        VerticalAlignment = VerticalAlignment.Center, Visibility = Visibility.Collapsed
    };

    private readonly TextBlock _message = new()
    {
        HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center,
        TextWrapping = TextWrapping.Wrap, Margin = new Thickness(16), Visibility = Visibility.Collapsed
    };

    // No longer placed in the view: the notes are published through Notes. UpdateOverlay still writes this text.
    private readonly TextBlock _note = new()
    {
        HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Top, FontSize = 12,
        TextWrapping = TextWrapping.Wrap, Margin = new Thickness(8), Visibility = Visibility.Collapsed
    };

    private readonly List<(string Key, object?[] Arguments)> _notes = [];
    private readonly NativeWorldScenePresenterOptions _options;
    private readonly NativeSceneOverlayStage _overlay;
    private readonly ToggleSwitch _pointSampling = new();
    private readonly RetiredResourceDisposal _retiredInputs = new();
    private readonly Grid _root = new();
    private readonly StackPanel _settings = new() { Spacing = 8 };
    private NativeSceneAppearance? _appearance;
    private DispatcherQueueTimer? _backgroundTimer;
    private bool _bound;
    private Exception? _cameraControlsFailure;
    private ICameraCollisionProvider? _collision;
    private WorldSceneModelComposer? _composition;
    private Task? _disposal;
    private bool _disposed;
    private MaterializedMarkerTargets? _elements;
    private NativeSceneCameraInput? _input;
    private Vector3 _inputUp;
    private LocalizationController? _localization;
    private (string Key, object?[] Arguments)? _messageText;
    private ConcurrentDictionary<string, ModelDocument?> _models = new(StringComparer.Ordinal);
    private CameraMotionOptions? _motion;
    private long _operation;
    private CameraMotionMode _pendingMode;
    private bool _presentationActive = true;
    private CancellationToken _presentationToken;
    private WorldScenePresentation? _requestedPresentation;
    private (CameraNavigationState? Camera, CameraMotionMode Mode, ulong? Selected)? _restore;
    private ulong? _selected;
    private IStringCatalog _strings = SharedStrings.Create();
    private CancellationToken _token;
    private bool _updatingDisplay;

    /// <summary>Configures the native view with the window's graphics; no scene or device is opened yet.</summary>
    /// <param name="graphics">The window-owned graphics, which must outlive this presenter.</param>
    /// <param name="options">The presenter settings, or null for the World tab defaults.</param>
    /// <exception cref="ArgumentNullException">The graphics are null.</exception>
    public NativeWorldScenePresenter(Direct3D12Graphics graphics, NativeWorldScenePresenterOptions? options = null)
    {
        ArgumentNullException.ThrowIfNull(graphics);
        _options = options ?? new NativeWorldScenePresenterOptions();
        UsePreferredAspectRatio = _options.UsePreferredAspectRatio;
        _options.ValidateForPresenter();
        SceneView.Configure(graphics);
        SceneView.ConfigureInspection(new SceneTriangleInspectionLimits(16_384, 65_536, 2_000_000, 16_384), 64);
        SceneView.HorizontalAlignment = HorizontalAlignment.Stretch;
        SceneView.VerticalAlignment = VerticalAlignment.Stretch;
        _overlay = new NativeSceneOverlayStage(SceneView, SetOverlayVisibility);
        _overlay.HelpTextChanged += OnOverlayHelpTextChanged;
        _overlay.SetPresentationActive(false);
        // Worlds currently expose no adopted draw-statistics snapshot. Do not invent counts or a second query.
        _overlay.SetVisibility(new SceneOverlayVisibility(false, true));
        _overlay.StatisticsItem.Visibility = Visibility.Collapsed;
        _root.Children.Add(_overlay);
        _root.Children.Add(_loading);
        _root.Children.Add(_message);
        PointSampledTextures = !_options.AuthoredFilteringRequired && _options.PointSampledTextures;
        FilterDistantTextures = !_options.AuthoredFilteringRequired && _options.FilterDistantTextures;
        _hiddenLayerSets.UnionWith(_options.HiddenLayerSets);
        _pointSampling.IsOn = PointSampledTextures;
        _distantFiltering.IsOn = FilterDistantTextures;
        _pointSampling.IsEnabled = !_options.AuthoredFilteringRequired;
        _distantFiltering.IsEnabled = !_options.AuthoredFilteringRequired;
        _settings.Children.Add(_cameraHeading);
        _settings.Children.Add(_cameraControls);
        _settings.Children.Add(_overlay.OptionsButton);
        _settings.Children.Add(_displayHeading);
        _settings.Children.Add(_pointSampling);
        _settings.Children.Add(_distantFiltering);
        _settings.Children.Add(_layersHeading);
        _settings.Children.Add(_layers);
        _pointSampling.Toggled += OnPointSamplingToggled;
        _distantFiltering.Toggled += OnDistantFilteringToggled;
        _root.Loaded += OnLoaded;
        SceneView.StateChanged += OnViewStateChanged;
        AutomationProperties.SetAutomationId(_root, "WorldScene");
        AutomationProperties.SetAutomationId(SceneView, "WorldScene.Viewport");
        AutomationProperties.SetAutomationId(_loading, "WorldScene.Loading");
        AutomationProperties.SetAutomationId(_message, "WorldScene.Message");
        AutomationProperties.SetLiveSetting(_message, AutomationLiveSetting.Polite);
        AutomationProperties.SetAutomationId(_settings, "WorldScene.Settings");
        AutomationProperties.SetHeadingLevel(_cameraHeading, AutomationHeadingLevel.Level3);
        AutomationProperties.SetHeadingLevel(_displayHeading, AutomationHeadingLevel.Level3);
        AutomationProperties.SetHeadingLevel(_layersHeading, AutomationHeadingLevel.Level4);
        AutomationProperties.SetAutomationId(_pointSampling, "WorldScene.PointSampling");
        AutomationProperties.SetAutomationId(_distantFiltering, "WorldScene.DistantFiltering");
        AutomationProperties.SetAutomationId(_layers, "WorldScene.Layers");
        AutomationProperties.SetAutomationId(_overlay.ControlsHelpStrip, "WorldScene.ControlsHelp");
        AutomationProperties.SetAutomationId(_overlay.ControlsHelpText, "WorldScene.ControlsHelp.Text");
        AutomationProperties.SetAutomationId(_overlay.ControlsHelpStrip.Chevron, "WorldScene.ControlsHelp.Expand");
        AutomationProperties.SetAutomationId(_overlay.OptionsButton, "WorldScene.Overlays");
        AutomationProperties.SetAutomationId(_overlay.ControlsHelpItem, "WorldScene.Overlays.ControlsHelp");
        RefreshText();
        UpdateDisplayControls();
    }

    /// <summary>Gets the native view, for frame captures and diagnostics; its scene belongs to this presenter.</summary>
    public NativeSceneView SceneView { get; } = new();

    /// <summary>Gets the current scene's existing camera input, or null without a live matching binding.</summary>
    /// <remarks>
    ///     Borrowed on the window's UI thread for retained camera and inspection controls; this presenter remains its
    ///     owner. Observe <see cref="StateChanged" /> and revalidate the view request and
    ///     <see cref="NativeSceneCameraInput.BindingIdentity" /> after scene replacement or camera restoration.
    ///     Consumers must not dispose this input or bind it to another scene.
    /// </remarks>
    public NativeSceneCameraInput? CameraInput => !_disposed && _bound &&
                                                  _input is { } input && input.IsBoundToView(SceneView)
        ? input
        : null;

    /// <summary>Gets whether the shown scene offers walking: the document's collision, or the shown geometry, samples ground.</summary>
    public bool CanWalk => _bound && _input is { IsBound: true } input && input.CanWalk;

    /// <summary>Gets the number of placements composed into the shown scene; zero when nothing is shown.</summary>
    public int PlacementCount => _bound ? _composition?.Map?.PlacementCount ?? 0 : 0;

    /// <summary>Gets the number of planned placements whose model could not be loaded.</summary>
    public int MissingModelCount => _composition?.MissingCount ?? 0;

    /// <summary>Gets what the composition plan of the last presentation found.</summary>
    public WorldSceneCompositionStates CompositionStates { get; private set; }

    /// <summary>
    ///     Gets the lowering of every model of the shown scene that declared source layer sets, with the world view's
    ///     policy (<see cref="WorldSceneLayerLowering" />): the set identities, member counts, default states and
    ///     exclusive groups a host can show beside "N layer sets lowered". Empty when no model declared a set and while
    ///     nothing is shown.
    /// </summary>
    public IReadOnlyList<WorldSceneLayerLowering> LayerLowerings { get; private set; } = [];

    /// <summary>
    ///     Gets the body the shown scene's geometry collision walks with: the document's
    ///     <see cref="WorldSceneDocument.WalkBody" /> when it supplies one, else the body derived from its motion options
    ///     (<see cref="WorldSceneDocument.ResolveWalkBody" />). Null when the document supplies its own
    ///     <see cref="WorldSceneDocument.Collision" /> and while nothing is shown.
    /// </summary>
    public SceneWalkBody? WalkBody { get; private set; }

    /// <summary>
    ///     Gets the collision the shown scene walks with: the document's <see cref="WorldSceneDocument.Collision" />; else,
    ///     when it declares a <see cref="WorldSceneDocument.GroundCollision" />, the
    ///     <see cref="CompositeCameraCollisionProvider" /> of that source and the shown geometry without the nodes it covers;
    ///     else the shown geometry. Null while nothing is shown. Borrowed: query it on the UI thread while its scene is
    ///     shown; once the scene is replaced its geometry refuses queries.
    /// </summary>
    public ICameraCollisionProvider? WalkCollision => _bound ? _collision : null;

    /// <summary>
    ///     Gets the number of nodes of the shown scene that the document's ground collision covers and the geometry
    ///     collision leaves out (<see cref="WorldSceneGroundCollision.FindCoveredNodes" />); zero without a ground
    ///     collision, when no shown model declares its layer set, and while nothing is shown.
    /// </summary>
    public int GroundCoveredNodeCount { get; private set; }

    /// <summary>Gets whether textures are presented point sampled at full resolution (faithful texture filtering).</summary>
    public bool PointSampledTextures { get; private set; }

    /// <summary>Gets whether the presenter requests display mipmaps for distant textures.</summary>
    public bool FilterDistantTextures { get; private set; }

    /// <summary>Gets the opt-in choice to contain scenes that declare a preferred aspect; null declarations fill the view.</summary>
    public bool UsePreferredAspectRatio { get; private set; }

    /// <summary>
    ///     Gets the frame counter the shown scene's screen background draws at, or null while no shown scene declares one.
    /// </summary>
    /// <remarks>
    ///     The counter starts at the first shown source's <see cref="IScreenBackgroundSource.FirstFrame" />, advances once
    ///     per tick at the shown source's <see cref="IScreenBackgroundSource.FramesPerSecond" /> while the scene is shown
    ///     and the pane active, and is never reset while this presenter lives, across presentations and sources alike.
    /// </remarks>
    public long? BackgroundFrame => _bound && !_disposed ? _backgroundCounter.ShownFrame : null;

    /// <summary>
    ///     Gets the identities of the layer sets the viewer turned off, which stay off for later scenes of this
    ///     presenter; a set the shown scene does not declare is kept for the next one.
    /// </summary>
    public IReadOnlyCollection<string> HiddenLayerSets => _hiddenLayerSets;

    /// <summary>
    ///     Gets the source-form lowering of every model of the shown scene that carried source geometry forms or extras
    ///     (<see cref="WorldSceneSourceLowering" />): what was dropped and how many vertex normals were rescaled. Empty
    ///     when no model carried any and while nothing is shown.
    /// </summary>
    public IReadOnlyList<WorldSceneSourceLowering> SourceLowerings { get; private set; } = [];

    /// <inheritdoc />
    /// <remarks>
    ///     A new list whenever the collected notes change, in the order they were found; empty while nothing is shown.
    ///     A failed click adds its warning to the shown scene's notes.
    /// </remarks>
    public IReadOnlyList<WorldSceneNote> Notes { get; private set; } = [];

    /// <inheritdoc />
    /// <summary>Gets the retained viewport root for the host to mount; ownership remains with this presenter.</summary>
    public FrameworkElement View => _root;

    /// <inheritdoc />
    public void FocusViewport() => (SceneView.Content as Control)?.Focus(FocusState.Programmatic);

    /// <inheritdoc />
    /// <summary>Gets the retained camera and display settings panel without transferring its ownership.</summary>
    public FrameworkElement? SettingsPanel => _settings;

    /// <inheritdoc />
    public WorldScenePresentation? Presentation { get; private set; }

    /// <inheritdoc />
    public bool IsReady { get; private set; }

    /// <inheritdoc />
    public bool IsPreparing { get; private set; }

    /// <inheritdoc />
    public Exception? Failure { get; private set; }

    /// <inheritdoc />
    /// <summary>Gets the current element-to-inspection bridge while a scene is bound, or null while unbound.</summary>
    public IWorldElementTargets? Elements => _bound ? _elements : null;

    /// <inheritdoc />
    /// <summary>Gets the stored full element identity while a scene is bound, or null when unbound or unselected.</summary>
    public ulong? SelectedElementId => _bound ? _selected : null;

    /// <inheritdoc />
    /// <summary>Resolves the bound selection through its current inspection bridge, or returns null when no target resolves.</summary>
    public InspectionTarget? SelectedTarget =>
        _bound && _selected is { } id && _elements is { } elements && elements.TryGetTarget(id, out var target)
            ? target
            : null;

    /// <summary>Changes source-aspect framing without replacing geometry, moving the camera or advancing playback.</summary>
    /// <param name="enabled">Whether to use the current and future documents' optional preferred aspect.</param>
    /// <returns>True when applied or unchanged; false when retained for the next scene or a camera rebind failed.</returns>
    /// <exception cref="ObjectDisposedException">The presenter was disposed.</exception>
    /// <remarks>The application owns the toggle. No Shared control or Windows setting is created.</remarks>
    public bool SetUsePreferredAspectRatio(bool enabled)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        if (UsePreferredAspectRatio == enabled)
        {
            return true;
        }

        if (!_bound || Presentation is not { } presentation || _appearance is not { } appearance ||
            _input is not { IsBound: true, State: { } camera } input)
        {
            UsePreferredAspectRatio = enabled;
            Publish();
            return false;
        }

        var next = appearance.WithPreferredAspectRatio(enabled ? presentation.Document.PreferredAspectRatio : null);
        if (next.PreferredAspectRatio == appearance.PreferredAspectRatio)
        {
            UsePreferredAspectRatio = enabled;
            Publish();
            return true;
        }

        var mode = input.Mode;
        try
        {
            ApplyCamera(input, next, camera, mode);
            UsePreferredAspectRatio = enabled;
            Publish();
            return true;
        }
        catch (Exception failure) when (failure is ArgumentException or InvalidOperationException or
                                            ArithmeticException or OperationCanceledException)
        {
            try
            {
                ApplyCamera(input, appearance, camera, mode);
            }
            catch (Exception restoreFailure) when (restoreFailure is ArgumentException or InvalidOperationException or
                                                       ArithmeticException or OperationCanceledException)
            {
                Failure = restoreFailure;
                _messageText = Message("WorldScene.Failed", restoreFailure.Message);
                Publish();
            }

            return false;
        }
    }

    /// <inheritdoc />
    public event EventHandler? SelectionChanged;

    /// <inheritdoc />
    public event EventHandler? StateChanged;

    /// <summary>
    ///     Gets or sets whether the controls help strip over the bottom of the picture is shown; true by default. A host
    ///     that shows <see cref="ControlsHelpText" /> in its own layout turns it off; the Overlays menu can show it again.
    /// </summary>
    public bool ShowControlsHelp
    {
        get => _showControlsHelp;
        set => SetOverlayVisibility(new SceneOverlayVisibility(false, value));
    }

    /// <summary>
    ///     Gets the controls help for the current camera mode, authored camera and inspection in the current language:
    ///     the text of the help strip, kept while the world is not presented.
    /// </summary>
    public string ControlsHelpText => _overlay.ControlsHelpText.Text;

    /// <summary>Raised after <see cref="ControlsHelpText" /> changed: another camera mode, inspection or language.</summary>
    public event EventHandler? ControlsHelpChanged;

    /// <summary>Retires the camera controls, the input and the native view, waiting for native retirement.</summary>
    /// <returns>The current attempt while pending or successful; a failed attempt permits an explicit retry.</returns>
    /// <remarks>
    ///     Retries retain pending camera inputs. Camera-control disposal and lower-level native retirement failures
    ///     remain reported when their owners cannot prove recovery; a retry does not establish native release.
    /// </remarks>
    public ValueTask DisposeAsync()
    {
        if (_disposal is { } current && (!current.IsCompleted || current.IsCompletedSuccessfully))
        {
            return new ValueTask(current);
        }

        var completion = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        _disposal = completion.Task;
        if (!_disposed)
        {
            _disposed = true;
            ++_operation;
            _bound = false;
            IsReady = false;
            IsPreparing = false;
            _overlay.SetPresentationActive(false);
            SelectionChanged = null;
            StateChanged = null;
        }

        _ = CompleteDisposalAsync(completion);
        return new ValueTask(completion.Task);
    }

    /// <inheritdoc />
    /// <summary>Starts a replacement presentation with a fresh source-model cache and no pending camera restoration.</summary>
    /// <param name="presentation">The retained entry and scene requested from this presenter's owning UI thread.</param>
    /// <param name="cancellationToken">The presentation lifetime; cancellation abandons its preparation and binding.</param>
    /// <returns>
    ///     True when prepared and bound; first-frame readiness is reported separately. Refusal, failure or cancellation
    ///     returns false.
    /// </returns>
    /// <exception cref="ArgumentNullException">The presentation is null.</exception>
    /// <exception cref="ObjectDisposedException">This presenter has been disposed.</exception>
    public async Task<bool> SetPresentationAsync(WorldScenePresentation presentation,
        CancellationToken cancellationToken)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        ArgumentNullException.ThrowIfNull(presentation);
        // A new presentation loads its models afresh; a display change recomposes from the ones loaded here.
        _models = new ConcurrentDictionary<string, ModelDocument?>(StringComparer.Ordinal);
        _restore = null;
        _requestedPresentation = presentation;
        _presentationToken = cancellationToken;
        return await PresentAsync(presentation, cancellationToken);
    }

    /// <inheritdoc />
    /// <summary>Supersedes presentation work and requests clearing of the scene, selection and camera bindings.</summary>
    /// <returns>
    ///     Completion after preceding preparation and the captured native retirement drain; an already disposed presenter
    ///     returns immediately.
    /// </returns>
    /// <remarks>
    ///     A newer operation can supersede the state-reset callback; retirement of the captured native graph still drains.
    ///     Cleanup failures propagate without disposing the presenter.
    /// </remarks>
    public async Task ClearAsync()
    {
        if (_disposed)
        {
            return;
        }

        var operation = ++_operation;
        _requestedPresentation = null;
        _presentationToken = CancellationToken.None;
        _models = new ConcurrentDictionary<string, ModelDocument?>(StringComparer.Ordinal);
        _restore = null;
        await _compositionOwner.ClearAsync(token =>
        {
            RequireCurrent(operation, token);
            Reset(null, false);
            RequireCurrent(operation, token);
            _cameraControls.ClearBinding();
            _input?.ClearBinding();
            return Task.CompletedTask;
        }, SceneView.ClearAsync);
    }

    /// <inheritdoc />
    /// <summary>Updates camera controls, native presentation and background timing for the view's active state.</summary>
    /// <param name="active">Whether the retained view is active; changing it keeps the scene and camera.</param>
    /// <remarks>Does nothing after disposal and does not replace or retire the scene.</remarks>
    public void SetPresentationActive(bool active)
    {
        if (_disposed)
        {
            return;
        }

        _presentationActive = active;
        _cameraControls.SetPresentationActive(active);
        SceneView.SetPresentationActive(active);
        UpdateControlsHelp();
        _backgroundCounter.SetActive(active);
        UpdateBackgroundTimer();
    }

    /// <inheritdoc />
    /// <summary>Reads the bound input's immutable navigation state without moving the camera.</summary>
    /// <returns>The current state, or null when the scene or input is unbound or the presenter is disposed.</returns>
    public CameraNavigationState? CaptureCamera()
    {
        return _bound && !_disposed && _input is { IsBound: true } input ? input.State : null;
    }

    /// <inheritdoc />
    /// <summary>Attempts to apply a camera with the current lighting and movement mode after first-frame readiness.</summary>
    /// <param name="camera">The requested navigation state in the presented document's coordinate frame.</param>
    /// <returns>True when applied; false when unavailable or a handled camera failure prevents application.</returns>
    /// <exception cref="ArgumentNullException">The camera is null.</exception>
    /// <remarks>
    ///     A handled failure attempts to restore the previous state. Restoration failure is published through Failure;
    ///     rollback is not guaranteed. Binding may fall back from walking to flying when ground queries are unavailable.
    /// </remarks>
    public bool TryApplyCamera(CameraNavigationState camera)
    {
        ArgumentNullException.ThrowIfNull(camera);
        if (!IsReady || _disposed || _input is not { IsBound: true } input || _appearance is not { } appearance ||
            input.State is not { } previous)
        {
            return false;
        }

        var mode = input.Mode;
        try
        {
            ApplyCamera(input, appearance, camera, mode);
            return true;
        }
        catch (Exception failure) when (failure is ArgumentException or InvalidOperationException or
                                            ArithmeticException or OperationCanceledException)
        {
            try
            {
                // Keep the camera usable: restore the previous pose under the same lighting and mode.
                ApplyCamera(input, appearance, previous, mode);
            }
            catch (Exception restoreFailure) when (restoreFailure is ArgumentException or
                                                       InvalidOperationException or ArithmeticException or
                                                       OperationCanceledException)
            {
                Failure = restoreFailure;
                _messageText = Message("WorldScene.Failed", restoreFailure.Message);
                Publish();
            }

            return false;
        }
    }

    /// <inheritdoc />
    /// <summary>
    ///     Changes the bound scene's element selection and attempts to update its native outline without moving the
    ///     camera.
    /// </summary>
    /// <param name="elementId">The full scene element identity, or null to clear the selection.</param>
    /// <returns>
    ///     True when the selection change is accepted; false when unbound, disposed or the identity has no composed
    ///     placement.
    /// </returns>
    /// <remarks>An accepted selection can precede a usable native picker, so success does not guarantee a visible outline.</remarks>
    public bool SelectElement(ulong? elementId)
    {
        if (!_bound || _disposed || _composition?.Map is not { } map)
        {
            return false;
        }

        if (elementId is not { } id)
        {
            _selected = null;
            ClearNativeSelection();
            return true;
        }

        if (!map.TryGetPlacement(id, out var placement))
        {
            return false;
        }

        _selected = id;
        ShowNativeSelection(map, placement);
        return true;
    }

    /// <inheritdoc />
    /// <summary>Selects a composed element, then attempts to frame its resolved bounds with the current camera.</summary>
    /// <param name="elementId">The full identity of the scene element to select and frame.</param>
    /// <returns>True only when the framing camera is applied; false when selection, readiness or handled framing checks fail.</returns>
    /// <remarks>Selection happens first and may remain changed even when framing returns false.</remarks>
    public bool NavigateToElement(ulong elementId)
    {
        if (!SelectElement(elementId) || _composition is not { Map: { } map } composition ||
            !map.TryGetPlacement(elementId, out var placement) || _motion is not { } motion ||
            Presentation is not { } presentation || _input?.State is not { } camera)
        {
            return false;
        }

        var instance = presentation.Document.Instances[composition.InstanceIndices[placement]];
        var bounds = WorldSceneCameraPlan.ResolveElementBounds(instance, motion.UnitScale);
        var aspect = SceneView.Snapshot.PresentedCamera?.AspectRatio ?? OpeningAspect(presentation.Document);
        try
        {
            return TryApplyCamera(CameraViewCommands.Frame(camera, bounds, aspect, motion.EyeHeight * .5));
        }
        catch (Exception failure) when (failure is ArgumentException or ArithmeticException)
        {
            return false;
        }
    }

    /// <summary>
    ///     Turns faithful texture magnification on or off: hard texels up close, as the classic software renderers drew
    ///     them, or as their samplers declare. Distant filtering controls minification independently; with it off,
    ///     faithful filtering retains full-resolution point sampling. The shown scene is recomposed and keeps its camera.
    /// </summary>
    /// <param name="pointSampled">Whether texture magnification is point sampled.</param>
    /// <returns>
    ///     True when the shown scene now presents the setting, or nothing changed; false when no scene is shown (the
    ///     setting applies to the next one), an authored-only source refuses the override, or the recomposed scene could not
    ///     be shown.
    /// </returns>
    /// <exception cref="ObjectDisposedException">The presenter was disposed.</exception>
    public async Task<bool> SetPointSampledTexturesAsync(bool pointSampled)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        if (_options.AuthoredFilteringRequired && pointSampled)
        {
            return false;
        }

        if (PointSampledTextures == pointSampled)
        {
            return true;
        }

        PointSampledTextures = pointSampled;
        UpdateDisplayControls();
        return await RecomposeAsync();
    }

    /// <summary>Changes display minification, keeping the shown scene's camera and cached source models.</summary>
    /// <param name="filter">Whether to request display mipmaps.</param>
    /// <returns>
    ///     Whether the scene presents the setting; false also covers a refused authored-only override or a next-scene
    ///     setting.
    /// </returns>
    /// <exception cref="ObjectDisposedException">The presenter was disposed.</exception>
    public async Task<bool> SetFilterDistantTexturesAsync(bool filter)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        if (_options.AuthoredFilteringRequired && filter)
        {
            return false;
        }

        if (FilterDistantTextures == filter)
        {
            return true;
        }

        FilterDistantTextures = filter;
        UpdateDisplayControls();
        return await RecomposeAsync();
    }

    /// <summary>Turns one layer set of the shown scene on or off; the scene is recomposed and keeps its camera.</summary>
    /// <param name="setId">The set's identity, as its model declares it.</param>
    /// <param name="visible">Whether the set's members are drawn.</param>
    /// <returns>
    ///     True when the shown scene now presents the choice, or nothing changed; false when no scene is shown (the choice
    ///     applies to the next one) or the recomposed scene could not be shown.
    /// </returns>
    /// <exception cref="ObjectDisposedException">The presenter was disposed.</exception>
    /// <exception cref="ArgumentNullException">The identity is null.</exception>
    public async Task<bool> SetLayerSetVisibleAsync(string setId, bool visible)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        ArgumentNullException.ThrowIfNull(setId);
        var changed = visible ? _hiddenLayerSets.Remove(setId) : _hiddenLayerSets.Add(setId);
        if (!changed)
        {
            return true;
        }

        UpdateDisplayControls();
        return await RecomposeAsync();
    }

    /// <summary>Presents a scene with the current display settings, restoring a retained camera once it presents.</summary>
    /// <param name="presentation">The scene.</param>
    /// <param name="cancellationToken">The presentation lifetime.</param>
    /// <returns>Whether the scene is shown.</returns>
    private async Task<bool> PresentAsync(WorldScenePresentation presentation, CancellationToken cancellationToken)
    {
        var operation = ++_operation;
        var models = _models;
        // Admission is registered before Reset/Publish can reenter a public setter or dispose this presenter.
        try
        {
            return await _compositionOwner.PresentAsync(
                token => PresentCoreAsync(presentation, models, operation, token), cancellationToken);
        }
        catch (Exception failure)
        {
            if (IsStale(operation))
            {
                return false;
            }

            // Admission/cancellation callback failures can occur before PresentCore starts. Keep the existing
            // visible failure/false-result contract; the owner still retains callback failures for shutdown.
            _bound = false;
            IsReady = false;
            IsPreparing = false;
            _notes.Clear();
            _backgroundCounter.Clear();
            UpdateBackgroundTimer();
            Failure = failure;
            _messageText = Message("WorldScene.Failed", failure.Message);
            Publish();
            return false;
        }
    }

    /// <summary>Runs the complete presentation under owned cancellation and the single preparation slot.</summary>
    /// <param name="presentation">The requested scene, independent of the previously shown presentation.</param>
    /// <param name="models">The exact request's reusable source-model cache.</param>
    /// <param name="operation">The operation identity registered before callbacks.</param>
    /// <param name="cancellationToken">The retained selection token, linked to the external presentation lifetime.</param>
    /// <returns>Whether this operation adopted its scene before cancellation or supersession.</returns>
    private async Task<bool> PresentCoreAsync(WorldScenePresentation presentation,
        ConcurrentDictionary<string, ModelDocument?> models, long operation, CancellationToken cancellationToken)
    {
        try
        {
            RequireCurrent(operation, cancellationToken);
            Reset(presentation, true);
            RequireCurrent(operation, cancellationToken);
            var document = presentation.Document;
            var plan = WorldSceneCompositionPlan.Create(document, _options.ExcludedStates,
                _options.MaximumPlacements, cancellationToken);
            CompositionStates = plan.States;
            if (plan.IsRefused)
            {
                return await RefuseAsync(operation, Refusal(plan));
            }

            if (document.Content is not { } content)
            {
                return await RefuseAsync(operation, Message("WorldScene.NoContent"));
            }

            // The composition runs off the UI thread: it takes a snapshot of the display settings.
            HashSet<string>? hidden = _hiddenLayerSets.Count == 0
                ? null
                : new HashSet<string>(_hiddenLayerSets, StringComparer.Ordinal);
            var pointSampled = PointSampledTextures;
            var preparation = FilterDistantTextures ? FilteredPreparation : DeclaredPreparation;
            var composition = await Task.Run(
                () => WorldSceneModelComposer.ComposeAsync(presentation, plan, content, hidden, pointSampled, models,
                    cancellationToken),
                cancellationToken);
            RequireCurrent(operation, cancellationToken);
            _composition = composition;
            LayerLowerings = composition.Layers;
            SourceLowerings = composition.Sources;
            BuildLayerToggles();
            if (composition.Map is not { } map)
            {
                return await RefuseAsync(operation,
                    Message("WorldScene.MissingModels", composition.MissingCount, plan.PlacementCount));
            }

            await WaitForLayoutAsync(operation, cancellationToken);
            var input = EnsureInput(document.WorldUp);
            var up = _inputUp;
            var motion = WorldSceneCameraPlan.CreateMotionOptions(document, up);
            var camera = WorldSceneCameraPlan.CreateStartCamera(document, up, motion,
                OpeningAspect(document));
            var light = WorldSceneCameraPlan.ResolveLightDirection(up, WorldSceneCameraPlan.ResolveFront(document, up));
            // The scene opens at the presenter's background counter, which a new scene continues and never resets.
            var background = document.ScreenBackground;
            if (_backgroundCounter.Present(background) is { } backgroundFrame)
            {
                SceneView.SetBackgroundFrame(backgroundFrame);
            }

            var appearance = new NativeSceneAppearance(camera.Pose, camera.Lens,
                    _options.ResolveBackground(map.Document), light, .75f,
                    new Vector3(.2f)).WithScreenBackground(background)
                .WithPreferredAspectRatio(UsePreferredAspectRatio ? document.PreferredAspectRatio : null);
            _cameraControls.ClearBinding();
            var composed = map.Document;
            // World cameras, placements and collision already share these exact source-coordinate numbers.
            var replaced = await SceneView.ReplaceAsync(
                _ => Task.FromResult(_options.CreateInput(composed, document)), preparation,
                appearance, Limits, cancellationToken);
            RequireCurrent(operation, cancellationToken);
            if (!replaced)
            {
                throw SceneView.Snapshot.Failure ??
                      new InvalidOperationException("The native scene view could not prepare the composed scene.");
            }

            // A source toggle can arrive while native preparation yields. Adopt the latest choice before binding input.
            var preferredAspect = UsePreferredAspectRatio ? document.PreferredAspectRatio : null;
            if (appearance.PreferredAspectRatio != preferredAspect)
            {
                camera = WorldSceneCameraPlan.CreateStartCamera(document, up, motion, OpeningAspect(document));
                appearance = appearance.WithCamera(camera.Pose, camera.Lens).WithPreferredAspectRatio(preferredAspect);
                SceneView.SetAppearance(appearance);
            }

            SceneWalkBody? body = null;
            var collision = document.Collision;
            var covered = 0;
            if (collision is null)
            {
                body = document.ResolveWalkBody(motion);
                var distance = (float)Math.Max(document.Bounds.Radius * 4, motion.EyeHeight * 8d);
                if (document.GroundCollision is { } ground)
                {
                    // The ground source walks its layer set as a floor only: the geometry collision leaves those nodes
                    // out, and the composition takes the floor from both and walls and ceilings from the geometry.
                    var nodes = ground.FindCoveredNodes(map, PlacedModels(document, composition), cancellationToken);
                    covered = nodes.Count(static flag => flag);
                    Func<int, bool>? uncovered = covered == 0 ? null : node => !nodes[node];
                    var geometry = SceneView.CreateGeometryCollisionProvider(body, distance, 2_000_000, uncovered,
                        cancellationToken);
                    collision = new CompositeCameraCollisionProvider(ground.Provider, geometry, body);
                }
                else
                {
                    collision = SceneView.CreateGeometryCollisionProvider(body, distance, 2_000_000, cancellationToken);
                }
            }

            WalkBody = body;
            GroundCoveredNodeCount = covered;
            _motion = motion;
            _collision = collision;
            _appearance = appearance;
            _token = cancellationToken;
            // Binding needs only the adopted source; mode commands need a presented viewport, so the initial
            // mode waits for the first frame (TryCompleteReady).
            input.Bind(camera, motion, collision, cancellationToken);
            _cameraControls.Bind(input, cancellationToken);
            _pendingMode = _restore?.Mode ?? _options.InitialMode;
            RequireCurrent(operation, cancellationToken);
            var domain = new InspectionDomain(document, presentation.Entry.SourceGeneration, composed, this,
                ElementGranularity, map.SelectableElementIds.Count);
            _elements = MaterializedMarkerTargets.FromElements(domain, map.SelectableElementIds);
            if (composition.MissingCount > 0)
            {
                _notes.Add(Message("WorldScene.MissingModels", composition.MissingCount, plan.PlacementCount));
            }

            if (composition.Layers.Count > 0)
            {
                _notes.Add(Message("WorldScene.LayersLowered",
                    composition.Layers.Sum(static lowering => lowering.SetCount),
                    composition.Layers.Sum(static lowering => lowering.DrawnSetCount),
                    composition.Layers.Sum(static lowering => lowering.HiddenSetCount - lowering.ViewerHiddenSetCount),
                    composition.Layers.Sum(static lowering => lowering.ViewerHiddenSetCount)));
            }

            if (composition.Sources.Any(static lowering => lowering.LoweredPrimitiveCount > 0 ||
                                                           lowering.LoweredImageCount > 0 ||
                                                           lowering.MergedSamplerCount > 0))
            {
                _notes.Add(Message("WorldScene.SourcesLowered",
                    composition.Sources.Sum(static lowering => lowering.LoweredPrimitiveCount),
                    composition.Sources.Sum(static lowering => lowering.RenormalizedNormalCount),
                    composition.Sources.Sum(static lowering => lowering.LoweredImageCount),
                    composition.Sources.Sum(static lowering => lowering.MergedSamplerCount)));
            }

            if ((plan.States & (WorldSceneCompositionStates.StreamedContentSkipped |
                                WorldSceneCompositionStates.BillboardsSkipped |
                                WorldSceneCompositionStates.LightsSkipped |
                                WorldSceneCompositionStates.WaterSkipped)) !=
                0)
            {
                _notes.Add(Message("WorldScene.Skipped"));
            }

            if ((plan.States & WorldSceneCompositionStates.DuplicateElementIds) != 0)
            {
                _notes.Add(Message("WorldScene.Duplicates"));
            }

            _bound = true;
            TryCompleteReady();
            Publish();
            return true;
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested || IsStale(operation))
        {
            if (!IsStale(operation))
            {
                IsPreparing = false;
                Publish();
            }

            return false;
        }
        catch (Exception failure)
        {
            if (IsStale(operation))
            {
                return false;
            }

            IsPreparing = false;
            Failure = failure;
            _messageText = Message("WorldScene.Failed", failure.Message);
            Publish();
            return false;
        }
    }

    /// <summary>Applies a camera: new appearance, a fresh input binding in the given mode, and rebound controls.</summary>
    /// <param name="input">The bound input.</param>
    /// <param name="appearance">The current appearance, whose lighting is kept.</param>
    /// <param name="camera">The camera to apply.</param>
    /// <param name="mode">The movement mode to keep.</param>
    private void ApplyCamera(NativeSceneCameraInput input, NativeSceneAppearance appearance,
        CameraNavigationState camera, CameraMotionMode mode)
    {
        // Rebuild the camera on the input's exact world up: binding requires the fixed-up basis bit for bit.
        var state = new CameraNavigationState(camera.Pose.Position, camera.Pivot, _inputUp, camera.Lens, camera.Limits);
        var next = appearance.WithCamera(state.Pose, state.Lens);
        SceneView.SetAppearance(next);
        _appearance = next;
        Bind(input, state, mode);
    }

    /// <summary>Rebinds this world's camera and mode while retaining its perspective angle across orthographic navigation.</summary>
    /// <param name="input">The input.</param>
    /// <param name="camera">The camera matching the current appearance.</param>
    /// <param name="mode">The mode; walking falls back to flying without ground queries.</param>
    private void Bind(NativeSceneCameraInput input, CameraNavigationState camera, CameraMotionMode mode)
    {
        var admitted = mode == CameraMotionMode.Walk && !CameraMotion.CanUseMode(mode, _collision)
            ? CameraMotionMode.Fly
            : mode;
        input.BindPreserved(camera, _motion!, _collision, admitted, _token);
        _cameraControls.Bind(input, _token);
    }

    /// <summary>Fits the opening camera to the content area before the native surface is mounted.</summary>
    /// <param name="document">The scene's optional source framing declaration.</param>
    /// <returns>The legacy layout aspect, or the contained physical aspect at the current root DPI.</returns>
    private float OpeningAspect(WorldSceneDocument document)
    {
        var width = SceneView.ActualWidth;
        var height = SceneView.ActualHeight;
        if (width <= 0 || height <= 0)
        {
            return 16f / 9;
        }

        if (!UsePreferredAspectRatio || document.PreferredAspectRatio is null)
        {
            return (float)(width / height);
        }

        var scale = SceneView.XamlRoot?.RasterizationScale ?? 1;
        var pixelsWide = checked((uint)Math.Max(1, Math.Round(width * scale)));
        var pixelsHigh = checked((uint)Math.Max(1, Math.Round(height * scale)));
        return SceneViewportFraming.Resolve(pixelsWide, pixelsHigh, document.PreferredAspectRatio).AspectRatio;
    }

    /// <summary>Creates the camera input for a world up, replacing an input made for another one.</summary>
    /// <param name="worldUp">The document's world up.</param>
    /// <returns>The input.</returns>
    private NativeSceneCameraInput EnsureInput(Vector3 worldUp)
    {
        DrainRetiredInputs();
        var options = new NativeSceneCameraInputOptions(worldUp, WorldSceneCameraPlan.PolarMargin / 2,
            Math.PI - WorldSceneCameraPlan.PolarMargin / 2, _options.OrbitRadiansPerHeight,
            _options.WheelFactorPerDetent, _options.DragThresholdDip, true);
        if (_input is { } current && Vector3.Distance(_inputUp, options.WorldUp) <= 1e-6f)
        {
            return current;
        }

        if (_input is not null)
        {
            _cameraControls.ClearBinding();
            RetireInput();
            DrainRetiredInputs();
        }

        var input = new NativeSceneCameraInput(SceneView, options);
        input.ClickRequested += OnClick;
        input.StateChanged += OnCameraInputStateChanged;
        _input = input;
        _inputUp = options.WorldUp;
        return input;
    }

    /// <summary>Transfers the current input before cleanup can fail or defer native capture release.</summary>
    private void RetireInput()
    {
        if (_input is not { } input)
        {
            return;
        }

        input.ClickRequested -= OnClick;
        input.StateChanged -= OnCameraInputStateChanged;
        _retiredInputs.Add(() =>
        {
            input.Dispose();
            if (input.HasPendingCleanup)
            {
                throw new InvalidOperationException("World scene camera input cleanup remains pending.");
            }
        }, "World scene camera input");
        _input = null;
    }

    /// <summary>Retries already-retired inputs, rejecting replacement while any cleanup is still executing.</summary>
    private void DrainRetiredInputs()
    {
        _retiredInputs.Dispose();
        if (_retiredInputs.HasPending)
        {
            throw new InvalidOperationException("World scene camera input cleanup remains pending.");
        }
    }

    /// <summary>Shows a selected placement as the native selection outline when the native picker's numbering is known.</summary>
    /// <param name="map">The composition map.</param>
    /// <param name="placement">The selected placement.</param>
    private void ShowNativeSelection(WorldSceneCompositionMap map, int placement)
    {
        try
        {
            var inspection = SceneView.Inspection;
            if (inspection.Domain is not { } domain || !map.MatchesPickDomain(domain) ||
                !map.TryGetPickOccurrence(placement, out var occurrence))
            {
                return;
            }

            SceneView.TryRestoreInspection(domain, new InspectionTarget(domain, occurrence));
        }
        catch (InvalidOperationException)
        {
            // The native picker is busy or not prepared: the element stays selected, without the outline for now.
        }
    }

    /// <summary>Clears the native selection outline.</summary>
    private void ClearNativeSelection()
    {
        try
        {
            if (SceneView.Inspection.Domain is not null)
            {
                SceneView.ClearInspection();
            }
        }
        catch (InvalidOperationException)
        {
            // The native picker is busy or not prepared; no outline is shown either way.
        }
    }

    /// <summary>Resolves a stationary click to the picked placement's element.</summary>
    /// <param name="sender">The camera input.</param>
    /// <param name="click">The click and its presented camera.</param>
    private void OnClick(object? sender, NativeSceneCameraClickEventArgs click)
    {
        if (!_bound || _disposed || _composition?.Map is not { } map)
        {
            return;
        }

        try
        {
            if (!SceneView.TryInspect(click, InspectionTriangleFaces.Both, InspectionMissBehavior.ClearSelection,
                    CancellationToken.None))
            {
                return;
            }

            var inspection = SceneView.Inspection;
            ulong? element = null;
            if (inspection.SelectedNodeIndex is { } node && map.TryGetPlacementOfNode(node, out var placement))
            {
                if (map.IsSelectable(placement))
                {
                    element = map.GetElementId(placement);
                }
                else
                {
                    SceneView.ClearInspection();
                }
            }

            _selected = element;
            SelectionChanged?.Invoke(this, EventArgs.Empty);
        }
        catch (Exception failure) when (failure is InvalidOperationException or ArgumentException or
                                            ArithmeticException or OperationCanceledException)
        {
            _notes.Add(Message("WorldScene.Failed", failure.Message));
            Publish();
        }
    }

    /// <summary>Becomes ready once the bound scene first presents, and reports a native failure of the scene.</summary>
    /// <param name="sender">The native view.</param>
    /// <param name="args">Unused.</param>
    private void OnViewStateChanged(object? sender, EventArgs args)
    {
        if (_disposed || !_bound)
        {
            return;
        }

        UpdateControlsHelp();
        if (SceneView.Snapshot is { State: NativeSceneViewState.Faulted, Failure: { } failure } &&
            !ReferenceEquals(failure, Failure))
        {
            Failure = failure;
            IsPreparing = false;
            _messageText = Message("WorldScene.Failed", failure.Message);
            _backgroundCounter.Clear();
            UpdateBackgroundTimer();
            Publish();
            return;
        }

        if (!IsReady && TryCompleteReady())
        {
            Publish();
        }
        else if (PublishNotes())
        {
            StateChanged?.Invoke(this, EventArgs.Empty);
        }
    }

    /// <summary>Applies the initial movement mode once the bound scene has presented, and marks the presenter ready.</summary>
    /// <returns>True when the presenter became ready now.</returns>
    /// <remarks>
    ///     Camera mode commands need a presented, active viewport; before the first frame they are refused, so the mode is
    ///     applied on the first state change that finds the scene presented.
    /// </remarks>
    private bool TryCompleteReady()
    {
        if (!_bound || IsReady || _disposed || _input is not { IsBound: true } input ||
            SceneView.Snapshot is not { IsSourceCurrent: true, State: NativeSceneViewState.Presented })
        {
            return false;
        }

        try
        {
            var mode = _pendingMode == CameraMotionMode.Walk && !input.CanWalk ? CameraMotionMode.Fly : _pendingMode;
            if (mode != CameraMotionMode.Orbit && input.Mode != mode)
            {
                input.SetMode(mode);
            }
        }
        catch (Exception failure) when (failure is InvalidOperationException or OperationCanceledException)
        {
            // Not navigable yet; the next state change retries.
            return false;
        }

        IsReady = true;
        IsPreparing = false;
        _backgroundCounter.MarkReady();
        UpdateBackgroundTimer();
        if (_restore is { } restore)
        {
            // A display change recomposed the scene: put the camera and the selection back where they were.
            _restore = null;
            if (restore.Camera is { } camera)
            {
                TryApplyCamera(camera);
            }

            if (restore.Selected is { } selected)
            {
                SelectElement(selected);
            }
        }

        return true;
    }

    /// <summary>Starts, retimes or stops the screen background timer so it runs exactly while the counter runs.</summary>
    private void UpdateBackgroundTimer()
    {
        if (!_disposed && _backgroundCounter.IsRunning)
        {
            var timer = _backgroundTimer ??= CreateBackgroundTimer();
            var interval = _backgroundCounter.Interval;
            if (timer.Interval != interval)
            {
                timer.Interval = interval;
            }

            if (!timer.IsRunning)
            {
                timer.Start();
            }
        }
        else if (_backgroundTimer is { IsRunning: true } running)
        {
            running.Stop();
        }
    }

    /// <summary>Creates the repeating screen background timer on the root's dispatcher.</summary>
    /// <returns>The stopped timer.</returns>
    private DispatcherQueueTimer CreateBackgroundTimer()
    {
        var timer = _root.DispatcherQueue.CreateTimer();
        timer.IsRepeating = true;
        timer.Tick += OnBackgroundTick;
        return timer;
    }

    /// <summary>Advances the screen background counter by one frame and hands it to the shown scene.</summary>
    /// <param name="sender">The timer.</param>
    /// <param name="args">Unused.</param>
    private void OnBackgroundTick(DispatcherQueueTimer sender, object args)
    {
        if (_disposed || _backgroundCounter.Advance() is not { } frame)
        {
            sender.Stop();
            return;
        }

        try
        {
            SceneView.SetBackgroundFrame(frame);
        }
        catch (ObjectDisposedException)
        {
            sender.Stop();
        }
        catch (InvalidOperationException)
        {
            // A frame capture holds the view during this tick; the next tick hands the counter on.
        }
    }

    /// <summary>Recomposes the shown (or preparing) scene for a display change, keeping its camera and selection.</summary>
    /// <returns>Whether the recomposed scene is shown; false when no scene is shown or preparing.</returns>
    private async Task<bool> RecomposeAsync()
    {
        if (_disposed || _requestedPresentation is not { } presentation)
        {
            return false;
        }

        var token = _presentationToken;
        if (token.IsCancellationRequested)
        {
            return false;
        }

        if (_bound)
        {
            _restore = (CaptureCamera(), _input?.Mode ?? _options.InitialMode, _selected);
        }

        return await PresentAsync(presentation, token);
    }

    /// <summary>Lists one switch per layer set without alternatives that the shown scene's models declare members for.</summary>
    /// <remarks>
    ///     Sets are listed once by identity, in first-declaration order, labeled as declared (the identity when the label
    ///     is empty). Alternatives of an exclusive group keep the world policy's choice and are not listed, nor is a set
    ///     whose declarations hold no member in any shown model (a reader that keeps its ceilings in the meshes may
    ///     declare an empty ceiling set), because its switch would change nothing.
    /// </remarks>
    private void BuildLayerToggles()
    {
        _updatingDisplay = true;
        try
        {
            _layers.Children.Clear();
            var sets = LayerLowerings.SelectMany(static lowering => lowering.Sets).ToArray();
            var members = new Dictionary<string, long>(StringComparer.Ordinal);
            foreach (var set in sets)
            {
                members[set.Id] = members.GetValueOrDefault(set.Id) + set.MemberCount;
            }

            var listed = new HashSet<string>(StringComparer.Ordinal);
            foreach (var set in sets)
            {
                if (set.ExclusiveGroup is not null || members[set.Id] == 0 || !listed.Add(set.Id))
                {
                    continue;
                }

                var label = string.IsNullOrWhiteSpace(set.Label) ? set.Id : set.Label;
                var toggle = new CheckBox
                    { Content = label, Tag = set.Id, IsChecked = !_hiddenLayerSets.Contains(set.Id) };
                AutomationProperties.SetName(toggle, label);
                AutomationProperties.SetAutomationId(toggle, "WorldScene.Layer." + set.Id);
                toggle.Checked += OnLayerToggled;
                toggle.Unchecked += OnLayerToggled;
                _layers.Children.Add(toggle);
            }
        }
        finally
        {
            _updatingDisplay = false;
        }

        UpdateDisplayControls();
    }

    /// <summary>Shows the display settings' state: enabled while a scene is shown, the Layers section when it has sets.</summary>
    private void UpdateDisplayControls()
    {
        _updatingDisplay = true;
        try
        {
            var enabled = !_disposed && !IsPreparing;
            _pointSampling.IsOn = PointSampledTextures;
            _pointSampling.IsEnabled = enabled && !_options.AuthoredFilteringRequired;
            _distantFiltering.IsOn = FilterDistantTextures;
            _distantFiltering.IsEnabled = enabled && !_options.AuthoredFilteringRequired;
            foreach (var toggle in _layers.Children.OfType<CheckBox>())
            {
                toggle.IsChecked = toggle.Tag is string id && !_hiddenLayerSets.Contains(id);
                toggle.IsEnabled = enabled;
            }

            var listed = _layers.Children.Count > 0 ? Visibility.Visible : Visibility.Collapsed;
            _layers.Visibility = listed;
            _layersHeading.Visibility = listed;
        }
        finally
        {
            _updatingDisplay = false;
        }
    }

    /// <summary>Applies the faithful texture filtering switch.</summary>
    /// <param name="sender">The switch.</param>
    /// <param name="args">Unused.</param>
    private void OnPointSamplingToggled(object sender, RoutedEventArgs args)
    {
        if (_updatingDisplay || _disposed)
        {
            return;
        }

        _ = SetPointSampledTexturesAsync(_pointSampling.IsOn);
    }

    /// <summary>Applies the distance filtering switch.</summary>
    /// <param name="sender">The switch.</param>
    /// <param name="args">Unused.</param>
    private void OnDistantFilteringToggled(object sender, RoutedEventArgs args)
    {
        if (_updatingDisplay || _disposed)
        {
            return;
        }

        _ = SetFilterDistantTexturesAsync(_distantFiltering.IsOn);
    }

    /// <summary>Applies a layer set's switch.</summary>
    /// <param name="sender">The set's check box.</param>
    /// <param name="args">Unused.</param>
    private void OnLayerToggled(object sender, RoutedEventArgs args)
    {
        if (_updatingDisplay || _disposed || sender is not CheckBox { Tag: string id } toggle)
        {
            return;
        }

        _ = SetLayerSetVisibleAsync(id, toggle.IsChecked == true);
    }

    /// <summary>Waits until the native view has a real size, as the shared scene presenter does before framing.</summary>
    /// <param name="operation">The presentation attempt.</param>
    /// <param name="token">The presentation lifetime.</param>
    /// <returns>Completion once the view is loaded and sized.</returns>
    private async Task WaitForLayoutAsync(long operation, CancellationToken token)
    {
        var completion = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);

        // <summary>Cancels the captured layout wait when stale or canceled, or completes it for a loaded view with positive dimensions.</summary>
        // <remarks>Only observes the existing native view; event subscription and removal belong to the enclosing wait.</remarks>
        void Observe()
        {
            if (IsStale(operation) || token.IsCancellationRequested)
            {
                completion.TrySetCanceled(token);
            }
            else if (SceneView.IsLoaded && SceneView.ActualWidth > 0 && SceneView.ActualHeight > 0)
            {
                completion.TrySetResult();
            }
        }

        RoutedEventHandler loaded = (_, _) => Observe();
        SizeChangedEventHandler resized = (_, _) => Observe();
        SceneView.Loaded += loaded;
        SceneView.SizeChanged += resized;
        using var registration = token.Register(() => completion.TrySetCanceled(token));
        try
        {
            Observe();
            await completion.Task;
            RequireCurrent(operation, token);
        }
        finally
        {
            SceneView.Loaded -= loaded;
            SceneView.SizeChanged -= resized;
        }
    }

    /// <summary>Refuses a presentation with a visible message and clears the previous scene.</summary>
    /// <param name="operation">The presentation attempt.</param>
    /// <param name="message">The message key and arguments.</param>
    /// <returns>False.</returns>
    private async Task<bool> RefuseAsync(long operation, (string Key, object?[] Arguments) message)
    {
        _messageText = message;
        Failure = new NotSupportedException(Render(message));
        _cameraControls.ClearBinding();
        _input?.ClearBinding();
        await SceneView.ClearAsync();
        if (IsStale(operation))
        {
            return false;
        }

        IsPreparing = false;
        Publish();
        return false;
    }

    /// <summary>Gets the refusal message of a refused plan.</summary>
    /// <param name="plan">The plan.</param>
    /// <returns>The message key and arguments.</returns>
    private (string Key, object?[] Arguments) Refusal(WorldSceneCompositionPlan plan)
    {
        if ((plan.States & WorldSceneCompositionStates.TooManyPlacements) != 0)
        {
            return Message("WorldScene.TooManyPlacements", plan.CandidateCount, _options.MaximumPlacements);
        }

        return (plan.States & WorldSceneCompositionStates.StreamedContentOnly) != 0
            ? Message("WorldScene.StreamedOnly")
            : Message("WorldScene.Empty");
    }

    /// <summary>
    ///     Lists the model each composed placement places, with its layer sets, for a ground collision's coverage: the
    ///     model the composition lowered for the placement's key, or null for a model that declared no layer set.
    /// </summary>
    /// <param name="document">The scene document whose instances the composition placed.</param>
    /// <param name="composition">The composition.</param>
    /// <returns>One entry per composed placement, in placement order.</returns>
    private static ModelDocument?[] PlacedModels(WorldSceneDocument document, WorldSceneModelComposer composition)
    {
        // Each lowering keeps the model exactly as the composition loaded it, layer sets included; its node indices are
        // the placed document's.
        var declared = composition.Layers.Where(static lowering => lowering.ModelKey is not null)
            .ToDictionary(static lowering => lowering.ModelKey!, static lowering => lowering.Source,
                StringComparer.Ordinal);
        var placed = new ModelDocument?[composition.InstanceIndices.Count];
        for (var placement = 0; placement < placed.Length; placement++)
        {
            placed[placement] =
                declared.GetValueOrDefault(document.Instances[composition.InstanceIndices[placement]].ModelKey);
        }

        return placed;
    }

    /// <summary>Forgets the shown scene's state for a new presentation or a clear.</summary>
    /// <param name="presentation">The new presentation, or null.</param>
    /// <param name="preparing">Whether a presentation is now being prepared.</param>
    private void Reset(WorldScenePresentation? presentation, bool preparing)
    {
        Presentation = presentation;
        _bound = false;
        IsReady = false;
        _pendingMode = CameraMotionMode.Orbit;
        IsPreparing = preparing;
        Failure = null;
        _messageText = null;
        _notes.Clear();
        _selected = null;
        _elements = null;
        _composition = null;
        _motion = null;
        _collision = null;
        _appearance = null;
        _token = CancellationToken.None;
        CompositionStates = WorldSceneCompositionStates.None;
        LayerLowerings = [];
        SourceLowerings = [];
        WalkBody = null;
        GroundCoveredNodeCount = 0;
        _backgroundCounter.Clear();
        UpdateBackgroundTimer();
        if (presentation is null)
        {
            BuildLayerToggles();
        }

        Publish();
    }

    /// <summary>Publishes the notes, shows the current state and raises <see cref="StateChanged" />.</summary>
    private void Publish()
    {
        PublishNotes();
        UpdateOverlay();
        UpdateDisplayControls();
        StateChanged?.Invoke(this, EventArgs.Empty);
    }

    /// <summary>Publishes collected notes and any current shown scene's completed display-filtering limitation.</summary>
    /// <returns>True when the published notes changed.</returns>
    private bool PublishNotes()
    {
        var notes = _notes.ToList();
        var snapshot = SceneView.Snapshot;
        if (_bound && IsReady && Failure is null &&
            snapshot is { IsSourceCurrent: true, DisplayFiltering: { IsTextureAdmissionComplete: true } filtering } &&
            ReferenceEquals(snapshot.Document, _composition?.Map?.Document) && filtering.Filtering.FiltersDistance &&
            (filtering.BudgetImageCount > 0 || filtering.FloatImageCount > 0 ||
             filtering.SamplerFallbackImageCount > 0))
        {
            notes.Add(Message("WorldScene.DistantFilteringStatus"));
        }

        if (SameNotes(Notes, notes))
        {
            return false;
        }

        Notes = [.. notes.Select(static note => WorldSceneNote.Create(note.Key, note.Arguments))];
        return true;
    }

    /// <summary>Compares published notes with the collected ones by key and argument values, in order.</summary>
    /// <param name="published">The published notes.</param>
    /// <param name="notes">The collected keys and arguments.</param>
    /// <returns>True when both hold the same notes.</returns>
    private static bool SameNotes(IReadOnlyList<WorldSceneNote> published,
        List<(string Key, object?[] Arguments)> notes)
    {
        return published.Count == notes.Count && published.Zip(notes).All(static pair =>
            string.Equals(pair.First.Key, pair.Second.Key, StringComparison.Ordinal) &&
            pair.First.Arguments.SequenceEqual(pair.Second.Arguments));
    }

    /// <summary>Rejects a continuation of a replaced, canceled or disposed presentation.</summary>
    /// <param name="operation">The presentation attempt.</param>
    /// <param name="token">The presentation lifetime.</param>
    private void RequireCurrent(long operation, CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        if (IsStale(operation))
        {
            throw new OperationCanceledException("The world scene presentation was replaced.", token);
        }
    }

    /// <summary>Tests whether a presentation attempt was replaced or the presenter disposed.</summary>
    /// <param name="operation">The attempt.</param>
    /// <returns>True when the attempt is no longer current.</returns>
    private bool IsStale(long operation)
    {
        return _disposed || operation != _operation;
    }

    /// <summary>Adopts the window's language owner once mounted.</summary>
    /// <param name="sender">The root.</param>
    /// <param name="args">The load notification.</param>
    private void OnLoaded(object sender, RoutedEventArgs args)
    {
        if (_disposed || Localization.Localization.GetContext(_root) is not { } owner ||
            ReferenceEquals(owner, _localization))
        {
            return;
        }

        if (_localization is not null)
        {
            _localization.Language.Changed -= OnLanguageChanged;
        }

        _localization = owner;
        owner.Language.Changed += OnLanguageChanged;
        _cameraControls.SetLocalization(owner);
        _overlay.SetLocalization(owner);
        RefreshText();
    }

    /// <summary>Refreshes captions in the new display language.</summary>
    /// <param name="sender">The language.</param>
    /// <param name="args">Unused.</param>
    private void OnLanguageChanged(object? sender, EventArgs args)
    {
        RefreshText();
    }

    /// <summary>Refreshes captions and accessible names from the shared catalog.</summary>
    private void RefreshText()
    {
        _strings = SharedStrings.Create(_localization?.Language.Culture,
            _localization?.Language.IsPseudoLocalized ?? false);
        _cameraHeading.Text = _strings.GetString("WorldScene.Camera");
        AutomationProperties.SetName(_settings, _cameraHeading.Text);
        _displayHeading.Text = _strings.GetString("WorldScene.Display");
        var pointSampling = _strings.GetString("WorldScene.PointSampling");
        var pointSamplingHelp = _strings.GetString("WorldScene.PointSamplingHelp");
        _pointSampling.Header = pointSampling;
        AutomationProperties.SetName(_pointSampling, pointSampling);
        AutomationProperties.SetHelpText(_pointSampling, pointSamplingHelp);
        ToolTipService.SetToolTip(_pointSampling, pointSamplingHelp);
        var distant = _strings.GetString("WorldScene.DistantFiltering");
        var distantHelp = _strings.GetString("WorldScene.DistantFilteringHelp");
        _distantFiltering.Header = distant;
        AutomationProperties.SetName(_distantFiltering, distant);
        AutomationProperties.SetHelpText(_distantFiltering, distantHelp);
        ToolTipService.SetToolTip(_distantFiltering, distantHelp);
        _layersHeading.Text = _strings.GetString("WorldScene.Layers");
        AutomationProperties.SetName(_layers, _layersHeading.Text);
        AutomationProperties.SetName(SceneView, _strings.GetString("WorldScene.Viewport"));
        AutomationProperties.SetName(_loading, _strings.GetString("WorldScene.Loading"));
        UpdateOverlay();
    }

    /// <summary>Shows the loading indicator and the blocking message; the note text is no longer placed in the view.</summary>
    private void UpdateOverlay()
    {
        UpdateControlsHelp();
        _loading.IsActive = IsPreparing;
        _loading.Visibility = IsPreparing ? Visibility.Visible : Visibility.Collapsed;
        if (IsPreparing)
        {
            _message.Text = _strings.GetString("WorldScene.Loading");
        }
        else
        {
            _message.Text = _messageText is { } message ? Render(message) : "";
        }

        _message.Visibility = _message.Text.Length > 0 ? Visibility.Visible : Visibility.Collapsed;
        _note.Text = string.Join("\n", _notes.Select(Render));
        _note.Visibility = _note.Text.Length > 0 ? Visibility.Visible : Visibility.Collapsed;
    }

    /// <summary>Shows only controls admitted by the exact existing camera and selectable placement domain.</summary>
    private void UpdateControlsHelp()
    {
        var input = _input;
        var current = !_disposed && _presentationActive && _bound && IsReady && Failure is null &&
                      !_token.IsCancellationRequested && input is { IsBound: true };
        if (current)
        {
            _overlay.SetControlsHelp(NativeSceneControlsHelp.ResourceKey(input!.Mode,
                input.AuthoredCameraNodeIndex.HasValue, _composition?.Map?.SelectableElementIds.Count > 0));
        }

        _overlay.SetPresentationActive(current);
        if (_overlay.OptionsButton.IsEnabled != current)
        {
            _overlay.OptionsButton.IsEnabled = current;
        }
    }

    /// <summary>Updates the shared help after a camera command without issuing another command or querying a frame.</summary>
    /// <param name="sender">The existing camera input.</param>
    /// <param name="args">Unused.</param>
    private void OnCameraInputStateChanged(object? sender, EventArgs args)
    {
        UpdateControlsHelp();
    }

    /// <summary>Applies the existing overlay menu's visibility choice without changing camera or renderer state.</summary>
    /// <param name="visibility">The requested strip visibility.</param>
    private void SetOverlayVisibility(SceneOverlayVisibility visibility)
    {
        _showControlsHelp = visibility.ShowControlsHelp;
        _overlay.SetVisibility(visibility);
    }

    /// <summary>Passes a new help text on to the host.</summary>
    /// <param name="sender">The overlay stage.</param>
    /// <param name="args">Unused.</param>
    private void OnOverlayHelpTextChanged(object? sender, EventArgs args)
    {
        ControlsHelpChanged?.Invoke(this, EventArgs.Empty);
    }

    /// <summary>Pairs a message key with its arguments.</summary>
    /// <param name="key">The resource key.</param>
    /// <param name="arguments">The format arguments.</param>
    /// <returns>The message.</returns>
    private static (string Key, object?[] Arguments) Message(string key, params object?[] arguments)
    {
        return (key, arguments);
    }

    /// <summary>Renders a message in the current language.</summary>
    /// <param name="message">The key and arguments.</param>
    /// <returns>The text.</returns>
    private string Render((string Key, object?[] Arguments) message)
    {
        return message.Arguments.Length == 0
            ? _strings.GetString(message.Key)
            : _strings.Format(message.Key, message.Arguments);
    }

    /// <summary>Retires the controls, the input and the native view, collecting every failure.</summary>
    /// <returns>The retirement.</returns>
    private async Task DisposeCoreAsync()
    {
        List<Exception> failures = [];
        try
        {
            // Close admission and drain composition, layout and native-adoption continuations before releasing
            // their borrowed source or touching final native retirement. Noncooperative providers are not abandoned.
            await _compositionOwner.DisposeAsync();
        }
        catch (Exception failure)
        {
            // LatestOnlyJob reports callback failures after drainage and retains that historical failure on retry.
            failures.Add(failure);
        }

        _requestedPresentation = null;
        _presentationToken = CancellationToken.None;
        _root.Loaded -= OnLoaded;
        _pointSampling.Toggled -= OnPointSamplingToggled;
        _distantFiltering.Toggled -= OnDistantFilteringToggled;
        if (_backgroundTimer is { } backgroundTimer)
        {
            backgroundTimer.Tick -= OnBackgroundTick;
            backgroundTimer.Stop();
            _backgroundTimer = null;
        }

        _backgroundCounter.Clear();
        _models = new ConcurrentDictionary<string, ModelDocument?>(StringComparer.Ordinal);
        _restore = null;
        _overlay.Retire();
        SceneView.StateChanged -= OnViewStateChanged;
        if (_localization is not null)
        {
            _localization.Language.Changed -= OnLanguageChanged;
        }

        _localization = null;
        if (_cameraControlsFailure is { } controlsFailure)
        {
            failures.Add(controlsFailure);
        }
        else
        {
            try
            {
                _cameraControls.Dispose();
            }
            catch (Exception failure)
            {
                // These controls mark themselves disposed before fallible native cleanup and cannot prove a retry.
                _cameraControlsFailure = failure;
                failures.Add(failure);
            }
        }

        try
        {
            RetireInput();
            DrainRetiredInputs();
        }
        catch (Exception failure)
        {
            failures.Add(failure);
        }

        try
        {
            await SceneView.DisposeAsync();
        }
        catch (Exception failure)
        {
            failures.Add(failure);
        }

        if (failures.Count != 0)
        {
            throw new AggregateException("World scene presenter retirement failed.", failures);
        }
    }

    /// <summary>Completes the already-published attempt without allowing cleanup callbacks to start a second drain.</summary>
    /// <param name="completion">The current attempt retained by every concurrent or reentrant caller.</param>
    private async Task CompleteDisposalAsync(TaskCompletionSource completion)
    {
        try
        {
            await DisposeCoreAsync();
            completion.TrySetResult();
        }
        catch (Exception failure)
        {
            completion.TrySetException(failure);
        }
    }
}
