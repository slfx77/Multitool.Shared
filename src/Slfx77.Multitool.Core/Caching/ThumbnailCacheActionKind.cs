namespace Slfx77.Multitool.Core.Caching;

/// <summary>The settings page's last storage action, as its status line reports it.</summary>
public enum ThumbnailCacheActionKind
{
    /// <summary>A new limit was recorded and applied.</summary>
    LimitApplied,

    /// <summary>The limit could not be applied.</summary>
    ApplyFailed,

    /// <summary>Saved thumbnails were cleared.</summary>
    Cleared,

    /// <summary>Saved thumbnails could not be cleared.</summary>
    ClearFailed,

    /// <summary>The cache folder could not be opened in the file manager.</summary>
    OpenFailed
}
