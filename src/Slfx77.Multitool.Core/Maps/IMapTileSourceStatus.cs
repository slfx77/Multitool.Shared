// SPDX-License-Identifier: 0BSD

namespace Slfx77.Multitool.Core.Maps;

/// <summary>
///     The optional build status of an <see cref="IMapRasterTileSource" />, so a map view can say why a tiled layer is
///     empty.
/// </summary>
/// <remarks>
///     A tile source whose content is built lazily, such as a top-down render of a level assembled on first use, may
///     implement this beside <see cref="IMapRasterTileSource" />. While a visible tiled layer's source is not
///     <see cref="MapTileSourceState.Ready" />, map views start their status line with the layer's label and its state,
///     and with the reason when the build failed. <see cref="StatusChanged" /> may be raised on any thread; views marshal
///     it to their own thread before reading <see cref="State" /> and <see cref="Message" />, so both must be readable
///     from any thread. Raise it with the source instance itself as the sender, the <see cref="EventHandler" />
///     convention: views identify the source, and so the layers it serves, by the sender, and ignore an event whose
///     sender is not one of their current document's sources. Views also redraw on the event, so a source whose
///     generation changes when its build completes should raise it after the new generation is visible. A view that has
///     retired its document ignores later events.
/// </remarks>
public interface IMapTileSourceStatus
{
    /// <summary>Gets the current state of the content behind the tiles.</summary>
    MapTileSourceState State { get; }

    /// <summary>
    ///     Gets the reason when <see cref="State" /> is <see cref="MapTileSourceState.Failed" />; otherwise optional
    ///     detail.
    /// </summary>
    string? Message { get; }

    /// <summary>
    ///     Raised on any thread, with this source as the sender, after <see cref="State" /> or <see cref="Message" />
    ///     changes.
    /// </summary>
    event EventHandler? StatusChanged;
}
