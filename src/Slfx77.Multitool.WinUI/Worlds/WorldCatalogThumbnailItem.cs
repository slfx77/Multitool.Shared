// SPDX-License-Identifier: 0BSD

using Slfx77.Multitool.Core.Localization;
using Slfx77.Multitool.Core.Worlds;
using Slfx77.Multitool.WinUI.Images;

namespace Slfx77.Multitool.WinUI.Worlds;

/// <summary>Retains a catalog occurrence and its full metadata independently of native container recycling.</summary>
internal sealed class WorldCatalogThumbnailItem : ThumbnailItem<WorldEntry>
{
    private IStringCatalog _strings = SharedStrings.Create();

    /// <summary>Whether the captured provider supports this exact entry.</summary>
    internal bool SupportsArtwork { get; init; }

    /// <inheritdoc />
    /// <summary>Gets the provider's captured artwork support for this exact catalog entry.</summary>
    public override bool CanRequestThumbnail => SupportsArtwork;

    /// <inheritdoc />
    /// <summary>Gets the optional content count in the current display culture.</summary>
    public override string Caption => Reference.ContentCount?.ToString("N0", _strings.Culture) ?? string.Empty;

    /// <inheritdoc />
    /// <summary>Catalog tiles do not display a provenance badge.</summary>
    public override string Badge => string.Empty;

    /// <inheritdoc />
    /// <summary>Uses the concise caption for help text; the base tile still appends current failure diagnostics.</summary>
    public override string Metadata => WorldCatalogFilter.FormatEntryCaption(Reference, _strings);

    /// <summary>Updates captions and assistive text without replacing the entry, pixels or selection.</summary>
    /// <param name="strings">The window's current display catalog.</param>
    internal void SetStrings(IStringCatalog strings)
    {
        _strings = strings;
        RefreshMetadata(strings);
    }
}
