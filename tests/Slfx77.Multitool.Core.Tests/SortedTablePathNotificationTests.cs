using Slfx77.Multitool.Core.Presentation;
using Xunit;

namespace Slfx77.Multitool.Core.Tests;

/// <summary>Checks that reflected path normalization and queued root-change matching use the same segments.</summary>
public sealed class SortedTablePathNotificationTests
{
    /// <summary>Checks normalized direct, padded and empty-segment paths after a normal root notification.</summary>
    /// <param name="path">The authored equivalent public-property path.</param>
    [Theory]
    [InlineData("Child.Name")]
    [InlineData(" Child . . Name ")]
    [InlineData(". . Child..Name. ")]
    public void NormalizedPathReordersAfterOrdinaryRootNotification(string path)
    {
        var first = new SortedTablePathTestRow(new SortedTableTestRow("clip1"));
        var second = new SortedTablePathTestRow(new SortedTableTestRow("clip2"));
        var queue = new SortedTableTestQueue();
        using var view = new SortedTableView(new object[] { second, first }, queue.TryEnqueue, static () => null);
        view.SetSort(path, ascending: true);
        Assert.Equal([first, second], view.Cast<object?>());

        first.ReplaceChild(new SortedTableTestRow("clip3"));
        Assert.Equal(1, queue.PendingCount);
        queue.Drain();
        Assert.Equal([second, first], view.Cast<object?>());
        Assert.Equal("clip3", TablePropertyValue.Get(first, path));

        first.ReplaceChild(null);
        queue.Drain();
        Assert.Equal([first, second], view.Cast<object?>());
    }

    /// <summary>Checks unrelated parent notifications and documents the unsupported independent nested-observer boundary.</summary>
    [Fact]
    public void UnrelatedAndNestedNotificationsDoNotQueueButAllPropertiesDoes()
    {
        var child = new SortedTableTestRow("clip1");
        var first = new SortedTablePathTestRow(child);
        var second = new SortedTablePathTestRow(new SortedTableTestRow("clip2"));
        var queue = new SortedTableTestQueue();
        using var view = new SortedTableView(new object[] { second, first }, queue.TryEnqueue, static () => null);
        view.SetSort(" Child . . Name ", ascending: true);

        first.Notify("Unrelated");
        child.Rename("clip3");
        Assert.Equal(0, child.ObserverCount);
        Assert.Equal(0, queue.PendingCount);
        Assert.Equal([first, second], view.Cast<object?>());

        first.Notify(null);
        Assert.Equal(1, queue.PendingCount);
        queue.Drain();
        Assert.Equal([second, first], view.Cast<object?>());
    }
}
