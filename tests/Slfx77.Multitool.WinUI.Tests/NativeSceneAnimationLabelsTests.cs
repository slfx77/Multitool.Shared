using Slfx77.Multitool.WinUI.Direct3D12.Scenes;
using Xunit;

namespace Slfx77.Multitool.WinUI.Tests;

/// <summary>Checks copied display-only labels against original clip ordinals without XAML or a graphics device.</summary>
public sealed class NativeSceneAnimationLabelsTests
{
    /// <summary>Later caller mutations cannot rename a prepared presentation or reorder its clip identities.</summary>
    [Fact]
    public void LabelsSnapshotInputAndRetainOriginalIndexOrder()
    {
        string?[] source = ["idle.gr2", "run.gr2", "idle.gr2"];
        var labels = new NativeSceneAnimationLabels(source);
        source[0] = "replaced.gr2";
        source[1] = null;
        Assert.Equal(3, labels.Count);
        Assert.Equal("idle.gr2", labels.GetDisplayName(0, "same authored name"));
        Assert.Equal("run.gr2", labels.GetDisplayName(1, "same authored name"));
        Assert.Equal("idle.gr2", labels.GetDisplayName(2, "different authored name"));
        labels.RequireClipCount(3);
    }

    /// <summary>Missing captions preserve valid source names verbatim, including unnamed and whitespace-only clips.</summary>
    /// <param name="label">An omitted or blank optional caption.</param>
    /// <param name="authoredName">The original name, which remains valid even when blank.</param>
    [Theory]
    [InlineData(null, @"D:\source\idle.max")]
    [InlineData("", "D:/source/idle.max")]
    [InlineData(" \t", "  source name  ")]
    [InlineData(null, "")]
    [InlineData(" ", " \t")]
    public void BlankLabelsPreserveAuthoredNames(string? label, string authoredName)
    {
        var labels = new NativeSceneAnimationLabels([label]);
        Assert.Equal(authoredName, labels.GetDisplayName(0, authoredName));
    }

    /// <summary>An explicit caption is displayed exactly, without trimming or deriving a different source identity.</summary>
    [Fact]
    public void ExplicitLabelsRetainTheirText()
    {
        var labels = new NativeSceneAnimationLabels([" idle.gr2 "]);
        Assert.Equal(" idle.gr2 ", labels.GetDisplayName(0, "source"));
    }

    /// <summary>Both shorter and longer snapshots are rejected before a different document can be bound.</summary>
    /// <param name="clipCount">A document count that differs from the two supplied labels.</param>
    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(3)]
    public void LabelCountMustMatchTheWholeDocument(int clipCount)
    {
        var labels = new NativeSceneAnimationLabels(["first", "second"]);
        Assert.Throws<ArgumentException>(() => labels.RequireClipCount(clipCount));
    }

    /// <summary>No animation is a valid empty snapshot; invalid ordinals and null inputs remain explicit errors.</summary>
    [Fact]
    public void EmptySnapshotsAndInvalidArgumentsAreExplicit()
    {
        var empty = new NativeSceneAnimationLabels([]);
        empty.RequireClipCount(0);
        Assert.Equal(0, empty.Count);
        Assert.Throws<ArgumentOutOfRangeException>(() => empty.GetDisplayName(0, ""));
        var labels = new NativeSceneAnimationLabels([null]);
        Assert.Throws<ArgumentOutOfRangeException>(() => labels.GetDisplayName(-1, ""));
        Assert.Throws<ArgumentOutOfRangeException>(() => labels.GetDisplayName(1, ""));
        Assert.Throws<ArgumentOutOfRangeException>(() => labels.RequireClipCount(-1));
        Assert.Throws<ArgumentNullException>(() => labels.GetDisplayName(0, null!));
        Assert.Throws<ArgumentNullException>(() => new NativeSceneAnimationLabels(null!));
    }
}
