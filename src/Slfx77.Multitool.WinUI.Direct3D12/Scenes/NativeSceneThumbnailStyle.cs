// SPDX-License-Identifier: 0BSD
using System.Numerics;
using Slfx77.Multitool.Core.Presentation;

namespace Slfx77.Multitool.WinUI.Direct3D12.Scenes;

/// <summary>The one look of model tiles in every application's browser: camera, light, background and capture limits.</summary>
/// <remarks>
///     An application states what a tile shows and which way its source faces; it does not choose an angle of its
///     own. A source whose materials use another neutral level (PlayStation texture modulation, for example)
///     passes its own intensities and keeps the direction and camera.
/// </remarks>
public static class NativeSceneThumbnailStyle
{
    /// <summary>Identifies this style in persistent tile keys. Any change to a value below needs a new version.</summary>
    public const string RecipeVersion = "tile-style-v1;" + PortraitFraming.RecipeVersion;

    /// <summary>Directional intensity on a lit figure whose materials are neutral at one.</summary>
    public const float CharacterKeyIntensity = 0.75f;

    /// <summary>The largest colour target one tile may allocate.</summary>
    public const long MaximumTargetBytes = 32 * Mebibyte;

    /// <summary>The largest read-back one tile may allocate.</summary>
    public const long MaximumReadbackBytes = 64 * Mebibyte;

    private const long Mebibyte = 1024L * 1024;
    private const double MinimumRadius = 0.01;

    /// <summary>Ambient light on a lit figure whose materials are neutral at one.</summary>
    public static Vector3 CharacterFill { get; } = new(0.2f);

    /// <summary>The bounded preparation every tile uses.</summary>
    public static NativeScenePreparationOptions Preparation { get; } = new(256 * Mebibyte, 16 * (int)Mebibyte, 256 * Mebibyte);

    /// <summary>The native allocation limits of a tile that needs no inspection, transmission or large multisample target.</summary>
    public static NativeSceneLimits Limits { get; } = new(256 * (ulong)Mebibyte, 512 * (ulong)Mebibyte, 32 * (ulong)Mebibyte,
        inspectionBytes: 0, presentedNormalBytes: 32 * Mebibyte, transmissionBytes: 0, multisampleColorBytes: 32 * (ulong)Mebibyte);

    /// <summary>The linear grey that shows behind a tile only where its output is opaque.</summary>
    /// <param name="subject">What the tile shows.</param>
    /// <returns>A darker grey behind objects and levels, a lighter one behind a figure.</returns>
    public static Vector3 Background(NativeSceneThumbnailSubject subject) =>
        new(subject == NativeSceneThumbnailSubject.Character ? 0.15f : 0.04f);

    /// <summary>The direction toward the light of a figure: in front of it, raised, and off to the side it is turned from.</summary>
    /// <param name="front">Nonzero direction from the figure toward its front.</param>
    /// <param name="up">Nonzero figure-up direction, not parallel to <paramref name="front" />.</param>
    /// <returns>A unit direction from the surface toward the light.</returns>
    /// <exception cref="ArgumentException">The axes are not finite or are parallel.</exception>
    public static Vector3 CharacterKey(Vector3 front, Vector3 up)
    {
        var side = Vector3.Cross(up, front);
        if (!float.IsFinite(side.LengthSquared()) || side.LengthSquared() == 0)
        {
            throw new ArgumentException("A figure's front and up must be finite and not parallel.", nameof(front));
        }
        return Vector3.Normalize(Vector3.Normalize(front) + 0.45f * Vector3.Normalize(up) - 0.45f * Vector3.Normalize(side));
    }

    /// <summary>The light and background of a tile. Its camera is a placeholder that <see cref="Frame" /> replaces.</summary>
    /// <param name="subject">What the tile shows.</param>
    /// <param name="front">Direction from the subject toward its front; only a figure's light depends on it.</param>
    /// <param name="up">The subject's up direction.</param>
    /// <param name="background">An authored linear clear colour, or null for <see cref="Background" />.</param>
    /// <param name="keyIntensity">A figure's directional intensity, or null for <see cref="CharacterKeyIntensity" />.</param>
    /// <param name="fill">A figure's ambient light, or null for <see cref="CharacterFill" />.</param>
    /// <returns>An evenly lit appearance for an object or level, or a keyed one for a figure.</returns>
    public static NativeSceneAppearance Appearance(NativeSceneThumbnailSubject subject, Vector3 front, Vector3 up,
        Vector3? background = null, float? keyIntensity = null, Vector3? fill = null)
    {
        var figure = subject == NativeSceneThumbnailSubject.Character;
        return new NativeSceneAppearance(new CameraPose(new(0, 0, -5), Vector3.UnitZ, Vector3.UnitY),
            CameraLens.Orthographic(2, .01f, 100), background ?? Background(subject),
            figure ? CharacterKey(front, up) : Vector3.Normalize(up),
            figure ? keyIntensity ?? CharacterKeyIntensity : 1,
            figure ? fill ?? CharacterFill : Vector3.One);
    }

    /// <summary>Frames the complete subject for a tile.</summary>
    /// <param name="subject">What the tile shows.</param>
    /// <param name="bounds">Bounds of the complete posed subject in document coordinates.</param>
    /// <param name="front">Nonzero direction from the subject toward its front; a level ignores it.</param>
    /// <param name="up">Nonzero subject-up direction.</param>
    /// <param name="aspectRatio">Positive finite output width divided by height.</param>
    /// <param name="region">An optional resolved face region, used for a figure only.</param>
    /// <returns>
    ///     An orthographic frame: true isometric with the front toward the lower left for an object, a shallow
    ///     three-quarter view facing right for a figure, and isometric from above for a level.
    /// </returns>
    /// <exception cref="ArgumentOutOfRangeException">The subject is unknown.</exception>
    public static CameraFrame Frame(NativeSceneThumbnailSubject subject, Bounds3 bounds, Vector3 front, Vector3 up,
        float aspectRatio, PortraitRegion? region = null) => subject switch
    {
        NativeSceneThumbnailSubject.Object => PortraitFraming.Create(bounds, front, up, aspectRatio, MinimumRadius,
            region: null, orientation: PortraitFramingOrientation.ObjectFrontLowerLeft),
        NativeSceneThumbnailSubject.Character => PortraitFraming.Create(bounds, front, up, aspectRatio, MinimumRadius,
            region, PortraitFramingOrientation.CharacterFacingRight),
        // Every component positive is above the ground for any positive up axis.
        NativeSceneThumbnailSubject.Level => CameraFraming.Orthographic(bounds, Vector3.One, up, aspectRatio, MinimumRadius),
        _ => throw new ArgumentOutOfRangeException(nameof(subject))
    };
}
