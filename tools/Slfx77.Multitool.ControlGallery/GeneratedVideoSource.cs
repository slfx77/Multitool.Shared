using System.Runtime.InteropServices.WindowsRuntime;
using Windows.Media.Core;
using Windows.Media.MediaProperties;
using Windows.Media.Playback;

namespace Slfx77.Multitool.ControlGallery;

/// <summary>Generates finite moving BGRA video with marked image edges for native layout acceptance.</summary>
internal sealed class GeneratedVideoSource : IDisposable
{
    private const int Width = 320;
    private const int Height = 180;
    private const int FramesPerSecond = 12;
    private readonly int _frameCount;
    private readonly object _gate = new();
    private readonly MediaStreamSource _stream;
    private readonly MediaSource _source;
    private int _nextFrame;
    private bool _disposed;

    /// <summary>Creates a seekable native source whose samples are generated on demand without buffering the video.</summary>
    /// <param name="durationSeconds">The finite generated duration, from one second through one day.</param>
    /// <exception cref="ArgumentOutOfRangeException">The duration is outside the bounded fixture range.</exception>
    internal GeneratedVideoSource(int durationSeconds = 30)
    {
        if (durationSeconds is < 1 or > 86400) throw new ArgumentOutOfRangeException(nameof(durationSeconds));
        _frameCount = FramesPerSecond * durationSeconds;
        var properties = VideoEncodingProperties.CreateUncompressed(MediaEncodingSubtypes.Bgra8, Width, Height);
        properties.FrameRate.Numerator = FramesPerSecond;
        properties.FrameRate.Denominator = 1;
        _stream = new MediaStreamSource(new VideoStreamDescriptor(properties))
        {
            CanSeek = true,
            Duration = TimeSpan.FromSeconds(durationSeconds),
            BufferTime = TimeSpan.Zero
        };
        _stream.Starting += OnStarting;
        _stream.SampleRequested += OnSampleRequested;
        _source = MediaSource.CreateFromMediaStreamSource(_stream);
        Player = new MediaPlayer { Source = _source, AutoPlay = false, Volume = 0.17 };
    }

    /// <summary>The gallery-owned native player borrowed by the actual shared preview.</summary>
    internal MediaPlayer Player { get; }

    /// <summary>Detaches sample production and disposes the player after its borrowed preview has detached.</summary>
    public void Dispose()
    {
        lock (_gate)
        {
            if (_disposed) return;
            _disposed = true;
            _stream.Starting -= OnStarting;
            _stream.SampleRequested -= OnSampleRequested;
        }

        Player.Pause();
        Player.Source = null;
        Player.Dispose();
        _source.Dispose();
    }

    /// <summary>Aligns explicit seeks to the generated frame cadence while retaining ordinary pause/resume position.</summary>
    /// <param name="sender">The retained stream requesting playback or seek preparation.</param>
    /// <param name="args">The optional explicit start position and its native completion request.</param>
    private void OnStarting(MediaStreamSource sender, MediaStreamSourceStartingEventArgs args)
    {
        lock (_gate)
        {
            if (_disposed) return;
            if (args.Request.StartPosition is { } position)
                _nextFrame = Math.Clamp((int)Math.Floor(position.TotalSeconds * FramesPerSecond), 0, _frameCount);
            args.Request.SetActualStartPosition(TimeSpan.FromSeconds((double)_nextFrame / FramesPerSecond));
        }
    }

    /// <summary>Returns one bounded frame with bright edge markers and a moving stripe, or signals end of stream.</summary>
    /// <param name="sender">The retained stream requesting its next frame.</param>
    /// <param name="args">The native video-sample request completed synchronously.</param>
    private void OnSampleRequested(MediaStreamSource sender, MediaStreamSourceSampleRequestedEventArgs args)
    {
        lock (_gate)
        {
            if (_disposed || _nextFrame >= _frameCount)
            {
                args.Request.Sample = null;
                return;
            }

            var pixels = new byte[Width * Height * 4];
            for (var y = 0; y < Height; y++)
            for (var x = 0; x < Width; x++)
            {
                var offset = (y * Width + x) * 4;
                pixels[offset] = (byte)(x * 255 / (Width - 1));
                pixels[offset + 1] = (byte)(y * 255 / (Height - 1));
                pixels[offset + 2] = (byte)(Math.Abs(x - _nextFrame * 7 % Width) < 6 ? 255 : 48);
                pixels[offset + 3] = 255;
                if (y < 4 || y >= Height - 4 || x < 4 || x >= Width - 4)
                {
                    pixels[offset] = 0;
                    pixels[offset + 1] = 255;
                    pixels[offset + 2] = 255;
                }
            }

            var sample = MediaStreamSample.CreateFromBuffer(pixels.AsBuffer(), TimeSpan.FromSeconds((double)_nextFrame / FramesPerSecond));
            sample.Duration = TimeSpan.FromSeconds(1d / FramesPerSecond);
            args.Request.Sample = sample;
            _nextFrame++;
        }
    }
}
