namespace Slfx77.Multitool.Core.Caching;

/// <summary>Retains bounded metadata for one committed disk entry, never decoded values.</summary>
/// <param name="Length">The committed file length in bytes.</param>
/// <param name="LastUse">The persisted use time, in UTC ticks of the file's last write time.</param>
/// <remarks>The entry's digest is its catalog key; no filename string is retained per entry.</remarks>
internal readonly record struct DiskCacheEntry(long Length, long LastUse);
