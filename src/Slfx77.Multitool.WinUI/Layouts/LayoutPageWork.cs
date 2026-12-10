// SPDX-License-Identifier: 0BSD

using Slfx77.Multitool.Core.Concurrency;
using Slfx77.Multitool.Core.Layouts;

namespace Slfx77.Multitool.WinUI.Layouts;

internal sealed class LayoutPageWork : IAsyncDisposable
{
    private readonly LatestOnlyJob _requests = new(maximumConcurrency: 1);

    internal Task RenderAsync(Func<CancellationToken, Task<ILayoutDocument>> open, int requested,
        Action<RenderedLayoutPage> publish, CancellationToken cancellationToken = default) =>
        _requests.RunOnContextAsync(async token =>
        {
            var document = await open(token);
            token.ThrowIfCancellationRequested();
            var cursor = LayoutPageCursor.At(requested, document.PageCount);
            var pixels = cursor.PageCount == 0
                ? null
                : await Task.Run(() => document.Draw(cursor.Page, token), token);
            return new RenderedLayoutPage(document, cursor, pixels);
        }, publish, cancellationToken);

    internal void Cancel() => _requests.Cancel();

    public ValueTask DisposeAsync() => _requests.DisposeAsync();
}

internal sealed record RenderedLayoutPage(ILayoutDocument Document, LayoutPageCursor Cursor, byte[]? Pixels);
