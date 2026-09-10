using System.Text.Json.Nodes;

namespace Slfx77.Multitool.Core.Models;

/// <summary>Serializes scene metadata using explicit primitive contracts in trimmed applications.</summary>
public static class SceneJson
{
    /// <summary>Writes a JSON node graph without relying on reflection-based serializer discovery.</summary>
    /// <param name="node">A JSON graph containing standard primitive values, arrays, and objects.</param>
    /// <returns>The complete compact JSON representation of the supplied graph.</returns>
    /// <exception cref="ArgumentNullException">The node is null.</exception>
    /// <exception cref="NotSupportedException">A node contains a custom CLR value outside the primitive JSON contracts.</exception>
    public static string Serialize(JsonNode node)
    {
        ArgumentNullException.ThrowIfNull(node);
        return node.ToJsonString(SceneJsonContext.Default.Options);
    }
}
