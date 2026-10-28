namespace Slfx77.Multitool.Core.Caching;

/// <summary>Why a thumbnail was or was not saved; drawing the thumbnail never depends on it.</summary>
public enum ThumbnailStoreOutcome
{
    /// <summary>The thumbnail was saved.</summary>
    Stored,

    /// <summary>A valid thumbnail for the same complete key was already saved and kept.</summary>
    AlreadyStored,

    /// <summary>The cache is at its limit; nothing was evicted and this thumbnail was not saved.</summary>
    Full,

    /// <summary>The thumbnail can never fit the cache at its current limit.</summary>
    TooLarge,

    /// <summary>The cache is turned off.</summary>
    Off,

    /// <summary>Storage failed; <see cref="ThumbnailDiskCache.LastError" /> holds the reason.</summary>
    Unavailable
}
