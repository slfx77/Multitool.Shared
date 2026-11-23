using System.Numerics;
using Slfx77.Multitool.Core.Presentation;

namespace Slfx77.Multitool.WinUI.Direct3D12.Scenes;

/// <summary>One finite native scene camera and explicit linear lighting profile.</summary>
/// <remarks>
///     The caller keeps the world-to-clip matrix, eye and forward direction coherent.
///     The matrix uses row-vector order and Direct3D's zero-to-one clip depth. Eye and forward
///     drive transparent ordering and view-dependent material lighting without altering source coordinates.
/// </remarks>
internal sealed class SceneRenderParameters
{
    /// <summary>Uses one shared camera frame for both the actual clip transform and transparent depth ordering.</summary>
    /// <param name="camera">The immutable frame also available to the presentation's inspection provider.</param>
    /// <param name="background">Linear RGB background in the unit interval.</param>
    /// <param name="lightDirection">Nonzero finite direction from a surface toward the light.</param>
    /// <param name="lightIntensity">Finite nonnegative directional intensity.</param>
    /// <param name="ambient">Finite nonnegative linear RGB ambient light.</param>
    /// <param name="backgroundAlpha">Unit-interval clear alpha; ordinary viewport backgrounds remain opaque.</param>
    /// <param name="wireframe">Draws triangle edges using their existing material instead of filled triangles.</param>
    /// <param name="screenBackground">
    ///     The borrowed consumer screen background drawn first in every frame, or null. It needs this camera frame, so
    ///     only this constructor accepts one.
    /// </param>
    /// <param name="preferredAspectRatio">Optional contained viewport aspect; null preserves the complete target.</param>
    /// <exception cref="ArgumentException">A screen background is named and the clear alpha is below one.</exception>
    internal SceneRenderParameters(CameraFrame camera, Vector3 background, Vector3 lightDirection,
        float lightIntensity, Vector3 ambient, float backgroundAlpha = 1, bool wireframe = false,
        IScreenBackgroundSource? screenBackground = null, double? preferredAspectRatio = null)
        : this((camera ?? throw new ArgumentNullException(nameof(camera))).ViewProjection,
            camera.Pose.Position, camera.Pose.Forward, background, lightDirection, lightIntensity, ambient,
            backgroundAlpha, wireframe, camera.Lens.IsPerspective)
    {
        // The background pass writes every pixel opaque; a translucent clear under it would be overwritten unseen.
        if (screenBackground is not null && BackgroundAlpha < 1)
        {
            throw new ArgumentException("A screen background draws opaque; its clear alpha must be one.",
                nameof(backgroundAlpha));
        }

        Camera = camera;
        ScreenBackground = screenBackground;
        SceneViewportFraming.ValidateAspectRatio(preferredAspectRatio);
        PreferredAspectRatio = preferredAspectRatio;
    }

    /// <summary>Validates and retains one complete camera, background and explicit lighting sample.</summary>
    /// <param name="viewProjection">Finite world-to-clip matrix, already in row-vector multiplication order.</param>
    /// <param name="eye">Finite world-space eye used for transparent depth ordering.</param>
    /// <param name="forward">Nonzero finite world-space view direction, normalized here.</param>
    /// <param name="background">Linear RGB background in the unit interval; native targets remain opaque.</param>
    /// <param name="lightDirection">Nonzero finite direction from a surface toward the light, normalized here.</param>
    /// <param name="lightIntensity">Finite nonnegative directional light intensity.</param>
    /// <param name="ambient">Finite nonnegative linear RGB ambient light.</param>
    /// <param name="backgroundAlpha">Finite alpha in [0,1] for the cleared target.</param>
    /// <param name="wireframe">Draws triangle edges without changing the material or transparent draw ordering.</param>
    /// <param name="perspective">Whether material view direction comes from the eye rather than constant negative forward.</param>
    /// <exception cref="ArgumentOutOfRangeException">A matrix, direction, color or intensity is outside its stated domain.</exception>
    internal SceneRenderParameters(Matrix4x4 viewProjection, Vector3 eye, Vector3 forward,
        Vector3 background, Vector3 lightDirection, float lightIntensity, Vector3 ambient,
        float backgroundAlpha = 1, bool wireframe = false, bool perspective = true)
    {
        if (!Finite(viewProjection))
        {
            throw new ArgumentOutOfRangeException(nameof(viewProjection));
        }

        if (!Finite(eye))
        {
            throw new ArgumentOutOfRangeException(nameof(eye));
        }

        if (!Finite(background) || background.X < 0 || background.Y < 0 || background.Z < 0 ||
            background.X > 1 || background.Y > 1 || background.Z > 1)
        {
            throw new ArgumentOutOfRangeException(nameof(background));
        }

        if (!float.IsFinite(lightIntensity) || lightIntensity < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(lightIntensity));
        }

