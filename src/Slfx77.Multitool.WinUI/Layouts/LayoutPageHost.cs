// SPDX-License-Identifier: 0BSD

using System.Diagnostics;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation.Peers;
using Microsoft.UI.Xaml.Controls;
using Slfx77.Multitool.Core.Browsing;
using Slfx77.Multitool.Core.Layouts;
using Slfx77.Multitool.WinUI.Images;
using Slfx77.Multitool.WinUI.Workspaces;
using UiLocalization = Slfx77.Multitool.WinUI.Localization.Localization;

namespace Slfx77.Multitool.WinUI.Layouts;

internal sealed class LayoutPageHost(ImagePreviewControl picture, TextBlock status, DocumentWorkspace workspace) : IAsyncDisposable
{
    private readonly LayoutPageWork _work = new();
    private BrowserSnapshot? _snapshot;
    private LayoutCatalog _catalog = LayoutCatalog.Empty;
    private ILayoutDocument? _document;
    private CancellationTokenSource? _request;
    private LayoutPageCursor _cursor;

    internal LayoutEntry? Entry { get; private set; }
    internal int Page => _cursor.Page;

    internal void SetSource(BrowserSnapshot? snapshot, LayoutCatalog catalog)
    {
        CancelRequest();
        _snapshot = snapshot;
        _catalog = catalog;
        Entry = null;
        _document = null;
        _cursor = default;
        Blank();
    }

    internal void Show(LayoutEntry entry, int page)
    {
        if (Entry != entry)
        {
            _document = null;
        }

        Entry = entry;
        _ = ShowPageAsync(page);
    }

    internal void TurnPage(int step)
    {
        if (_request is null && _document is not null && _cursor.Step(step) is { } target)
        {
            _ = ShowPageAsync(target.Page);
        }
    }

    public ValueTask DisposeAsync()
    {
        SetSource(null, LayoutCatalog.Empty);
        return _work.DisposeAsync();
    }

    private void CancelRequest()
    {
        var request = _request;
        _request = null;
        request?.Cancel();
        _work.Cancel();
    }

    private void Blank()
    {
        picture.Clear();
        picture.SetLoading(false);
        picture.Visibility = Visibility.Collapsed;
        ClearStatus();
        workspace.SetPage(0, 0);
    }

    private void ClearStatus() => UiLocalization.SetRaw(status, TextBlock.TextProperty, string.Empty);

    private async Task ShowPageAsync(int requested)
    {
        CancelRequest();
        _cursor = LayoutPageCursor.At(requested, _document?.PageCount ?? int.MaxValue);
        if (Entry is not { } entry || _snapshot is not { } snapshot || snapshot.CancellationToken.IsCancellationRequested)
        {
            Blank();
            return;
        }

        var catalog = _catalog;
        using var request = CancellationTokenSource.CreateLinkedTokenSource(snapshot.CancellationToken);
        _request = request;
        var token = request.Token;
        bool IsCurrent() => ReferenceEquals(_request, request) && !token.IsCancellationRequested;

        picture.Clear();
        picture.Visibility = Visibility.Visible;
        picture.SetLoading(true);
        ClearStatus();
        ShowPageNumber(busy: true);

        var cachedDocument = _document;
        async Task<ILayoutDocument> OpenDocumentAsync(CancellationToken cancellationToken)
        {
            if (cachedDocument is not null)
            {
                return cachedDocument;
            }

            await using var lease = snapshot.AcquireLease();
            return await Task.Run(() => catalog.Open(entry, snapshot.Source, cancellationToken), cancellationToken);
        }

        try
        {
            await _work.RenderAsync(OpenDocumentAsync, requested, Publish, token);
        }
        catch (OperationCanceledException) when (token.IsCancellationRequested)
        {
        }
        catch (Exception error)
        {
            if (!IsCurrent())
            {
                return;
            }

            Trace.TraceWarning("Cannot draw layout {0}, page {1}: {2}", entry.Title, requested + 1L, error);
            picture.Visibility = Visibility.Collapsed;
            ShowStatus("Layouts.Unavailable");
        }
        finally
        {
            if (ReferenceEquals(_request, request))
            {
                _request = null;
                picture.SetLoading(false);
                ShowPageNumber(busy: token.IsCancellationRequested);
            }
        }

        void Publish(RenderedLayoutPage page)
        {
            if (!IsCurrent())
            {
                return;
            }

            _document = page.Document;
            _cursor = page.Cursor;
            if (page.Pixels is not { } pixels)
            {
                picture.Visibility = Visibility.Collapsed;
                ShowStatus("Layouts.NoPages");
                return;
            }

            picture.SetSource(BitmapHelper.CreateFromBgra(page.Document.Width, page.Document.Height, pixels));
        }
    }

    private void ShowStatus(string key)
    {
        UiLocalization.BindShared(status, TextBlock.TextProperty, key);
        Announce(status);
    }

    // An entry whose document is not open yet has no page count.
    private void ShowPageNumber(bool busy)
    {
        if (_document is { } document)
        {
            workspace.SetPage(_cursor.Number, document.PageCount, busy);
        }
        else
        {
            workspace.SetPage(0, 0);
        }
    }

    private static void Announce(TextBlock text)
    {
        var peer = FrameworkElementAutomationPeer.FromElement(text) ??
                   FrameworkElementAutomationPeer.CreatePeerForElement(text);
        peer?.RaiseAutomationEvent(AutomationEvents.LiveRegionChanged);
    }
}
