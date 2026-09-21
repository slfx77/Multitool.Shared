namespace Slfx77.Multitool.Core.Caching;

/// <summary>Retains bounded metadata for one committed disk entry, never decoded values.</summary>
internal sealed record DiskCacheEntry(string Name, long Length, long LastUse);
