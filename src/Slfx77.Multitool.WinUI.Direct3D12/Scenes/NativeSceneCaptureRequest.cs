using Slfx77.Multitool.Core.Models;
using Slfx77.Multitool.Core.Presentation;

namespace Slfx77.Multitool.WinUI.Direct3D12.Scenes;

/// <summary>One immutable offscreen capture: output size, camera policy, lighting, sampled time and budgets.</summary>
/// <remarks>
///     Validation is portable; no native resource is created here. Coordinates, units and camera
///     conventions are the caller's. The same request type serves command-line captures, cached thumbnails
///     and portraits; none of those policies is built in.
/// </remarks>
public sealed class NativeSceneCaptureRequest
{
    /// <summary>The largest supported width or height, matching the Direct3D 12 2D texture limit.</summary>
    public const int MaximumDimension = SceneCaptureState.MaximumDimension;

    private const long Mebibyte = 1024L * 1024;
    private readonly IReadOnlyList<SceneAnimationLayer>? _animationLayers;
    private readonly string? _applicationTextureDigest;
    private readonly float _backgroundAlpha = 1;
    private readonly long? _backgroundFrame;
    private readonly int? _clipIndex;
    private readonly string? _displayBlendsDigest;
    private readonly string? _drawScheduleDigest;
    private readonly IReadOnlyDictionary<string, bool>? _layerVisibility;
    private readonly NativeSceneLimits _limits = new(256UL * 1024 * 1024, 512UL * 1024 * 1024, 256UL * 1024 * 1024);
    private readonly long _maximumReadbackBytes = 512 * Mebibyte;
    private readonly long _maximumTargetBytes = 256 * Mebibyte;

    private readonly NativeScenePreparationOptions _preparation = new(256 * Mebibyte, 16 * (int)Mebibyte,
        256 * Mebibyte);

    private readonly double _timeSeconds;

    /// <summary>Validates the output size and the lighting/background profile.</summary>
    /// <param name="width">Positive pixel width, at most <see cref="MaximumDimension" />.</param>
    /// <param name="height">Positive pixel height, at most <see cref="MaximumDimension" />.</param>
    /// <param name="appearance">Lighting and background; its camera is used unless <see cref="FrameCamera" /> is supplied.</param>
    /// <exception cref="ArgumentOutOfRangeException">A dimension is outside the supported range.</exception>
    /// <exception cref="ArgumentNullException">The appearance is null.</exception>
    public NativeSceneCaptureRequest(int width, int height, NativeSceneAppearance appearance)
    {
        if (width is <= 0 or > MaximumDimension)
        {
            throw new ArgumentOutOfRangeException(nameof(width));
        }

        if (height is <= 0 or > MaximumDimension)
        {
            throw new ArgumentOutOfRangeException(nameof(height));
        }

        ArgumentNullException.ThrowIfNull(appearance);
        Width = width;
        Height = height;
        Appearance = appearance;
    }

    /// <summary>Gets the output pixel width.</summary>
    public int Width { get; }

    /// <summary>Gets the output pixel height.</summary>
    public int Height { get; }

    /// <summary>Gets the actual integer-fitted content aspect used by camera framing, independent of output dimensions.</summary>
    public float AspectRatio => SceneViewportFraming.Resolve((uint)Width, (uint)Height,
        Appearance.PreferredAspectRatio).AspectRatio;

    /// <summary>Gets the lighting, background and default camera.</summary>
    public NativeSceneAppearance Appearance { get; }

    /// <summary>Gets clear alpha in [0,1]; one produces opaque pixels, zero a transparent background.</summary>
    /// <exception cref="ArgumentOutOfRangeException">The value is non-finite or outside [0,1].</exception>
    /// <exception cref="ArgumentException">
    ///     The value is below one and the appearance names a screen background, which draws every pixel opaque.
    /// </exception>
    public float BackgroundAlpha
    {
        get => _backgroundAlpha;
        init
        {
            if (!float.IsFinite(value) || value is < 0 or > 1)
            {
                throw new ArgumentOutOfRangeException(nameof(BackgroundAlpha));
            }

            if (value < 1 && Appearance.ScreenBackground is not null)
            {
                throw new ArgumentException(
                    "A capture with a screen background draws opaque; its clear alpha must be one.",
                    nameof(BackgroundAlpha));
            }

            _backgroundAlpha = value;
        }
    }

