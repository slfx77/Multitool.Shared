using System.Diagnostics.CodeAnalysis;
using System.Numerics;
using Slfx77.Multitool.Core.Inspection;
using Slfx77.Multitool.Core.Lifetime;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Presentation;
using Slfx77.Multitool.Media.Models;
using Slfx77.Multitool.WinUI.Rendering;
using Vortice.Direct3D;
using Vortice.Direct3D12;
using Vortice.Mathematics;

namespace Slfx77.Multitool.WinUI.Direct3D12.Scenes;

/// <summary>Draws one exact prepared ModelDocument through the shared native viewport session.</summary>
/// <remarks>
///     The containing session owns this renderer before initialization, retains its graphics
///     lease and surface during calls, and proves GPU retirement before disposal. Pose, normal and
///     image workspaces remain borrowed and must be serialized with rendering. This bounded profile
///     implements base color, authored rigid/deformed normal maps, occlusion and Lambert/unlit materials; game rendering
///     extensions remain explicit. A consumer screen background named by the initial parameters is drawn right after the
///     clear, before every scene draw (<see cref="SceneScreenBackgroundPass" />); without one the recorded commands are
///     exactly those of a renderer that has no screen background support.
/// </remarks>
internal sealed class SceneRenderer : INativeViewportRenderer
{
    private readonly SceneRenderBudget _budget;
    private readonly NativeSceneColorDomain _colorDomain;
    private readonly NativeSceneDepthFormat _depthFormat;
    private readonly NativeSceneDisplayBlends? _displayBlends;
    private readonly Func<INativeSceneDrawRoute>? _drawRouteFactory;
    private readonly NativeSceneSurfaceAnimation? _surfaceAnimation;
    private readonly NativeSceneDrawSchedule? _drawSchedule;
    private readonly bool _hasCameraAffectedNormals;
    private readonly bool _hasScreenBackground;
    private readonly bool _hasTransmission;
    private readonly bool _hasViewDepthOffsets;
    private readonly SceneDrawOrder _order;
    private readonly SceneTexturePixels _pixels;
    private readonly uint _preferredSampleCount;
    private readonly ScenePresentationWorkspace? _presentation;
    private readonly RetiredResourceDisposal _resources = new();

    private readonly SceneSampleWorkspace? _samples;

    // Recording is serialized; retain the public array-overload argument instead of allocating per clear.
    private readonly Vortice.RawRect[] _sceneClearRectangles = new Vortice.RawRect[1];

    [SuppressMessage("Usage", "CA2213", Justification =
        "InitializeResources registers this reusable texture retirement owner in _resources before populating it; Dispose drains _resources and retains failed releases.")]
    private readonly RetiredResourceDisposal _textureResources = new();

    private readonly int _thread = Environment.CurrentManagedThreadId;

    [SuppressMessage("Usage", "CA2213", Justification =
        "InitializeResources registers this owner in _resources before attribute initialization; Dispose drains that collection and retains failed releases for retry.")]
    private SceneAttributeBuffers? _attributeBuffers;

    private Direct3D12Device? _device;
    private IDirect3D12NativeSceneDrawRoute? _drawRoute;
    private bool _faulted;

    [SuppressMessage("Usage", "CA2213", Justification =
        "InitializeResources registers geometry in _resources before Initialize; Dispose drains that collection and retains failed releases for retry.")]
    private SceneGeometryBuffers? _geometry;

    private Direct3D12GraphicsLease? _graphics;
    private bool _initializationAttempted;
    private bool _initialized;

    [SuppressMessage("Usage", "CA2213", Justification =
        "Inspection registers this owner in _resources before Prepare allocates native targets; Dispose drains that collection and retains failed releases for retry.")]
    private SceneInspectionTargets? _inspectionTargets;

    private NativeViewportFrame _lastFrame;
    private SceneNormalWorkspace _normals;

    [SuppressMessage("Usage", "CA2213", Justification =
        "Rendering registers this owner in _resources before Prepare allocates the snapshot; Dispose drains that collection and retains failed releases for retry.")]
    private SceneOpaqueSnapshot? _opaqueSnapshot;

    private bool _operating;
    private bool _orderDirty = true;
    private SceneRenderParameters _parameters;

    [SuppressMessage("Usage", "CA2213", Justification =
        "InitializeResources registers pipelines in _resources before native initialization; Dispose drains that collection and retains failed releases for retry.")]
    private ScenePipelineResources? _pipeline;

    private ScenePoseWorkspace _pose;
    private ScenePresentationNormals? _presentationNormals;
    private Direct3D12RenderContext? _recording;
    private SceneNormalWorkspace _renderNormals;
    private long _sampleRevision;

    [SuppressMessage("Usage", "CA2213", Justification =
        "InitializeScreenBackground registers the pass in _resources before Initialize; Dispose drains that collection and retains failed releases for retry.")]
    private SceneScreenBackgroundPass? _screenBackground;

    private int? _selectedNodeIndex;
    private bool _selectionDirty = true;

    [SuppressMessage("Usage", "CA2213", Justification =
        "InitializeResources registers the overlay in _resources before Initialize; Dispose drains that collection and retains failed releases for retry.")]
    private SceneSelectionOverlay? _selectionOverlay;
    private readonly NativeSceneCollisionOverlay? _collisionSource;
    private SceneCollisionOverlay? _collisionOverlay;
    private bool _collisionOverlayVisible;

    private Matrix4x4 _skyProjection;
    private bool _stopping;

    [SuppressMessage("Usage", "CA2213", Justification =
        "InitializeResources registers frame targets in _resources before later Prepare calls; Dispose drains that collection and retains failed releases for retry.")]
    private SceneFrameTargets? _targets;

    [SuppressMessage("Usage", "CA2213", Justification =
        "InitializeTextures registers each graph in _textureResources before Initialize; replacement drains that owner, and final Dispose reaches it through _resources.")]
    private SceneTextureResources? _textures;

    private long _uploadedPresentationVersion;

    /// <summary>Retains a source whose positions and normals are published together through two complete CPU pairs.</summary>
    /// <param name="samples">Borrowed complete sample owner; evaluation and rendering are serialized on the owning thread.</param>
    /// <param name="pixels">Images prepared using the owner's currently published pose before rendering begins.</param>
    /// <param name="budget">Separate aligned native allocation limits.</param>
    /// <param name="parameters">Initial coherent camera and lighting sample.</param>
    /// <param name="sampleCount">One or four preferred color/depth samples; unsupported devices retain one sample.</param>
    /// <param name="drawRouteFactory">Optional resource-free application route owner created on the native thread.</param>
    /// <param name="colorDomain">
    ///     Immutable whole-scene color arithmetic; display-space output requires a complete application
    ///     route.
    /// </param>
    /// <param name="drawSchedule">Optional exact static transparent queue, retained without a second resource owner.</param>
    /// <param name="depthFormat">Exact color-pass and inspection depth storage.</param>
    /// <param name="displayBlends">Optional exact stock materials using display-encoded framebuffer blending.</param>
    /// <param name="layers">
    ///     The prepared input's shared layer state, or null to draw the source defaults of any declared layer sets.
    /// </param>
    /// <param name="collisionOverlay">Optional immutable geometry for the interactive collision wireframe.</param>
    /// <param name="surfaceAnimation">Optional source sampler for the current pose's vertex surfaces.</param>
    /// <exception cref="InvalidOperationException">The sample owner has no complete published sample.</exception>
    internal SceneRenderer(SceneSampleWorkspace samples, SceneTexturePixels pixels,
        SceneRenderBudget budget, SceneRenderParameters parameters, uint sampleCount = 1,
        Func<INativeSceneDrawRoute>? drawRouteFactory = null,
        NativeSceneColorDomain colorDomain = NativeSceneColorDomain.LinearLightSrgb,
        NativeSceneDrawSchedule? drawSchedule = null,
        NativeSceneDepthFormat depthFormat = NativeSceneDepthFormat.D32Float,
        NativeSceneDisplayBlends? displayBlends = null, SceneLayerVisibility? layers = null,
        NativeSceneCollisionOverlay? collisionOverlay = null, NativeSceneSurfaceAnimation? surfaceAnimation = null)
        : this(RequireSample(samples).Pose, samples.Normals, pixels, budget, parameters, sampleCount, colorDomain,
            drawSchedule, depthFormat, displayBlends, layers)
    {
        NativeSceneColorPolicy.ValidateProgram(colorDomain, drawRouteFactory is not null);
        if (drawSchedule is not null && drawRouteFactory is null)
        {
            throw new NotSupportedException("Scheduled scenes require complete application routes.");
        }

        _samples = samples;
        _drawRouteFactory = drawRouteFactory;
        _collisionSource = collisionOverlay;
        _surfaceAnimation = surfaceAnimation;
    }

