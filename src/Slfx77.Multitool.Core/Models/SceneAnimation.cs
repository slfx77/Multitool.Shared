namespace Slfx77.Multitool.Core.Models;

/// <summary>A clip of explicit node-target morph channels.</summary>
public sealed class SceneAnimation
{
    /// <summary>Copies channels and optional native metadata without rewriting clip names.</summary>
    public SceneAnimation(string name, IEnumerable<SceneMorphTrack> morphTracks, string? extrasJson = null)
    {
        ArgumentNullException.ThrowIfNull(name);
        Name = name;
        MorphTracks = SceneCollections.Copy(morphTracks);
        ExtrasJson = SceneCollections.Extras(extrasJson);
    }

    /// <summary>The clip label; its index remains the identity.</summary>
    public string Name { get; }
    /// <summary>One channel per animated node in this clip.</summary>
    public IReadOnlyList<SceneMorphTrack> MorphTracks { get; }
    /// <summary>Scoped source metadata as immutable JSON.</summary>
    public string? ExtrasJson { get; }
}
