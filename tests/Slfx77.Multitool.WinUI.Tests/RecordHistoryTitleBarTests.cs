// SPDX-License-Identifier: 0BSD

using Xunit;

namespace Slfx77.Multitool.WinUI.Tests;

/// <summary>
///     Pins where the Records page's Back and Forward stand (owner, December 21: "Title bar like BMT"), read as text
///     from the sources embedded into this assembly, because the WinUI library is not loaded here. A window whose
///     shell called ShowRecordHistory has the buttons in its title bar and none in the page's toolbar; the page on
///     screen is the one they operate, and an application's own record page joins the same way. Near misses: a
///     second pair left in the toolbar, both the page and the title bar answering Alt+Left, and a page hidden behind
///     another tab still holding the buttons.
/// </summary>
public sealed class RecordHistoryTitleBarTests
{
    private static string Source(string name)
    {
        var resource = "RecordHistorySource." + name;
        using var stream = typeof(RecordHistoryTitleBarTests).Assembly.GetManifestResourceStream(resource) ??
                           throw new InvalidOperationException("Missing embedded source " + resource);
        using var reader = new StreamReader(stream);
        return reader.ReadToEnd();
    }

    /// <summary>The shell offers the title-bar history and keeps one owner for the pages that come and go.</summary>
    [Fact]
    public void TheShellPutsRecordHistoryInTheTitleBar()
    {
        var shell = Source("ApplicationShell.xaml.cs");
        Assert.Contains("public void ShowRecordHistory()", shell, StringComparison.Ordinal);
        Assert.Contains("AttachRecordHistory(pages);", shell, StringComparison.Ordinal);
        Assert.Contains("internal RecordPageHistory? RecordPages { get; private set; }", shell, StringComparison.Ordinal);
    }

    /// <summary>The buttons show only over a Records page that is on screen and operate the newest one.</summary>
    [Fact]
    public void TheTitleBarOperatesThePageOnScreen()
    {
        var history = Source("RecordPageHistory.cs");
        Assert.Contains("public bool OwnsRecordNavigation => _pages.Count > 0;", history, StringComparison.Ordinal);
        Assert.Contains("private IRecordHistoryOwner? Current => _pages.Count > 0 ? _pages[^1] : null;", history,
            StringComparison.Ordinal);
        var follower = Source("TitleBarRecordHistory.cs");
        Assert.Contains("if (_presentation.IsPresented)", follower, StringComparison.Ordinal);
        Assert.Contains("_titleBar?.Withdraw(_history);", follower, StringComparison.Ordinal);
        Assert.Contains("titleBar?.Present(_history);", follower, StringComparison.Ordinal);
    }

    /// <summary>An application's own record page can stand its buttons in the title bar as Shared's page does.</summary>
    [Fact]
    public void AnApplicationPageJoinsTheSameWay()
    {
        var follower = Source("TitleBarRecordHistory.cs");
        Assert.Contains("public sealed class TitleBarRecordHistory : IDisposable", follower, StringComparison.Ordinal);
        Assert.Contains("public TitleBarRecordHistory(FrameworkElement page, IRecordHistoryOwner history)", follower,
            StringComparison.Ordinal);
        var page = Source("RecordWorkspace.cs");
        Assert.Contains("_titleBar = new TitleBarRecordHistory(this, this);", page, StringComparison.Ordinal);
    }

    /// <summary>With the buttons in the title bar the toolbar has none and the page leaves Alt+Left to them.</summary>
    [Fact]
    public void TheToolbarKeepsNoSecondPair()
    {
        var page = Source("RecordWorkspace.cs");
        Assert.Contains("_toolbar.ShowHistory(!titleBar.InTitleBar);", page, StringComparison.Ordinal);
        Assert.Contains("if (_titleBar is { InTitleBar: true } || args.Key is not (VirtualKey.Left or VirtualKey.Right)", page,
            StringComparison.Ordinal);
        var toolbar = Source("RecordToolbar.cs");
        Assert.Contains("_history.Visibility = visibility;", toolbar, StringComparison.Ordinal);
    }
}
