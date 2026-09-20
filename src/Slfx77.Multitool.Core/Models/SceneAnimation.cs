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
    /// <remarks>Channel domains, conflicts and numeric values are checked by <see cref="SceneValidation.Validate"/>.
    /// A clip with no channels or transform bases requires a positive explicit duration and typed flipbook content; it supplies
    /// the existing scene clock without inventing a geometry channel. The presentation workspace validates its selected groups.</remarks>
    /// <exception cref="ArgumentNullException">The name or required channel sequence is null.</exception>
    /// <exception cref="ArgumentException">A channel or transform basis is null, or metadata is not a JSON object.</exception>
    /// <exception cref="System.Text.Json.JsonException">Metadata is malformed JSON.</exception>
    public SceneAnimation(string name, IEnumerable<SceneMorphTrack> morphTracks, string? extrasJson = null,
        IEnumerable<SceneTransformTrack>? transformTracks = null, IEnumerable<SceneMatrixTrack>? matrixTracks = null,
        float? durationSeconds = null, IEnumerable<SceneTransformBasis>? transformBases = null)
    {
        ArgumentNullException.ThrowIfNull(name);
        Name = name;
        MorphTracks = SceneCollections.Copy(morphTracks);
        TransformTracks = SceneCollections.Copy(transformTracks ?? []);
        MatrixTracks = SceneCollections.Copy(matrixTracks ?? []);
        TransformBases = SceneCollections.Copy(transformBases ?? []);
        DurationSeconds = durationSeconds;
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
    /// <summary>An optional authored playback duration, retained separately from the last channel key.</summary>
    public float? DurationSeconds { get; }
    /// <summary>Scoped source metadata as immutable JSON.</summary>
    public string? ExtrasJson { get; }
}
