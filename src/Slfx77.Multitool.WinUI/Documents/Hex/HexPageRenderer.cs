// SPDX-License-Identifier: 0BSD

using Slfx77.Multitool.Core.Documents;
using Slfx77.Multitool.Core.Documents.Hex;

namespace Slfx77.Multitool.WinUI.Documents.Hex;

/// <summary>
///     Reads and shows the hex view's current page: the visible rows of Hex mode through the page cache and the run
///     planner, or the decoded page of Text mode, with the position and status lines.
/// </summary>
/// <remarks>
///     <para>
///         Every <see cref="Render" /> supersedes the one before it: the earlier read is canceled and its bytes, if
///         they still arrive, are dropped, as is everything read for a session that retired meanwhile. Bytes already in
///         RAM are shown at once; the loading status appears only while a read waits for the source. A Text-mode step
///         back is first moved to a character start (<see cref="HexNavigator.AlignText" />), and the page then reads
///         four bytes more than <see cref="HexNavigator.TextPageBytes" /> so its last character is whole, as AWE read
///         it.
///     </para>
///     <para>
///         A failed read settles <see cref="HexViewStatus.Failed" /> and is reported; a canceled one settles
///         <see cref="HexViewStatus.Canceled" /> unless the view canceled it quietly because it was hidden. Use on the
///         view's UI thread.
///     </para>
/// </remarks>
internal sealed class HexPageRenderer
{
    private readonly HexNavigator _navigator;
    private readonly Action<Exception> _report;
    private readonly HexRows _rows;
    private readonly Action<bool> _stateChanged;
    private readonly HexPositionLine _status;
    private readonly HexTextPresenter _text;
    private readonly HexViewTheme _theme;
    private CancellationTokenSource? _cancellation;
    private bool _quiet;
    private long _request;

    /// <summary>Draws into the view's parts, all borrowed.</summary>
    /// <param name="navigator">The view's position.</param>
    /// <param name="rows">The Hex-mode columns.</param>
    /// <param name="text">The Text-mode page.</param>
    /// <param name="status">The position and status lines.</param>
    /// <param name="theme">The palette for the run colors.</param>
    /// <param name="stateChanged">
    ///     Called when <see cref="IsReading" /> changed (false) or a Text page moved the position or its page length
    ///     (true); the view refreshes its commands and bars.
    /// </param>
    /// <param name="report">Receives read failures; it must not throw.</param>
    /// <exception cref="ArgumentNullException">An argument is null.</exception>
    public HexPageRenderer(HexNavigator navigator, HexRows rows, HexTextPresenter text,
        HexPositionLine status, HexViewTheme theme, Action<bool> stateChanged, Action<Exception> report)
    {
        ArgumentNullException.ThrowIfNull(navigator);
        ArgumentNullException.ThrowIfNull(rows);
        ArgumentNullException.ThrowIfNull(text);
        ArgumentNullException.ThrowIfNull(status);
        ArgumentNullException.ThrowIfNull(theme);
        ArgumentNullException.ThrowIfNull(stateChanged);
        ArgumentNullException.ThrowIfNull(report);
        _navigator = navigator;
        _rows = rows;
        _text = text;
        _status = status;
        _theme = theme;
        _stateChanged = stateChanged;
        _report = report;
    }

    /// <summary>Whether the latest render waits for the source.</summary>
    public bool IsReading { get; private set; }

    /// <summary>Reads and shows the navigator's current page of a session, superseding any earlier render.</summary>
    /// <param name="session">The shown source's session.</param>
    /// <param name="encoding">The Text-mode encoding.</param>
    /// <param name="highlightOffset">The first highlighted source offset, or null.</param>
    /// <param name="highlightLength">The highlighted byte count.</param>
    /// <exception cref="ArgumentNullException">The session is null.</exception>
    public void Render(HexSourceSession session, AssetContentEncoding encoding, long? highlightOffset,
        int highlightLength)
    {
        ArgumentNullException.ThrowIfNull(session);
        _cancellation?.Cancel();
        var cancellation = new CancellationTokenSource();
        _cancellation = cancellation;
        _quiet = false;
        IsReading = false;
        var highlight = highlightOffset is { } start && highlightLength > 0
            ? (start, start + highlightLength)
            : (0L, 0L);
        _ = RenderAsync(session, encoding, highlight, cancellation, ++_request);
    }

    /// <summary>Cancels the render in flight.</summary>
    /// <param name="quiet">True when the view is hidden: the cancel leaves the status as it was.</param>
    public void Cancel(bool quiet)
    {
        _quiet = quiet;
        _cancellation?.Cancel();
        _cancellation = null;
    }

