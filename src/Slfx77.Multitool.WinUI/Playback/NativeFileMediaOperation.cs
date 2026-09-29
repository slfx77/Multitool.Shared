using System.Runtime.ExceptionServices;
using Windows.Graphics.DirectX;
using Windows.Media.Core;
using Windows.Media.Playback;
using Microsoft.Graphics.Canvas;
using Microsoft.UI;
using Slfx77.Multitool.Core.Media;
using Slfx77.Multitool.Media.Video;

namespace Slfx77.Multitool.WinUI.Playback;

/// <summary>Owns one offscreen native decoder and serializes event handling, frame copies and retirement.</summary>
internal sealed class NativeFileMediaOperation : IDisposable
{
    private static readonly TimeSpan Deadline = TimeSpan.FromSeconds(20);
    private readonly CancellationToken _cancellationToken;
    private readonly int? _cellPixels;

    private readonly TaskCompletionSource<NativeFileMediaResult> _completion =
        new(TaskCreationOptions.RunContinuationsAsynchronously);

    private readonly object _gate = new();
    private bool _captureReady;
    private CanvasDevice? _device;
    private bool _disposed;
    private bool _frameAvailable;
    private int _height;
    private MediaPlaybackItem? _item;
    private MediaFileMetadata? _metadata;
    private MediaPlayer? _player;
    private bool _seeking;
    private MediaSource? _source;
    private CanvasRenderTarget? _surface;
    private NativeMediaTrackSupport? _trackSupport;
    private int _width;

    /// <summary>Creates only managed ownership state; native initialization follows inside the caller's disposal scope.</summary>
    private NativeFileMediaOperation(int? cellPixels, CancellationToken cancellationToken)
    {
        _cellPixels = cellPixels;
        _cancellationToken = cancellationToken;
    }

    /// <summary>Whether retirement or an already committed result prohibits further native work.</summary>
    private bool Inactive => _disposed || _completion.Task.IsCompleted;

    /// <summary>Drains the active event/copy gate, rejects late callbacks and closes every native source and graphics owner.</summary>
    /// <remarks>
    ///     Native disposal occurs outside the gate so a native close waiting for a late callback cannot deadlock it.
    ///     Synchronous decoder/GPU calls must finish before their resources are released; the deadline cancels managed waits.
    /// </remarks>
    public void Dispose()
    {
        lock (_gate)
        {
            if (_disposed) return;
            _disposed = true;
            _captureReady = false;
        }

        Exception? failure = null;
        if (_trackSupport is { } trackSupport) Release(trackSupport.Dispose, ref failure);
        if (_player is { } player)
        {
            Release(() => player.MediaOpened -= OnOpened, ref failure);
            Release(() => player.MediaFailed -= OnFailed, ref failure);
            Release(() => player.MediaEnded -= OnEnded, ref failure);
            Release(() => player.VideoFrameAvailable -= OnFrame, ref failure);
            Release(() => player.PlaybackSession.SeekCompleted -= OnSeekCompleted, ref failure);
            Release(() => player.Source = null, ref failure);
            Release(player.Dispose, ref failure);
        }

        if (_source is { } source) Release(source.Dispose, ref failure);
        if (_surface is { } surface) Release(surface.Dispose, ref failure);
        if (_device is { } device) Release(device.Dispose, ref failure);
        _item = null;
        _trackSupport = null;
        _source = null;
        _player = null;
        _surface = null;
        _device = null;
        if (failure is not null) ExceptionDispatchInfo.Capture(failure).Throw();
    }

