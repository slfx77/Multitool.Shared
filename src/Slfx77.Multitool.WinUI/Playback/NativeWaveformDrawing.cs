using Windows.Foundation;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Data;
using Microsoft.UI.Xaml.Markup;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Shapes;
using Slfx77.Multitool.Core.Media;
using Path = Microsoft.UI.Xaml.Shapes.Path;

namespace Slfx77.Multitool.WinUI.Playback;

/// <summary>Builds bounded native channel geometry only when an envelope or its layout changes.</summary>
internal sealed class NativeWaveformDrawing : IDisposable
{
    /// <summary>
    ///     The played layer's path: the accent fill as a theme resource, so light, dark, high contrast (the system
    ///     highlight color) and a changed accent follow without code. The unplayed layer and the marker keep the owner's
    ///     foreground (BMT review update 141: the played part in the accent color).
    /// </summary>
    private const string PlayedPathMarkup =
        "<Path xmlns=\"http://schemas.microsoft.com/winfx/2006/xaml/presentation\" StrokeThickness=\"1\" " +
        "Fill=\"{ThemeResource AccentFillColorDefaultBrush}\" Stroke=\"{ThemeResource AccentFillColorDefaultBrush}\" />";

    /// <summary>The least height in a side panel, where one or two channels share it.</summary>
    internal const double LowHeight = 64;

    /// <summary>The height beside a file preview, which has more room than a line of dialogue.</summary>
    internal const double FileHeight = 112;

    private readonly Border _marker = new() { Width = 1, IsHitTestVisible = false };
    private readonly Control _owner;
    private readonly Canvas _played = new() { IsHitTestVisible = false, Opacity = 0.9 };
    private readonly RectangleGeometry _playedClip = new();
    private readonly Canvas _unplayed = new() { IsHitTestVisible = false, Opacity = 0.3 };
    private double _durationSeconds;
    private AudioWaveformEnvelope? _envelope;
    private double _fraction;

    /// <summary>Creates a retained drawing group with independently owned played and unplayed geometries.</summary>
    internal NativeWaveformDrawing(Control owner)
    {
        _owner = owner;
        View = new Grid { Height = 96, IsHitTestVisible = false };
        _played.Clip = _playedClip;
        View.Children.Add(_unplayed);
        View.Children.Add(_played);
        _marker.HorizontalAlignment = HorizontalAlignment.Left;
        _marker.SetBinding(Border.BackgroundProperty, ForegroundBinding());
        View.Children.Add(_marker);
        View.SizeChanged += OnSizeChanged;
    }

    /// <summary>The frame's height in a side panel, or zero outside one.</summary>
    internal double PanelHeight
    {
        get;
        set
        {
            field = value;
            View.Height = LeastHeight;
        }
    }

    /// <summary>The noninteractive bounded drawing behind the native range control.</summary>
    internal Grid View { get; }

    /// <summary>Detaches the only layout observer and releases all source-derived geometry.</summary>
    public void Dispose()
    {
        View.SizeChanged -= OnSizeChanged;
        _envelope = null;
        _unplayed.Children.Clear();
        _played.Children.Clear();
    }

    /// <summary>Replaces the previous immutable snapshot and preserves source-channel separation.</summary>
    internal void SetEnvelope(AudioWaveformEnvelope? envelope, double durationSeconds)
    {
        _envelope = envelope;
        _durationSeconds = durationSeconds;
        View.Height = Math.Clamp((envelope?.Channels ?? 2) * 32, LeastHeight, 384);
        Rebuild();
    }

    // The frame around a low drawing takes one pixel on each side.
    private double LeastHeight => PanelHeight > 0 ? PanelHeight - 2 : 96;

    /// <summary>Moves only a clip and marker; playback never reconstructs channel geometry.</summary>
    internal void SetPosition(double fraction)
    {
        _fraction = double.IsFinite(fraction) ? Math.Clamp(fraction, 0, 1) : 0;
        var width = Math.Max(0, View.ActualWidth);
        var height = Math.Max(0, View.ActualHeight);
        _playedClip.Rect = new Rect(0, 0, width * _fraction, height);
        _marker.Margin = new Thickness(Math.Max(0, width * _fraction - 0.5), 0, 0, 0);
    }

