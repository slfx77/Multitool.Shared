namespace Slfx77.Multitool.Core.Caching;

/// <summary>The state of one application's thumbnail cache as the settings page reports it.</summary>
public enum ThumbnailCacheState
{
    /// <summary>The cache saves new thumbnails.</summary>
    Ready,

    /// <summary>Some parts are full: some new thumbnails are drawn when shown and not saved.</summary>
    NearlyFull,

    /// <summary>Every part is full: new thumbnails are drawn when shown and not saved. Nothing is evicted.</summary>
    Full,

    /// <summary>The cache is turned off: nothing is read or written.</summary>
    Off,

    /// <summary>The cache cannot be used; thumbnails are drawn when shown.</summary>
    Unavailable
}
