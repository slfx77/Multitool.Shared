using Slfx77.Multitool.Core.Localization;

namespace Slfx77.Multitool.Core.Caching;

/// <summary>Formats the thumbnail cache settings text through a window's catalog and display culture.</summary>
/// <remarks>
///     Sizes are binary and labeled MB and GB, as File Explorer labels them: 16 MB is 16,777,216 bytes. Numbers use
///     <see cref="IStringCatalog.Culture" />, never the process culture, so "1.5 GB" follows the display language's
///     decimal separator. The unit words are catalog keys, so a translation can use its own symbols.
/// </remarks>
public static class ThumbnailCachePresentation
{
    private const double Mebibyte = 1024d * 1024;
    private const double Gibibyte = Mebibyte * 1024;

    /// <summary>Formats a size: MB below 1 GB, GB from 1 GB, with at most two decimals.</summary>
    /// <param name="bytes">The size in bytes; negative values are shown as zero.</param>
    /// <param name="catalog">The window's catalog.</param>
    /// <returns>For example "512 MB", "1.5 GB" or "0.06 MB".</returns>
    public static string FormatSize(long bytes, IStringCatalog catalog)
    {
        ArgumentNullException.ThrowIfNull(catalog);
        var value = Math.Max(0, bytes);
        var gigabytes = value >= Gibibyte;
        var number = (gigabytes ? value / Gibibyte : value / Mebibyte).ToString("0.##", catalog.Culture);
        return catalog.Format(gigabytes ? "Settings.ThumbnailCache.Gigabytes" : "Settings.ThumbnailCache.Megabytes",
            number);
    }

    /// <summary>Formats a limit: "Off" for zero, otherwise its size.</summary>
    /// <param name="bytes">The limit in bytes.</param>
    /// <param name="catalog">The window's catalog.</param>
    /// <returns>The slider's value text and thumb tooltip.</returns>
    public static string FormatLimit(long bytes, IStringCatalog catalog)
    {
        ArgumentNullException.ThrowIfNull(catalog);
        return bytes <= 0 ? catalog.GetString("Settings.ThumbnailCache.Off") : FormatSize(bytes, catalog);
    }

    /// <summary>Formats a slider position.</summary>
    /// <param name="steps">The number of 16 MB steps.</param>
    /// <param name="catalog">The window's catalog.</param>
    /// <returns>The value text.</returns>
    public static string FormatSteps(int steps, IStringCatalog catalog)
    {
        return FormatLimit(Math.Clamp(steps, 0, ThumbnailCacheLimit.MaximumSteps) * ThumbnailCacheLimit.StepBytes,
            catalog);
    }

    /// <summary>Formats the "In use" line.</summary>
    /// <param name="usage">The latest measurement, or null while measuring.</param>
    /// <param name="catalog">The window's catalog.</param>
    /// <returns>"Measuring…", or the bytes and count against the limit.</returns>
    public static string FormatUsage(ThumbnailCacheUsage? usage, IStringCatalog catalog)
    {
        ArgumentNullException.ThrowIfNull(catalog);
        if (usage is null)
        {
            return catalog.GetString("Settings.ThumbnailCache.Measuring");
        }

        var count = usage.PictureCount.ToString("N0", catalog.Culture);
        return usage.State == ThumbnailCacheState.Off
            ? catalog.Format("Settings.ThumbnailCache.InUseOff", FormatSize(usage.PictureBytes, catalog), count)
            : catalog.Format("Settings.ThumbnailCache.InUse", FormatSize(usage.PictureBytes, catalog),
                FormatLimit(usage.LimitBytes, catalog), count);
    }

    /// <summary>Formats removal progress.</summary>
    /// <param name="progress">The latest progress.</param>
    /// <param name="catalog">The window's catalog.</param>
    /// <returns>"Removing thumbnails: 1,204 of 9,800".</returns>
    public static string FormatProgress(ThumbnailCacheProgress progress, IStringCatalog catalog)
    {
        ArgumentNullException.ThrowIfNull(catalog);
        return catalog.Format("Settings.ThumbnailCache.Removing", progress.Removed.ToString("N0", catalog.Culture),
            Math.Max(progress.Total, progress.Removed).ToString("N0", catalog.Culture));
    }

    /// <summary>Chooses the one status message to show, highest first.</summary>
    /// <param name="usage">The latest measurement, or null while measuring.</param>
    /// <param name="action">The last storage action, or null.</param>
    /// <param name="catalog">The window's catalog.</param>
    /// <returns>The message, or null when there is nothing to say.</returns>
    /// <remarks>
    ///     Order: cache unavailable (with its reason), a failed last action, Off, Full, Nearly full, then a successful
    ///     last action (Limit applied, Cleared). A failure is never hidden behind a state that is already shown.
    /// </remarks>
    public static string? FormatStatus(ThumbnailCacheUsage? usage, ThumbnailCacheAction? action,
        IStringCatalog catalog)
    {
        ArgumentNullException.ThrowIfNull(catalog);
        if (usage?.State == ThumbnailCacheState.Unavailable)
        {
            return catalog.Format("Settings.ThumbnailCache.StatusUnavailable", usage.Error ?? string.Empty);
        }

        if (action is { Failed: true })
        {
            return catalog.Format(action.Kind switch
            {
                ThumbnailCacheActionKind.ApplyFailed => "Settings.ThumbnailCache.ApplyFailed",
                ThumbnailCacheActionKind.ClearFailed => "Settings.ThumbnailCache.ClearFailedWithReason",
                _ => "Settings.ThumbnailCache.OpenFailed"
            }, action.Error ?? string.Empty);
        }

        switch (usage?.State)
        {
            case ThumbnailCacheState.Off: return catalog.GetString("Settings.ThumbnailCache.StatusOff");
            case ThumbnailCacheState.Full: return catalog.GetString("Settings.ThumbnailCache.StatusFull");
            case ThumbnailCacheState.NearlyFull: return catalog.GetString("Settings.ThumbnailCache.StatusNearlyFull");
        }

        return action?.Kind switch
        {
            ThumbnailCacheActionKind.LimitApplied => catalog.GetString("Settings.ThumbnailCache.Applied"),
            ThumbnailCacheActionKind.Cleared => catalog.GetString("ThumbnailCache.Cleared"),
            _ => null
        };
    }

    /// <summary>The slider step for a recorded limit, snapping one written off the 16 MB grid to the nearest step.</summary>
    /// <param name="usage">The latest measurement.</param>
    /// <returns>The step count.</returns>
    public static int StepsFor(ThumbnailCacheUsage usage)
    {
        ArgumentNullException.ThrowIfNull(usage);
        return usage.State == ThumbnailCacheState.Off ? 0 : ThumbnailCacheLimit.Nearest(usage.LimitBytes).Steps;
    }
}
