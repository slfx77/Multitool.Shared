using System.Globalization;
using Slfx77.Multitool.Core.Caching;
using Slfx77.Multitool.Core.Localization;
using Xunit;

namespace Slfx77.Multitool.Core.Tests;

/// <summary>Pins the user-set limit grid, its entry bound, the settings text and the apply-after-release rule.</summary>
public sealed class ThumbnailCacheLimitTests
{
    /// <summary>Off, one step, the default and the top map to exact bytes and entry bounds.</summary>
    /// <param name="steps">The slider steps.</param>
    /// <param name="bytes">The expected bytes.</param>
    /// <param name="entries">The expected entry bound.</param>
    [Theory]
    [InlineData(0, 0L, 0)]
    [InlineData(1, 16L * 1024 * 1024, 512)]
    [InlineData(32, 512L * 1024 * 1024, 16384)]
    [InlineData(1024, 16L * 1024 * 1024 * 1024, 524288)]
    public void StepsMapToBinaryBytesAndScaledEntryBound(int steps, long bytes, int entries)
    {
        var limit = ThumbnailCacheLimit.FromSteps(steps);
        Assert.Equal(bytes, limit.Bytes);
        Assert.Equal(entries, limit.EntryBound);
        Assert.Equal(steps == 0, limit.IsOff);
        Assert.Equal(limit, ThumbnailCacheLimit.FromBytes(bytes));
    }

    /// <summary>The default is exactly the bytes and entries earlier builds record, so their strict check still passes.</summary>
    [Fact]
    public void DefaultEqualsTheEarlierRecordedQuota()
    {
        Assert.Equal(ThumbnailDiskCache.DefaultMaximumBytes, ThumbnailCacheLimit.Default.Bytes);
        Assert.Equal(ThumbnailDiskCache.DefaultMaximumEntries, ThumbnailCacheLimit.Default.EntryBound);
        Assert.Equal(1025, ThumbnailCacheLimit.MaximumSteps + 1);
    }