    /// <summary>Rebuilds at most 2,048 columns per channel after an actual size change.</summary>
    private void OnSizeChanged(object sender, SizeChangedEventArgs args)
    {
        Rebuild();
    }

    /// <summary>Converts each exact column interval to a signed, per-channel polygon in the visible source timeline.</summary>
    private void Rebuild()
    {
        _unplayed.Children.Clear();
        _played.Children.Clear();
        var width = View.ActualWidth;
        var height = View.ActualHeight;
        if (_envelope is not { BinCount: > 0 } envelope || !double.IsFinite(width) || width <= 0 || height <= 0)
        {
            SetPosition(_fraction);
            return;
        }

        var columns = new AudioWaveformColumns(envelope,
            (int)Math.Clamp(Math.Ceiling(width), 1, AudioWaveformColumns.MaximumColumns));
        var seconds = _durationSeconds > 0
            ? _durationSeconds
            : Math.Max(envelope.ProcessedFrames, envelope.TotalFrames ?? 0) / (double)envelope.SampleRate;
        if (seconds <= 0)
        {
            return;
        }

        var scaleX = width / seconds / envelope.SampleRate;
        var channelHeight = height / envelope.Channels;
        for (var channel = 0; channel < envelope.Channels; channel++)
        {
            var center = (channel + 0.5) * channelHeight;
            var scaleY = Math.Max(1, channelHeight * 0.5 - 3);
            var points = new List<Point>(columns.Count * 4);
            for (var column = 0; column < columns.Count; column++)
            {
                var y = center - columns.GetPeak(column, channel).Maximum * scaleY;
                points.Add(new Point(Math.Min(width, columns.GetStartFrame(column) * scaleX), y));
                points.Add(new Point(Math.Min(width, columns.GetEndFrame(column) * scaleX), y));
            }

            for (var column = columns.Count - 1; column >= 0; column--)
            {
                var y = center - columns.GetPeak(column, channel).Minimum * scaleY;
                points.Add(new Point(Math.Min(width, columns.GetEndFrame(column) * scaleX), y));
                points.Add(new Point(Math.Min(width, columns.GetStartFrame(column) * scaleX), y));
            }

            _unplayed.Children.Add(CreatePath(points, false));
            _played.Children.Add(CreatePath(points, true));
        }

        SetPosition(_fraction);
    }

    /// <summary>Uses the containing native control's theme-aware foreground, including high-contrast changes.</summary>
    private Binding ForegroundBinding()
    {
        return new Binding { Source = _owner, Path = new PropertyPath(nameof(Control.Foreground)) };
    }

    /// <summary>Builds a path with its own native geometry and a visible baseline for exact silence.</summary>
    /// <param name="points">Nonempty bounded channel coordinates, reused as values between the two layers.</param>
    /// <param name="played">True for the played layer (accent color), false for the unplayed one (foreground).</param>
    /// <returns>A path owning its geometry, figure, segment and native point collection.</returns>
    private Path CreatePath(List<Point> points, bool played)
    {
        // WinUI geometry objects cannot be attached to both paths. Only coordinate values are shared.
        var nativePoints = new PointCollection();
        foreach (var point in points)
        {
            nativePoints.Add(point);
        }

        var figure = new PathFigure { StartPoint = points[0], IsClosed = true, IsFilled = true };
        figure.Segments.Add(new PolyLineSegment { Points = nativePoints });
        var geometry = new PathGeometry();
        geometry.Figures.Add(figure);
        if (played)
        {
            var accented = (Path)XamlReader.Load(PlayedPathMarkup);
            accented.Data = geometry;
            return accented;
        }

        var path = new Path { Data = geometry, StrokeThickness = 1 };
        path.SetBinding(Shape.FillProperty, ForegroundBinding());
        path.SetBinding(Shape.StrokeProperty, ForegroundBinding());
        return path;
    }
}
