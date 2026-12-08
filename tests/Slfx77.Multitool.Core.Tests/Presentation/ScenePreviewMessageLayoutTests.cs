// SPDX-License-Identifier: 0BSD

using Slfx77.Multitool.Core.Presentation;
using Xunit;

namespace Slfx77.Multitool.Core.Tests.Presentation;

/// <summary>
///     Pins where a scene preview's message lies (never over a picture), how tall it may grow below one, and the
///     automation identifiers a GUI check finds it by.
/// </summary>
/// <remarks>The values are worked by hand from the rule: 40% of the preview's height below a picture.</remarks>
public sealed class ScenePreviewMessageLayoutTests
{
    /// <summary>
    ///     With nothing presented the message takes the picture's place; with a picture or the map it lies below; with no
    ///     message nothing is shown.
    /// </summary>
    /// <param name="hasMessage">Whether a message is set.</param>
    /// <param name="pictureShown">Whether a mounted view or the map is shown.</param>
    /// <param name="expected">Where the message lies.</param>
    /// <remarks>Near miss: a message centred in the viewport while a picture shows is a note over the preview.</remarks>
    [Theory]
    [InlineData(true, false, ScenePreviewMessagePlacement.InPlaceOfPicture)]
    [InlineData(true, true, ScenePreviewMessagePlacement.BelowPicture)]
    [InlineData(false, false, ScenePreviewMessagePlacement.Hidden)]
    [InlineData(false, true, ScenePreviewMessagePlacement.Hidden)]
    public void MessageLiesInThePicturesPlaceOnlyWhileNothingIsPresented(bool hasMessage, bool pictureShown,
        ScenePreviewMessagePlacement expected)
    {
        Assert.Equal(expected, ScenePreviewMessageLayout.Place(hasMessage, pictureShown));
    }

    /// <summary>Below a picture the message takes at most 40% of the preview's height; before layout, no limit.</summary>
    /// <param name="previewHeight">The preview's laid-out height.</param>
    /// <param name="expected">The message's height limit.</param>
    [Theory]
    [InlineData(600, 240)]
    [InlineData(250, 100)]
    [InlineData(0, double.PositiveInfinity)]
    [InlineData(-5, double.PositiveInfinity)]
    [InlineData(double.NaN, double.PositiveInfinity)]
    [InlineData(double.PositiveInfinity, double.PositiveInfinity)]
    public void MessageBelowAPictureTakesAtMostItsShare(double previewHeight, double expected)
    {
        Assert.Equal(expected, ScenePreviewMessageLayout.BelowPictureHeightLimit(previewHeight), 9);
    }

    /// <summary>The automation identifiers stay the prefix, then Message, then the part.</summary>
    [Fact]
    public void AutomationIdentifiersAreStable()
    {
        Assert.Equal("Models.NativePreview.Message", ScenePreviewMessageLayout.AutomationId("Models.NativePreview"));
        Assert.Equal("Scene.Native.Message.Summary",
            ScenePreviewMessageLayout.AutomationId("Scene.Native", ScenePreviewMessageLayout.SummaryPart));
        Assert.Equal("Scene.Native.Message.Reason",
            ScenePreviewMessageLayout.AutomationId("Scene.Native", ScenePreviewMessageLayout.ReasonPart));
        Assert.Equal("Scene.Native.Message.NotDrawn",
            ScenePreviewMessageLayout.AutomationId("Scene.Native", ScenePreviewMessageLayout.NotDrawnPart));
        Assert.Equal("Scene.Native.Message.Loading",
            ScenePreviewMessageLayout.AutomationId("Scene.Native", ScenePreviewMessageLayout.LoadingPart));
        Assert.ThrowsAny<ArgumentException>(() => ScenePreviewMessageLayout.AutomationId(" "));
        Assert.ThrowsAny<ArgumentException>(() => ScenePreviewMessageLayout.AutomationId("Scene.Native", ""));
    }
}
