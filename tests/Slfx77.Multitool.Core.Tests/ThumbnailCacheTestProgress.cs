using Slfx77.Multitool.Core.Caching;

namespace Slfx77.Multitool.Core.Tests;

/// <summary>Records progress synchronously on the reporting worker and can cancel after a chosen removal.</summary>
/// <param name="cancelAfter">
///     Cancels <paramref name="cancellation" /> once this many removals are reported; zero never
///     cancels.
/// </param>
/// <param name="cancellation">The source to cancel, or null.</param>
internal sealed class ThumbnailCacheTestProgress(long cancelAfter = 0, CancellationTokenSource? cancellation = null)
    : IProgress<ThumbnailCacheProgress>
{
    private readonly List<ThumbnailCacheProgress> _reports = [];

    /// <summary>Every report, in order.</summary>
    public IReadOnlyList<ThumbnailCacheProgress> Reports => _reports;

    /// <summary>Records one report and cancels at the chosen count.</summary>
    public void Report(ThumbnailCacheProgress value)
    {
        _reports.Add(value);
        if (cancelAfter > 0 && value.Removed >= cancelAfter)
        {
            cancellation?.Cancel();
        }
    }
}
