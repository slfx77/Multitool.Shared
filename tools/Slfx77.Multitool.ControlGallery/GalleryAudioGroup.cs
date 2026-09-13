using Slfx77.Multitool.Core.Browsing;
using Slfx77.Multitool.Core.Localization;
using Slfx77.Multitool.WinUI.Browsing;

namespace Slfx77.Multitool.ControlGallery;

/// <summary>Adapts synthetic audio occurrences to the production filter and native grouped gallery APIs.</summary>
internal sealed class GalleryAudioGroup : IDisposable
{
    private readonly DisplayLanguage _language;
    private readonly int _generation;
    private readonly int _identityBase;
    private bool _populated;

    /// <summary>Creates one stable group and typed observable projection, optionally empty until first expansion.</summary>
    /// <param name="language">The retained window display catalog.</param>
    /// <param name="generation">The exact synthetic source revision.</param>
    /// <param name="identityBase">The first distinct occurrence number in this group.</param>
    /// <param name="name">The source label, which may duplicate another group's label.</param>
    /// <param name="initialCount">The bounded number of indexed fixture entries.</param>
    /// <param name="expanded">The initial presentation intent.</param>
    /// <param name="populateOnExpand">Whether first expansion creates eight deferred fixture entries.</param>
    /// <param name="artworkOnFinalEntry">Whether the final occurrence advertises generated artwork for retirement checks.</param>
    internal GalleryAudioGroup(DisplayLanguage language, int generation, int identityBase,
        string name, int initialCount, bool expanded, bool populateOnExpand = false, bool artworkOnFinalEntry = false)
    {
        _language = language;
        _generation = generation;
        _identityBase = identityBase;
        PopulateOnExpand = populateOnExpand;
        Filter = new BrowserFilterController<GalleryAudioThumbnailItem>(static item => new[] { item.DisplayName, item.Metadata });
        Group = new ThumbnailGroup(Filter.VisibleItems) { DisplayName = name, IsExpanded = expanded };
        Items = CreateItems(initialCount, artworkOnFinalEntry);
        Filter.ReplaceItems(Items);
        RefreshMetadata();
    }

    /// <summary>The existing portable filtering implementation, with source and selection ownership external.</summary>
    internal BrowserFilterController<GalleryAudioThumbnailItem> Filter { get; }
    /// <summary>The exact native header retained across query, layout and language changes.</summary>
    internal ThumbnailGroup Group { get; }
    /// <summary>The current once-created synthetic leaves, retained across collapse and search changes.</summary>
    internal IReadOnlyList<GalleryAudioThumbnailItem> Items { get; private set; }
    /// <summary>Whether first expansion should add bounded generated entries to this fixture group.</summary>
    internal bool PopulateOnExpand { get; }

    /// <summary>Adds a second native presentation of an existing fixture leaf without copying its identity.</summary>
    /// <param name="item">The neighboring group's last occurrence, shown first at this group boundary.</param>
    internal void PrependRepeatedLeaf(GalleryAudioThumbnailItem item)
    {
        Items = new[] { item }.Concat(Items).ToArray();
        Filter.ReplaceItems(Items);
        RefreshMetadata();
    }

    /// <summary>Populates one synthetic deferred group exactly once without decoding or pretending to recover a file.</summary>
    internal void Populate()
    {
        if (!PopulateOnExpand || _populated) return;
        _populated = true;
        Items = CreateItems(8);
        Filter.ReplaceItems(Items);
        RefreshMetadata();
    }

    /// <summary>Creates deterministic duplicate-name leaves with distinct occurrence identities.</summary>
    /// <param name="count">The bounded number of fixture entries to create.</param>
    /// <param name="artworkOnFinalEntry">Whether only the last generated occurrence has synthetic artwork.</param>
    /// <returns>New occurrence objects owned by this fixture source generation.</returns>
    private GalleryAudioThumbnailItem[] CreateItems(int count, bool artworkOnFinalEntry = false)
    {
        var items = new GalleryAudioThumbnailItem[count];
        for (var index = 0; index < count; index++)
            items[index] = new GalleryAudioThumbnailItem
            {
                Reference = _identityBase + index, Generation = _generation,
                Language = _language, DisplayName = $"voice-{index / 2:D3}.wav",
                IsChecked = index % 2 == 0,
                HasArtwork = artworkOnFinalEntry && index == count - 1
            };
        return items;
    }

    /// <summary>Refreshes existing localized headers and leaf metadata without touching a query or source.</summary>
    internal void RefreshMetadata()
    {
        Group.Summary = _language.Format("Gallery.AudioGroups.GroupSummary", Items.Count);
        Group.Metadata = $"{Group.DisplayName}\n{Group.Summary}\nfixture/generation-{_generation}/container-{_identityBase}.omt";
        foreach (var item in Items) item.RefreshMetadata();
    }

    /// <summary>Releases filter-owned reference snapshots after the native view detaches its observations.</summary>
    public void Dispose() => Filter.Dispose();
}
