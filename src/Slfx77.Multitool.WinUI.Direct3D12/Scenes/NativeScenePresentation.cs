using System.Numerics;
using Slfx77.Multitool.Core.Maps;
using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Presentation;

namespace Slfx77.Multitool.WinUI.Direct3D12.Scenes;

/// <summary>One normalized scene, optional specialized bounds and borrowed presentation identity.</summary>
/// <remarks>This value owns no source session, source lease, camera or native resource.</remarks>
public sealed class NativeScenePresentation
{
    private readonly NativeSceneAnimationLabels? _animationLabels;
    private readonly SceneAnimationTimeline? _animationTimeline;
    private readonly IReadOnlyDictionary<string, bool>? _layerVisibility;

    /// <summary>Retains the exact normalized scene and explicit initial-camera policy after adapter admission.</summary>
    /// <param name="document">Owned immutable normalized scene data.</param>
    /// <param name="bounds">Bounds measured from this document's selected scene.</param>
    /// <param name="identity">The adapter's borrowed reference identity, echoed without interpretation on failure.</param>
    /// <param name="frameCamera">Initial camera policy using these bounds and the actual measured viewport aspect.</param>
    public NativeScenePresentation(ModelDocument document, Bounds3 bounds, object identity,
        Func<Bounds3, float, CameraNavigationState> frameCamera)
        : this(document, bounds, identity, frameCamera,
            document?.DefaultSceneIndex ?? throw new ArgumentNullException(nameof(document)))
    {
    }

    /// <summary>Retains an explicitly admitted scene within the unchanged normalized document.</summary>
    /// <param name="document">The immutable document, including all scenes and source metadata.</param>
    /// <param name="bounds">Bounds measured from the requested scene's reachable placements.</param>
    /// <param name="identity">The adapter's borrowed source identity.</param>
    /// <param name="frameCamera">The framing policy for these scene-specific bounds.</param>
    /// <param name="sceneIndex">The exact zero-based scene whose roots will be presented and captured.</param>
    /// <exception cref="ArgumentOutOfRangeException">The scene index is outside the document.</exception>
    public NativeScenePresentation(ModelDocument document, Bounds3 bounds, object identity,
        Func<Bounds3, float, CameraNavigationState> frameCamera, int sceneIndex)
        : this(document, identity, frameCamera, sceneIndex)
    {
        ArgumentNullException.ThrowIfNull(bounds);
        Bounds = bounds;
    }

    /// <summary>Uses the native renderer's prepared rest sample to frame the document's default scene.</summary>
    /// <param name="document">The immutable normalized document.</param>
    /// <param name="identity">The borrowed adapter identity.</param>
    /// <param name="frameCamera">Camera policy applied to prepared bounds and the measured viewport aspect.</param>
    public NativeScenePresentation(ModelDocument document, object identity,
        Func<Bounds3, float, CameraNavigationState> frameCamera)
        : this(document, identity, frameCamera,
            document?.DefaultSceneIndex ?? throw new ArgumentNullException(nameof(document)))
    {
    }

    /// <summary>Frames selected roots from the same rest sample used by native material preparation and rendering.</summary>
    /// <param name="document">The complete immutable document, including all source scenes.</param>
    /// <param name="identity">The borrowed adapter identity, compared by reference.</param>
    /// <param name="frameCamera">Initial camera policy; retained cameras bypass this callback.</param>
    /// <param name="sceneIndex">The exact zero-based scene to prepare.</param>
    /// <exception cref="ArgumentOutOfRangeException">The scene index is outside the document.</exception>
    public NativeScenePresentation(ModelDocument document, object identity,
        Func<Bounds3, float, CameraNavigationState> frameCamera, int sceneIndex)
    {
        ArgumentNullException.ThrowIfNull(document);
        ArgumentNullException.ThrowIfNull(identity);
        ArgumentNullException.ThrowIfNull(frameCamera);
        ArgumentOutOfRangeException.ThrowIfNegative(sceneIndex);
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(sceneIndex, document.Scenes.Count);
        Document = document;
        SceneIndex = sceneIndex;
        Identity = identity;
        FrameCamera = frameCamera;
    }

    /// <summary>The exact scene consumed by the existing native input factory.</summary>
    public ModelDocument Document { get; }

    /// <summary>The admitted scene ordinal; labels and shared node identities do not select roots.</summary>
    public int SceneIndex { get; }

    /// <summary>Optional specialized framing bounds; null measures the native renderer's prepared rest sample.</summary>
    public Bounds3? Bounds { get; }

    /// <summary>The uninterpreted adapter identity compared by reference, never by display name.</summary>
    public object Identity { get; }

    /// <summary>The borrowed initial framing policy; preserved cameras do not invoke it.</summary>
    public Func<Bounds3, float, CameraNavigationState> FrameCamera { get; }

    /// <summary>Linear RGB clear color in the unit interval, applied even when preserving the camera.</summary>
    public Vector3 Background { get; init; } = new(0.04f);

    /// <summary>Navigation for a freshly framed view. A retained camera keeps its own mode.</summary>
    public CameraMotionMode InitialCameraMode
    {
        get;
        init => field = Enum.IsDefined(value) ? value : throw new ArgumentOutOfRangeException(nameof(value));
    } = CameraMotionMode.Orbit;

    /// <summary>Optional immutable collision lines for this presentation. Omit to draw the scene alone.</summary>
    public NativeSceneCollisionOverlay? CollisionOverlay { get; init; }

    /// <summary>Gets an optional initial studio-light direction from the surface toward the light in document coordinates.</summary>
    /// <remarks>
    ///     Null retains the existing preview direction. The presenter validates and normalizes an override through
    ///     <see cref="NativeSceneAppearance" /> without changing intensity, ambient illumination or authored materials.
    ///     This is presentation illumination, not an assertion about original-engine scene lights.
    /// </remarks>
    public Vector3? InitialLightDirection { get; init; }

