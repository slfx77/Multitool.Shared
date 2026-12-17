// SPDX-License-Identifier: 0BSD

using Slfx77.Multitool.WinUI.Images;

namespace Slfx77.Multitool.ControlGallery;

/// <summary>A generated gallery context-probe row that requests artwork, shows a check and counts check writes.</summary>
internal sealed class GalleryContextProbeTile : ThumbnailTile
{
    /// <summary>The second table column's text, distinct from every display name.</summary>
    public required string Kind { get; init; }

    /// <summary>Counts every export-check write; a context gesture must leave it unchanged.</summary>
    public int CheckWrites { get; private set; }

    /// <summary>Shows the stock export check in the thumbnail template.</summary>
    public override bool CanCheck => true;

    /// <summary>Counts each write before storing the standalone check state.</summary>
    public override bool IsChecked
    {
        get => base.IsChecked;
        set
        {
            CheckWrites++;
            base.IsChecked = value;
        }
    }

    /// <summary>Shows the kind under the thumbnail as well as in the second table column.</summary>
    public override string Caption => Kind;

    /// <summary>Adds no provenance badge.</summary>
    public override string Badge => string.Empty;
}
