namespace Slfx77.Multitool.Core.Caching;

/// <summary>The result of the settings page's last storage action.</summary>
/// <param name="Kind">What happened.</param>
/// <param name="Error">The failure reason, for a failed action.</param>
public sealed record ThumbnailCacheAction(ThumbnailCacheActionKind Kind, string? Error = null)
{
    /// <summary>Whether the action failed.</summary>
    public bool Failed => Kind is ThumbnailCacheActionKind.ApplyFailed or ThumbnailCacheActionKind.ClearFailed
        or ThumbnailCacheActionKind.OpenFailed;
}
