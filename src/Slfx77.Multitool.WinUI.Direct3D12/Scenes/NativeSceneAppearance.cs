using System.Numerics;
using Slfx77.Multitool.Core.Presentation;

namespace Slfx77.Multitool.WinUI.Direct3D12.Scenes;

/// <summary>Immutable camera and linear lighting settings for the shared native scene presentation.</summary>
/// <remarks>
///     Coordinates, units, up direction and clipping distances are explicit adapter choices.
///     The view calculates projection from the actual native surface aspect; it does not infer game axes.
///     An optional consumer screen background (<see cref="WithScreenBackground" />) travels with the camera and lighting
///     through every camera and fill change; a portable capture state carries none.
/// </remarks>
public sealed class NativeSceneAppearance
{
    /// <summary>Validates one coherent camera, background and directional lighting profile.</summary>
    /// <param name="camera">Finite position and orthonormal orientation in document coordinates.</param>
    /// <param name="lens">Perspective or orthographic projection with explicit clipping distances.</param>
    /// <param name="background">Linear RGB background in the unit interval.</param>
    /// <param name="lightDirection">Finite nonzero direction from the surface toward the light.</param>
    /// <param name="lightIntensity">Finite nonnegative directional intensity.</param>
    /// <param name="ambient">Finite nonnegative linear RGB ambient light.</param>
    /// <param name="wireframe">Whether to render triangle edges instead of filled surfaces.</param>
    /// <exception cref="ArgumentNullException">The camera or lens is null.</exception>
    /// <exception cref="ArgumentOutOfRangeException">A lighting value is invalid.</exception>
    /// <exception cref="ArithmeticException">The camera cannot produce a supported finite Float32 matrix.</exception>
    public NativeSceneAppearance(CameraPose camera, CameraLens lens, Vector3 background,
        Vector3 lightDirection, float lightIntensity, Vector3 ambient, bool wireframe = false)
    {
        var parameters = new SceneRenderParameters(new CameraFrame(camera, lens, 1),
            background, lightDirection, lightIntensity, ambient, wireframe: wireframe);
        Camera = camera;
        Lens = lens;
        Background = parameters.Background;
        LightDirection = new Vector3(parameters.LightDirectionAndIntensity.X,
            parameters.LightDirectionAndIntensity.Y, parameters.LightDirectionAndIntensity.Z);
        LightIntensity = lightIntensity;
        Ambient = ambient;
        Wireframe = wireframe;
    }

    /// <summary>Copies validated lighting unchanged while validating a replacement camera and lens.</summary>
    /// <param name="source">The appearance whose stored lighting, background and screen background remain exact.</param>
    /// <param name="camera">Replacement immutable pose in the same document coordinates.</param>
    /// <param name="lens">Replacement immutable lens and clipping distances.</param>
    /// <param name="wireframe">An explicit fill mode, or null to retain the source mode.</param>
    /// <exception cref="ArgumentNullException">The camera or lens is null.</exception>
    /// <exception cref="ArithmeticException">The camera cannot produce a supported finite Float32 matrix.</exception>
    private NativeSceneAppearance(NativeSceneAppearance source, CameraPose camera, CameraLens lens,
        bool? wireframe = null)
    {
        _ = new CameraFrame(camera, lens, 1);
        Camera = camera;
        Lens = lens;
        Background = source.Background;
        LightDirection = source.LightDirection;
        LightIntensity = source.LightIntensity;
        Ambient = source.Ambient;
        Wireframe = wireframe ?? source.Wireframe;
        ScreenBackground = source.ScreenBackground;
        PreferredAspectRatio = source.PreferredAspectRatio;
    }

    /// <summary>Copies every validated value exactly and replaces only the screen background.</summary>
    /// <param name="source">The appearance whose camera, lens, lighting, background and fill remain exact.</param>
    /// <param name="screenBackground">The replacement consumer screen background, or null for none.</param>
    private NativeSceneAppearance(NativeSceneAppearance source, IScreenBackgroundSource? screenBackground)
    {
        Camera = source.Camera;
        Lens = source.Lens;
        Background = source.Background;
        LightDirection = source.LightDirection;
        LightIntensity = source.LightIntensity;
        Ambient = source.Ambient;
        Wireframe = source.Wireframe;
        ScreenBackground = screenBackground;
        PreferredAspectRatio = source.PreferredAspectRatio;
    }

    /// <summary>Restores a portable capture profile without adding another normalization to saved lighting.</summary>
    /// <param name="state">The complete validated state with its original camera basis.</param>
    private NativeSceneAppearance(SceneCaptureState state)
    {
        _ = new SceneRenderParameters(new CameraFrame(state.Camera, state.Lens, 1), state.Background,
            state.LightDirection, state.LightIntensity, state.Ambient, wireframe: state.Wireframe);
        Camera = state.Camera;
        Lens = state.Lens;
        Background = state.Background;
        LightDirection = state.LightDirection;
        LightIntensity = state.LightIntensity;
        Ambient = state.Ambient;
        Wireframe = state.Wireframe;
        PreferredAspectRatio = state.PreferredAspectRatio;
    }

    /// <summary>Gets the exact immutable camera pose.</summary>
    public CameraPose Camera { get; }

    /// <summary>Gets the explicit lens and clipping distances.</summary>
    public CameraLens Lens { get; }

    /// <summary>Gets the linear RGB background.</summary>
    public Vector3 Background { get; }

    /// <summary>Gets the stored direction toward the light; native parameter creation normalizes it for rendering.</summary>
    public Vector3 LightDirection { get; }

