using System.Collections.ObjectModel;
using System.Numerics;
using Slfx77.Multitool.Core.Models;

namespace Slfx77.Multitool.Core.Presentation;

/// <summary>An immutable, source-independent scene image specification copied from an acknowledged presentation.</summary>
/// <remarks>
///     Source acquisition and scene/clip bounds within that source remain adapter responsibilities.
///     This state preserves camera roll, projection, lighting and independent clocks. It excludes inspector
///     selection overlays, source paths, playback intent and application navigation state.
/// </remarks>
public sealed class SceneCaptureState
{
    /// <summary>The maximum supported image width or height.</summary>
    public const int MaximumDimension = 16384;

    /// <summary>The maximum tightly packed RGBA8 image payload, matching the default native color-target allowance.</summary>
    public const long MaximumPixelBytes = 256L * 1024 * 1024;

    /// <summary>The maximum number of independently sampled animation layers retained by one capture.</summary>
    public const int MaximumAnimationLayers = 4096;

    /// <summary>Validates a complete capture specification without acquiring a source or native resources.</summary>
    /// <param name="sceneIndex">Nonnegative original scene index.</param>
    /// <param name="width">Positive physical image width within the capture limit.</param>
    /// <param name="height">Positive physical image height within the capture limit.</param>
    /// <param name="camera">Immutable camera position and orientation, including roll.</param>
    /// <param name="lens">
    ///     Immutable perspective or orthographic lens; named orthographic views retain their camera
    ///     orientation.
    /// </param>
    /// <param name="background">Finite linear RGB clear color in the unit interval.</param>
    /// <param name="lightDirection">Finite nonzero direction toward the light, retained without renormalization.</param>
    /// <param name="ambient">Finite nonnegative linear RGB ambient light.</param>
    /// <param name="lightIntensity">Finite nonnegative directional intensity.</param>
    /// <param name="wireframe">Whether the scene uses triangle-edge rendering.</param>
    /// <param name="clipIndex">A nonnegative original clip index, or null for authored rest or explicit layers.</param>
    /// <param name="clipTimeSeconds">Finite nonnegative exact clip-local time; zero for authored rest.</param>
    /// <param name="presentationTimeSeconds">Finite nonnegative independent scene clock within the native capture time range.</param>
    /// <param name="animationLayers">
    ///     Optional bounded ordered samples; null uses the legacy clip selection, and empty
    ///     explicitly selects rest.
    /// </param>
    /// <param name="preferredAspectRatio">Optional positive finite source framing ratio; null fills the output.</param>
    /// <exception cref="ArgumentNullException">Camera or lens is null.</exception>
    /// <exception cref="ArgumentException">A legacy clip and explicit animation layers are both selected.</exception>
    /// <exception cref="ArgumentOutOfRangeException">A dimension, identity, color, direction or time is invalid.</exception>
    /// <exception cref="ArithmeticException">The camera cannot form finite matrices at the requested image aspect.</exception>
    /// <remarks>Native allocation alignment and driver overhead are checked by the renderer independently.</remarks>
    public SceneCaptureState(int sceneIndex, int width, int height, CameraPose camera, CameraLens lens,
        Vector3 background, Vector3 lightDirection, Vector3 ambient, float lightIntensity, bool wireframe,
        int? clipIndex, float clipTimeSeconds, double presentationTimeSeconds,
        IEnumerable<SceneAnimationLayer>? animationLayers = null, double? preferredAspectRatio = null)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(sceneIndex);
        if (width is <= 0 or > MaximumDimension)
        {
            throw new ArgumentOutOfRangeException(nameof(width));
        }

        if (height is <= 0 or > MaximumDimension)
        {
            throw new ArgumentOutOfRangeException(nameof(height));
        }

        if ((long)width * height * 4 > MaximumPixelBytes)
        {
            throw new ArgumentOutOfRangeException(nameof(width), "Capture pixels exceed the bounded image payload.");
        }

        ArgumentNullException.ThrowIfNull(camera);
        ArgumentNullException.ThrowIfNull(lens);
        var framing = SceneViewportFraming.Resolve((uint)width, (uint)height, preferredAspectRatio);
        _ = new CameraFrame(camera, lens, framing.AspectRatio);
        CameraMath.RequireFinite(background, nameof(background));
        if (background.X < 0 || background.Y < 0 || background.Z < 0 || background.X > 1 || background.Y > 1 ||
            background.Z > 1)
        {
            throw new ArgumentOutOfRangeException(nameof(background));
        }

