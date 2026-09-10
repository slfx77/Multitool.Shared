using System.Numerics;
using Slfx77.Multitool.Core.Presentation;

namespace Slfx77.Multitool.WinUI.Direct3D12.Scenes;

/// <summary>Immutable camera and linear lighting settings for the shared native scene presentation.</summary>
/// <remarks>Coordinates, units, up direction and clipping distances are explicit adapter choices.
/// The view calculates projection from the actual native surface aspect; it does not infer game axes.</remarks>
public sealed class NativeSceneAppearance
{
    /// <summary>Validates one coherent camera, background and directional lighting profile.</summary>
    /// <param name="camera">Finite position and orthonormal orientation in document coordinates.</param>
    /// <param name="lens">Perspective or orthographic projection with explicit clipping distances.</param>
    /// <param name="background">Linear RGB background in the unit interval.</param>
    /// <param name="lightDirection">Finite nonzero direction from the surface toward the light.</param>
    /// <param name="lightIntensity">Finite nonnegative directional intensity.</param>
    /// <param name="ambient">Finite nonnegative linear RGB ambient light.</param>
    /// <exception cref="ArgumentNullException">The camera or lens is null.</exception>
    /// <exception cref="ArgumentOutOfRangeException">A lighting value is invalid.</exception>
    /// <exception cref="ArithmeticException">The camera cannot produce a supported finite Float32 matrix.</exception>
    public NativeSceneAppearance(CameraPose camera, CameraLens lens, Vector3 background,
        Vector3 lightDirection, float lightIntensity, Vector3 ambient)
    {
        var parameters = new SceneRenderParameters(new CameraFrame(camera, lens, 1),
            background, lightDirection, lightIntensity, ambient);
        Camera = camera;
        Lens = lens;
        Background = parameters.Background;
        LightDirection = new Vector3(parameters.LightDirectionAndIntensity.X,
            parameters.LightDirectionAndIntensity.Y, parameters.LightDirectionAndIntensity.Z);
        LightIntensity = lightIntensity;
        Ambient = ambient;
    }

    /// <summary>Gets the exact immutable camera pose.</summary>
    public CameraPose Camera { get; }
    /// <summary>Gets the explicit lens and clipping distances.</summary>
    public CameraLens Lens { get; }
    /// <summary>Gets the linear RGB background.</summary>
    public Vector3 Background { get; }
    /// <summary>Gets the normalized direction toward the light.</summary>
    public Vector3 LightDirection { get; }
    /// <summary>Gets directional intensity.</summary>
    public float LightIntensity { get; }
    /// <summary>Gets linear RGB ambient lighting.</summary>
    public Vector3 Ambient { get; }

    /// <summary>Calculates rendering and inspection matrices for the current physical surface.</summary>
    /// <param name="aspectRatio">Positive finite physical width divided by height.</param>
    /// <returns>The shared immutable camera frame for this exact aspect.</returns>
    internal CameraFrame CreateFrame(float aspectRatio) => new(Camera, Lens, aspectRatio);

    /// <summary>Combines one already calculated camera with this immutable lighting profile.</summary>
    /// <param name="frame">The actual frame also retained for inspection.</param>
    /// <returns>The native renderer's complete parameter sample.</returns>
    internal SceneRenderParameters CreateParameters(CameraFrame frame) =>
        new(frame, Background, LightDirection, LightIntensity, Ambient);
}
