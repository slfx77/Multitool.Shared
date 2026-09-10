using Microsoft.UI.Dispatching;
using Slfx77.Multitool.Core.Media;

namespace Slfx77.Multitool.WinUI.Images;

/// <summary>Runs AWT's bounded thumbnail pipeline with application-owned decoders and exact references.</summary>
public sealed class ThumbnailLoader<TReference> : IDisposable where TReference : notnull
{
    private readonly DispatcherQueue _dispatcher;
    private readonly int _cellPixels;
    private readonly double _deviceScale;
    private ThumbnailSession<TReference>? _session;
    private bool _disposed;

    /// <summary>Creates a loader for one gallery's device-pixel cell size and presentation dispatcher.</summary>
    public ThumbnailLoader(DispatcherQueue dispatcher, int cellPixels, double deviceScale)
    {
        ArgumentNullException.ThrowIfNull(dispatcher);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(cellPixels);
        if (!double.IsFinite(deviceScale) || deviceScale <= 0) throw new ArgumentOutOfRangeException(nameof(deviceScale));
        _dispatcher = dispatcher;
        _cellPixels = cellPixels;
        _deviceScale = deviceScale;
    }

    /// <summary>Publishes a new source before cancelling and draining the old source's decoder.</summary>
    /// <param name="decode">Returns a fitted, owned RGBA buffer; expected format failures return null.</param>
    /// <param name="cancellationToken">The source snapshot's retirement token.</param>
    public void BeginSession(Func<TReference, int, CancellationToken, DecodedImage?> decode, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(decode);
        ObjectDisposedException.ThrowIf(_disposed, this);
        var next = new ThumbnailSession<TReference>(decode, Work, cancellationToken);
        Interlocked.Exchange(ref _session, next)?.Dispose();
    }

    /// <summary>Stops decoding before the source owner releases its resources.</summary>
    public void ClearSession() => Interlocked.Exchange(ref _session, null)?.Dispose();

    /// <summary>Queues one realized tile without duplicating an existing visual or pending request.</summary>
    public void Request(ThumbnailItem<TReference> item)
    {
        ArgumentNullException.ThrowIfNull(item);
        var session = Volatile.Read(ref _session);
        if (session is null) return;
        if (!ReferenceEquals(item.SessionIdentity, session.Identity))
        {
            item.Reset();
            item.SessionIdentity = session.Identity;
        }
        if (item.Thumbnail is not null || !item.TryBeginRequest(session.Identity)) return;
        if (!session.Worker.Enqueue(item)) item.EndRequest(session.Identity);
    }

    /// <summary>Releases the current worker and all cached decoded images once.</summary>
    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        ClearSession();
    }

    /// <summary>Skips recycled tiles, then decodes and publishes through two source-generation checks.</summary>
    private void Work(ThumbnailSession<TReference> session, ThumbnailItem<TReference> item)
    {
        if (!item.IsRealized || !ReferenceEquals(item.SessionIdentity, session.Identity))
        { item.EndRequest(session.Identity); return; }
        byte[]? bgra = null;
        var width = 0;
        var height = 0;
        try
        {
            if (!session.Cache.TryGet(item.Reference, out var fitted))
            {
                session.Token.ThrowIfCancellationRequested();
                fitted = session.Decode(item.Reference, _cellPixels, session.Token);
                session.Token.ThrowIfCancellationRequested();
                session.Cache.Set(item.Reference, fitted);
            }
            if (fitted is not null)
            {
                width = fitted.Width;
                height = fitted.Height;
                bgra = BitmapHelper.ToPremultipliedBgra(fitted.Pixels.Span);
            }
        }
        catch (OperationCanceledException) when (session.Token.IsCancellationRequested)
        { item.EndRequest(session.Identity); return; }
        catch (Exception error) when (error is InvalidDataException or ArgumentException or OverflowException or IOException or IndexOutOfRangeException)
        { /* One bad image retains the existing failed-tile behavior. */ }
        if (session.Token.IsCancellationRequested) { item.EndRequest(session.Identity); return; }
        if (!_dispatcher.TryEnqueue(() =>
        {
            if (session.Token.IsCancellationRequested || !ReferenceEquals(Volatile.Read(ref _session), session)
                || !ReferenceEquals(item.SessionIdentity, session.Identity) || !item.IsRealized)
            { item.EndRequest(session.Identity); return; }
            item.EndRequest(session.Identity);
            item.SetThumbnail(bgra is null ? null : BitmapHelper.CreateFromBgra(width, height, bgra), _deviceScale);
        })) item.EndRequest(session.Identity);
    }
}
