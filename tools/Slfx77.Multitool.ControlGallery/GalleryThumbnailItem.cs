using Slfx77.Multitool.WinUI.Images;

namespace Slfx77.Multitool.ControlGallery;

/// <summary>Identifies generated source pixels independently of deliberately repeated display names.</summary>
internal sealed class GalleryThumbnailItem : ThumbnailItem<int>
{
    /// <summary>Reports the generated image dimensions.</summary>
    public override string Caption => "96×64";
    /// <summary>Leaves provenance badges empty for this generated source.</summary>
    public override string Badge => string.Empty;
    /// <summary>Exposes duplicate-name disambiguation without decoding or relying on a display label as identity.</summary>
    public override string Metadata => $"{DisplayName}\nfixture/duplicate-names/item-{Reference:D4}.rgba\n{Caption}\nreference={Reference}";
}