    /// <summary>
    ///     Gets the frame counter the appearance's screen background draws at, or null for the source's
    ///     <see cref="IScreenBackgroundSource.FirstFrame" />; unused without a screen background.
    /// </summary>
    /// <remarks>A capture is a pure function of its request: no clock advances while it renders.</remarks>
    /// <exception cref="ArgumentOutOfRangeException">The value is negative.</exception>
    public long? BackgroundFrame
    {
        get => _backgroundFrame;
        init => _backgroundFrame = value is null or >= 0
            ? value
            : throw new ArgumentOutOfRangeException(nameof(BackgroundFrame));
    }

    /// <summary>Whether output preserves displayed RGB and forces alpha opaque, matching a native viewport's AlphaMode.Ignore.</summary>
    /// <remarks>
    ///     False retains ordinary offscreen straight-alpha output, including transparent backgrounds.
    ///     Copied viewport state sets this true because antialiased line coverage can alter target alpha
    ///     even when RGB was written without blending; unpremultiplying would change the displayed colors.
    /// </remarks>
    public bool IgnoreOutputAlpha { get; init; }

    /// <summary>Draws the acquired source's collision wireframe in the color capture when explicitly enabled.</summary>
    /// <remarks>The input must supply collision lines when enabled. The inspection image excludes the overlay.</remarks>
    public bool ShowCollisionOverlay { get; init; }

    internal NativeSceneCollisionOverlay? ResolveCollisionOverlay(NativeSceneCollisionOverlay? overlay) =>
        ShowCollisionOverlay
            ? overlay ?? throw new ArgumentException(
                "The capture requested a collision overlay but its source supplied no collision lines.", nameof(overlay))
            : null;

    /// <summary>Gets the scene color contract included in capture identity and checked against the acquired source.</summary>
    /// <remarks>
    ///     Display-space capture requires BackgroundAlpha equal to one, IgnoreOutputAlpha true and no screen background.
    ///     Unsupported requests are refused before source acquisition; no background or alpha option is silently changed.
    /// </remarks>
    public NativeSceneColorDomain ColorDomain { get; init; }

    /// <summary>Gets the exact depth representation shared by color rendering and integer inspection.</summary>
    public NativeSceneDepthFormat DepthFormat { get; init; }

    /// <summary>Gets the expected scheduling digest, available before source acquisition and cache lookup.</summary>
    /// <remarks>Set this to NativeSceneDrawSchedule.Digest; null requires an acquired input with no schedule.</remarks>
    /// <exception cref="ArgumentException">A supplied value is not a complete SHA-256 hexadecimal digest.</exception>
    public string? DrawScheduleDigest
    {
        get => _drawScheduleDigest;
        init
        {
            if (value is not null && (value.Length != 64 || !value.All(static digit =>
                    digit is >= '0' and <= '9' or >= 'a' and <= 'f' or >= 'A' and <= 'F')))
            {
                throw new ArgumentException("A scheduling digest must be a complete SHA-256 value.", nameof(value));
            }

            _drawScheduleDigest = value?.ToUpperInvariant();
        }
    }

    /// <summary>Gets the expected application texture digest before source acquisition or cache lookup.</summary>
    /// <exception cref="ArgumentException">A supplied value is not a complete SHA-256 hexadecimal digest.</exception>
    public string? ApplicationTextureDigest
    {
        get => _applicationTextureDigest;
        init
        {
            if (value is not null && (value.Length != 64 || !value.All(static digit =>
                    digit is >= '0' and <= '9' or >= 'a' and <= 'f' or >= 'A' and <= 'F')))
            {
                throw new ArgumentException("An application texture digest must be a complete SHA-256 value.",
                    nameof(value));
            }

            _applicationTextureDigest = value?.ToUpperInvariant();
        }
    }