    /// <summary>Retains one privately prepared scene domain and its explicit native rendering limits.</summary>
    /// <param name="pose">Borrowed published pose; updates must finish before Render begins.</param>
    /// <param name="normals">Borrowed complete normal sample for this exact pose's instance domain.</param>
    /// <param name="pixels">Borrowed completed image preparation for this exact pose.</param>
    /// <param name="budget">Separate aligned native allocation limits.</param>
    /// <param name="parameters">Initial coherent camera and linear lighting sample.</param>
    /// <param name="sampleCount">One or four preferred color/depth samples; unsupported devices retain one sample.</param>
    /// <param name="colorDomain">The immutable target arithmetic, validated before native initialization.</param>
    /// <param name="drawSchedule">Optional exact static transparent queue, checked before native allocation.</param>
    /// <param name="depthFormat">Exact depth storage validated before native initialization.</param>
    /// <param name="displayBlends">Optional exact stock materials using display-encoded framebuffer blending.</param>
    /// <param name="layers">
    ///     The prepared input's shared layer state, or null to draw the source defaults of any declared layer sets.
    /// </param>
    /// <exception cref="ArgumentNullException">A required prepared input is null.</exception>
    /// <exception cref="ArgumentException">
    ///     Prepared inputs do not share the same exact source domain, or the layer state belongs to another document.
    /// </exception>
    /// <exception cref="ArgumentOutOfRangeException">The requested sample count is neither one nor four.</exception>
    internal SceneRenderer(ScenePoseWorkspace pose, SceneNormalWorkspace normals, SceneTexturePixels pixels,
        SceneRenderBudget budget, SceneRenderParameters parameters, uint sampleCount = 1,
        NativeSceneColorDomain colorDomain = NativeSceneColorDomain.LinearLightSrgb,
        NativeSceneDrawSchedule? drawSchedule = null,
        NativeSceneDepthFormat depthFormat = NativeSceneDepthFormat.D32Float,
        NativeSceneDisplayBlends? displayBlends = null, SceneLayerVisibility? layers = null)
    {
        _ = NativeSceneDepthPolicy.TargetFormat(depthFormat);
        ArgumentNullException.ThrowIfNull(pose);
        ArgumentNullException.ThrowIfNull(normals);
        ArgumentNullException.ThrowIfNull(pixels);
        ArgumentNullException.ThrowIfNull(parameters);
        NativeSceneColorPolicy.ValidateBackground(colorDomain, parameters.BackgroundAlpha,
            parameters.ScreenBackground is not null);
        NativeSceneColorPolicy.ValidateMaterials(colorDomain, pose, drawSchedule, CancellationToken.None);
        displayBlends?.ValidatePose(pose, colorDomain, drawSchedule, CancellationToken.None);
        if (displayBlends is not null)
        {
            NativeSceneDisplayBlends.ValidateBackground(parameters.BackgroundAlpha,
                parameters.ScreenBackground is not null);
        }

        NativeSceneDrawOrderAdmission.ValidateParameters(drawSchedule, parameters);
        if (sampleCount is not (1 or 4))
        {
            throw new ArgumentOutOfRangeException(nameof(sampleCount));
        }

        if (!ReferenceEquals(pixels.Pose, pose) || !ReferenceEquals(normals.Document, pose.Document) ||
            !ReferenceEquals(normals.Instances, pose.Instances))
        {
            throw new ArgumentException("Scene rendering inputs must retain the exact same pose instance domain.");
        }

        _pose = pose;
        _normals = normals;
        _renderNormals = normals;
        _pixels = pixels;
        _budget = budget;
        _colorDomain = colorDomain;
        _depthFormat = depthFormat;
        _drawSchedule = drawSchedule;
        _displayBlends = displayBlends;
        _preferredSampleCount = sampleCount;
        _parameters = parameters;
        _hasScreenBackground = parameters.ScreenBackground is not null;
        var animatedVisibility = pose.Document.Animations.Any(static clip =>
            clip.PropertyTracks.Any(static track => track.Target.Kind == ScenePropertyKind.NodeVisibility));
        var authoredVisibility = pose.Document.Nodes.Any(static node => !node.Visible);
        // Layer sets keep the presentation so a toggle needs only its update and a new draw order.
        var layered = pose.Document.LayerSets.Count != 0;
        if (ScenePresentationWorkspace.HasEffects(pose.Document))
        {
            var presentation = ScenePresentationWorkspace.CreateForPose(pose, layers);
            if (layered || authoredVisibility || animatedVisibility || presentation.HasCameraAffectedSkins ||
                pose.Instances.Any(instance =>
                    presentation.IsSky(instance.NodeIndex) ||
                    presentation.IsBillboard(instance.NodeIndex) || presentation.IsFlipbook(instance.NodeIndex)))
            {
                if (presentation.RequiresCamera && parameters.Camera is null)
                {
                    throw new NotSupportedException("View-dependent scene geometry requires an explicit camera frame.");
                }

                _presentation = presentation;
                _hasCameraAffectedNormals = presentation.HasCameraAffectedSkins;
            }
        }

        _order = new SceneDrawOrder(pose, _presentation, budget.DrawOrderBytes, drawSchedule, displayBlends);
        _hasViewDepthOffsets = pose.Instances.Any(instance =>
        {
            var material = pose.Document.Meshes[instance.MeshIndex].Primitives[instance.PrimitiveIndex].MaterialIndex;
            return material is { } index && pose.Document.Materials[index].RenderState?.ViewDepthOffset is not null;
        });
        ValidateViewDepthParameters(parameters);
        _hasTransmission = pose.Instances.Any(instance =>
        {
            var material = pose.Document.Meshes[instance.MeshIndex].Primitives[instance.PrimitiveIndex].MaterialIndex;
            return material is { } index && pose.Document.Materials[index].TransmissionFactor > 0;
        });
    }

    /// <summary>Gets the pose version from the last successful real native Present.</summary>
    internal long PresentedPoseVersion { get; private set; }

    /// <summary>
    ///     Gets the complete sample revision acknowledged by the last real Present, independent of pair-local pose
    ///     versions.
    /// </summary>
    internal long PresentedSampleRevision { get; private set; }

    /// <summary>Gets the current viewport session generation from the last successful real native Present.</summary>
    internal long PresentedGeneration { get; private set; }

    /// <summary>Gets the number of successful real native Present calls from this renderer.</summary>
    internal long PresentedFrames { get; private set; }

    /// <summary>Gets submitted scene draws from the last successful render, including offscreen capture.</summary>
    internal int LastDrawCount { get; private set; }

    /// <summary>Gets the admitted visible color/depth sample count, or zero before device admission.</summary>
    internal uint SampleCount { get; private set; }

    /// <summary>Gets the background frame counter the next frame's screen background request carries.</summary>
    internal long BackgroundFrame { get; private set; }

    /// <summary>Gets conservative aligned texture staging bytes still owned before verified upload retirement.</summary>
    internal ulong TextureUploadAllocationBytes => _textures?.UploadAllocationBytes ?? 0;

    /// <summary>Gets admitted default texture bytes plus staging that has not fully retired.</summary>
    internal ulong ResidentTextureAllocationBytes => _textures?.ResidentAllocationBytes ?? 0;

    /// <summary>Gets the screen background's aligned texture and upload-bank bytes, charged to the texture budget.</summary>
    internal ulong ScreenBackgroundAllocationBytes => _screenBackground?.AllocationBytes ?? 0;

    /// <summary>Whether ID results must be ordered by acknowledged test depth while retaining original hit coordinates.</summary>
    internal bool UsesRasterInspectionDepth
    {
        get
        {
            VerifyIdle();
            if (!_initialized || _orderDirty)
            {
                throw new InvalidOperationException("Inspection requires an acknowledged rendered frame.");
            }

            return _hasViewDepthOffsets;
        }
    }

    /// <summary>Gets readiness only after all native owners initialize; a failed frame permanently faults this owner.</summary>
    public NativeViewportRenderState State => _stopping ? NativeViewportRenderState.Empty :
        _faulted ? NativeViewportRenderState.Faulted :
        _initialized ? NativeViewportRenderState.Ready : NativeViewportRenderState.Preparing;

    /// <summary>Gets false; the owning scene controller invalidates for camera and absolute pose updates.</summary>
    public bool RequiresContinuousFrames => false;

    /// <summary>Reports readiness and explicit parameter changes to the containing host.</summary>
    public event EventHandler? StateChanged;

    /// <summary>Publishes each native owner before allocating its resources under the borrowed graphics lease.</summary>
    /// <param name="graphics">The actual Direct3D12 lease retained by the containing viewport session.</param>
    /// <exception cref="ArgumentException">The lease is not the required native backend.</exception>
    /// <exception cref="InvalidOperationException">Initialization was attempted or prepared samples are incoherent.</exception>
    /// <remarks>Any partial failure leaves all allocated children reachable for retired disposal.</remarks>
    public void Initialize(INativeViewportGraphicsLease graphics)
    {
        VerifyIdle();
        if (_initializationAttempted)
        {
            throw new InvalidOperationException("Scene renderer initialization is one-shot.");
        }

        var lease = graphics as Direct3D12GraphicsLease ??
                    throw new ArgumentException("Scene rendering requires the shared Direct3D12 graphics provider.",
                        nameof(graphics));
        _graphics = lease;
        InitializeDevice(lease.Device);
    }

