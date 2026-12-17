namespace Slfx77.Multitool.Core.Caching;

/// <summary>The storage engine's result for one store request.</summary>
internal enum DiskCacheStoreResult
{
    /// <summary>A new entry was published.</summary>
    Stored,

    /// <summary>A valid entry for the same complete key already existed and was kept.</summary>
    AlreadyStored,

    /// <summary>The entry's shard is at its byte or entry bound and the format refuses instead of evicting.</summary>
    Full,

    /// <summary>The entry can never fit one shard, or its length is outside the codec's bounds.</summary>
    TooLarge,

    /// <summary>The recorded configuration says the cache is turned off.</summary>
    Off,

    /// <summary>Storage failed; <c>LastError</c> holds the reason.</summary>
    Unavailable
}
