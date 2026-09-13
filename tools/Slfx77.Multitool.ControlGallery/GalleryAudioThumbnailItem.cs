using Slfx77.Multitool.Core.Localization;
using Slfx77.Multitool.WinUI.Images;

namespace Slfx77.Multitool.ControlGallery;

/// <summary>Exercises intentional audio artwork absence and distinct list metadata with duplicate filenames.</summary>
internal sealed class GalleryAudioThumbnailItem : ThumbnailItem<int>
{
    /// <summary>The retained window catalog, read only to format current display metadata.</summary>
    public required DisplayLanguage Language { get; init; }
    /// <summary>The exact synthetic source revision used to distinguish replaced leaf identities.</summary>
    public required int Generation { get; init; }
    /// <summary>Whether this one fixture occurrence advertises bounded synthetic artwork.</summary>
    public bool HasArtwork { get; init; }
    /// <summary>The compact known duration, including a valid zero duration for the first entry.</summary>
    public override string Caption => $"{Reference / 60}:{Reference % 60:D2}";
    /// <summary>The localized full list summary, independent of the thumbnail caption.</summary>
    public override string ListCaption => Language.Format("Gallery.AudioGroups.RowSummary", Caption, Reference);
    /// <summary>Leaves badges empty; no recovery or artwork is claimed by generated fixture rows.</summary>
    public override string Badge => string.Empty;
    /// <summary>Suppresses requests except for the single repeated occurrence with generated artwork.</summary>
    public override bool CanRequestThumbnail => HasArtwork;
    /// <summary>Exercises independent native export checks in both layouts without creating a preview.</summary>
    public override bool CanCheck => true;
    /// <summary>Uses the native music-note marker instead of an image failure marker.</summary>
    public override string NoArtworkGlyph => "\uE8D6";
    /// <summary>Exposes full localized metadata plus unambiguous synthetic source and occurrence details.</summary>
    public override string Metadata => $"{DisplayName}\n{ListCaption}\nfixture/generation-{Generation}/entry-{Reference:D4}.wav";
}