    /// <summary>Uploads a coherent pose, records source draws and presents through the existing shared native recorder.</summary>
    /// <param name="surface">Current borrowed surface from this exact graphics device.</param>
    /// <param name="frame">Exact presentation generation supplied by the containing session.</param>
    /// <returns>True only after actual native Present succeeds.</returns>
    /// <exception cref="InvalidOperationException">Readiness, sample identity or native frame completion fails.</exception>
    /// <remarks>
    ///     A partial recording or failed Present faults this owner; it is retired instead of replaying partially
    ///     transitioned uploads.
    /// </remarks>
    public bool Render(INativeViewportSurface surface, in NativeViewportFrame frame)
    {
        VerifyIdle();
        if (!_initialized || _graphics is null || surface is not Direct3D12Surface native ||
            !ReferenceEquals(native.Device, _graphics.Device))
        {
            throw new InvalidOperationException("The scene has no matching initialized native surface.");
        }

        RenderTarget(native, frame, null, CancellationToken.None);
        return true;
    }

    /// <summary>Releases all already-retired children while preserving failed owners and the borrowed lease for retry.</summary>
    /// <exception cref="InvalidOperationException">Disposal is cross-thread or a native operation is still active.</exception>
    /// <exception cref="AggregateException">A native child release failed and remains owned.</exception>
    public void Dispose()
    {
        if (Environment.CurrentManagedThreadId != _thread || _operating)
        {
            throw new InvalidOperationException("Scene retirement requires its idle owning UI thread.");
        }

        _device?.VerifyNoExternalCallback();
        _stopping = true;
        _resources.Dispose();
        _graphics = null;
        _device = null;
        _recording = null;
        _initialized = false;
    }

    /// <summary>Changes camera and lighting together without recreating the scene or any native resource owner.</summary>
    /// <param name="parameters">Complete finite camera and lighting sample.</param>
    /// <exception cref="InvalidOperationException">A native operation is active, faulted, or accessed from another thread.</exception>
    /// <exception cref="ObjectDisposedException">Retirement has begun.</exception>
    /// <exception cref="NotSupportedException">
    ///     The parameters add or remove a screen background (another source object of the same presence is accepted), or
    ///     view-dependent content lacks a camera frame.
    /// </exception>
    internal void SetParameters(SceneRenderParameters parameters)
    {
        VerifyIdle();
        ArgumentNullException.ThrowIfNull(parameters);
        NativeSceneColorPolicy.ValidateBackground(_colorDomain, parameters.BackgroundAlpha,
            parameters.ScreenBackground is not null);
        NativeSceneDrawOrderAdmission.ValidateParameters(_drawSchedule, parameters);
        if (_displayBlends is not null)
        {
            NativeSceneDisplayBlends.ValidateBackground(parameters.BackgroundAlpha,
                parameters.ScreenBackground is not null);
        }

        if (parameters.ScreenBackground is not null != _hasScreenBackground)
        {
            throw new NotSupportedException(
                "A scene renderer keeps the screen background presence it was created with.");
        }

        if (_hasViewDepthOffsets && parameters.Camera is null)
        {
            throw new NotSupportedException("Explicit view-depth offsets require an acknowledged camera frame.");
        }

        if (_presentation?.RequiresCamera == true && parameters.Camera is null)
        {
            throw new NotSupportedException("View-dependent scene geometry requires an explicit camera frame.");
        }

        _parameters = parameters;
        _orderDirty = true;
        StateChanged?.Invoke(this, EventArgs.Empty);
    }

    /// <summary>Whether the current renderer draws its source's collision lines.</summary>
    internal bool CollisionOverlayVisible => _collisionOverlayVisible;

    /// <summary>Changes the displayed overlay while retaining the already prepared scene and camera.</summary>
    internal bool SetCollisionOverlayVisible(bool visible)
    {
        VerifyIdle();
        if (_collisionSource is null || _collisionOverlayVisible == visible)
        {
            return false;
        }

        _collisionOverlayVisible = visible;
        StateChanged?.Invoke(this, EventArgs.Empty);
        return true;
    }

    /// <summary>Changes only the outline's original node index within this renderer's exact source document.</summary>
    /// <param name="nodeIndex">Selected placement, or null to remove the outline.</param>
    /// <exception cref="ArgumentOutOfRangeException">The index is outside this source's nodes.</exception>
    /// <exception cref="InvalidOperationException">The renderer is operating, faulted or accessed from another thread.</exception>
    internal void SetSelection(int? nodeIndex)
    {
        VerifyIdle();
        if (nodeIndex is { } node && (uint)node >= (uint)_pose.Document.Nodes.Count)
        {
            throw new ArgumentOutOfRangeException(nameof(nodeIndex));
        }

        if (_selectedNodeIndex == nodeIndex)
        {
            return;
        }

        _selectedNodeIndex = nodeIndex;
        _selectionDirty = true;
        StateChanged?.Invoke(this, EventArgs.Empty);
    }

    /// <summary>Asks for one frame that redraws the shared layer state the presentation reads.</summary>
    /// <exception cref="InvalidOperationException">The renderer is operating, faulted or accessed from another thread.</exception>
    /// <exception cref="ObjectDisposedException">Retirement has begun.</exception>
    /// <remarks>
    ///     The next frame re-runs the presentation update and the draw order only: no pose is published, no geometry
    ///     is staged and no GPU resource changes. A scene whose skins face the camera restages them, as after any
    ///     camera change. A scene without layer sets has nothing to redraw.
    /// </remarks>
    internal void InvalidateVisibility()
    {
        VerifyIdle();
        if (_presentation?.Layers is null)
        {
            return;
        }

        _orderDirty = true;
        StateChanged?.Invoke(this, EventArgs.Empty);
    }

    /// <summary>Sets the background frame counter that the screen background request of every later frame carries.</summary>
    /// <param name="frame">The nonnegative counter.</param>
    /// <exception cref="ArgumentOutOfRangeException">The counter is negative.</exception>
    /// <exception cref="InvalidOperationException">The renderer is operating, faulted or accessed from another thread.</exception>
    /// <exception cref="ObjectDisposedException">Retirement has begun.</exception>
    /// <remarks>
    ///     A change requests exactly one more frame through <see cref="StateChanged" /> when the scene draws a screen
    ///     background; it changes neither the camera nor the presentation proof, and requests no continuous frames.
    /// </remarks>
    internal void SetBackgroundFrame(long frame)
    {
        VerifyIdle();
        ArgumentOutOfRangeException.ThrowIfNegative(frame);
        if (BackgroundFrame == frame)
        {
            return;
        }

        BackgroundFrame = frame;
        if (_hasScreenBackground)
        {
            StateChanged?.Invoke(this, EventArgs.Empty);
        }
    }

    /// <summary>Initializes the same scene pipeline for an explicitly owned offscreen device.</summary>
    /// <param name="device">The capture owner retains this device until renderer retirement.</param>
    internal void InitializeOffscreen(Direct3D12Device device)
    {
        InitializeDevice(device);
    }

    /// <summary>Registers and initializes scene children once, independently of the target's presentation mechanism.</summary>
    /// <param name="device">The caller-owned graphics device on this renderer's thread.</param>
    private void InitializeDevice(Direct3D12Device device)
    {
        VerifyIdle();
        ArgumentNullException.ThrowIfNull(device);
        if (_initializationAttempted)
        {
            throw new InvalidOperationException("Scene renderer initialization is one-shot.");
        }

        _initializationAttempted = true;
        _device = device;
        _operating = true;
        try
        {
            _recording = _graphics is null
                ? Direct3D12RenderContext.ForDevice(device)
                : Direct3D12RenderContext.FromLease(_graphics);
            _recording.Prepare(this, static (in context, renderer) => renderer.InitializeResources(in context));
            _initialized = true;
        }
        catch
        {
            _faulted = true;
            throw;
        }
        finally
        {
            _operating = false;
        }

        StateChanged?.Invoke(this, EventArgs.Empty);
    }