    /// <summary>Values off the grid, above 16 GiB or negative are refused; near misses one step either side are not.</summary>
    [Fact]
    public void OffGridAndOutOfRangeValuesAreRejected()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => ThumbnailCacheLimit.FromBytes(15L * 1024 * 1024));
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            ThumbnailCacheLimit.FromBytes(ThumbnailCacheLimit.MaximumBytes + ThumbnailCacheLimit.StepBytes));
        Assert.Throws<ArgumentOutOfRangeException>(() => ThumbnailCacheLimit.FromBytes(-ThumbnailCacheLimit.StepBytes));
        Assert.Throws<ArgumentOutOfRangeException>(() => ThumbnailCacheLimit.FromSteps(1025));
        Assert.Throws<ArgumentOutOfRangeException>(() => ThumbnailCacheLimit.FromSteps(-1));
        Assert.Equal(1, ThumbnailCacheLimit.FromBytes(ThumbnailCacheLimit.StepBytes).Steps);
        Assert.Equal(1024, ThumbnailCacheLimit.FromBytes(ThumbnailCacheLimit.MaximumBytes).Steps);
    }

    /// <summary>A recorded limit off the grid snaps to the nearest step, and any nonzero record stays on.</summary>
    [Fact]
    public void RecordedOffGridLimitSnapsWithoutTurningOff()
    {
        Assert.Equal(1, ThumbnailCacheLimit.Nearest(1024 + 16 * 180).Steps);
        Assert.Equal(32, ThumbnailCacheLimit.Nearest(512L * 1024 * 1024 + 1).Steps);
        Assert.Equal(33, ThumbnailCacheLimit.Nearest(520L * 1024 * 1024).Steps);
        Assert.True(ThumbnailCacheLimit.Nearest(0).IsOff);
        Assert.Equal(1024, ThumbnailCacheLimit.Nearest(long.MaxValue).Steps);
    }

    /// <summary>The slider's value text reads Off, MB below 1 GB and GB from 1 GB, in the display culture.</summary>
    /// <param name="steps">The slider steps.</param>
    /// <param name="english">The en-US text.</param>
    /// <param name="german">The de-DE text, whose decimal separator is a comma.</param>
    [Theory]
    [InlineData(0, "Off", "Off")]
    [InlineData(1, "16 MB", "16 MB")]
    [InlineData(32, "512 MB", "512 MB")]
    [InlineData(64, "1 GB", "1 GB")]
    [InlineData(96, "1.5 GB", "1,5 GB")]
    [InlineData(1024, "16 GB", "16 GB")]
    public void ValueTextFollowsTheCatalogCulture(int steps, string english, string german)
    {
        Assert.Equal(english, ThumbnailCachePresentation.FormatSteps(steps, Catalog("en-US")));
        Assert.Equal(german, ThumbnailCachePresentation.FormatSteps(steps, Catalog("de-DE")));
    }

    /// <summary>In use shows bytes against the limit with a grouped count; while measuring it says so.</summary>
    [Fact]
    public void UsageTextReportsBytesLimitAndCount()
    {
        var catalog = Catalog("en-US");
        Assert.Equal("Measuring\u2026", ThumbnailCachePresentation.FormatUsage(null, catalog));
        var usage = new ThumbnailCacheUsage("C:\\cache", 512L * 1024 * 1024, 16384, 3_271_648, 13_802, 0,
            ThumbnailCacheState.Ready, null);
        Assert.Equal("In use: 3.12 MB of 512 MB (13,802 thumbnails)",
            ThumbnailCachePresentation.FormatUsage(usage, catalog));
        Assert.Equal("In use: 0 MB (0 thumbnails)",
            ThumbnailCachePresentation.FormatUsage(
                usage with { LimitBytes = 0, PictureBytes = 0, PictureCount = 0, State = ThumbnailCacheState.Off },
                catalog));
    }

    /// <summary>One status at a time: unavailable, a failed action, Off, Full, Nearly full, then a successful action.</summary>
    [Fact]
    public void StatusPrecedenceShowsTheHighestMessage()
    {
        var catalog = Catalog("en-US");
        var ready = new ThumbnailCacheUsage("C:\\cache", 512L * 1024 * 1024, 16384, 0, 0, 0, ThumbnailCacheState.Ready,
            null);
        var applied = new ThumbnailCacheAction(ThumbnailCacheActionKind.LimitApplied);
        var failed = new ThumbnailCacheAction(ThumbnailCacheActionKind.ApplyFailed, "disk full");
        Assert.Null(ThumbnailCachePresentation.FormatStatus(ready, null, catalog));
        Assert.Equal("Limit applied.", ThumbnailCachePresentation.FormatStatus(ready, applied, catalog));
        Assert.Equal("The cache is nearly full. Some new thumbnails are not saved.",
            ThumbnailCachePresentation.FormatStatus(ready with { State = ThumbnailCacheState.NearlyFull }, applied,
                catalog));
        Assert.Equal("The cache is full. New thumbnails are drawn when shown and are not saved.",
            ThumbnailCachePresentation.FormatStatus(ready with { State = ThumbnailCacheState.Full }, applied, catalog));
        Assert.Equal("The cache is off. Thumbnails are drawn when shown and are not saved.",
            ThumbnailCachePresentation.FormatStatus(ready with { State = ThumbnailCacheState.Off }, null, catalog));
        Assert.Equal("The limit could not be applied: disk full",
            ThumbnailCachePresentation.FormatStatus(ready with { State = ThumbnailCacheState.Full }, failed, catalog));
        Assert.Equal("The cache cannot be used. Thumbnails are drawn when shown. locked",
            ThumbnailCachePresentation.FormatStatus(
                ready with { State = ThumbnailCacheState.Unavailable, Error = "locked" }, failed, catalog));
        Assert.Equal("Stored thumbnail artwork cleared.",
            ThumbnailCachePresentation.FormatStatus(ready, new ThumbnailCacheAction(ThumbnailCacheActionKind.Cleared),
                catalog));
    }

    /// <summary>Progress never reports more removed than total.</summary>
    [Fact]
    public void ProgressTextGroupsAndBoundsTheTotal()
    {
        Assert.Equal("Removing thumbnails: 1,204 of 9,800",
            ThumbnailCachePresentation.FormatProgress(new ThumbnailCacheProgress(1204, 9800), Catalog("en-US")));
        Assert.Equal("Removing thumbnails: 12 of 12",
            ThumbnailCachePresentation.FormatProgress(new ThumbnailCacheProgress(12, 3), Catalog("en-US")));
    }

    /// <summary>A drag applies only on release; keys apply after the quiet time or on focus loss, once each.</summary>
    [Fact]
    public void LimitAppliesAfterReleaseQuietTimeOrFocusLossOnce()
    {
        var editor = new ThumbnailCacheLimitEditor(ThumbnailCacheLimit.Default);
        editor.BeginDrag();
        Assert.False(editor.Change(40));
        Assert.False(editor.Change(48));
        Assert.Null(editor.QuietTimeElapsed());
        Assert.Null(editor.FocusLost());
        Assert.Equal(48, editor.EndDrag()!.Value.Steps);
        Assert.Null(editor.EndDrag());

        Assert.True(editor.Change(49));
        Assert.True(editor.Change(50));
        Assert.Equal(50, editor.QuietTimeElapsed()!.Value.Steps);
        Assert.Null(editor.QuietTimeElapsed());
        Assert.False(editor.Change(50));

        Assert.True(editor.Change(0));
        Assert.True(editor.FocusLost()!.Value.IsOff);
        Assert.Null(editor.FocusLost());
        Assert.True(editor.Change(5000));
        Assert.Equal(1024, editor.Value);
    }

    /// <summary>A measurement resets an idle slider but never a value the user is still editing.</summary>
    [Fact]
    public void ResetKeepsAnUncommittedEdit()
    {
        var editor = new ThumbnailCacheLimitEditor(ThumbnailCacheLimit.Default);
        Assert.True(editor.Reset(ThumbnailCacheLimit.FromSteps(64)));
        Assert.Equal(64, editor.Value);
        Assert.True(editor.Change(70));
        Assert.False(editor.Reset(ThumbnailCacheLimit.FromSteps(64)));
        Assert.Equal(70, editor.Value);
        Assert.Equal(70, editor.QuietTimeElapsed()!.Value.Steps);
        Assert.True(editor.Reset(ThumbnailCacheLimit.FromSteps(64)));
        Assert.Equal(64, editor.Value);
    }

    /// <summary>Creates the shared catalog for an explicit display culture, never the process culture.</summary>
    private static IStringCatalog Catalog(string culture)
    {
        return SharedStrings.Create(CultureInfo.GetCultureInfo(culture));
    }
}
