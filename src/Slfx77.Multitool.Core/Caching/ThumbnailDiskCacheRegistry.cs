namespace Slfx77.Multitool.Core.Caching;

/// <summary>Shares one opened thumbnail cache per folder in this process.</summary>
/// <remarks>
///     Applications that create one owner per window (or per browser) then use a single catalog per folder, so their
///     windows do not count each other's writes as foreign mutations that force a rescan. Entries are weak: the cache
///     lives as long as some owner holds it. Opening runs outside the lock; a racing open keeps the first published
///     instance.
/// </remarks>
internal static class ThumbnailDiskCacheRegistry
{
    private static readonly object Gate = new();

    private static readonly Dictionary<string, WeakReference<ThumbnailDiskCache>> Instances =
        new(OperatingSystem.IsWindows() || OperatingSystem.IsMacOS()
            ? StringComparer.OrdinalIgnoreCase
            : StringComparer.Ordinal);

    /// <summary>Returns this process's opened cache for a folder, opening it at its recorded limit when needed.</summary>
    /// <param name="directory">The cache folder.</param>
    /// <param name="cancellationToken">Cancels opening.</param>
    /// <returns>The shared instance, or null when the folder records Off and no instance is open.</returns>
    /// <exception cref="IOException">Storage is unavailable or linked.</exception>
    /// <exception cref="InvalidDataException">The record is corrupt or unusable.</exception>
    /// <exception cref="OperationCanceledException">Opening was canceled.</exception>
    public static ThumbnailDiskCache? Open(string directory, CancellationToken cancellationToken)
    {
        var path = Path.GetFullPath(directory);
        lock (Gate)
        {
            if (Instances.TryGetValue(path, out var weak) && weak.TryGetTarget(out var existing))
            {
                return existing;
            }
        }

        var opened = ThumbnailDiskCache.Open(path, cancellationToken);
        if (opened is null)
        {
            return null;
        }

        lock (Gate)
        {
            if (Instances.TryGetValue(path, out var weak) && weak.TryGetTarget(out var existing))
            {
                return existing;
            }

            foreach (var dead in Instances.Where(pair => !pair.Value.TryGetTarget(out _)).Select(pair => pair.Key)
                         .ToArray())
            {
                Instances.Remove(dead);
            }

            Instances[path] = new WeakReference<ThumbnailDiskCache>(opened);
            return opened;
        }
    }
}