    /// <summary>Gets the expected stock display-blend digest before acquisition and cache lookup.</summary>
    /// <remarks>Requires opaque output and backing. Null requires an acquired input without this policy.</remarks>
    /// <exception cref="ArgumentException">A supplied value is not a complete SHA-256 hexadecimal digest.</exception>
    public string? DisplayBlendsDigest
    {
        get => _displayBlendsDigest;
        init
        {
            if (value is not null && (value.Length != 64 || !value.All(static digit =>
                    digit is >= '0' and <= '9' or >= 'a' and <= 'f' or >= 'A' and <= 'F')))
            {
                throw new ArgumentException("A display-blend digest must be a complete SHA-256 value.", nameof(value));
            }

            _displayBlendsDigest = value?.ToUpperInvariant();
        }
    }

    /// <summary>Gets the original document clip to sample, or null for the rest pose.</summary>
    /// <exception cref="ArgumentOutOfRangeException">The index is negative.</exception>
    public int? ClipIndex
    {
        get => _clipIndex;
        init
        {
            if (value < 0)
            {
                throw new ArgumentOutOfRangeException(nameof(ClipIndex));
            }

            if (value is not null && _animationLayers is not null)
            {
                throw new ArgumentException("A capture selects a single clip or explicit animation layers, not both.");
            }

            _clipIndex = value;
        }
    }

    /// <summary>Gets optional independently timed and weighted animation layers, copied when assigned.</summary>
    /// <remarks>
    ///     Null uses ClipIndex; an empty list samples rest with TimeSeconds as the effect clock.
    ///     Layer times are explicit and are not changed by LoopClip. Source-dependent validation occurs
    ///     during sampling, before any draw. The source workspace bounds the number of simultaneous layers.
    /// </remarks>
    /// <exception cref="ArgumentException">A single clip is already selected.</exception>
    public IReadOnlyList<SceneAnimationLayer>? AnimationLayers
    {
        get => _animationLayers;
        init
        {
            if (value is not null && _clipIndex is not null)
            {
                throw new ArgumentException("A capture selects a single clip or explicit animation layers, not both.");
            }

            _animationLayers = value is null ? null : Array.AsReadOnly(value.ToArray());
        }
    }

    /// <summary>Gets absolute scene time in seconds, also used unchanged as presentation (effect) time.</summary>
    /// <remarks>A screen background does not read this clock; it draws at <see cref="BackgroundFrame" />.</remarks>
    /// <exception cref="ArgumentOutOfRangeException">The time is negative, non-finite or not representable as Float32.</exception>
    public double TimeSeconds
    {
        get => _timeSeconds;
        init => _timeSeconds = double.IsFinite(value) && value >= 0 && value <= float.MaxValue
            ? value
            : throw new ArgumentOutOfRangeException(nameof(TimeSeconds));
    }

    /// <summary>Gets whether clip-local time wraps at the clip's positive authored duration.</summary>
    /// <remarks>True matches a looping animation mixer; false samples the absolute time unchanged.</remarks>
    public bool LoopClip { get; init; } = true;

    /// <summary>Gets an optional camera policy evaluated at the requested framing pose.</summary>
    /// <remarks>
    ///     By default it receives ordinary posed geometry bounds, or conservative standalone effect
    ///     bounds when only non-sky billboards/flipbooks exist, and the fitted content aspect.
    ///     MeasureBounds and FrameFromRestPose override those defaults.
    ///     When null, the appearance camera is used.
    /// </remarks>
    public Func<Bounds3?, float, CameraFrame>? FrameCamera { get; init; }

    /// <summary>Gets an optional bounds policy for the exact published pose, such as a portrait region.</summary>
    /// <remarks>
    ///     Invoked only when FrameCamera is set. The pose is borrowed for this synchronous callback;
    ///     do not retain or mutate it. Null uses the ordinary native viewer's framing bounds.
    /// </remarks>
    public Func<ScenePoseWorkspace, CancellationToken, Bounds3?>? MeasureBounds { get; init; }

    /// <summary>Gets whether camera framing uses the rest pose before sampling the capture's animation.</summary>
    /// <remarks>
    ///     False frames the sampled pose. True preserves fixed camera clipping based on the rest
    ///     geometry while still rendering the requested animation time.
    /// </remarks>
    public bool FrameFromRestPose { get; init; }

