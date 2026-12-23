// SPDX-License-Identifier: 0BSD

using Xunit;

namespace Slfx77.Multitool.WinUI.Tests;

/// <summary>
///     Pins the bar over a file page's list, read as text from the sources embedded into this assembly (the controls
///     need a XAML host to run). The list is the first of three panels, about 220 pixels wide, so its bar holds the
///     labeled Details and Thumbnails buttons and the Filters funnel, as the page was designed. The thumbnail size
///     control is 96 pixels wide and pushed Thumbnails out of view and Filters onto a second line; the file page
///     leaves it out, and the buttons alone still switch the view.
/// </summary>
public sealed class FileWorkspaceBarTests
{
    private static string Source(string name)
    {
        var resource = "FileWorkspaceSource." + name;
        using var stream = typeof(FileWorkspaceBarTests).Assembly.GetManifestResourceStream(resource) ??
                           throw new InvalidOperationException("Missing embedded source " + resource);
        using var reader = new StreamReader(stream);
        return reader.ReadToEnd();
    }

    /// <summary>The file page asks for labeled views without the size control, then the funnel.</summary>
    [Fact]
    public void TheFilePageBarHasNoSizeControl()
    {
        var page = Source("FileWorkspace.cs");
        var labeled = page.IndexOf("Toolbar.UseLabeledViews();", StringComparison.Ordinal);
        var hidden = page.IndexOf("Toolbar.HideThumbnailSize();", StringComparison.Ordinal);
        var funnel = page.IndexOf("Toolbar.UseFilterIcon();", StringComparison.Ordinal);
        Assert.True(labeled >= 0 && hidden > labeled && funnel > hidden);
    }

    /// <summary>Leaving the size control out only hides it; the view buttons keep their own handlers.</summary>
    [Fact]
    public void HidingTheSizeControlLeavesTheViewButtonsWorking()
    {
        var selector = Source("BrowserViewSelector.cs");
        Assert.Contains("internal void HideSize() => _size.Visibility = Visibility.Collapsed;", selector, StringComparison.Ordinal);
        Assert.Contains("_list.Click += OnListClick;", selector, StringComparison.Ordinal);
        Assert.Contains("_thumbnails.Click += OnThumbnailsClick;", selector, StringComparison.Ordinal);
    }
}