    /// <summary>Gets an optional application draw-route factory for this exact source presentation.</summary>
    /// <remarks>
    ///     Admission and CPU preparation retain the delegate without invoking it. The native host creates and owns a
    ///     fresh uninitialized route before its fallible initialization; the browser snapshot remains the source owner.
    /// </remarks>
    public Func<INativeSceneDrawRoute>? DrawRouteFactory { get; init; }

    /// <summary>Optional source surface animation sampled with the pose during live or offscreen vertex upload.</summary>
    public NativeSceneSurfaceAnimation? SurfaceAnimation { get; init; }

    /// <summary>Gets the immutable scene color contract; default presentations retain linear-light sRGB rendering.</summary>
    /// <remarks>Display-space presentation requires complete application route coverage and an opaque clear.</remarks>
    public NativeSceneColorDomain ColorDomain { get; init; }

    /// <summary>Gets the exact depth representation shared by color rendering and integer inspection.</summary>
    public NativeSceneDepthFormat DepthFormat { get; init; }

    /// <summary>Gets an optional scheduling declaration for this exact immutable scene.</summary>
    public NativeSceneDrawSchedule? DrawSchedule { get; init; }

    /// <summary>Gets exact additional texture uses without creating a native route during preparation.</summary>
    public NativeSceneTextureDeclarations? ApplicationTextures { get; init; }

    /// <summary>Gets stock display-blend materials bound to this exact presentation document and scene.</summary>
    public NativeSceneDisplayBlends? DisplayBlends { get; init; }

    /// <summary>Gets the initial state of named layer sets, applied over the source defaults when the scene is prepared.</summary>
    /// <remarks>
    ///     Null keeps every set at its default. An identity the document does not declare is ignored. The table is
    ///     copied when it is set; later changes go through <see cref="NativeSceneView.SetLayerSetVisible" />. Framing
    ///     the native path measures leaves out the nodes these states hide; when they hide every framed node, it frames
    ///     all of them instead, so the view still opens on the scene. Explicit <see cref="Bounds" /> are used as given.
    /// </remarks>
    public IReadOnlyDictionary<string, bool>? LayerVisibility
    {
        get => _layerVisibility;
        init => _layerVisibility = value is null
            ? null
            : new Dictionary<string, bool>(value, StringComparer.Ordinal).AsReadOnly();
    }

    /// <summary>Gets optional copied display labels in original document animation order.</summary>
    /// <remarks>
    ///     Null retains authored clip names. Blank entries also retain their authored names. Labels affect only the
    ///     ordinary clip selector; independent timeline binding keeps that selector hidden and unchanged.
    /// </remarks>
    /// <exception cref="ArgumentException">The label count differs from this document's animation count.</exception>
    public NativeSceneAnimationLabels? AnimationLabels
    {
        get => _animationLabels;
        init
        {
            value?.RequireClipCount(Document.Animations.Count);
            _animationLabels = value;
        }
    }

    /// <summary>Whether the first ordinary timed clip repeats when the presentation initially binds it.</summary>
    /// <remarks>The presenter still starts paused. Independent animation timelines own their own loop policy.</remarks>
    public bool InitialAnimationLoop { get; init; }

    /// <summary>Optionally selects independent clip intervals for this exact document instead of the default first clip.</summary>
    /// <remarks>The presenter samples time zero paused, then the existing native transport owns playback.</remarks>
    /// <exception cref="ArgumentException">The policy refers to another document.</exception>
    public SceneAnimationTimeline? AnimationTimeline
    {
        get => _animationTimeline;
        init
        {
            if (value is not null && !ReferenceEquals(value.Document, Document))
            {
                throw new ArgumentException("The animation timeline belongs to another presentation document.",
                    nameof(value));
            }

            _animationTimeline = value;
        }
    }

    /// <summary>Formats a reproducible command using this exact source's captured options and the current render state.</summary>
    /// <remarks>
    ///     The callback is synchronous and borrows no additional source owner. Null hides command copying.
    ///     The presenter revokes it with this presentation; producers must capture immutable source options.
    /// </remarks>
    public Func<SceneCaptureState, string>? CreateCaptureCommand { get; init; }

    /// <summary>Enables a derived geometry map in this exact world's explicit ground-plane coordinates.</summary>
    /// <remarks>
    ///     Null omits map mode. The adapter supplies units, axes and world/cell identity;
    ///     Shared projects the adopted scene and retains its actual inspection domain.
    /// </remarks>
    public MapCoordinateSpace? MapCoordinates { get; init; }

    /// <summary>Opts into continuous walls and slope-filtered floors from the current visual geometry.</summary>
    /// <remarks>
    ///     False preserves the existing ground/ceiling-only policy. The generic presenter uses
    ///     Bethesda's 24-to-112 radius/eye-height and 0.05-to-112 contact-offset proportions, scaled once
    ///     to its actual camera height. This is a visual navigation aid, not authored game collision.
    /// </remarks>
    public bool ResolveVisualWalls { get; init; }

    /// <summary>Optionally admits and measures another scene from this same retained document.</summary>
    /// <remarks>
    ///     The callback borrows normalized arrays and must honor cancellation. It returns the requested
    ///     ordinal with the same document and adapter identity, preserving capture and other applicable options.
    ///     Throw a descriptive exception for unsupported or empty scenes. Null hides the selector. The presenter
    ///     owns request cancellation and retirement; the callback must not replace a source or operate the viewport.
    /// </remarks>
    public Func<int, CancellationToken, Task<NativeScenePresentation>>? PrepareSceneAsync { get; init; }
}