    /// <summary>Gets the state of named layer sets for this capture, copied when assigned.</summary>
    /// <remarks>
    ///     Null keeps the states the acquired input names, or the source defaults. A table replaces the input's states
    ///     and applies over the defaults; an identity the document does not declare is ignored. The default framing
    ///     leaves out the nodes the states hide, and frames all of them when the states hide every framed node;
    ///     <see cref="MeasureBounds" /> sees no layer state. A host capturing what a live view shows passes that
    ///     view's <c>NativeSceneView.LayerSetStates</c>. Thumbnail identity includes only this table: an adapter whose
    ///     acquired input names its own states must pass them here or fold them into its own key.
    /// </remarks>
    public IReadOnlyDictionary<string, bool>? LayerVisibility
    {
        get => _layerVisibility;
        init => _layerVisibility = value is null
            ? null
            : new Dictionary<string, bool>(value, StringComparer.Ordinal).AsReadOnly();
    }

    /// <summary>Gets CPU sample and image preparation budgets.</summary>
    /// <exception cref="ArgumentNullException">The value is null.</exception>
    public NativeScenePreparationOptions Preparation
    {
        get => _preparation;
        init => _preparation = value ?? throw new ArgumentNullException(nameof(Preparation));
    }

    /// <summary>Gets GPU geometry, texture and depth budgets.</summary>
    /// <exception cref="ArgumentNullException">The value is null.</exception>
    public NativeSceneLimits Limits
    {
        get => _limits;
        init => _limits = value ?? throw new ArgumentNullException(nameof(Limits));
    }

    /// <summary>Gets the aligned color-target allocation limit.</summary>
    /// <exception cref="ArgumentOutOfRangeException">The value is not positive.</exception>
    public long MaximumTargetBytes
    {
        get => _maximumTargetBytes;
        init => _maximumTargetBytes =
            value > 0 ? value : throw new ArgumentOutOfRangeException(nameof(MaximumTargetBytes));
    }

    /// <summary>Gets the combined readback-heap and returned-pixel limit.</summary>
    /// <exception cref="ArgumentOutOfRangeException">The value is not positive.</exception>
    public long MaximumReadbackBytes
    {
        get => _maximumReadbackBytes;
        init => _maximumReadbackBytes =
            value > 0 ? value : throw new ArgumentOutOfRangeException(nameof(MaximumReadbackBytes));
    }

    /// <summary>Reproduces portable render state using explicit local clip time and an independent scene-effect clock.</summary>
    /// <param name="state">The validated camera, physical dimensions, appearance and source indices.</param>
    /// <param name="displayBlendsDigest">Optional exact native blend policy, absent from portable camera/time state.</param>
    /// <returns>
    ///     A native request with fixed camera, opaque background, no implicit wrapping and exact selected layers or
    ///     authored rest.
    /// </returns>
    /// <exception cref="ArgumentNullException">The state is null.</exception>
    /// <remarks>
    ///     The caller must acquire the correct source and select <see cref="SceneCaptureState.SceneIndex" />
    ///     on its input. Native allocation limits and source clip identity remain independently validated.
    ///     Inspector selection overlays are excluded; live image saving captures those display-only overlays separately.
    ///     A portable state carries no screen background, so neither does the request.
    /// </remarks>
    public static NativeSceneCaptureRequest FromState(SceneCaptureState state, string? displayBlendsDigest = null)
    {
        ArgumentNullException.ThrowIfNull(state);
        return new NativeSceneCaptureRequest(state.Width, state.Height, NativeSceneAppearance.FromCaptureState(state))
        {
            AnimationLayers = state.AnimationLayers ??
                              (state.ClipIndex is { } clip
                                  ? [new SceneAnimationLayer(clip, state.ClipTimeSeconds)]
                                  : []),
            TimeSeconds = state.PresentationTimeSeconds,
            LoopClip = false,
            IgnoreOutputAlpha = true,
            DisplayBlendsDigest = displayBlendsDigest
        };
    }

    /// <summary>Converts absolute time to the clip-local time sampled for a clip with the given authored duration.</summary>
    /// <param name="durationSeconds">The clip's authored duration, when known.</param>
    /// <returns>Wrapped time for a looping clip with a positive duration; otherwise the absolute time.</returns>
    internal float ClipSeconds(float? durationSeconds)
    {
        return LoopClip && durationSeconds is { } duration && float.IsFinite(duration) && duration > 0
            ? (float)(TimeSeconds % duration)
            : (float)TimeSeconds;
    }
}
