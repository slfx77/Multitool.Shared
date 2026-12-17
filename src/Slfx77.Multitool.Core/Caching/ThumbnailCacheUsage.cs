namespace Slfx77.Multitool.Core.Caching;

/// <summary>One measurement of an application's saved thumbnails, for the settings page.</summary>
/// <param name="StoragePath">The cache folder, or null when no per-user folder is available.</param>
/// <param name="LimitBytes">
///     The recorded limit in bytes as recorded (an explicit caller may record one off the 16 MiB
///     grid); zero when Off.
/// </param>
/// <param name="EntryBound">The recorded entry bound; zero when Off.</param>
/// <param name="PictureBytes">The logical bytes of the saved thumbnail files (disk allocation can be slightly more).</param>
/// <param name="PictureCount">The number of saved thumbnails.</param>
/// <param name="FullParts">How many of the sixteen parts cannot take another thumbnail of their largest saved size.</param>
/// <param name="State">The state to report.</param>
/// <param name="Error">The reason the cache cannot be used, when <paramref name="State" /> is Unavailable.</param>
/// <remarks>
///     Only the thumbnail folder is counted. Application companion stores registered with
///     <see cref="ApplicationThumbnailCache.AddCompanion" /> are cleared and turned off with it but not counted, so the
///     value never exceeds the limit and matches the folder the page opens. While Off, the counts are whatever files an
///     interrupted removal left; nothing serves them.
/// </remarks>
public sealed record ThumbnailCacheUsage(
    string? StoragePath,
    long LimitBytes,
    int EntryBound,
    long PictureBytes,
    long PictureCount,
    int FullParts,
    ThumbnailCacheState State,
    string? Error);
