using Slfx77.Multitool.Core.Assets;

namespace Slfx77.Multitool.Core.Layouts;

/// <summary>Supplies one kind of layout from the application's current records or catalog.</summary>
public interface ILayoutProvider
{
    /// <summary>The invariant identifier also carried by this provider's entries.</summary>
    string Kind { get; }

    /// <summary>The available entries, obtained without reading their page data.</summary>
    IReadOnlyList<LayoutEntry> Entries { get; }

    /// <summary>Reads an entry on a worker while the caller holds a lease on its asset source.</summary>
    /// <remarks>The returned document owns its page data and can draw pages after the lease is released.</remarks>
    ILayoutDocument Open(LayoutEntry entry, IAssetSource source, CancellationToken cancellationToken);
}
