namespace Slfx77.Multitool.Core.Models;

/// <summary>A named scene with exact topological root indices.</summary>
public sealed class SceneDefinition
{
    /// <summary>Copies the ordered root list and optional scene metadata.</summary>
    public SceneDefinition(string name, IEnumerable<int> rootNodeIndices, string? extrasJson = null)
    {
        ArgumentNullException.ThrowIfNull(name);
        Name = name;
        RootNodeIndices = SceneCollections.Copy(rootNodeIndices);
        ExtrasJson = SceneCollections.Extras(extrasJson);
    }

    /// <summary>The scene label.</summary>
    public string Name { get; }

    /// <summary>Exact root nodes; shared roots across scenes retain identity.</summary>
    public IReadOnlyList<int> RootNodeIndices { get; }

    /// <summary>Scoped source metadata as immutable JSON.</summary>
    public string? ExtrasJson { get; }
}
