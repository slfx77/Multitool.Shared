namespace Slfx77.Multitool.Core.Caching;

/// <summary>An application-owned store cleared and turned off together with its thumbnail cache.</summary>
/// <remarks>
///     For example, records an application writes only after the matching pixels were saved. The thumbnail cache never
///     reads, counts or limits a companion; it calls <see cref="Clear" /> on a worker when the user clears the cache or
///     turns it off.
/// </remarks>
public interface IThumbnailCacheCompanion
{
    /// <summary>Removes the companion's saved records.</summary>
    /// <param name="cancellationToken">Cancels between files.</param>
    /// <returns>Whether every record was removed.</returns>
    /// <exception cref="OperationCanceledException">Clearing was canceled.</exception>
    bool Clear(CancellationToken cancellationToken);
}