    /// <summary>Allocates scene resources inside the same guarded preparation callback available to application renderers.</summary>
    /// <remarks>
    ///     Children are owned before their fallible initialization; the enclosing viewport retains every prerequisite on
    ///     failure.
    /// </remarks>
    /// <param name="context">Active preparation scope enclosing all application resource creation.</param>
    private void InitializeResources(in Direct3D12PreparationContext context)
    {
        var device = _device!;
        NativeSceneColorPolicy.ValidateProgram(_colorDomain, _drawRouteFactory is not null);
        if (_drawSchedule is not null && _drawRouteFactory is null)
        {
            throw new NotSupportedException("Scheduled scenes require complete application routes.");
        }

        SampleCount = SceneMultisampling.SelectSampleCount(device, _preferredSampleCount, _hasTransmission,
            _colorDomain, _depthFormat, _displayBlends is not null);
        CaptureSample();
        VerifySamples();
        (int MeshIndex, int PrimitiveIndex)[] sourceNormals = [];
        if (_drawRouteFactory is not null)
        {
            var route = _drawRouteFactory() ??
                        throw new InvalidOperationException("The application draw-route factory returned no owner.");
            // Retain the owner before querying application properties or performing fallible native initialization.
            _resources.Add(route, "application scene draw route");
            _drawRoute = route as IDirect3D12NativeSceneDrawRoute ??
                         throw new NotSupportedException("The application draw route does not support Direct3D12.");
            if (!ReferenceEquals(route.Document, _pose.Document))
            {
                throw new ArgumentException("A draw route must retain this exact source document.");
            }

            var declarations = route.Primitives ??
                               throw new ArgumentException("A draw route must declare its source primitives.");
            var snapshot = declarations.ToArray();
            NativeSceneColorPolicy.ValidateCoverage(_colorDomain, _pose, snapshot);
            NativeSceneDrawOrderAdmission.ValidateRoutes(_pose, _drawSchedule, snapshot);
            _pixels.ApplicationTextures?.ValidateRoutes(snapshot);
            _displayBlends?.ValidateRoutes(snapshot);
            _attributeBuffers = new SceneAttributeBuffers(device, _pose, snapshot);
            _resources.Add(_attributeBuffers, "application scene source attributes");
            sourceNormals = snapshot.Where(static primitive => primitive.NormalPolicy == NativeSceneNormalPolicy.Source)
                .Select(static primitive => (primitive.MeshIndex, primitive.PrimitiveIndex)).ToArray();
        }

        if (_hasCameraAffectedNormals || sourceNormals.Length != 0)
        {
            _presentationNormals = new ScenePresentationNormals(_pose, _normals.MinimumReciprocalCondition,
                _budget.PresentedNormalBytes, sourceNormals);
        }

        var attributeBytes = _attributeBuffers?.AllocationBytes ?? 0;
        var collisionBytes = _collisionSource is { } collision
            ? SceneUploadBuffer.GetAllocationSize(device, collision.ByteLength)
            : 0;
        var reservedBytes = checked(attributeBytes + collisionBytes +
                                    SceneUploadBuffer.GetAllocationSize(device, SceneSelectionOverlay.AllocationByteLength));
        if (reservedBytes > _budget.GeometryBytes)
        {
            throw new InvalidOperationException(_collisionSource is null
                ? "The scene geometry budget cannot admit source attributes and its fixed selection outline."
                : "The scene geometry budget cannot admit source attributes and overlays.");
        }

        _geometry = new SceneGeometryBuffers(device, _pose);
        _resources.Add(_geometry, "scene geometry");
        _geometry.Initialize(_budget.GeometryBytes - reservedBytes, default);
        _attributeBuffers?.Initialize(default);
        _drawRoute?.Initialize(in context, SampleCount);
        _selectionOverlay = new SceneSelectionOverlay(device);
        _resources.Add(_selectionOverlay, "scene selection outline");
        _selectionOverlay.Initialize();
        if (_collisionSource is { } wireframe)
        {
            _collisionOverlay = new SceneCollisionOverlay(device, wireframe);
            _resources.Add(_collisionOverlay, "scene collision wireframe");
            _collisionOverlay.Initialize();
        }
        _resources.Add(_textureResources, "scene texture graphs");
        InitializeTextures(_budget.TextureBytes, default);
        _pipeline = new ScenePipelineResources(device, SampleCount, _colorDomain, _depthFormat);
        _resources.Add(_pipeline, "scene pipelines");
        _pipeline.Initialize(_collisionOverlay is not null);
        if (_displayBlends is not null)
        {
            _pipeline.PrepareDisplayBlendPipelines();
        }

        if (_hasTransmission)
        {
            _pipeline.PrepareTransmissionPipelines();
        }

        if (_hasViewDepthOffsets)
        {
            _pipeline.PrepareViewDepthOffsetPipelines();
        }

        InitializeScreenBackground(device);
        _targets = new SceneFrameTargets(device, SampleCount, _colorDomain, _depthFormat, _displayBlends is not null);
        _resources.Add(_targets, "scene frame targets");
    }

    /// <summary>Creates the screen background pass for a scene that declares a source; any other scene creates nothing.</summary>
    /// <param name="device">The renderer's device, inside the guarded preparation callback.</param>
    /// <remarks>The pass is owned before its fallible initialization, as every renderer child is.</remarks>
    private void InitializeScreenBackground(Direct3D12Device device)
    {
        if (!_hasScreenBackground)
        {
            return;
        }

        _screenBackground = new SceneScreenBackgroundPass(device, SampleCount, AdmitScreenBackground, _depthFormat);
        _resources.Add(_screenBackground, "scene screen background");
        _screenBackground.Initialize();
    }

    /// <summary>Owns each texture graph before its fallible initialization, under one reusable retirement owner.</summary>
    /// <param name="maximumBytes">The complete graph's aligned texture and staging allowance.</param>
    /// <param name="cancellationToken">Cancellation during graph preflight, allocation and row copies.</param>
    private void InitializeTextures(ulong maximumBytes, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var textures = new SceneTextureResources(_device!, _pixels, _drawRoute is not null, _hasScreenBackground);
        _textureResources.Add(textures, "scene textures");
        _textures = textures;
        textures.Initialize(maximumBytes, cancellationToken);
    }

    /// <summary>Gives the required background capacity priority over optional display mip chains.</summary>
    /// <param name="backgroundBytes">The exact aligned background texture and two upload-bank allocation.</param>
    /// <param name="cancellationToken">Cancellation before retirement and throughout replacement graph preparation.</param>
    /// <returns>The current graph, or its owned replacement admitted within the remaining budget.</returns>
    /// <remarks>
    ///     The pass has retired its old image before this call, so replacement never overlaps old background storage.
    ///     A graph that already fits is retained; a failed replacement remains owned and faults the frame.
    /// </remarks>
    private SceneTextureResources AdmitScreenBackground(ulong backgroundBytes, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (backgroundBytes > _budget.TextureBytes)
        {
            throw new InvalidOperationException("The screen background exceeds the scene texture budget.");
        }

        var maximumBytes = _budget.TextureBytes - backgroundBytes;
        if (_textures!.AllocationBytes <= maximumBytes)
        {
            return _textures;
        }

        _device!.PrepareResourceUpdates();
        cancellationToken.ThrowIfCancellationRequested();
        _textureResources.Dispose();
        // A completed fence can still leave failed staging releases owned by the device. Do not spend their bytes again.
        if (_textures.UploadAllocationBytes != 0)
        {
            throw new InvalidOperationException(
                "Retired scene texture staging must be released before readmitting display mipmaps.");
        }

        _textures = null;
        cancellationToken.ThrowIfCancellationRequested();
        InitializeTextures(maximumBytes, cancellationToken);
        cancellationToken.ThrowIfCancellationRequested();
        _screenBackground!.RebindDescriptor(_textures!);
        _opaqueSnapshot?.RebindDescriptors(_textures!);
        return _textures!;
    }

    /// <summary>Submits the ordinary scene draws and a target copy without presenting a window or advancing viewport counters.</summary>
    /// <param name="target">Fixed offscreen target owned by the capture operation.</param>
    /// <param name="readback">Preallocated exact-target readback, retained until its copy fence completes.</param>
    /// <param name="cancellationToken">Cancellation during CPU staging or recording; the caller still proves retirement.</param>
    internal void RenderOffscreen(Direct3D12OffscreenTarget target, Direct3D12TargetReadback readback,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(target);
        ArgumentNullException.ThrowIfNull(readback);
        RenderTarget(target, default, readback, cancellationToken);
    }

    /// <summary>Records one whole-frame inspection pass of the staged frame, and its copy, after the color frame.</summary>
    /// <param name="targets">Prepared full-size integer, depth and readback owner on this renderer's device.</param>
    /// <param name="cancellationToken">Checked before recording and between draws; cancellation faults this renderer.</param>
    /// <remarks>Uses <see cref="Inspect" />'s guard and pipelines, but one depth buffer for the whole frame.</remarks>
    internal void RenderOffscreenInspection(SceneInspectionFrameTargets targets, CancellationToken cancellationToken)
    {
        VerifyIdle();
        if (!_initialized || _device is null || _orderDirty || !_geometry!.HasPose ||
            _geometry.PoseVersion != _sampleRevision ||
            (_hasCameraAffectedNormals && _uploadedPresentationVersion != _presentation!.Version))
        {
            throw new InvalidOperationException("Inspection requires an unchanged staged native frame.");
        }

        VerifySamples();
        var steps = SceneInspectionFrameOrder.Create(_order, _pose, _presentation, cancellationToken);
        _pipeline!.GetInspectionPipeline(false, false, _parameters.Wireframe);
        if (_hasViewDepthOffsets)
        {
            _pipeline.GetInspectionPipeline(false, false, _parameters.Wireframe, true);
        }

        _operating = true;
        try
        {
            _recording!.RecordTarget(targets, in _lastFrame, (Renderer: this, Targets: targets, Steps: steps,
                    Token: cancellationToken), static (in context, state) => state.Targets.RecordPass(in context,
                    state.Steps, state.Renderer._geometry!, state.Renderer._textures!,
                    state.Renderer._pipeline!.RootSignature, state.Renderer._parameters.PreferredAspectRatio,
                    state.Renderer, static (in frame, owner, index) => owner.Draw(in frame, index, true), state.Token),
                false, cancellationToken);
        }
        catch
        {
            _faulted = true;
            throw;
        }
        finally
        {
            _operating = false;
        }
    }

    /// <summary>Borrows the acknowledged authored draw order for synchronous inspection result resolution.</summary>
    /// <returns>The existing original-instance comparer, or null when the scene keeps ordinary ordering.</returns>
    /// <exception cref="InvalidOperationException">The renderer has no unchanged staged frame.</exception>
    /// <remarks>Call after successful inspection and serialize rendering or retirement until resolution completes.</remarks>
    internal IComparer<int>? GetInspectionDrawOrder()
    {
        VerifyIdle();
        if (!_initialized || _orderDirty)
        {
            throw new InvalidOperationException("Inspection ordering requires an unchanged staged native frame.");
        }

        VerifySamples();
        return _order.HasAuthoredOrdering || _hasViewDepthOffsets ? _order : null;
    }

