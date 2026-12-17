// SPDX-License-Identifier: 0BSD

using System.Text.Json;

namespace Slfx77.Multitool.Media.Models.Import;

/// <summary>Retains the authored local visibility default independently of animation and descendant state.</summary>
internal static class GlbNodeVisibilityReader
{
    internal const string ExtensionName = "KHR_node_visibility";

    /// <summary>Reads the optional boolean, retaining the extension's visible default when omitted.</summary>
    /// <param name="node">The exact source node, before schema-default serialization can remove fields.</param>
    /// <returns>The local rest value; inherited visibility is evaluated by shared scene presentation.</returns>
    /// <exception cref="InvalidDataException">The extension or its visible field has the wrong JSON type.</exception>
    internal static bool Read(JsonElement node)
    {
        if (!node.TryGetProperty("extensions", out var extensions) ||
            !extensions.TryGetProperty(ExtensionName, out var extension))
        {
            return true;
        }

        if (extension.ValueKind != JsonValueKind.Object)
        {
            throw new InvalidDataException("KHR_node_visibility must be an object.");
        }

        if (!extension.TryGetProperty("visible", out var visible))
        {
            return true;
        }

        if (visible.ValueKind is not (JsonValueKind.True or JsonValueKind.False))
        {
            throw new InvalidDataException("KHR_node_visibility.visible must be a boolean.");
        }

        return visible.GetBoolean();
    }
}
