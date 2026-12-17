namespace Slfx77.Multitool.Core.Models;

/// <summary>One reusable mesh definition; scene nodes provide its instances.</summary>
public sealed class SceneMesh
{
    /// <summary>Copies the ordered primitive list and its optional metadata.</summary>
    /// <param name="name">The source mesh label.</param>
    /// <param name="primitives">Ordered geometry in a common morph-target domain.</param>
    /// <param name="extrasJson">Optional object-shaped source metadata.</param>
    /// <param name="morphWeights">Optional authored rest weights; null means all targets start at zero.</param>
    public SceneMesh(string name, IEnumerable<ScenePrimitive> primitives, string? extrasJson = null,
        IEnumerable<float>? morphWeights = null)
    {
        ArgumentNullException.ThrowIfNull(name);
        Name = name;
        Primitives = SceneCollections.Copy(primitives);
        ExtrasJson = SceneCollections.Extras(extrasJson);
        MorphWeights = morphWeights is null ? null : SceneCollections.Copy(morphWeights);
    }

    /// <summary>The mesh label, independent of index identity.</summary>
    public string Name { get; }

    /// <summary>Ordered draw primitives.</summary>
    public IReadOnlyList<ScenePrimitive> Primitives { get; }

    /// <summary>Copied authored rest weights, or null for the implicit zero vector.</summary>
    public IReadOnlyList<float>? MorphWeights { get; }

    /// <summary>Scoped source metadata as immutable JSON.</summary>
    public string? ExtrasJson { get; }
}