    /// <summary>Runs one render and turns its failure into a status and a report.</summary>
    private async Task RenderAsync(HexSourceSession session, AssetContentEncoding encoding,
        (long Start, long End) highlight, CancellationTokenSource cancellation, long request)
    {
        var token = cancellation.Token;
        try
        {
            if (_navigator.Mode == HexViewMode.Hex)
            {
                await RenderRowsAsync(session, highlight, request, token);
            }
            else
            {
                await RenderTextAsync(session, encoding, request, token);
            }
        }
        catch (OperationCanceledException) when (token.IsCancellationRequested ||
                                                 session.Source.SourceCancellation.IsCancellationRequested)
        {
            if (IsCurrent(session, request) && !_quiet)
            {
                _status.Settle(HexViewStatus.Canceled);
            }
        }
        catch (Exception error)
        {
            if (IsCurrent(session, request))
            {
                _status.Settle(HexViewStatus.Failed, error.Message);
                _report(error);
            }
        }
        finally
        {
            if (ReferenceEquals(_cancellation, cancellation))
            {
                _cancellation = null;
            }

            cancellation.Dispose();
            if (IsCurrent(session, request) && IsReading)
            {
                IsReading = false;
                _stateChanged(false);
            }
        }
    }

    /// <summary>Hex mode: reads the visible rows and hands their planned runs to the columns.</summary>
    private async Task RenderRowsAsync(HexSourceSession session, (long Start, long End) highlight, long request,
        CancellationToken token)
    {
        var top = _navigator.TopOffset;
        var topRow = _navigator.TopRow;
        var count = (int)Math.Min((long)(_navigator.VisibleRows + _rows.PartialRows) * HexRowLayout.BytesPerRow, ByteWindowCache.WindowBytes);
        var bytes = await ReadAsync(session, top, count, token);
        if (bytes is null || !IsCurrent(session, request))
        {
            return;
        }

        var planner = session.Planner(_theme.Palette);
        var rows = (bytes.Length + HexRowLayout.BytesPerRow - 1) / HexRowLayout.BytesPerRow;
        _rows.Show(session.Layout.OffsetColumn(topRow, rows),
            planner.PlanHexColumn(bytes, top, highlight.Start, highlight.End),
            _rows.TintsText
                ? planner.PlanTintedAsciiColumn(bytes, top, highlight.Start, highlight.End)
                : planner.PlanAsciiColumn(bytes, top, highlight.Start, highlight.End));
        _status.ShowPosition(session.Layout, top, top + bytes.Length);
        _status.ShowSettled();
    }

    /// <summary>Text mode: aligns a step back, reads the page and decodes it.</summary>
    private async Task RenderTextAsync(HexSourceSession session, AssetContentEncoding encoding, long request,
        CancellationToken token)
    {
        if (_navigator.TextNeedsAlignment)
        {
            var windowOffset = _navigator.TextAlignmentWindowOffset;
            var window = await ReadAsync(session, windowOffset, HexNavigator.TextAlignmentWindowBytes, token);
            if (window is null || !IsCurrent(session, request))
            {
                return;
            }

            _ = _navigator.AlignText(window, windowOffset, encoding);
        }

        var offset = _navigator.TextOffset;
        var bytes = await ReadAsync(session, offset, HexNavigator.TextPageBytes + 4, token);
        if (bytes is null || !IsCurrent(session, request))
        {
            return;
        }

        var page = AssetContentFormatting.FormatText(bytes, offset, encoding);
        _navigator.SetTextPageByteCount(page.ConsumedByteCount);
        _text.Show(page.Text);
        _status.ShowPosition(session.Layout, offset, offset + page.ConsumedByteCount);
        _status.SettleTextPage(page.HadInvalidBytes);
        _stateChanged(true);
    }

    /// <summary>Reads through the cache, showing the loading status only when the bytes are not in RAM.</summary>
    private async Task<byte[]?> ReadAsync(HexSourceSession session, long offset, int count, CancellationToken token)
    {
        var pending = session.Cache.ReadLatestAsync(offset, count, token);
        if (!pending.IsCompleted && !IsReading)
        {
            IsReading = true;
            _status.ShowLoading();
            _stateChanged(false);
        }

        return await pending;
    }

    /// <summary>Whether a render is the latest and its session is still shown.</summary>
    private bool IsCurrent(HexSourceSession session, long request) => request == _request && !session.IsRetired;
}
