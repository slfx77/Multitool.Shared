// SPDX-License-Identifier: 0BSD

using System.Text;

namespace Slfx77.Multitool.WinUI.Maps;

/// <summary>Composes the status-line prefix that says why a visible tiled layer is empty or incomplete.</summary>
/// <remarks>
///     Each visible tiled layer whose source reports a build status other than ready contributes one part, in document
///     order: "label: building", or "label: failed: reason" with the source's reason. Hidden layers and ready layers
///     contribute nothing. The parts are joined, and placed ahead of the rest of the status line, by the separator the
///     map's status line already uses between hover text and coordinates. The format strings arrive resolved (the map
///     passes <c>Map.TileLayerBuilding</c> and <c>Map.TileLayerFailed</c> from its catalog), so this file takes plain
///     values only and names no Win2D, XAML or map type; the portable WinUI tests link it.
/// </remarks>
internal static class MapTileStatusText
{
    /// <summary>The separator between parts of the map's status line.</summary>
    internal const string Separator = "  ·  ";

    /// <summary>A tiled layer's build status, as its source reports it.</summary>
    internal enum LayerStatus
    {
        /// <summary>The content exists; nothing is shown.</summary>
        Ready,

        /// <summary>The content is being built.</summary>
        Building,

        /// <summary>The content could not be built.</summary>
        Failed
    }

    /// <summary>Composes the prefix from the tiled layers that report a status.</summary>
    /// <param name="layers">The tiled layers that report a status, in document order.</param>
    /// <param name="buildingFormat">The composite format for a building layer; {0} is the label.</param>
    /// <param name="failedFormat">The composite format for a failed layer; {0} is the label, {1} the reason.</param>
    /// <param name="provider">The display culture.</param>
    /// <returns>The prefix, or null when no visible layer is building or failed.</returns>
    /// <exception cref="FormatException">A format string is invalid.</exception>
    internal static string? Prefix(IReadOnlyList<Layer> layers, string buildingFormat, string failedFormat,
        IFormatProvider provider)
    {
        ArgumentNullException.ThrowIfNull(layers);
        ArgumentNullException.ThrowIfNull(buildingFormat);
        ArgumentNullException.ThrowIfNull(failedFormat);
        ArgumentNullException.ThrowIfNull(provider);
        StringBuilder? prefix = null;
        foreach (var layer in layers)
        {
            if (!layer.Visible || layer.Status == LayerStatus.Ready)
            {
                continue;
            }

            if (prefix is null)
            {
                prefix = new StringBuilder();
            }
            else
            {
                prefix.Append(Separator);
            }

            prefix.Append(layer.Status == LayerStatus.Building
                ? string.Format(provider, buildingFormat, layer.Label)
                : string.Format(provider, failedFormat, layer.Label, layer.Message ?? string.Empty).TrimEnd());
        }

        return prefix?.ToString();
    }

    /// <summary>Places a prefix ahead of the rest of the status line.</summary>
    /// <param name="prefix">The prefix, or null for none.</param>
    /// <param name="text">The rest of the status line, possibly empty.</param>
    /// <returns>The status line.</returns>
    internal static string Compose(string? prefix, string text)
    {
        ArgumentNullException.ThrowIfNull(text);
        if (prefix is null)
        {
            return text;
        }

        return text.Length == 0 ? prefix : prefix + Separator + text;
    }

    /// <summary>One tiled layer that reports a build status.</summary>
    /// <param name="Label">The layer's display label.</param>
    /// <param name="Visible">Whether the layer is drawn: visible and not superseded.</param>
    /// <param name="Status">Its source's status.</param>
    /// <param name="Message">Its source's reason, shown for a failed layer.</param>
    internal readonly record struct Layer(string Label, bool Visible, LayerStatus Status, string? Message);
}
