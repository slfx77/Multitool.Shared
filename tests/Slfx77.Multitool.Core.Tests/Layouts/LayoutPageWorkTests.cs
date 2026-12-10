// SPDX-License-Identifier: 0BSD

using Slfx77.Multitool.Core.Layouts;
using Slfx77.Multitool.WinUI.Layouts;
using Xunit;

namespace Slfx77.Multitool.Core.Tests.Layouts;

public sealed class LayoutPageWorkTests
{
    private static readonly TimeSpan TestWait = TimeSpan.FromSeconds(10);

    [Fact]
    public async Task ReplacingAPageRequestWaitsForTheEarlierDrawAndPublishesOnlyTheNewPage()
    {
        var token = TestContext.Current.CancellationToken;
        await using var work = new LayoutPageWork();
        using var release = new ManualResetEventSlim();
        var entered = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var secondEntered = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var document = new TestDocument(page =>
        {
            if (page == 0)
            {
                entered.SetResult();
                Assert.True(release.Wait(TestWait, token));
            }
            else
            {
                secondEntered.SetResult();
            }
        });
        List<int> published = [];
        var earlier = work.RenderAsync(_ => Task.FromResult<ILayoutDocument>(document), 0,
            page => published.Add(page.Cursor.Page), token);
        await entered.Task.WaitAsync(TestWait, token);

        var later = work.RenderAsync(_ =>
        {
            Assert.True(release.IsSet);
            return Task.FromResult<ILayoutDocument>(document);
        }, 1,
            page => published.Add(page.Cursor.Page), token);
        try
        {
            Assert.False(later.IsCompleted);
            Assert.False(secondEntered.Task.IsCompleted);
        }
        finally
        {
            release.Set();
        }

        await Task.WhenAll(earlier, later).WaitAsync(TestWait, token);
        Assert.Equal([1], published);
    }

    [Fact]
    public async Task RetiringTheSourceDrainsTheRunningDrawAndSuppressesItsPublication()
    {
        var token = TestContext.Current.CancellationToken;
        await using var work = new LayoutPageWork();
        using var source = CancellationTokenSource.CreateLinkedTokenSource(token);
        using var release = new ManualResetEventSlim();
        var entered = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var document = new TestDocument(_ =>
        {
            entered.SetResult();
            Assert.True(release.Wait(TestWait, token));
        });
        var published = false;
        var render = work.RenderAsync(_ => Task.FromResult<ILayoutDocument>(document), 0,
            _ => published = true, source.Token);
        await entered.Task.WaitAsync(TestWait, token);

        await source.CancelAsync();
        var retirement = work.DisposeAsync().AsTask();
        try
        {
            Assert.False(retirement.IsCompleted);
        }
        finally
        {
            release.Set();
        }

        await Task.WhenAll(render, retirement).WaitAsync(TestWait, token);
        Assert.False(published);
    }

    private sealed class TestDocument(Action<int> onDraw) : ILayoutDocument
    {
        public int PageCount => 2;
        public int Width => 1;
        public int Height => 1;

        public byte[] Draw(int pageIndex, CancellationToken cancellationToken)
        {
            onDraw(pageIndex);
            return [0, 0, 0, 255];
        }
    }
}