    /// <summary>Admits every selected typed rule before accepting a camera or starting GPU recording.</summary>
    /// <param name="parameters">The proposed complete camera and lighting sample.</param>
    /// <exception cref="NotSupportedException">An offset lacks a coherent camera or representable shader terms.</exception>
    private void ValidateViewDepthParameters(SceneRenderParameters parameters)
    {
        if (!_hasViewDepthOffsets)
        {
            return;
        }

        foreach (var instance in _pose.Instances)
        {
            var index = _pose.Document.Meshes[instance.MeshIndex].Primitives[instance.PrimitiveIndex].MaterialIndex;
            if (index is { } material)
            {
                SceneViewDepthOffsetParameters.Create(_pose.Document.Materials[material].RenderState?.ViewDepthOffset,
                    parameters.Camera);
            }
        }
    }

    /// <summary>Queries the already staged frame with one integer/depth result per original candidate node.</summary>
    /// <param name="candidates">Conservative original node/primitive ranges, with no semantic identity aliases.</param>
    /// <param name="location">Device pixel and derivative quad within the original physical viewport.</param>
    /// <param name="faces">Additional posed-world winding restriction; material culling still applies.</param>
    /// <param name="cancellationToken">Cancellation before recording, between nodes and after mandatory queue drain.</param>
    /// <returns>Owned nearest surviving instance/triangle/depth pixels in candidate order; zero identifiers mean a miss.</returns>
    /// <remarks>
    ///     The same geometry, transforms, textures and samplers draw into a two-by-two target using
    ///     the original viewport scale. Each node receives fresh depth so opaque references do not prevent
    ///     repeated-click selection behind them. There is one recording, submission and fence for the batch.
    ///     Authored ordering sorts each candidate's original range with reusable storage in O(C log C) time
    ///     for C candidate draws; undeclared scenes retain their original linear submission path.
    ///     No pose evaluation, camera change, visible presentation, selection overlay or playback tick occurs.
    /// </remarks>
    internal SceneInspectionPixel[] Inspect(IReadOnlyList<SceneInspectionCandidate> candidates,
        SceneInspectionLocation location, InspectionTriangleFaces faces, CancellationToken cancellationToken)
    {
        VerifyIdle();
        ArgumentNullException.ThrowIfNull(candidates);
        cancellationToken.ThrowIfCancellationRequested();
        if (!_initialized || _device is null || _orderDirty || !_geometry!.HasPose ||
            _geometry.PoseVersion != _sampleRevision ||
            (_hasCameraAffectedNormals && _uploadedPresentationVersion != _presentation!.Version))
        {
            throw new InvalidOperationException("Inspection requires an unchanged staged native frame.");
        }

        if (faces is < InspectionTriangleFaces.Both or > InspectionTriangleFaces.Back)
        {
            throw new ArgumentOutOfRangeException(nameof(faces));
        }

        VerifySamples();
        if (candidates.Count == 0)
        {
            return [];
        }

        foreach (var candidate in candidates)
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (candidate.FirstInstance < 0 || candidate.InstanceCount <= 0 ||
                candidate.FirstInstance > _pose.Instances.Count - candidate.InstanceCount)
            {
                throw new ArgumentException("Raster candidate has an invalid instance range.", nameof(candidates));
            }

            for (var index = candidate.FirstInstance;
                 index < candidate.FirstInstance + candidate.InstanceCount;
                 index++)
            {
                if (_pose.Instances[index].NodeIndex != candidate.NodeIndex)
                {
                    throw new ArgumentException("Raster candidate crosses source node identities.", nameof(candidates));
                }
            }
        }

        if (_inspectionTargets is null)
        {
            _inspectionTargets = new SceneInspectionTargets(_device, _depthFormat);
            _resources.Add(_inspectionTargets, "scene inspection targets and readback");
        }

        // Admission and shader creation precede recording; a budget failure cannot strand a command list.
        _inspectionTargets.Prepare(candidates.Count, _budget.InspectionBytes);
        _pipeline!.GetInspectionPipeline(false, false, _parameters.Wireframe);
        if (_hasViewDepthOffsets)
        {
            _pipeline.GetInspectionPipeline(false, false, _parameters.Wireframe, true);
        }