        if (!Finite(ambient) || ambient.X < 0 || ambient.Y < 0 || ambient.Z < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(ambient));
        }

        if (!float.IsFinite(backgroundAlpha) || backgroundAlpha < 0 || backgroundAlpha > 1)
        {
            throw new ArgumentOutOfRangeException(nameof(backgroundAlpha));
        }

        ViewProjection = viewProjection;
        Eye = eye;
        Forward = Unit(forward, nameof(forward));
        Background = background;
        BackgroundAlpha = backgroundAlpha;
        Wireframe = wireframe;
        IsPerspective = perspective;
        LightDirectionAndIntensity = new Vector4(Unit(lightDirection, nameof(lightDirection)), lightIntensity);
        Ambient = new Vector4(ambient, 0);
    }

    /// <summary>Gets the exact finite row-vector clip transform.</summary>
    internal Matrix4x4 ViewProjection { get; }

    /// <summary>Gets the coherent camera basis required by view-dependent geometry, or null for legacy matrix-only callers.</summary>
    internal CameraFrame? Camera { get; }

    /// <summary>Gets the world-space eye for depth ordering and perspective reflectance.</summary>
    internal Vector3 Eye { get; }

    /// <summary>Gets a unit world-space forward direction for transparent draw ordering.</summary>
    internal Vector3 Forward { get; }

    /// <summary>Gets whether reflectance uses the position-dependent eye direction.</summary>
    internal bool IsPerspective { get; }

    /// <summary>Gets the explicit linear background RGB.</summary>
    internal Vector3 Background { get; }

    /// <summary>Gets clear alpha, independently of viewport presentation's opaque composition policy.</summary>
    internal float BackgroundAlpha { get; }

    /// <summary>Gets whether material-bearing triangle edges replace filled triangles.</summary>
    internal bool Wireframe { get; }

    /// <summary>Gets the borrowed consumer screen background, or null; present only with <see cref="Camera" />.</summary>
    internal IScreenBackgroundSource? ScreenBackground { get; }

    /// <summary>Gets optional contained framing; null preserves the full render target.</summary>
    internal double? PreferredAspectRatio { get; }

    /// <summary>Gets unit light direction XYZ and nonnegative intensity W.</summary>
    internal Vector4 LightDirectionAndIntensity { get; }

    /// <summary>Gets nonnegative linear RGB ambient light; W is reserved.</summary>
    internal Vector4 Ambient { get; }

    /// <summary>Checks all sixteen source coefficients without decomposition or matrix normalization.</summary>
    /// <param name="value">Matrix to admit.</param>
    /// <returns>True when every coefficient is finite.</returns>
    private static bool Finite(Matrix4x4 value)
    {
        return float.IsFinite(value.M11) && float.IsFinite(value.M12) && float.IsFinite(value.M13) &&
               float.IsFinite(value.M14) &&
               float.IsFinite(value.M21) && float.IsFinite(value.M22) && float.IsFinite(value.M23) &&
               float.IsFinite(value.M24) &&
               float.IsFinite(value.M31) && float.IsFinite(value.M32) && float.IsFinite(value.M33) &&
               float.IsFinite(value.M34) &&
               float.IsFinite(value.M41) && float.IsFinite(value.M42) && float.IsFinite(value.M43) &&
               float.IsFinite(value.M44);
    }

    /// <summary>Checks a vector's components without changing authored magnitude.</summary>
    /// <param name="value">Vector to admit.</param>
    /// <returns>True when all components are finite.</returns>
    private static bool Finite(Vector3 value)
    {
        return float.IsFinite(value.X) && float.IsFinite(value.Y) && float.IsFinite(value.Z);
    }

    /// <summary>Normalizes a finite nonzero direction with scaled double arithmetic.</summary>
    /// <param name="value">Direction, including supported very small or large finite magnitudes.</param>
    /// <param name="parameter">Name of the caller's direction parameter for a domain error.</param>
    /// <returns>A finite unit direction rounded once to the shader's float domain.</returns>
    /// <exception cref="ArgumentOutOfRangeException">The direction is zero or nonfinite.</exception>
    private static Vector3 Unit(Vector3 value, string parameter)
    {
        if (!Finite(value))
        {
            throw new ArgumentOutOfRangeException(parameter);
        }

        var scale = Math.Max(Math.Abs((double)value.X), Math.Max(Math.Abs((double)value.Y), Math.Abs((double)value.Z)));
        if (scale == 0)
        {
            throw new ArgumentOutOfRangeException(parameter);
        }

        var x = value.X / scale;
        var y = value.Y / scale;
        var z = value.Z / scale;
        var length = Math.Sqrt(x * x + y * y + z * z);
        return new Vector3((float)(x / length), (float)(y / length), (float)(z / length));
    }
}
