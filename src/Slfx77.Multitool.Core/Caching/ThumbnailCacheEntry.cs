namespace Slfx77.Multitool.Core.Caching;

/// <summary>Retains bounded metadata for one committed disk entry, never decoded pixels.</summary>
internal sealed record ThumbnailCacheEntry(string Name, long Length, long LastUse);
