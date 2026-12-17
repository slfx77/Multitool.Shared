// SPDX-License-Identifier: 0BSD

using Slfx77.Multitool.Core.Documents;
using Slfx77.Multitool.Core.Worlds;
using Slfx77.Multitool.WinUI.Images;

namespace Slfx77.Multitool.WinUI.Worlds;

/// <summary>Supplies bounded artwork for one exact world-source catalog without changing its navigation.</summary>
/// <remarks>
///     The host owns the provider returned by its factory. Rendering runs on the existing thumbnail worker and must
///     never wait for UI dispatch. The application retains its borrowed world source until host thumbnail retirement
///     succeeds, including when native disposal fails and must be retried. A provider must not own that source.
/// </remarks>
public interface IWorldCatalogThumbnailProvider : IAsyncDisposable
{
    /// <summary>Describes the actual preview framing, rather than implying an actor portrait or a complete overview.</summary>
    DocumentText Description { get; }

    /// <summary>Checks supported entry capabilities without reading source data; called on the UI thread.</summary>
    /// <param name="entry">An exact member of the captured catalog.</param>
    /// <returns>Whether a realized tile may request artwork.</returns>
    bool CanRender(WorldEntry entry);

    /// <summary>Produces one owned image or an explicit refusal, using the captured source and existing cache budget.</summary>
    /// <param name="entry">An exact member of the captured catalog.</param>
    /// <param name="pixels">The positive square extent in device pixels.</param>
    /// <param name="cancellationToken">Cancels recycled, replaced or retired requests.</param>
    /// <returns>Owned pixels and diagnostics, a refusal with its reason, or no artwork.</returns>
    ValueTask<ThumbnailContent?> RenderAsync(WorldEntry entry, int pixels, CancellationToken cancellationToken);
}
