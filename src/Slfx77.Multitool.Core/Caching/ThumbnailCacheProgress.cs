namespace Slfx77.Multitool.Core.Caching;

/// <summary>Progress of a clear or a lowered limit, reported after each removed thumbnail.</summary>
/// <param name="Removed">Thumbnails removed so far.</param>
/// <param name="Total">The estimated number to remove; never less than <paramref name="Removed" />.</param>
public readonly record struct ThumbnailCacheProgress(long Removed, long Total);