    /// <summary>Runs one bounded native operation and releases all source owners before publishing its result.</summary>
    /// <param name="path">The caller-retained immutable absolute file path.</param>
    /// <param name="cellPixels">Null for metadata only, otherwise the already validated poster dimension bound.</param>
    /// <param name="cancellationToken">The original caller cancellation token.</param>
    /// <returns>Only managed metadata and owned pixels; all native resources have been disposed.</returns>
    internal static async Task<NativeFileMediaResult> ReadAsync(string path, int? cellPixels,
        CancellationToken cancellationToken)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(path);
        if (!Path.IsPathFullyQualified(path) || !Uri.TryCreate(path, UriKind.Absolute, out var uri) || !uri.IsFile)
            throw new ArgumentException("Native media probing requires an absolute local file path.", nameof(path));
        cancellationToken.ThrowIfCancellationRequested();
        using var deadline = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        deadline.CancelAfter(Deadline);
        using var operation = new NativeFileMediaOperation(cellPixels, deadline.Token);
        try
        {
            operation.Open(uri);
            var result = await operation._completion.Task.WaitAsync(deadline.Token).ConfigureAwait(false);
            cancellationToken.ThrowIfCancellationRequested();
            return result;
        }
        catch (OperationCanceledException error) when (!cancellationToken.IsCancellationRequested)
        {
            throw new TimeoutException("The Windows media probe or poster did not complete within 20 seconds.", error);
        }
        catch (OperationCanceledException)
        {
            throw new OperationCanceledException(cancellationToken);
        }
    }

    /// <summary>Installs handlers before opening a muted source, without creating any XAML or system transport surface.</summary>
    private void Open(Uri uri)
    {
        lock (_gate)
        {
            _cancellationToken.ThrowIfCancellationRequested();
            _source = MediaSource.CreateFromUri(uri);
            _item = new MediaPlaybackItem(_source);
            _trackSupport = new NativeMediaTrackSupport(_item, OnTrackFailure);
            _player = new MediaPlayer();
            _player.AutoPlay = false;
            _player.IsMuted = true;
            _player.Volume = 0;
            _player.IsVideoFrameServerEnabled = _cellPixels is not null;
            _player.CommandManager.IsEnabled = false;
            _player.MediaOpened += OnOpened;
            _player.MediaFailed += OnFailed;
            _player.MediaEnded += OnEnded;
            _player.VideoFrameAvailable += OnFrame;
            _player.PlaybackSession.SeekCompleted += OnSeekCompleted;
            _player.Source = _item;
        }
    }

    /// <summary>Snapshots resolved metadata and either completes the probe or prepares exactly one poster request.</summary>
    private void OnOpened(MediaPlayer sender, object args)
    {
        lock (_gate)
        {
            if (Inactive) return;
            try
            {
                _cancellationToken.ThrowIfCancellationRequested();
                _trackSupport!.Activate();
                var session = sender.PlaybackSession;
                var width = checked((int)session.NaturalVideoWidth);
                var height = checked((int)session.NaturalVideoHeight);
                var audioCount = checked(_item!.AudioTracks.Count);
                var videoCount = checked(_item.VideoTracks.Count);
                var duration = _source!.Duration;
                if (duration is null && session.NaturalDuration > TimeSpan.Zero) duration = session.NaturalDuration;
                if (duration < TimeSpan.Zero || audioCount + (long)videoCount == 0)
                    throw new InvalidDataException("Windows resolved no playable tracks or an invalid media duration.");
                var hasDimensions = videoCount > 0 && width > 0 && height > 0;
                _metadata = new MediaFileMetadata(duration, audioCount, videoCount,
                    hasDimensions ? width : null, hasDimensions ? height : null);
                if (_cellPixels is null || videoCount == 0)
                {
                    Complete(null);
                    return;
                }

                PrepareSurface(width, height, _cellPixels.Value);
                var position = VideoPosterPosition.GetDefaultPosition(duration, session.CanSeek);
                if (position > TimeSpan.Zero)
                {
                    _frameAvailable = false;
                    _seeking = true;
                    session.Position = position;
                }
                else
                {
                    _captureReady = true;
                    if (_frameAvailable)
                    {
                        CopyFrame(sender);
                        return;
                    }
                }

                sender.Play();
            }
            catch (Exception error)
            {
                Fail(error);
            }
        }
    }

    /// <summary>Admits natural video dimensions before allocating one aspect-fitted GPU output surface.</summary>
    private void PrepareSurface(int width, int height, int maximum)
    {
        if (width <= 0 || height <= 0 || (long)width * height > VideoPoster.MaximumSourcePixels)
            throw new InvalidDataException(
                "Native video dimensions are unavailable or exceed the shared poster source-pixel limit.");
        var scale = Math.Min(1d, maximum / (double)Math.Max(width, height));
        _width = Math.Max(1, (int)Math.Floor(width * scale));
        _height = Math.Max(1, (int)Math.Floor(height * scale));
        _cancellationToken.ThrowIfCancellationRequested();
        _device = new CanvasDevice();
        _surface = new CanvasRenderTarget(_device, _width, _height, 96,
            DirectXPixelFormat.B8G8R8A8UIntNormalized, CanvasAlphaMode.Ignore);
        using var drawing = _surface.CreateDrawingSession();
        drawing.Clear(Colors.Black);
    }

    /// <summary>Admits subsequent frame notifications only after the requested native seek has completed.</summary>
    private void OnSeekCompleted(MediaPlaybackSession sender, object args)
    {
        lock (_gate)
        {
            if (Inactive || !_seeking) return;
            _seeking = false;
            _captureReady = true;
        }
    }

    /// <summary>Copies a current frame only while this operation owns the active surface and selected seek generation.</summary>
    private void OnFrame(MediaPlayer sender, object args)
    {
        lock (_gate)
        {
            if (Inactive) return;
            _frameAvailable = true;
            if (!_captureReady || _seeking) return;
            try
            {
                CopyFrame(sender);
            }
            catch (Exception error)
            {
                Fail(error);
            }
        }
    }

    /// <summary>Reads one bounded BGRA surface into owned storage and converts it in place to opaque RGBA.</summary>
    private void CopyFrame(MediaPlayer sender)
    {
        _cancellationToken.ThrowIfCancellationRequested();
        sender.CopyFrameToVideoSurface(_surface!);
        _cancellationToken.ThrowIfCancellationRequested();
        var pixels = _surface!.GetPixelBytes();
        if (pixels.Length != checked(_width * _height * 4))
            throw new InvalidDataException("The native poster surface returned an inconsistent pixel buffer.");
        for (var offset = 0; offset < pixels.Length; offset += 4)
        {
            if ((offset & 16383) == 0) _cancellationToken.ThrowIfCancellationRequested();
            (pixels[offset], pixels[offset + 2]) = (pixels[offset + 2], pixels[offset]);
            pixels[offset + 3] = byte.MaxValue;
        }

        _cancellationToken.ThrowIfCancellationRequested();
        Complete(new DecodedImage(_width, _height, pixels));
    }

    /// <summary>Returns no poster when a resolved video reaches its end without delivering an available frame.</summary>
    private void OnEnded(MediaPlayer sender, object args)
    {
        lock (_gate)
        {
            if (Inactive) return;
            if (_metadata is null) Fail(new InvalidDataException("Windows ended media before resolving its metadata."));
            else Complete(null);
        }
    }

    /// <summary>Preserves native decoder failures instead of claiming missing audio or unsupported files are empty media.</summary>
    private void OnFailed(MediaPlayer sender, MediaPlayerFailedEventArgs args)
    {
        lock (_gate)
        {
            if (Inactive) return;
            var message = $"Windows media decoding failed ({args.Error}): {args.ErrorMessage}";
            Fail((Exception?)NativeMediaUnsupportedException.TryCreate((int)args.Error, args.ExtendedErrorCode, message)
                 ?? new InvalidDataException(message, args.ExtendedErrorCode));
        }
    }

    /// <summary>Rejects selected unsupported tracks even when another stream allowed the native player to open.</summary>
    private void OnTrackFailure(Exception error)
    {
        lock (_gate)
        {
            if (Inactive) return;
            Fail(error);
        }
    }

    /// <summary>Publishes managed output asynchronously so disposal never runs inline within a native event callback.</summary>
    private void Complete(DecodedImage? poster)
    {
        _captureReady = false;
        _completion.TrySetResult(new NativeFileMediaResult(_metadata!, poster));
    }

    /// <summary>Captures callback failures on the awaiting operation rather than throwing across the native event boundary.</summary>
    private void Fail(Exception error)
    {
        _captureReady = false;
        _completion.TrySetException(error);
    }

    /// <summary>Attempts every independent release while preserving the first cleanup failure and its original stack.</summary>
    private static void Release(Action release, ref Exception? failure)
    {
        try
        {
            release();
        }
        catch (Exception error)
        {
            failure ??= error;
        }
    }
}