    /// <summary>Gets directional intensity.</summary>
    public float LightIntensity { get; }

    /// <summary>Gets linear RGB ambient lighting.</summary>
    public Vector3 Ambient { get; }

    /// <summary>Gets whether triangle edges are rendered using the existing material and depth policies.</summary>
    public bool Wireframe { get; }

    /// <summary>Gets the borrowed consumer screen background drawn first in every frame, or null to keep the clear color.</summary>
    public IScreenBackgroundSource? ScreenBackground { get; }

    /// <summary>Gets the optional contained viewport aspect; null fills the physical target as before.</summary>
    /// <remarks>This presentation policy is separate from an authored lens's crop-to-fill aspect.</remarks>
    public double? PreferredAspectRatio { get; private init; }

    /// <summary>Changes only the contained viewport aspect, retaining the camera, lighting and background.</summary>
    /// <param name="aspectRatio">Positive finite preferred width divided by height, or null for the full target.</param>
    /// <returns>A new appearance whose unused target area is opaque black.</returns>
    /// <exception cref="ArgumentOutOfRangeException">The aspect is not positive and finite.</exception>
    public NativeSceneAppearance WithPreferredAspectRatio(double? aspectRatio)
    {
        SceneViewportFraming.ValidateAspectRatio(aspectRatio);
        return new NativeSceneAppearance(this, Camera, Lens) { PreferredAspectRatio = aspectRatio };
    }

    /// <summary>Builds the same native parameter input captured from a view, preserving saved direction components exactly.</summary>
    /// <param name="state">Validated portable camera, lighting and rendering options.</param>
    /// <returns>An immutable appearance without source acquisition or GPU work.</returns>
    /// <remarks>A portable state cannot hold a live consumer object, so the result has no screen background.</remarks>
    internal static NativeSceneAppearance FromCaptureState(SceneCaptureState state)
    {
        ArgumentNullException.ThrowIfNull(state);
        return new NativeSceneAppearance(state);
    }

    /// <summary>Changes the camera without renormalizing or otherwise changing stored lighting.</summary>
    /// <param name="camera">Replacement immutable pose in the same document coordinates.</param>
    /// <param name="lens">Replacement immutable lens and clipping distances.</param>
    /// <returns>A new appearance retaining the exact stored background, light direction, intensity and ambient color.</returns>
    /// <exception cref="ArgumentNullException">The camera or lens is null.</exception>
    /// <exception cref="ArithmeticException">The camera cannot produce a supported finite Float32 matrix.</exception>
    /// <remarks>
    ///     As with construction, validation uses aspect one. The presentation owner must also validate
    ///     the actual viewport aspect before publishing the camera. The source appearance remains unchanged.
    /// </remarks>
    public NativeSceneAppearance WithCamera(CameraPose camera, CameraLens lens)
    {
        return new NativeSceneAppearance(this, camera, lens);
    }

    /// <summary>Changes surface fill without changing the camera, lighting or background.</summary>
    /// <param name="wireframe">True displays triangle edges; false displays filled surfaces.</param>
    /// <returns>A new appearance retaining all other exact values.</returns>
    public NativeSceneAppearance WithWireframe(bool wireframe)
    {
        return new NativeSceneAppearance(this, Camera, Lens, wireframe);
    }

    /// <summary>Names the consumer screen background the scene draws first in every frame, keeping every other value.</summary>
    /// <param name="source">The borrowed source, or null to draw the clear color only.</param>
    /// <returns>A new appearance retaining the exact camera, lens, lighting, background and fill.</returns>
    /// <remarks>
    ///     A shown scene keeps the presence of a screen background it was opened with: give the source to the appearance a
    ///     view opens the scene with. A view refuses an appearance that adds or removes one later. A screen background
    ///     draws opaque, so a capture with a translucent clear refuses it.
    /// </remarks>
    public NativeSceneAppearance WithScreenBackground(IScreenBackgroundSource? source)
    {
        return new NativeSceneAppearance(this, source);
    }

    /// <summary>Calculates rendering and inspection matrices for the current physical surface.</summary>
    /// <param name="aspectRatio">Positive finite physical width divided by height.</param>
    /// <returns>The shared immutable camera frame for this exact aspect.</returns>
    internal CameraFrame CreateFrame(float aspectRatio)
    {
        return new CameraFrame(Camera, Lens, aspectRatio);
    }

    /// <summary>Calculates a camera at the fitted physical content rectangle, including integer pixel rounding.</summary>
    /// <param name="width">The complete target's physical width.</param>
    /// <param name="height">The complete target's physical height.</param>
    /// <returns>The same frame used by rendering, capture and inspection.</returns>
    internal CameraFrame CreateFrame(uint width, uint height)
    {
        return CreateFrame(SceneViewportFraming.Resolve(width, height, PreferredAspectRatio).AspectRatio);
    }

    /// <summary>Combines one already calculated camera with this immutable lighting profile.</summary>
    /// <param name="frame">The actual frame also retained for inspection.</param>
    /// <param name="backgroundAlpha">Unit-interval clear alpha; visible viewports keep the opaque default.</param>
    /// <returns>The native renderer's complete parameter sample, including any screen background.</returns>
    /// <exception cref="ArgumentException">A screen background is named and the clear alpha is below one.</exception>
    internal SceneRenderParameters CreateParameters(CameraFrame frame, float backgroundAlpha = 1)
    {
        return new SceneRenderParameters(frame, Background, LightDirection, LightIntensity, Ambient, backgroundAlpha,
            Wireframe, ScreenBackground, PreferredAspectRatio);
    }
}
