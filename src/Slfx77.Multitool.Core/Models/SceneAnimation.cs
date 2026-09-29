namespace Slfx77.Multitool.Core.Models;

/// <summary>A clip of exact-node morph, transform and matrix channels with optional affine transform bases.</summary>
public sealed class SceneAnimation
{
    /// <summary>Copies channels and optional native metadata without rewriting clip names.</summary>
    /// <param name="name">The display label; duplicate clip names retain independent document indices.</param>
    /// <param name="morphTracks">Ordered complete morph channels, which may be empty.</param>
    /// <param name="extrasJson">Optional object-shaped source metadata copied independently.</param>
    /// <param name="transformTracks">Channels targeting authored translation, rotation or scale; null supplies none.</param>
    /// <param name="matrixTracks">Full local-matrix channels with explicit interpolation policies; null supplies none.</param>
    /// <param name="durationSeconds">Optional authored duration, retained independently from channel key times.</param>
    /// <param name="transformBases">Constant post-transforms for sampled local components; null supplies none.</param>
    /// <param name="clock">Optional authored clock applied to clip-local input before individual track clocks.</param>
    /// <param name="timing">Optional source frame-rate interpretation and its evidence; it does not rescale existing seconds.</param>
    /// <param name="events">
    ///     Ordered original event times and opaque text; null supplies none. Events are retained, not
    ///     dispatched.
    /// </param>
    /// <param name="sourcePolicy">
    ///     Optional original weight and accumulation-root declarations, independent of runtime layer
    ///     weights.
    /// </param>
    /// <param name="eulerRotationTracks">Independent scalar axis curves driving exact-node rotations; null supplies none.</param>
    /// <param name="propertyTracks">Typed material, layer and visibility curves; null supplies none.</param>
    /// <param name="morphTargetTracks">Individual morph weights with independent timing; null supplies none.</param>
    /// <remarks>
    ///     Channel domains, conflicts and numeric values are checked by <see cref="SceneValidation.Validate" />.
    ///     A channel-free clip requires an explicit clock, events, or positive duration with typed flipbook content.
    ///     It retains source timing without inventing geometry channels. The presentation workspace validates selected groups.
    /// </remarks>
    /// <exception cref="ArgumentNullException">The name or required channel sequence is null.</exception>
    /// <exception cref="ArgumentException">A channel, transform basis or event is null, or metadata is not a JSON object.</exception>
    /// <exception cref="System.Text.Json.JsonException">Metadata is malformed JSON.</exception>
    public SceneAnimation(string name, IEnumerable<SceneMorphTrack> morphTracks, string? extrasJson = null,
        IEnumerable<SceneTransformTrack>? transformTracks = null, IEnumerable<SceneMatrixTrack>? matrixTracks = null,
        float? durationSeconds = null, IEnumerable<SceneTransformBasis>? transformBases = null,
        SceneAnimationClock? clock = null, SceneAnimationTiming? timing = null,
        IEnumerable<SceneAnimationEvent>? events = null, SceneAnimationSourcePolicy? sourcePolicy = null,
        IEnumerable<SceneEulerRotationTrack>? eulerRotationTracks = null,
        IEnumerable<ScenePropertyTrack>? propertyTracks = null,
        IEnumerable<SceneMorphTargetTrack>? morphTargetTracks = null)
    {
        ArgumentNullException.ThrowIfNull(name);
        Name = name;
        MorphTracks = SceneCollections.Copy(morphTracks);
        TransformTracks = SceneCollections.Copy(transformTracks ?? []);
        MatrixTracks = SceneCollections.Copy(matrixTracks ?? []);
        TransformBases = SceneCollections.Copy(transformBases ?? []);
        DurationSeconds = durationSeconds;
        Clock = clock;
        Timing = timing;
        Events = SceneCollections.Copy(events ?? []);
        SourcePolicy = sourcePolicy;
        EulerRotationTracks = SceneCollections.Copy(eulerRotationTracks ?? []);
        PropertyTracks = SceneCollections.Copy(propertyTracks ?? []);
        MorphTargetTracks = SceneCollections.Copy(morphTargetTracks ?? []);
        ExtrasJson = SceneCollections.Extras(extrasJson);
    }

    /// <summary>The clip label; its index remains the identity.</summary>
    public string Name { get; }

    /// <summary>One channel per animated node in this clip.</summary>
    public IReadOnlyList<SceneMorphTrack> MorphTracks { get; }

    /// <summary>Channels targeting individual authored local transform components.</summary>
    public IReadOnlyList<SceneTransformTrack> TransformTracks { get; }

    /// <summary>Full matrix channels requiring an explicit rendering extension.</summary>
    public IReadOnlyList<SceneMatrixTrack> MatrixTracks { get; }

    /// <summary>Owned constant affine post-transforms, each targeting one node's sampled local components.</summary>
    public IReadOnlyList<SceneTransformBasis> TransformBases { get; }

    /// <summary>Exact-node rotations with independent scalar axis keys and interpolation.</summary>
    public IReadOnlyList<SceneEulerRotationTrack> EulerRotationTracks { get; }

    /// <summary>Typed material, ordered texture-layer and node visibility channels.</summary>
    public IReadOnlyList<ScenePropertyTrack> PropertyTracks { get; }

    /// <summary>Individual morph weights; undriven targets retain their authored defaults.</summary>
    public IReadOnlyList<SceneMorphTargetTrack> MorphTargetTracks { get; }

    /// <summary>An optional authored playback duration, retained separately from the last channel key.</summary>
    public float? DurationSeconds { get; }

    /// <summary>The explicit clip clock, applied once before optional track clocks; null preserves legacy sampling.</summary>
    public SceneAnimationClock? Clock { get; }

    /// <summary>Source rate interpretation with provenance; null preserves an unknown rate without inventing FPS.</summary>
    public SceneAnimationTiming? Timing { get; }

    /// <summary>
    ///     Original ordered event times/text, including duplicates and empty strings; sampling does not execute game
    ///     events.
    /// </summary>
    public IReadOnlyList<SceneAnimationEvent> Events { get; }

    /// <summary>Original source weight and accumulation-root policy, retained without implicit blending or root motion.</summary>
    public SceneAnimationSourcePolicy? SourcePolicy { get; }

    /// <summary>Scoped source metadata as immutable JSON.</summary>
    public string? ExtrasJson { get; }
}
