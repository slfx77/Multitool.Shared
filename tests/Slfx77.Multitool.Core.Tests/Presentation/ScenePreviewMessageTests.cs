// SPDX-License-Identifier: 0BSD

using Slfx77.Multitool.Core.Localization;
using Slfx77.Multitool.Core.Presentation;
using Xunit;

namespace Slfx77.Multitool.Core.Tests.Presentation;

/// <summary>Pins what a scene preview's message holds, how it compares and the captions the preview adds to it.</summary>
public sealed class ScenePreviewMessageTests
{
    private static readonly string[] HostParts = ["texture wibble: figure regions not read", "spline appendage"];

    /// <summary>A message keeps the host's texts as given and copies the parts left out.</summary>
    [Fact]
    public void MessageKeepsTheHostsTextsAndCopiesTheParts()
    {
        var parts = new List<string>(HostParts);
        var message = new ScenePreviewMessage("Not drawn in the native view.", "line one\nline two", parts, true);
        parts.Add("added after");
        parts[0] = "changed after";
        Assert.Equal("Not drawn in the native view.", message.Summary);
        Assert.Equal("line one\nline two", message.Reason);
        Assert.Equal(HostParts, message.NotDrawn);
        Assert.True(message.IsLoading);
    }

    /// <summary>A blank reason counts as none, and no parts give an empty list rather than null.</summary>
    /// <param name="reason">A reason with nothing to read.</param>
    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("  \n ")]
    public void BlankReasonAndMissingPartsAreNone(string? reason)
    {
        var message = new ScenePreviewMessage("No geometry in this file.", reason);
        Assert.Null(message.Reason);
        Assert.Empty(message.NotDrawn);
        Assert.False(message.IsLoading);
    }

    /// <summary>A summary is required, and so is every part that is named.</summary>
    [Fact]
    public void SummaryAndEveryPartAreRequired()
    {
        Assert.ThrowsAny<ArgumentException>(() => new ScenePreviewMessage(null!));
        Assert.ThrowsAny<ArgumentException>(() => new ScenePreviewMessage(" "));
        Assert.ThrowsAny<ArgumentException>(() => new ScenePreviewMessage("Summary", null, ["sky", " "]));
        Assert.ThrowsAny<ArgumentException>(() => new ScenePreviewMessage("Summary", null, ["sky", null!]));
    }

    /// <summary>
    ///     Two messages that say the same are equal, so setting one again changes nothing; a part in another order, a
    ///     different reason or loading state is a different message.
    /// </summary>
    /// <remarks>Near miss: record equality on the list compares references, so equal lists would differ.</remarks>
    [Fact]
    public void MessagesThatSayTheSameAreEqual()
    {
        var first = new ScenePreviewMessage("Summary", "Reason", ["sky", "traffic"]);
        var second = new ScenePreviewMessage("Summary", "Reason", new List<string> { "sky", "traffic" });
        Assert.Equal(first, second);
        Assert.Equal(first.GetHashCode(), second.GetHashCode());
        Assert.NotEqual(first, new ScenePreviewMessage("Summary", "Reason", ["traffic", "sky"]));
        Assert.NotEqual(first, new ScenePreviewMessage("Summary", "Other", ["sky", "traffic"]));
        Assert.NotEqual(first, new ScenePreviewMessage("Summary", "Reason", ["sky", "traffic"], true));
        Assert.NotEqual(first, new ScenePreviewMessage("summary", "Reason", ["sky", "traffic"]));
    }

    /// <summary>The captions the preview adds to a message exist in the shared catalog.</summary>
    /// <param name="key">The caption's key.</param>
    [Theory]
    [InlineData("SceneMessage.Name")]
    [InlineData("SceneMessage.NotDrawn")]
    [InlineData("SceneMessage.Loading")]
    public void PreviewCaptionsAreLocalized(string key)
    {
        var text = SharedStrings.Create().GetString(key);
        Assert.False(string.IsNullOrWhiteSpace(text));
        Assert.NotEqual(key, text);
    }
}