        cancellationToken.ThrowIfCancellationRequested();
        _operating = true;
        try
        {
            // Cancellation inside this bounded query stops additional draws but still submits/drains the
            // already recorded prefix. It does not fault the shared recorder as a callback failure would.
            _recording!.RecordTarget(_inspectionTargets, in _lastFrame,
                (Renderer: this, Candidates: candidates, Location: location, Faces: faces, Token: cancellationToken),
                static (in context, state) => state.Renderer.RecordInspection(in context,
                    state.Candidates, state.Location, state.Faces, state.Token), false, CancellationToken.None);
            cancellationToken.ThrowIfCancellationRequested();
            return _inspectionTargets.Read(location.PixelX & 1, location.PixelY & 1, cancellationToken);
        }
        catch (OperationCanceledException canceled) when (!_recording!.IsFaulted)
        {
            try
            {
                _device.PrepareResourceUpdates();
            }
            catch (Exception retirementFailure)
            {
                _faulted = true;
                throw new AggregateException("Canceled inspection could not retire its native work.", canceled,
                    retirementFailure);
            }

            throw;
        }
        catch
        {
            _faulted = true;
            throw;
        }
        finally
        {
            _operating = false;
        }
    }

    /// <summary>Records the existing bounded integer query within the same guarded callback as color rendering.</summary>
    /// <param name="context">Active integer-target recording scope, with unchanged visible-frame identity.</param>
    /// <param name="candidates">Validated original node-instance ranges.</param>
    /// <param name="location">Even translated viewport and requested derivative lane.</param>
    /// <param name="faces">Requested geometric surface faces.</param>
    /// <param name="cancellationToken">Stops recording further draws; the caller drains the recorded prefix.</param>
    private void RecordInspection(in Direct3D12FrameContext context,
        IReadOnlyList<SceneInspectionCandidate> candidates, SceneInspectionLocation location,
        InspectionTriangleFaces faces, CancellationToken cancellationToken)
    {
        var commands = context.CommandList;
        _geometry!.EnlistRead();
        RestoreInspectionBindings(commands, location);
        var (_, target) = _inspectionTargets!.CurrentTarget();
        for (var slot = 0; slot < candidates.Count; slot++)
        {
            if (cancellationToken.IsCancellationRequested)
            {
                return;
            }

            var candidate = candidates[slot];
            commands.ClearRenderTargetView(target, new Color4(0, 0, 0, 0));
            commands.ClearDepthStencilView(_inspectionTargets.DepthTarget, ClearFlags.Depth, 1, 0);
            var ordered = _order.HasAuthoredOrdering
                ? _order.GetInspectionIndices(candidate.FirstInstance, candidate.InstanceCount)
                : default;
            for (var ordinal = 0; ordinal < candidate.InstanceCount; ordinal++)
            {
                if (cancellationToken.IsCancellationRequested)
                {
                    return;
                }

                var index = _order.HasAuthoredOrdering ? ordered[ordinal] : candidate.FirstInstance + ordinal;
                var node = _pose.Instances[index].NodeIndex;
                if (_presentation is not null &&
                    (_presentation.IsSky(node) || !_presentation.IsVisible(node)))
                {
                    continue;
                }

                if (Draw(in context, index, true, faces, inspectionLocation: location))
                {
                    RestoreInspectionBindings(commands, location);
                }
            }

            _inspectionTargets.Record(commands, slot);
        }
    }

    /// <summary>Restores the integer/depth targets and translated derivative quad after application recording.</summary>
    /// <param name="commands">The same open integer-query recorder.</param>
    /// <param name="location">Full visible viewport translated onto the two-by-two target.</param>
    private void RestoreInspectionBindings(ID3D12GraphicsCommandList commands, SceneInspectionLocation location)
    {
        _textures!.Bind(commands);
        commands.SetGraphicsRootSignature(_pipeline!.RootSignature);
        commands.RSSetViewport(new Viewport(location.X - location.QuadX, location.Y - location.QuadY,
            location.Width, location.Height, 0, 1));
        commands.RSSetScissorRect(new Vortice.RawRect(Math.Max(0, location.X - location.QuadX),
            Math.Max(0, location.Y - location.QuadY),
            Math.Min(2, location.X + (int)location.Width - location.QuadX),
            Math.Min(2, location.Y + (int)location.Height - location.QuadY)));
        commands.OMSetRenderTargets(_inspectionTargets!.CurrentTarget().Target, _inspectionTargets.DepthTarget);
        commands.IASetPrimitiveTopology(PrimitiveTopology.TriangleList);
        RestoreFixedDefaults(commands);
    }

    /// <summary>Stages and records one coherent scene through a common native pipeline for visible and offscreen targets.</summary>
    /// <param name="native">Exact target on the retained device.</param>
    /// <param name="frame">Viewport generation for a real presentation; ignored by offscreen capture.</param>
    /// <param name="readback">Null for actual viewport presentation, otherwise the owned offscreen copy.</param>
    /// <param name="cancellationToken">Checked during bounded staging and between primitive draws.</param>
    private void RenderTarget(IDirect3D12RenderTarget native, in NativeViewportFrame frame,
        Direct3D12TargetReadback? readback, CancellationToken cancellationToken)
    {
        VerifyIdle();
        if (!_initialized || _device is null || !ReferenceEquals(native.Device, _device))
        {
            throw new InvalidOperationException("The scene has no matching initialized native target.");
        }

        cancellationToken.ThrowIfCancellationRequested();
        _operating = true;
        try
        {
            CaptureSample();
            VerifySamples();
            var version = _pose.Version;
            var revision = _sampleRevision;
            var poseChanged = !_geometry!.HasPose || _geometry.PoseVersion != revision;
            if (poseChanged || _presentation?.IsCurrentFor(_pose) == false)
            {
                _orderDirty = true;
            }

            if (_orderDirty && _presentation is not null)
            {
                _presentation.Update(_pose, _parameters.Camera, cancellationToken);
                _skyProjection = _parameters.Camera is { } camera
                    ? SceneSkyProjection.Create(camera)
                    : _parameters.ViewProjection;
            }

            if (_presentationNormals is not null && (poseChanged ||
                                                     (_hasCameraAffectedNormals && _uploadedPresentationVersion !=
                                                         _presentation!.Version)))
            {
                _renderNormals = _presentationNormals.Evaluate(_pose,
                    _hasCameraAffectedNormals ? _presentation : null, cancellationToken);
            }

            if (_presentationNormals is null)
            {
                _renderNormals = _normals;
            }

            // Camera-only joint facing changes vertices as well as draw matrices. Restage both
            // positions and directions together even when the absolute animation pose is unchanged.
            if (poseChanged || (_hasCameraAffectedNormals &&
                                _uploadedPresentationVersion != _presentation!.Version))
            {
                SceneMaterialDrawState.Validate(_pose, cancellationToken);
                var surface = _surfaceAnimation?.Invoke(_pose.PresentationTimeSeconds);
                _geometry.BeginPose(revision, cancellationToken);
                for (var instance = 0; instance < _pose.Instances.Count; instance++)
                {
                    cancellationToken.ThrowIfCancellationRequested();
                    _geometry.StageInstance(instance,
                        (_presentation?.GetWorldPositions(instance) ?? _pose.GetWorldPositions(instance)).Span,
                        _renderNormals.GetWorldNormals(instance).Span,
                        _pose.WorldMatrices.Span[_pose.Instances[instance].NodeIndex],
                        _renderNormals.GetWorldTangents(instance).Span,
                        _renderNormals.GetWorldBitangents(instance).Span, _pose, surface);
                }

                VerifySamples();
                if (_pose.Version != version)
                {
                    throw new InvalidOperationException("The scene pose changed during native staging.");
                }

                _geometry.CommitPose();
                _uploadedPresentationVersion = _presentation?.Version ?? 0;
                _orderDirty = true;
            }

            if (_orderDirty)
            {
                _order.Update(_parameters, _presentation, cancellationToken);
                _orderDirty = false;
                _selectionDirty = true;
            }

            if (_selectionDirty)
            {
                _selectionOverlay!.Prepare(_pose, _selectedNodeIndex, _presentation);
                _selectionDirty = false;
            }

            _targets!.Prepare(native, _budget.DepthBytes, _budget.MultisampleColorBytes);
            if (_hasTransmission)
            {
                if (_opaqueSnapshot is null)
                {
                    _opaqueSnapshot = new SceneOpaqueSnapshot(_device, SampleCount);
                    _resources.Add(_opaqueSnapshot, "opaque scene transmission snapshot");
                }

                _opaqueSnapshot.Prepare(native.PixelWidth, native.PixelHeight, _budget.TransmissionBytes, _textures!,
                    native.CurrentTarget().Buffer, SampleCount > 1 ? _targets.ColorResource : null);
            }

            PrepareScreenBackground(native, cancellationToken);
            _recording!.RecordTarget(native, in frame,
                (Renderer: this, Target: native, Readback: readback, Token: cancellationToken),
                static (in context, state) =>
                    state.Renderer.RecordCommands(in context, state.Target, state.Readback, state.Token),
                readback is null, cancellationToken);
            _lastFrame = frame;
            LastDrawCount = _order.Indices.Length;
            if (readback is null)
            {
                PresentedPoseVersion = version;
                PresentedSampleRevision = revision;
                PresentedGeneration = frame.Generation;
                PresentedFrames++;
            }
        }
        catch
        {
            _faulted = true;
            throw;
        }
        finally
        {
            _operating = false;
        }
    }

    /// <summary>
    ///     Records scene policy using the public borrowed frame context while Shared retains submission and abort
    ///     authority.
    /// </summary>
    /// <param name="context">Synchronous exact-frame access, invalid outside this callback.</param>
    /// <param name="target">Stable internal target used by scene-wide binding restoration.</param>
    /// <param name="readback">Optional offscreen copy recorded before Shared submits the frame.</param>
    /// <param name="cancellationToken">Checked between primitive draws and shared passes.</param>
    private void RecordCommands(in Direct3D12FrameContext context, IDirect3D12RenderTarget target,
        Direct3D12TargetReadback? readback, CancellationToken cancellationToken)
    {
        var commands = context.CommandList;
        var color = context.ColorResource;
        _geometry!.EnlistRead();
        _textures!.RecordUploads(commands);
        RestoreSceneBindings(commands, target);
        // Straight source alpha composes into premultiplied target color, including a translucent clear.
        var alpha = _parameters.BackgroundAlpha;
        var background = NativeSceneColorPolicy.TargetColor(_parameters.Background, _colorDomain) * alpha;
        ClearSceneColor(commands, _targets!.ColorTarget,
            new Color4(background.X, background.Y, background.Z, alpha),
            SceneViewportFraming.Resolve(target.PixelWidth, target.PixelHeight, _parameters.PreferredAspectRatio));
        commands.ClearDepthStencilView(_targets.DepthTarget, ClearFlags.Depth, 1, 0);
        RecordScreenBackground(commands, target);
        var snapshotRecorded = false;
        var opaqueBlendRecorded = false;
        var backgroundDepthPending = _order.HasBackgroundPhase;
        foreach (var instance in _order.Indices)
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (_order.TakeBackgroundDepthClear(instance, ref backgroundDepthPending))
            {
                var clear = _depthFormat == NativeSceneDepthFormat.D24UnormS8
                    ? ClearFlags.Depth | ClearFlags.Stencil
                    : ClearFlags.Depth;
                commands.ClearDepthStencilView(_targets.DepthTarget, clear, 1, 0);
            }

            if (!opaqueBlendRecorded && _order.UsesOpaqueSnapshot(instance))
            {
                // Finish every opaque blend fragment before transmission captures its backing or soft coverage draws.
                DrawOpaqueBlendFragments(in context, target, cancellationToken);
                opaqueBlendRecorded = true;
            }

            if (_hasTransmission && !snapshotRecorded && _order.UsesOpaqueSnapshot(instance))
            {
                _targets.ResolveTo(commands, color);
                _opaqueSnapshot!.Record(commands, color, _textures, _pipeline!,
                    (Renderer: this, Target: target),
                    static (recorder, state) => state.Renderer.RestoreSceneBindings(recorder, state.Target),
                    cancellationToken);
                snapshotRecorded = true;
            }

            if (Draw(in context, instance))
            {
                RestoreSceneBindings(commands, target);
            }
        }

        if (_collisionOverlayVisible)
        {
            // Ordered PS1 pixels store an ordering-table key in the depth target. The collision wireframe
            // passes through those surfaces for inspection because this target has no comparable geometric depth.
            var useRasterDepth = _drawRoute is not ScenePs1GpuRoute { IsOrdered: true };
            _collisionOverlay?.Draw(commands, _pipeline!, _parameters.ViewProjection, _colorDomain, useRasterDepth);
        }
        _selectionOverlay!.Draw(commands, _pipeline!, _parameters.ViewProjection, _colorDomain);
        _targets.ResolveTo(commands, color);
        readback?.Record(commands, color, ResourceStates.RenderTarget);
    }

    /// <summary>Stages this frame's screen background image before recording; a scene without a source does nothing.</summary>
    /// <param name="native">The frame's target, whose pixel size the request carries.</param>
    /// <param name="cancellationToken">Cancellation around source callbacks, allocation and scene graph readmission.</param>
    /// <exception cref="InvalidOperationException">The parameters lost the renderer's source or camera frame.</exception>
    /// <remarks>
    ///     The request carries the target's size, the parameters' camera frame and <see cref="BackgroundFrame" />. The pass
    ///     capacity is reserved before optional scene mip chains. Any failure faults the frame like every other staging
    ///     failure, before a command is recorded.
    /// </remarks>
    private void PrepareScreenBackground(IDirect3D12RenderTarget native, CancellationToken cancellationToken)
    {
        if (_screenBackground is not { } background)
        {
            return;
        }

        // SetParameters keeps the presence fixed, and only a camera-frame parameter sample can name a source.
        var source = _parameters.ScreenBackground ??
                     throw new InvalidOperationException("The scene renderer lost its screen background source.");
        var camera = _parameters.Camera ??
                     throw new InvalidOperationException("A screen background requires an explicit camera frame.");
        var framing = SceneViewportFraming.Resolve(native.PixelWidth, native.PixelHeight,
            _parameters.PreferredAspectRatio);
        var request = new ScreenBackgroundRequest(framing.Width, framing.Height,
            camera, BackgroundFrame);
        background.Prepare(source, in request, _budget.TextureBytes, cancellationToken);
    }

    /// <summary>Records the staged screen background after the clear and restores the scene's bindings.</summary>
    /// <param name="commands">The open recorder, after the color and depth clear.</param>
    /// <param name="target">The frame's target, whose size the draw maps the image over.</param>
    /// <remarks>A scene without a source records nothing here.</remarks>
    private void RecordScreenBackground(ID3D12GraphicsCommandList commands, IDirect3D12RenderTarget target)
    {
        if (_screenBackground is not { } background)
        {
            return;
        }

        var framing = SceneViewportFraming.Resolve(target.PixelWidth, target.PixelHeight,
            _parameters.PreferredAspectRatio);
        background.Record(commands, _textures!, (uint)framing.Width, (uint)framing.Height,
            (uint)framing.X, (uint)framing.Y);
        RestoreSceneBindings(commands, target);
    }

    /// <summary>Writes complete color and depth for the exactly opaque fragments of eligible blended surfaces.</summary>
    /// <param name="context">The active color frame with the ordinary color and depth targets bound.</param>
    /// <param name="target">Target dimensions used to restore scene bindings after application draws.</param>
    /// <param name="cancellationToken">Cancellation checked before each retained placement.</param>
    /// <remarks>
    ///     Geometry, sampled material factors and texture bindings come from the same published pose as the soft pass.
    ///     Only existing visible placements are visited, with no new buffers or sorting. The soft pass excludes these
    ///     fragments so later triangles cannot overwrite nearer soft coverage by replaying an opaque fragment.
    /// </remarks>
    private void DrawOpaqueBlendFragments(in Direct3D12FrameContext context, IDirect3D12RenderTarget target,
        CancellationToken cancellationToken)
    {
        if (_parameters.Wireframe)
        {
            return;
        }

        foreach (var instanceIndex in _order.Indices)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var instance = _pose.Instances[instanceIndex];
            var primitive = _pose.Document.Meshes[instance.MeshIndex].Primitives[instance.PrimitiveIndex];
            var material = primitive.MaterialIndex is { } index ? _pose.Document.Materials[index] : null;
            if (!_order.IsApplicationScheduled(instanceIndex) &&
                SceneBlendFragmentPolicy.IsEligible(material, _presentation?.IsSky(instance.NodeIndex) == true,
                    _parameters.Wireframe) && Draw(in context, instanceIndex, opaqueBlend: true))
            {
                RestoreSceneBindings(context.CommandList, target);
            }
        }
    }

    /// <summary>Re-establishes scene-wide bindings after a pass; each following Draw supplies its PSO, arguments and geometry.</summary>
    /// <param name="commands">The same open direct recorder used by the pass sequence.</param>
    /// <param name="target">Current scene dimensions and retained render targets.</param>
    /// <remarks>
    ///     Descriptor heaps precede roots. Fixed-function defaults are restored even if an application route changed them.
    /// </remarks>
    private void RestoreSceneBindings(ID3D12GraphicsCommandList commands, IDirect3D12RenderTarget target)
    {
        _textures!.Bind(commands);
        commands.SetGraphicsRootSignature(_pipeline!.RootSignature);
        commands.SetGraphicsRootDescriptorTable(ScenePipelineResources.OpaqueTextureRootParameter,
            _textures.GetOpaqueGpuDescriptor(0));
        commands.SetGraphicsRootDescriptorTable(ScenePipelineResources.OpaqueSamplesRootParameter,
            _textures.GetOpaqueGpuDescriptor(SceneTextureResources.OpaqueSamplesDescriptor));
        commands.IASetPrimitiveTopology(PrimitiveTopology.TriangleList);
        var framing = SceneViewportFraming.Resolve(target.PixelWidth, target.PixelHeight,
            _parameters.PreferredAspectRatio);
        commands.RSSetViewport(new Viewport(framing.X, framing.Y, framing.Width, framing.Height, 0, 1));
        commands.RSSetScissorRect(new Vortice.RawRect(framing.X, framing.Y,
            framing.X + framing.Width, framing.Y + framing.Height));
        commands.OMSetRenderTargets(_targets!.ColorTarget, _targets.DepthTarget);
        RestoreFixedDefaults(commands);
    }

    /// <summary>Restores Direct3D defaults which application pipelines may alter independently of their PSO.</summary>
    /// <param name="commands">The active recorder whose stock draws do not supply a dynamic blend factor or stencil ID.</param>
    private static void RestoreFixedDefaults(ID3D12GraphicsCommandList commands)
    {
        commands.OMSetBlendFactor(1, 1, 1, 1);
        commands.OMSetStencilRef(0);
    }

    /// <summary>Clears bars opaque black and the contained scene to its declared premultiplied clear.</summary>
    /// <param name="commands">The current recorder; clears do not obey its viewport or scissor.</param>
    /// <param name="target">The complete scene color target.</param>
    /// <param name="color">The scene's ordinary clear, including its capture alpha.</param>
    /// <param name="framing">The resolved physical content rectangle.</param>
    private void ClearSceneColor(ID3D12GraphicsCommandList commands, CpuDescriptorHandle target,
        Color4 color, SceneViewportFraming framing)
    {
        if (framing.IsFullSurface)
        {
            commands.ClearRenderTargetView(target, color);
            return;
        }

        commands.ClearRenderTargetView(target, new Color4(0, 0, 0, 1));
        _sceneClearRectangles[0] = new Vortice.RawRect(framing.X, framing.Y,
            framing.X + framing.Width, framing.Y + framing.Height);
        commands.ClearRenderTargetView(target, color, 1, _sceneClearRectangles);
    }

    /// <summary>Records one original indexed primitive with its exact material and prepared normal diagnostic.</summary>
    /// <param name="context">The active recording scope for the current color or integer target.</param>
    /// <param name="instanceIndex">Original source instance index retained by the draw ordering.</param>
    /// <param name="inspection">Selects the integer surface query while borrowing the same geometry and bindings.</param>
    /// <param name="faces">Additional posed-world winding restriction for inspection only.</param>
    /// <param name="opaqueBlend">Selects the exactly opaque color/depth pass for an eligible blended surface.</param>
    /// <param name="inspectionLocation">Original visible-surface framing and derivative-quad location for inspection.</param>
    /// <returns>True when an application route or alternate color view requires scene-wide binding restoration.</returns>
    private bool Draw(in Direct3D12FrameContext context, int instanceIndex, bool inspection = false,
        InspectionTriangleFaces faces = InspectionTriangleFaces.Both, bool opaqueBlend = false,
        SceneInspectionLocation? inspectionLocation = null)
    {
        var commands = context.CommandList;
        var instance = _pose.Instances[instanceIndex];
        var primitive = _pose.Document.Meshes[instance.MeshIndex].Primitives[instance.PrimitiveIndex];
        var material = primitive.MaterialIndex is { } materialIndex ? _pose.Document.Materials[materialIndex] : null;
        var alphaMode = material?.AlphaMode ?? SceneAlphaMode.Opaque;
        var status = _renderNormals.GetStatus(instanceIndex);
        var correction = _presentation?.GetWorldCorrection(instance.NodeIndex) ?? Matrix4x4.Identity;
        var geometricSign = instance.SkinIndex is null
            ? SceneWindingPolicy.RigidSign(_pose.WorldMatrices.Span[instance.NodeIndex], correction)
            : 0;
        var winding = SceneWindingPolicy.CompensatesReflection(_pose.Document.ReflectedFaces,
            instance.SkinIndex is not null, geometricSign, material?.DoubleSided == true);
        var inspectionFaces = SceneWindingPolicy.RasterFaces(faces, winding);
        var sky = _presentation?.IsSky(instance.NodeIndex) == true;
        var route = _attributeBuffers?.GetRoute(instanceIndex);
        var splitBlend = !inspection && NativeSceneDrawOrderAdmission.UsesSplitBlend(material, sky,
            _parameters.Wireframe, route);
        var shaderAlphaMode = SceneShaderConstants.CreateAlphaFlag(alphaMode);
        if (splitBlend)
        {
            shaderAlphaMode = opaqueBlend
                ? SceneBlendFragmentPolicy.OpaqueOnlyShaderMode
                : SceneBlendFragmentPolicy.SoftOnlyShaderMode;
        }

        var pipelineAlphaMode = splitBlend && opaqueBlend ? SceneAlphaMode.Mask : alphaMode;
        // Projection reflection changes screen winding, not geometric front/back or the normal basis.
        // Compensate it in raster state only; inspection face filters retain their world-space meaning.
        if (_parameters.Camera?.ProjectionReversesOrientation == true)
        {
            winding = !winding;
        }

        var projection = _order.GetProjection(instanceIndex, _parameters.ViewProjection, _skyProjection);
        // The correction is orthogonal, including reflection. Transforming the world light into the original posed basis gives
        // the same lighting result without copying vertices or changing authored bases.
        var light = _parameters.LightDirectionAndIntensity;
        var perspective = (sky && !_order.IsSourceBackground(instanceIndex)) || _parameters.IsPerspective;
        var view = perspective ? _parameters.Eye : -_parameters.Forward;
        if (sky || _presentation?.IsBillboard(instance.NodeIndex) == true)
        {
            projection = correction * projection;
            var direction =
                Vector3.TransformNormal(new Vector3(light.X, light.Y, light.Z), Matrix4x4.Transpose(correction));
            light = new Vector4(direction, light.W);
            // Evaluate view-dependent reflectance in the same original posed basis as the normal.
            view = Vector3.TransformNormal(perspective ? view - correction.Translation : view,
                Matrix4x4.Transpose(correction));
        }

        var sampledMaterial = SceneMaterialDrawState.Read(_pose, primitive.MaterialIndex);
        if (route is not null)
        {
            var pass = NativeSceneDrawPass.Color;
            if (inspection)
            {
                pass = NativeSceneDrawPass.Inspection;
            }
            else if (splitBlend)
            {
                pass = opaqueBlend ? NativeSceneDrawPass.OpaqueOnly : NativeSceneDrawPass.SoftOnly;
            }

            var state = new NativeSceneDrawState
            {
                Textures = _textures!, NormalStatus = status,
                Parameters = _parameters, ViewProjection = projection, LightDirection = light,
                Framing = inspectionLocation?.Framing ?? SceneViewportFraming.Resolve(context.PixelWidth,
                    context.PixelHeight, _parameters.PreferredAspectRatio),
                ViewportTranslation = inspectionLocation is { } location
                    ? new Vector2(-location.QuadX, -location.QuadY)
                    : Vector2.Zero,
                ViewDirection = new Vector4(view, perspective ? 1 : 0),
                BaseColor = sampledMaterial.BaseColor, Emission = sampledMaterial.Emission,
                SpecularColor = sampledMaterial.SpecularColor, WindingClockwise = winding,
                Pass = pass,
                InspectionFaces = inspectionFaces, SampleCount = inspection ? 1 : SampleCount,
                ColorDomain = _colorDomain,
                DepthFormat = _depthFormat
            };
            var draw = new NativeSceneDrawContext(in context, _pose, _geometry!, _attributeBuffers!,
                route, instanceIndex, in state, ScreenBackgroundAllocationBytes);
            if (inspection)
            {
                _drawRoute!.RecordInspection(in draw);
            }
            else
            {
                _drawRoute!.RecordColor(in draw);
            }

            VerifySamples();
            return true;
        }

        var constants = new SceneShaderConstants(projection, sampledMaterial.BaseColor,
            light, _parameters.Ambient,
            new Vector4(shaderAlphaMode, SceneShaderConstants.CreateCutoffFlag(material),
                material?.Unlit == true ? 1 : 0,
                inspection
                    ? (float)inspectionFaces
                    : SceneShaderConstants.CreateNormalFlag(status, material?.RenderState?.BackFaceLighting)),
            SceneShaderConstants.CreateMapFlags(material, primitive),
            SceneShaderConstants.CreatePbrFlags(material),
            new Vector4(view, perspective ? 1 : 0),
            new Vector4(sampledMaterial.Emission,
                (material?.MetallicRoughnessTexture is not null ? 1 : 0) |
                (material?.SpecularTexture is not null ? 2 : 0) |
                (material?.EmissiveTexture is not null ? 4 : 0) |
                (material?.SpecularColorTexture is not null ? 8 : 0) |
                (material?.TransmissionTexture is not null ? 16 : 0) |
                (material?.ClearcoatTexture is not null ? 32 : 0) |
                (material?.ClearcoatRoughnessTexture is not null ? 64 : 0)),
            inspection
                ? new Vector3(0, BitConverter.UInt32BitsToSingle(checked((uint)instanceIndex + 1)), 0)
                : sampledMaterial.SpecularColor, material?.TransmissionFactor ?? 0,
            SceneShaderConstants.CreateClearcoatFlags(material, primitive),
            SceneViewDepthOffsetParameters.Create(material?.RenderState?.ViewDepthOffset, _parameters.Camera),
            SceneShaderConstants.CreateDrawBits(_textures!.GetPointMagnificationMask(primitive.MaterialIndex),
                material));
        var displayBlend = !inspection && _displayBlends?.Contains(primitive.MaterialIndex) == true;
        if (displayBlend)
        {
            commands.OMSetRenderTargets(_targets!.DisplayBlendColorTarget, _targets.DepthTarget);
        }

        commands.SetPipelineState(inspection
            ? _pipeline!.GetInspectionPipeline(material?.DoubleSided == true, winding, _parameters.Wireframe,
                material?.RenderState?.ViewDepthOffset is not null)
            : _pipeline!.GetPipeline(pipelineAlphaMode, material?.DoubleSided == true, winding, sky,
                _parameters.Wireframe,
                !sky && material?.TransmissionFactor > 0, material?.RenderState?.ViewDepthOffset is not null,
                displayBlend));
        commands.SetGraphicsRoot32BitConstants(ScenePipelineResources.ConstantsRootParameter, ref constants);
        var binding = _textures!.GetMaterialBinding(primitive.MaterialIndex);
        commands.SetGraphicsRootDescriptorTable(ScenePipelineResources.MaterialTexturesRootParameter, binding.Texture);
        commands.SetGraphicsRootDescriptorTable(ScenePipelineResources.MaterialSamplersRootParameter, binding.Sampler);
        var vertices = _geometry!.GetVertexView(instanceIndex);
        commands.IASetVertexBuffers(0, vertices);
        commands.IASetIndexBuffer(_geometry.GetIndexView(instanceIndex));
        commands.DrawIndexedInstanced(checked((uint)primitive.Indices.Count), 1, 0, 0, 0);
        // The caller restores the ordinary sRGB view before another draw or the selection pass.
        return displayBlend;
    }

    /// <summary>Admits only complete pose/normal samples whose published versions agree.</summary>
    /// <exception cref="InvalidOperationException">A prepared sample is missing or belongs to a different pose version.</exception>
    private void VerifySamples()
    {
        if (!_pose.HasPose || !_normals.HasNormals || _normals.PoseVersion != _pose.Version ||
            (_samples is not null && (_samples.Revision != _sampleRevision ||
                                      !ReferenceEquals(_samples.Pose, _pose) ||
                                      !ReferenceEquals(_samples.Normals, _normals))))
        {
            throw new InvalidOperationException(
                "Native scene rendering requires normals for the exact published pose version.");
        }
    }

    /// <summary>
    ///     Captures only a fully published CPU pair and changes the existing order workspace without replacing GPU
    ///     owners.
    /// </summary>
    /// <exception cref="InvalidOperationException">The sample owner has no complete or monotonically published sample.</exception>
    private void CaptureSample()
    {
        if (_samples is null)
        {
            _sampleRevision = _pose.Version;
            return;
        }

        var samples = RequireSample(_samples);
        var pose = samples.Pose;
        var normals = samples.Normals;
        var revision = samples.Revision;
        if (revision < _sampleRevision || !pose.HasPose || !normals.HasNormals || normals.PoseVersion != pose.Version ||
            !ReferenceEquals(normals.Document, pose.Document) || !ReferenceEquals(normals.Instances, pose.Instances))
        {
            throw new InvalidOperationException("The native source has no coherent complete CPU sample.");
        }

        if (revision == _sampleRevision)
        {
            if (!ReferenceEquals(pose, _pose) || !ReferenceEquals(normals, _normals))
            {
                throw new InvalidOperationException(
                    "A complete sample changed identity without a new publication revision.");
            }

            return;
        }

        _order.SetPose(pose);
        _pose = pose;
        _normals = normals;
        _sampleRevision = revision;
        _orderDirty = true;
    }

    /// <summary>Rejects an unprepared sample owner before borrowing its active pair.</summary>
    /// <param name="samples">Exact caller-owned complete sample workspace.</param>
    /// <returns>The validated owner, retained by the containing scene controller.</returns>
    private static SceneSampleWorkspace RequireSample(SceneSampleWorkspace samples)
    {
        ArgumentNullException.ThrowIfNull(samples);
        if (!samples.HasSample || samples.Revision <= 0)
        {
            throw new InvalidOperationException("Native scene rendering requires a complete prepared CPU sample.");
        }

        return samples;
    }

    /// <summary>Enforces the renderer's owning thread and rejects reentrant or permanently faulted use.</summary>
    /// <exception cref="InvalidOperationException">The call is reentrant, cross-thread or follows a failed native frame.</exception>
    /// <exception cref="ObjectDisposedException">Retirement has begun.</exception>
    private void VerifyIdle()
    {
        if (Environment.CurrentManagedThreadId != _thread)
        {
            throw new InvalidOperationException("Scene rendering stays on its owning UI thread.");
        }

        _device?.VerifyNoExternalCallback();
        ObjectDisposedException.ThrowIf(_stopping, this);
        if (_operating || _faulted)
        {
            throw new InvalidOperationException("The scene renderer cannot begin another operation.");
        }
    }
}
