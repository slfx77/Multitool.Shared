// SPDX-License-Identifier: 0BSD

using Slfx77.Multitool.WinUI.Rendering;
using Xunit;

namespace Slfx77.Multitool.WinUI.Tests;

/// <summary>
///     Pins which sections of a scene render pane show for the content its host supplied: a section shows only while
///     it has something under its heading, and a reason capture is unavailable takes the place of the capture content.
/// </summary>
/// <remarks>
///     The rule is the one <c>SceneRenderPane</c> applies; it is tested here without XAML or a window. Each case names
///     the near miss it rules out.
/// </remarks>
public sealed class SceneRenderPaneSectionsTests
{
    private const string Reason = "This viewer cannot save its picture.";

    /// <summary>A reason replaces the Save image command and leaves the other sections alone.</summary>
    /// <remarks>
    ///     Near misses: the command left beside the reason (a button that cannot work), and the whole pane hidden
    ///     (the camera commands and the output settings still apply).
    /// </remarks>
    [Fact]
    public void CaptureHiddenWhenUnavailable()
    {
        var sections = SceneRenderPaneSections.For(true, true, true, Reason);
        Assert.Equal(new SceneRenderPaneSections(true, false, true, true, true), sections);
        Assert.False(sections.IsEmpty);
    }

    /// <summary>The reason shows under the Capture heading also when the host supplied no capture content.</summary>
    /// <remarks>Near miss: a section decided by its content alone would hide the reason with the missing command.</remarks>
    [Fact]
    public void ReasonShowsWithoutCaptureContent()
    {
        var sections = SceneRenderPaneSections.For(false, false, false, Reason);
        Assert.Equal(new SceneRenderPaneSections(true, false, true, false, false), sections);
        Assert.False(sections.IsEmpty);
    }

    /// <summary>A null, empty or blank reason is no reason: the capture content shows.</summary>
    /// <param name="reason">The reason the host assigned.</param>
    /// <remarks>Near miss: a null check alone would hide the command behind an empty line of text.</remarks>
    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData(" \t")]
    public void BlankReasonIsNoReason(string? reason)
    {
        var sections = SceneRenderPaneSections.For(true, false, false, reason);
        Assert.Equal(new SceneRenderPaneSections(true, true, false, false, false), sections);
    }

    /// <summary>A section without content is collapsed with its heading, each one by itself.</summary>
    /// <param name="hasCapture">Whether the host supplied capture content.</param>
    /// <param name="hasCamera">Whether the host supplied camera content.</param>
    /// <param name="hasOutput">Whether the host supplied output content.</param>
    /// <param name="empty">Whether nothing shows at all.</param>
    /// <remarks>
    ///     Near misses: headings left over empty sections, and one section's content deciding another's (the Camera
    ///     section shown because Capture has content).
    /// </remarks>
    [Theory]
    [InlineData(false, false, false, true)]
    [InlineData(true, false, false, false)]
    [InlineData(false, true, false, false)]
    [InlineData(false, false, true, false)]
    [InlineData(true, false, true, false)]
    [InlineData(true, true, true, false)]
    public void EmptySectionsCollapse(bool hasCapture, bool hasCamera, bool hasOutput, bool empty)
    {
        var sections = SceneRenderPaneSections.For(hasCapture, hasCamera, hasOutput, null);
        Assert.Equal(hasCapture, sections.Capture);
        Assert.Equal(hasCapture, sections.CaptureContent);
        Assert.False(sections.Unavailable);
        Assert.Equal(hasCamera, sections.Camera);
        Assert.Equal(hasOutput, sections.Output);
        Assert.Equal(empty, sections.IsEmpty);
    }
}