        CameraMath.RequireFinite(lightDirection, nameof(lightDirection));
        ArgumentOutOfRangeException.ThrowIfEqual(lightDirection, Vector3.Zero);
        CameraMath.RequireFinite(ambient, nameof(ambient));
        if (ambient.X < 0 || ambient.Y < 0 || ambient.Z < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(ambient));
        }

        if (!float.IsFinite(lightIntensity) || lightIntensity < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(lightIntensity));
        }

        if (clipIndex < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(clipIndex));
        }

        if (!float.IsFinite(clipTimeSeconds) || clipTimeSeconds < 0 || (clipIndex is null && clipTimeSeconds != 0))
        {
            throw new ArgumentOutOfRangeException(nameof(clipTimeSeconds));
        }

        if (!double.IsFinite(presentationTimeSeconds) || presentationTimeSeconds < 0 ||
            presentationTimeSeconds > float.MaxValue)
        {
            throw new ArgumentOutOfRangeException(nameof(presentationTimeSeconds));
        }

        if (animationLayers is not null && clipIndex is not null)
        {
            throw new ArgumentException("A capture selects a legacy clip or explicit animation layers, not both.",
                nameof(animationLayers));
        }

        AnimationLayers = animationLayers is null ? null : CopyLayers(animationLayers);
        SceneIndex = sceneIndex;
        Width = width;
        Height = height;
        PreferredAspectRatio = preferredAspectRatio;
        Camera = camera;
        Lens = lens;
        Background = background;
        LightDirection = lightDirection;
        Ambient = ambient;
        LightIntensity = lightIntensity;
        Wireframe = wireframe;
        ClipIndex = clipIndex;
        ClipTimeSeconds = clipTimeSeconds;
        PresentationTimeSeconds = presentationTimeSeconds;
    }

    /// <summary>The exact source scene to acquire separately.</summary>
    public int SceneIndex { get; }

    /// <summary>The physical output width.</summary>
    public int Width { get; }

    /// <summary>The physical output height.</summary>
    public int Height { get; }

    /// <summary>The optional source framing ratio; physical output dimensions remain independent.</summary>
    public double? PreferredAspectRatio { get; }

    /// <summary>The immutable camera position and full orientation.</summary>
    public CameraPose Camera { get; }

    /// <summary>The immutable projection and clipping distances.</summary>
    public CameraLens Lens { get; }

    /// <summary>The exact linear RGB clear color.</summary>
    public Vector3 Background { get; }

    /// <summary>The exact saved direction toward the light, without additional normalization.</summary>
    public Vector3 LightDirection { get; }

    /// <summary>The linear RGB ambient lighting.</summary>
    public Vector3 Ambient { get; }

    /// <summary>The directional light intensity.</summary>
    public float LightIntensity { get; }

    /// <summary>Whether to render triangle edges.</summary>
    public bool Wireframe { get; }

    /// <summary>The selected original clip, or null for authored rest or explicit layers.</summary>
    public int? ClipIndex { get; }

    /// <summary>The selected clip's exact local time, independent of the scene clock.</summary>
    public float ClipTimeSeconds { get; }

    /// <summary>The absolute scene clock used for effects and presentation.</summary>
    public double PresentationTimeSeconds { get; }

    /// <summary>Owned ordered explicit samples; null retains legacy selection, while empty selects rest at the effect clock.</summary>
    /// <remarks>
    ///     Repeated original clip indices may sample distinct local times and weights. Source bounds remain an adapter
    ///     responsibility.
    /// </remarks>
    public IReadOnlyList<SceneAnimationLayer>? AnimationLayers { get; }

    /// <summary>Copies bounded layer values while rejecting invalid indices, times and weights before publication.</summary>
    /// <param name="layers">Potentially lazy samples in exact evaluation order.</param>
    /// <returns>A privately owned read-only collection; duplicate clip indices are preserved.</returns>
    /// <exception cref="ArgumentOutOfRangeException">A sample is invalid or the row limit is exceeded.</exception>
    /// <remarks>Enumeration costs O(n) time and retained space for n samples and disposes the producer on failure.</remarks>
    private static ReadOnlyCollection<SceneAnimationLayer> CopyLayers(IEnumerable<SceneAnimationLayer> layers)
    {
        var copy = new List<SceneAnimationLayer>();
        foreach (var layer in layers)
        {
            if (copy.Count == MaximumAnimationLayers)
            {
                throw new ArgumentOutOfRangeException(nameof(layers), "The capture exceeds its animation layer limit.");
            }

            if (layer.ClipIndex < 0 || !float.IsFinite(layer.TimeSeconds) || layer.TimeSeconds < 0 ||
                !float.IsFinite(layer.Weight) || layer.Weight < 0)
            {
                throw new ArgumentOutOfRangeException(nameof(layers),
                    "Capture layers require valid indices, finite nonnegative times and weights.");
            }

            copy.Add(layer);
        }

        return Array.AsReadOnly(copy.ToArray());
    }
}
