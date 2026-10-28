// SPDX-License-Identifier: 0BSD

using Slfx77.Multitool.Core.Documents;
using Slfx77.Multitool.Core.Localization;
using Slfx77.Multitool.Core.Worlds;
using Slfx77.Multitool.WinUI.Images;

namespace Slfx77.Multitool.WinUI.Worlds;

/// <summary>Retains a catalog occurrence and its full metadata independently of native container recycling.</summary>
internal sealed class WorldCatalogThumbnailItem : ThumbnailItem<WorldEntry>
{
    private IStringCatalog _strings = SharedStrings.Create();

    /// <summary>The adapter's actual framing description.</summary>
    internal required DocumentText Description { get; init; }

    /// <summary>The catalog's untruncated group path.</summary>
    internal required IReadOnlyList<WorldCatalogGroup> Groups { get; init; }

    /// <summary>Whether the captured provider supports this exact entry.</summary>
    internal bool SupportsArtwork { get; init; }

    /// <inheritdoc />
    public override bool CanRequestThumbnail => SupportsArtwork;

    /// <inheritdoc />
    public override string Caption => Reference.Detail ?? string.Empty;

    /// <inheritdoc />
    public override string Badge => SupportsArtwork ? Description.Resolve(_strings) : string.Empty;

    /// <inheritdoc />
    public override string Metadata => string.Join(Environment.NewLine,
        new[] { WorldCatalogFilter.FormatEntryLabel(Reference, _strings),
            string.Join(" / ", Groups.Select(group => WorldCatalogFilter.FormatGroupLabel(group, _strings))),
            Reference.Id, Badge }
            .Where(static part => part.Length > 0));

    /// <summary>Updates captions and assistive text without replacing the entry, pixels or selection.</summary>
    /// <param name="strings">The window's current display catalog.</param>
    internal void SetStrings(IStringCatalog strings)
    {
        _strings = strings;
        RefreshMetadata(strings);
    }
}
